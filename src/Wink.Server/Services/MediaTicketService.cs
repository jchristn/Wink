namespace Wink.Server.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Serialization;
    using Wink.Core.Settings;
    using Wink.Server.Classes;

    /// <summary>
    /// Makes and checks media links. Video players and image tags cannot send an Authorization header, so the link itself
    /// carries an encrypted, short-lived ticket. Opening a link checks the caller's session and permissions again.
    /// </summary>
    public class MediaTicketService
    {
        #region Public-Members

        /// <summary>
        /// Path that media links start with.
        /// </summary>
        public const string BasePath = "/api/v1/media/";

        #endregion

        #region Private-Members

        private const string _Purpose = "media-ticket";

        private static readonly TimeSpan _CacheLifetime = TimeSpan.FromSeconds(10);

        private readonly SecretProtector _Protector;
        private readonly AuthenticationService _Authentication;
        private readonly AuthorizationService _Authorization;
        private readonly Func<WinkSettings> _Settings;

        // A live viewer asks for several files a second, so a ticket that just passed is accepted again for a few seconds.
        private readonly ConcurrentDictionary<string, DateTime> _Checked = new ConcurrentDictionary<string, DateTime>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="protector">Encrypts tickets.</param>
        /// <param name="authentication">Checks that the caller is still signed in.</param>
        /// <param name="authorization">Checks that the caller may still see the camera.</param>
        /// <param name="settings">Current settings.</param>
        public MediaTicketService(SecretProtector protector, AuthenticationService authentication, AuthorizationService authorization, Func<WinkSettings> settings)
        {
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _Authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Make a link.
        /// </summary>
        /// <param name="context">Request context of the caller.</param>
        /// <param name="kind">What the link opens.</param>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="resourceId">Event identifier, recording identifier, or live stream key.</param>
        /// <param name="suffix">End of the path, for example "/recording.mp4".</param>
        /// <param name="contentType">Content type.</param>
        /// <returns>Link.</returns>
        public MediaLink Create(RequestContext context, MediaTicketKindEnum kind, string cameraId, string resourceId, string suffix, string contentType)
        {
            MediaTicket ticket = new MediaTicket
            {
                Kind = kind,
                CameraId = cameraId,
                ResourceId = resourceId,
                PrincipalType = context.PrincipalType,
                PrincipalId = context.PrincipalId,
                SessionId = context.SessionId,
                ExpiresUtc = DateTime.UtcNow.AddMinutes(_Settings().Security.MediaLinkLifetimeMinutes)
            };
            return new MediaLink { Url = BasePath + _Protector.Protect(_Purpose, WinkSerializer.Serialize(ticket)) + suffix, ExpiresUtc = ticket.ExpiresUtc, ContentType = contentType };
        }

        /// <summary>
        /// Check a ticket.
        /// </summary>
        /// <param name="value">Ticket from the link.</param>
        /// <param name="kind">What the link should open.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Ticket, or null when it is not valid, has expired, or the caller has lost access.</returns>
        public async Task<MediaTicket?> ReadAsync(string? value, MediaTicketKindEnum kind, CancellationToken token = default)
        {
            string? json = _Protector.Unprotect(_Purpose, value);
            if (json == null) return null;

            MediaTicket? ticket;
            try
            {
                ticket = WinkSerializer.Deserialize<MediaTicket>(json);
            }
            catch (JsonException)
            {
                return null;
            }

            DateTime now = DateTime.UtcNow;
            if (ticket == null || ticket.Kind != kind || ticket.ExpiresUtc <= now) return null;

            DateTime checkedUtc;
            if (_Checked.TryGetValue(value!, out checkedUtc) && now - checkedUtc < _CacheLifetime) return ticket;
            if (!await StillAllowedAsync(ticket, token).ConfigureAwait(false))
            {
                _Checked.TryRemove(value!, out _);
                return null;
            }

            _Checked[value!] = now;
            return ticket;
        }

        /// <summary>
        /// Forget old checks.
        /// </summary>
        public void Sweep()
        {
            DateTime cutoff = DateTime.UtcNow - _CacheLifetime;
            foreach (string key in _Checked.Where(kvp => kvp.Value < cutoff).Select(kvp => kvp.Key).ToList())
            {
                _Checked.TryRemove(key, out _);
            }
        }

        #endregion

        #region Private-Methods

        private async Task<bool> StillAllowedAsync(MediaTicket ticket, CancellationToken token)
        {
            RequestContext context = new RequestContext();
            string? error;
            if (ticket.SessionId != null) error = await _Authentication.ResumeSessionAsync(context, ticket.SessionId, token).ConfigureAwait(false);
            else if (ticket.PrincipalType == PrincipalTypeEnum.Credential && ticket.PrincipalId != null) error = await _Authentication.ResumeCredentialAsync(context, ticket.PrincipalId, token).ConfigureAwait(false);
            else return ticket.PrincipalType == PrincipalTypeEnum.Administrator && !String.IsNullOrEmpty(_Settings().Security.AdminApiKey);

            if (error != null || (context.TenantId != ticket.TenantId && !context.IsAdmin)) return false;

            ResourceTypeEnum resourceType = ticket.Kind == MediaTicketKindEnum.Live ? ResourceTypeEnum.Camera
                : ticket.Kind == MediaTicketKindEnum.Recording ? ResourceTypeEnum.Recording
                : ResourceTypeEnum.Event;
            AuthorizationResultEnum result = await _Authorization.AuthorizeAsync(context, new RoutePermission(resourceType, OperationTypeEnum.Read), token).ConfigureAwait(false);
            return result == AuthorizationResultEnum.Permitted && context.AllowsCamera(ticket.CameraId);
        }

        #endregion
    }
}
