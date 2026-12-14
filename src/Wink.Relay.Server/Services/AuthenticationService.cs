namespace Wink.Relay.Server.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Exceptions;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Observability;
    using Wink.Relay.Core.Security;
    using Wink.Relay.Core.Services;
    using Wink.Relay.Core.Settings;
    using Wink.Relay.Server.Classes;

    /// <summary>
    /// Works out who is calling. A Wink server signs each request with its secret key (x-access-key, x-date, x-nonce, and
    /// x-signature); the publisher sends x-api-key. A request may carry only one scheme, and a raw secret key is never accepted.
    /// Failed signatures are counted per access key, and a key with too many in a minute is locked out for a while.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class AuthenticationService
    {
        #region Private-Members

        private const int _MaxTrackedKeys = 50000;
        private static readonly TimeSpan _TouchInterval = TimeSpan.FromMinutes(1);
        private static readonly Regex _NoncePattern = new Regex("^[A-Za-z0-9_\\-]{22,128}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly DatabaseDriverBase _Database;
        private readonly ServerService _Servers;
        private readonly Func<RelaySettings> _Settings;
        private readonly AuditService _Audit;
        private readonly SlidingWindowCounter _Failures = new SlidingWindowCounter(TimeSpan.FromMinutes(1));
        private readonly ConcurrentDictionary<string, DateTime> _LockedUntil = new ConcurrentDictionary<string, DateTime>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="servers">Server secrets.</param>
        /// <param name="settings">Live settings.</param>
        /// <param name="audit">Audit trail.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public AuthenticationService(DatabaseDriverBase database, ServerService servers, Func<RelaySettings> settings, AuditService audit)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Servers = servers ?? throw new ArgumentNullException(nameof(servers));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Audit = audit ?? throw new ArgumentNullException(nameof(audit));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Authenticate a request and fill in the context.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="headers">Request headers.</param>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path as received, without the query.</param>
        /// <param name="query">Query string as received, or null.</param>
        /// <param name="body">Body bytes, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="RelayRequestException">Thrown with 400 for more than one scheme, 401 when the caller is not
        /// authenticated (ServerDisabled for a disabled server), and 429 for a locked-out access key.</exception>
        public async Task AuthenticateAsync(RequestContext context, NameValueCollection headers, string method, string path, string? query, byte[]? body, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(headers);

            string? adminKey = Value(headers[Constants.AdminKeyHeader]);
            string? accessKey = Value(headers[Constants.AccessKeyHeader]);
            string? signature = Value(headers[Constants.SignatureHeader]);
            string? secretKey = Value(headers[Constants.SecretKeyHeader]);
            bool signed = accessKey != null || signature != null;
            int schemes = (adminKey != null ? 1 : 0) + (signed ? 1 : 0) + (secretKey != null ? 1 : 0);

            if (schemes > 1)
            {
                RelayMetrics.RecordAuth("mixed", "failure");
                throw new RelayRequestException(ApiErrorEnum.BadRequest, 400, "Use one authentication scheme per request: either a signature or the admin key.");
            }

            if (secretKey != null)
            {
                RelayMetrics.RecordAuth("secret", "failure");
                throw Unauthorized("Sending the secret key is not accepted. Sign the request with x-access-key, x-date, x-nonce, and x-signature.");
            }

            if (adminKey != null)
            {
                AuthenticateAdmin(context, adminKey, method, path);
                return;
            }

            if (!signed)
            {
                RelayMetrics.RecordAuth("none", "failure");
                throw Unauthorized("Sign the request with x-access-key, x-date, x-nonce, and x-signature.");
            }

            await AuthenticateSignatureAsync(context, headers, accessKey, signature, method, path, query, body, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Forget old failures and expired lockouts.
        /// </summary>
        public void Sweep()
        {
            DateTime now = DateTime.UtcNow;
            _Failures.Sweep(now);
            foreach (KeyValuePair<string, DateTime> kvp in _LockedUntil)
            {
                if (kvp.Value <= now) _LockedUntil.TryRemove(kvp.Key, out _);
            }
        }

        #endregion

        #region Private-Methods

        private void AuthenticateAdmin(RequestContext context, string presented, string method, string path)
        {
            string? configured = _Settings().Security.AdminKey;
            if (String.IsNullOrWhiteSpace(configured) || !SecretHasher.FixedTimeEquals(configured, presented))
            {
                RelayMetrics.RecordAuth("admin", "failure");
                _Audit.Record(context, AuditEventTypeEnum.AdminDenied, AuditResultEnum.Failure, method + " " + path + (String.IsNullOrWhiteSpace(configured) ? ": admin routes are off" : ": wrong admin key"), null, "admin");
                throw Unauthorized(String.IsNullOrWhiteSpace(configured) ? "The admin routes are off: no admin key is configured." : "The admin key is not correct.");
            }

            context.IsAuthenticated = true;
            context.PrincipalType = PrincipalTypeEnum.Admin;
            context.PrincipalId = "admin";
            context.PrincipalName = "admin";
            RelayMetrics.RecordAuth("admin", "success");
            _Audit.Record(context, AuditEventTypeEnum.AdminAccess, AuditResultEnum.Success, method + " " + path);
        }

        private async Task AuthenticateSignatureAsync(RequestContext context, NameValueCollection headers, string? accessKey, string? signature, string method, string path, string? query, byte[]? body, CancellationToken token)
        {
            RelaySettings settings = _Settings();
            if (accessKey == null || signature == null) throw Refuse("Send x-access-key, x-date, x-nonce, and x-signature together.");
            if (accessKey.Length > 128) throw Refuse("The access key is not valid.");
            EnsureNotLockedOut(accessKey);

            string? date = Value(headers[Constants.DateHeader]);
            string? nonce = Value(headers[Constants.NonceHeader]);
            if (date == null || nonce == null) throw Refuse("Send x-access-key, x-date, x-nonce, and x-signature together.");

            DateTime now = DateTime.UtcNow;
            DateTimeOffset signedAt;
            if (!date.EndsWith("Z", StringComparison.Ordinal) && !Regex.IsMatch(date, "[+-][0-9]{2}:[0-9]{2}$"))
                throw Refuse("x-date must be an RFC 3339 time in UTC, such as 2026-12-14T21:14:00Z.");
            if (!DateTimeOffset.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out signedAt))
                throw Refuse("x-date must be an RFC 3339 time in UTC, such as 2026-12-14T21:14:00Z.");
            if (Math.Abs((now - signedAt.UtcDateTime).TotalSeconds) > settings.Security.ClockSkewSeconds)
                throw Refuse("x-date is more than " + settings.Security.ClockSkewSeconds + " seconds from the relay's clock. Check the server's clock.");
            if (!_NoncePattern.IsMatch(nonce)) throw Refuse("x-nonce must be at least 16 random bytes in base64url.");

            RegisteredServer? server = await _Database.Servers.ReadByAccessKeyAsync(accessKey, token).ConfigureAwait(false);
            string canonical = RequestSignature.Canonicalize(method, path, query, date, nonce, body);
            bool matches = false;
            if (server != null)
            {
                foreach (string secret in _Servers.UsableSecrets(server, now))
                {
                    if (RequestSignature.Matches(RequestSignature.Sign(secret, canonical), signature)) matches = true;
                }
            }

            if (!matches)
            {
                RecordFailure(context, accessKey);
                throw Refuse("The signature does not match. Check the secret key and how the request is canonicalized.");
            }

            // The nonce is remembered only for a valid signature, so a stranger cannot use up a server's nonces.
            if (!await _Database.Nonces.TryAddAsync(accessKey, nonce, now.AddSeconds(settings.Security.ClockSkewSeconds * 2), token).ConfigureAwait(false))
                throw Refuse("This nonce was already used. Send a new x-nonce with every request.");

            if (!server!.Active)
            {
                RelayMetrics.RecordAuth("signature", "disabled");
                throw new RelayRequestException(ApiErrorEnum.ServerDisabled, 401, "The publisher disabled this server" + (String.IsNullOrWhiteSpace(server.DisabledReason) ? "." : ": " + server.DisabledReason));
            }

            context.IsAuthenticated = true;
            context.PrincipalType = PrincipalTypeEnum.Server;
            context.PrincipalId = server.Id;
            context.PrincipalName = server.Name;
            context.Server = server;
            RelayMetrics.RecordAuth("signature", "success");
            if (server.LastUsedUtc == null || now - server.LastUsedUtc.Value > _TouchInterval || server.LastSourceIp != context.SourceIp)
                await _Database.Servers.SetLastUsedAsync(server.Id, now, context.SourceIp, token).ConfigureAwait(false);
        }

        private void EnsureNotLockedOut(string accessKey)
        {
            DateTime until;
            if (!_LockedUntil.TryGetValue(accessKey, out until)) return;
            DateTime now = DateTime.UtcNow;
            if (until <= now)
            {
                _LockedUntil.TryRemove(accessKey, out _);
                return;
            }

            RelayMetrics.RecordAuth("signature", "rate_limited");
            RelayMetrics.RecordRateLimited("lockout");
            throw RelayRequestException.TooMany("Too many requests with a wrong signature for this access key. Try again later.", (int)Math.Ceiling((until - now).TotalSeconds));
        }

        private void RecordFailure(RequestContext context, string accessKey)
        {
            SecuritySettings security = _Settings().Security;
            if (_Failures.Count > _MaxTrackedKeys) Sweep();
            DateTime now = DateTime.UtcNow;
            int retryAfter;
            if (_Failures.TryAdd(accessKey, 1, security.MaxBadSignaturesPerMinute - 1, now, out retryAfter)) return;

            _Failures.Release(accessKey, Int32.MaxValue);
            _LockedUntil[accessKey] = now.AddMinutes(security.LockoutMinutes);
            _Audit.Record(context, AuditEventTypeEnum.AuthLockout, AuditResultEnum.Failure,
                "Locked out for " + security.LockoutMinutes + " minute(s) after " + security.MaxBadSignaturesPerMinute + " wrong signatures in a minute.", null, accessKey);
        }

        private static RelayRequestException Refuse(string message)
        {
            RelayMetrics.RecordAuth("signature", "failure");
            return Unauthorized(message);
        }

        private static RelayRequestException Unauthorized(string message)
        {
            return new RelayRequestException(ApiErrorEnum.AuthenticationFailed, 401, message);
        }

        private static string? Value(string? header)
        {
            return String.IsNullOrWhiteSpace(header) ? null : header.Trim();
        }

        #endregion
    }
}
