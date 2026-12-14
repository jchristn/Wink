namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Exceptions;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Observability;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Security;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Registers servers, rotates their secret keys, and reads the secrets that may sign a request.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class ServerService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Database;
        private readonly SecretProtector _Protector;
        private readonly Func<RelaySettings> _Settings;
        private readonly SlidingWindowCounter _Registrations = new SlidingWindowCounter(TimeSpan.FromHours(1));

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Encrypts secrets.</param>
        /// <param name="settings">Live settings.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public ServerService(DatabaseDriverBase database, SecretProtector protector, Func<RelaySettings> settings)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register a server.
        /// </summary>
        /// <param name="request">Name and version.</param>
        /// <param name="sourceIp">Caller address, for the per-address limit.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The server and the one-time answer.</returns>
        /// <exception cref="RequestValidationException">Thrown when the name or version is not valid.</exception>
        /// <exception cref="RelayRequestException">Thrown with 429 past Limits.RegistrationsPerIpPerHour.</exception>
        public async Task<ServerRegistration> RegisterAsync(ServerRegisterRequest request, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            List<string> errors = new List<string>();
            string name = (request.Name ?? String.Empty).Trim();
            string? version = String.IsNullOrWhiteSpace(request.Version) ? null : request.Version.Trim();
            if (name.Length < 1 || name.Length > 128) errors.Add("Name must be 1 to 128 characters.");
            if (version != null && version.Length > 64) errors.Add("Version must be at most 64 characters.");
            if (errors.Count > 0) throw new RequestValidationException(errors);

            int retryAfter;
            if (!_Registrations.TryAdd(sourceIp ?? "unknown", 1, _Settings().Limits.RegistrationsPerIpPerHour, DateTime.UtcNow, out retryAfter))
            {
                RelayMetrics.RecordRegistration("rate_limited");
                RelayMetrics.RecordRateLimited("registration");
                throw RelayRequestException.TooMany("Too many registrations from this address. Try again later.", retryAfter);
            }

            string secret = NewSecret();
            RegisteredServer server = new RegisteredServer
            {
                AccessKey = Constants.AccessKeyPrefix + SecretHasher.GenerateSecret(32),
                SecretEncrypted = _Protector.Protect(SecretPurposes.ServerSecret, secret),
                SecretLastFour = LastFour(secret),
                Name = name,
                Version = version,
                SourceIp = sourceIp
            };

            await _Database.Servers.CreateAsync(server, token).ConfigureAwait(false);
            RelayMetrics.RecordRegistration("success");
            return new ServerRegistration
            {
                Server = server,
                Response = new ServerRegisterResponse { ServerId = server.Id, AccessKey = server.AccessKey, SecretKey = secret, CreatedUtc = server.CreatedUtc }
            };
        }

        /// <summary>
        /// Give a server a new secret key. The previous one keeps working for Security.RotationGraceSeconds.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The new secret key, once.</returns>
        public async Task<ServerRotateResponse> RotateAsync(RegisteredServer server, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(server);
            string secret = NewSecret();
            DateTime expires = DateTime.UtcNow.AddSeconds(_Settings().Security.RotationGraceSeconds);
            server.PreviousSecretEncrypted = server.SecretEncrypted;
            server.PreviousSecretExpiresUtc = expires;
            server.SecretEncrypted = _Protector.Protect(SecretPurposes.ServerSecret, secret);
            server.SecretLastFour = LastFour(secret);
            await _Database.Servers.UpdateAsync(server, token).ConfigureAwait(false);
            return new ServerRotateResponse { AccessKey = server.AccessKey, SecretKey = secret, PreviousSecretExpiresUtc = expires };
        }

        /// <summary>
        /// The secret keys that may sign a request for a server now: the current one, and the previous one during the grace time.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="nowUtc">Current time.</param>
        /// <returns>Secret keys; empty when none can be read (for example after the encryption key changed).</returns>
        public List<string> UsableSecrets(RegisteredServer server, DateTime nowUtc)
        {
            ArgumentNullException.ThrowIfNull(server);
            List<string> secrets = new List<string>();
            string? current = _Protector.Unprotect(SecretPurposes.ServerSecret, server.SecretEncrypted);
            if (current != null) secrets.Add(current);
            if (server.PreviousSecretExpiresUtc != null && server.PreviousSecretExpiresUtc.Value > nowUtc)
            {
                string? previous = _Protector.Unprotect(SecretPurposes.ServerSecret, server.PreviousSecretEncrypted);
                if (previous != null) secrets.Add(previous);
            }

            return secrets;
        }

        /// <summary>
        /// Describe a server to itself.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record without secrets.</returns>
        public async Task<ServerSelfResponse> DescribeAsync(RegisteredServer server, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(server);
            return new ServerSelfResponse
            {
                Id = server.Id,
                AccessKey = server.AccessKey,
                Name = server.Name,
                Version = server.Version,
                SecretLastFour = server.SecretLastFour,
                PreviousSecretExpiresUtc = server.PreviousSecretExpiresUtc != null && server.PreviousSecretExpiresUtc.Value > DateTime.UtcNow ? server.PreviousSecretExpiresUtc : null,
                Active = server.Active,
                DeviceCount = await _Database.Devices.CountForServerAsync(server.Id, null, token).ConfigureAwait(false),
                ActiveDeviceCount = await _Database.Devices.CountForServerAsync(server.Id, true, token).ConfigureAwait(false),
                CreatedUtc = server.CreatedUtc,
                LastUsedUtc = server.LastUsedUtc
            };
        }

        /// <summary>
        /// Describe a server to the publisher.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Server and counts.</returns>
        public async Task<ServerDetails> DetailsAsync(RegisteredServer server, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(server);
            DateTime now = DateTime.UtcNow;
            return new ServerDetails
            {
                Server = server,
                DeviceCount = await _Database.Devices.CountForServerAsync(server.Id, null, token).ConfigureAwait(false),
                ActiveDeviceCount = await _Database.Devices.CountForServerAsync(server.Id, true, token).ConfigureAwait(false),
                PushesLast24Hours = await _Database.Pushes.CountForServerSinceAsync(server.Id, now.AddDays(-1), token).ConfigureAwait(false),
                PushesLastHour = await _Database.Pushes.CountForServerSinceAsync(server.Id, now.AddHours(-1), token).ConfigureAwait(false)
            };
        }

        /// <summary>
        /// Forget addresses with no recent registrations.
        /// </summary>
        public void Sweep()
        {
            _Registrations.Sweep(DateTime.UtcNow);
        }

        #endregion

        #region Private-Methods

        private static string NewSecret()
        {
            return Constants.SecretKeyPrefix + SecretHasher.GenerateSecret(48);
        }

        private static string LastFour(string secret)
        {
            return secret.Substring(secret.Length - 4);
        }

        #endregion
    }
}
