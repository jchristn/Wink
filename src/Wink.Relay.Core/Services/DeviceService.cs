namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Exceptions;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Security;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Registers and removes devices. Every operation is scoped to the calling server. Thread safety: safe for concurrent use.
    /// </summary>
    public class DeviceService
    {
        #region Public-Members

        /// <summary>
        /// The form of an Expo push token.
        /// </summary>
        public static readonly Regex TokenPattern = new Regex("^(ExponentPushToken|ExpoPushToken)\\[[A-Za-z0-9_\\-]{1,200}\\]$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Database;
        private readonly SecretProtector _Protector;
        private readonly Func<RelaySettings> _Settings;
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Encrypts push tokens.</param>
        /// <param name="settings">Live settings.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public DeviceService(DatabaseDriverBase database, SecretProtector protector, Func<RelaySettings> settings)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register a push token for a server, or find it when it is already registered. A token registered again becomes active.
        /// </summary>
        /// <param name="serverId">Server identifier.</param>
        /// <param name="request">Platform and token.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The device and whether it is new.</returns>
        /// <exception cref="RequestValidationException">Thrown when the token is not an Expo push token.</exception>
        /// <exception cref="RelayRequestException">Thrown with 409 when the server has Limits.DevicesPerServer active devices.</exception>
        public async Task<DeviceRegisterResult> RegisterAsync(string serverId, DeviceRegisterRequest request, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(serverId)) throw new ArgumentNullException(nameof(serverId));
            ArgumentNullException.ThrowIfNull(request);
            string pushToken = (request.Token ?? String.Empty).Trim();
            if (!TokenPattern.IsMatch(pushToken)) throw new RequestValidationException(new List<string> { "Token must be an Expo push token such as ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]." });
            if (!Enum.IsDefined(request.Platform)) throw new RequestValidationException(new List<string> { "Platform must be Ios or Android." });

            string hash = HashToken(pushToken);
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                RelayDevice? existing = await _Database.Devices.ReadByTokenHashAsync(serverId, hash, token).ConfigureAwait(false);
                if (existing != null)
                {
                    existing.Platform = request.Platform;
                    if (!existing.Active)
                    {
                        existing.Active = true;
                        existing.LastFailure = null;
                        existing.LastFailureUtc = null;
                    }

                    await _Database.Devices.UpdateAsync(existing, token).ConfigureAwait(false);
                    return new DeviceRegisterResult { Device = existing, Created = false };
                }

                long count = await _Database.Devices.CountForServerAsync(serverId, null, token).ConfigureAwait(false);
                if (count >= _Settings().Limits.DevicesPerServer)
                {
                    // A token that Expo called gone makes room for the phone's new one.
                    RelayDevice? stale = await _Database.Devices.ReadOldestInactiveAsync(serverId, token).ConfigureAwait(false);
                    if (stale == null) throw RelayRequestException.Conflict("This server already has " + count + " devices, the most allowed. Remove one first.");
                    await _Database.Devices.DeleteAsync(stale.Id, token).ConfigureAwait(false);
                }

                RelayDevice device = new RelayDevice
                {
                    ServerId = serverId,
                    Platform = request.Platform,
                    TokenEncrypted = _Protector.Protect(SecretPurposes.PushToken, pushToken),
                    TokenHash = hash
                };

                await _Database.Devices.CreateAsync(device, token).ConfigureAwait(false);
                return new DeviceRegisterResult { Device = device, Created = true };
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <summary>
        /// Delete one of a server's devices.
        /// </summary>
        /// <param name="serverId">Server identifier.</param>
        /// <param name="deviceId">Device identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="RelayRequestException">Thrown with 404 when the server has no such device.</exception>
        public async Task DeleteAsync(string serverId, string deviceId, CancellationToken token = default)
        {
            RelayDevice? device = await _Database.Devices.ReadForServerAsync(serverId, deviceId, token).ConfigureAwait(false);
            if (device == null) throw RelayRequestException.NotFound("Device", deviceId);
            await _Database.Devices.DeleteAsync(device.Id, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Read a device's push token.
        /// </summary>
        /// <param name="device">Device.</param>
        /// <returns>Token, or null when it cannot be decrypted.</returns>
        public string? ReadToken(RelayDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);
            return _Protector.Unprotect(SecretPurposes.PushToken, device.TokenEncrypted);
        }

        /// <summary>
        /// Hash a push token for lookups.
        /// </summary>
        /// <param name="pushToken">Token.</param>
        /// <returns>Lowercase hexadecimal SHA-256.</returns>
        public static string HashToken(string pushToken)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pushToken))).ToLowerInvariant();
        }

        #endregion
    }
}
