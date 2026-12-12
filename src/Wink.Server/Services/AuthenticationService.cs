namespace Wink.Server.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Observability;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;
    using Wink.Server.Classes;

    /// <summary>
    /// Works out who is calling. A request must use exactly one scheme, and always resolves to exactly one caller.
    /// </summary>
    public class AuthenticationService
    {
        #region Private-Members

        private const string _TokenPurpose = "session-token";
        private const int _MaxTrackedKeys = 50000;

        private static readonly TimeSpan _TouchInterval = TimeSpan.FromMinutes(1);

        private readonly DatabaseDriverBase _Database;
        private readonly SecretProtector _Protector;
        private readonly Func<WinkSettings> _Settings;
        private readonly AuditService _Audit;
        private readonly ConcurrentDictionary<string, Queue<DateTime>> _Failures = new ConcurrentDictionary<string, Queue<DateTime>>(StringComparer.OrdinalIgnoreCase);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Encrypts session tokens.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="audit">Audit trail.</param>
        public AuthenticationService(DatabaseDriverBase database, SecretProtector protector, Func<WinkSettings> settings, AuditService audit)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Audit = audit ?? throw new ArgumentNullException(nameof(audit));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Authenticate a request from its headers and fill in the context.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="headers">Request headers.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Null on success, or the reason for refusing.</returns>
        public async Task<string?> AuthenticateAsync(RequestContext context, NameValueCollection headers, CancellationToken token = default)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (headers == null) throw new ArgumentNullException(nameof(headers));

            string? bearer = Bearer(headers["Authorization"]);
            string? sessionToken = Value(headers["x-token"]);
            string? accessKey = Value(headers["x-access-key"]);

            if (bearer != null && sessionToken != null && bearer != sessionToken) return Refuse("token", "Authorization and x-token carry different tokens.");
            sessionToken ??= bearer;
            int schemes = new string?[] { sessionToken, accessKey }.Count(v => v != null);
            if (schemes > 1) return Refuse("mixed", "Use one sign-in method per request.");
            if (schemes < 1) return "Sign in first. Send 'Authorization: Bearer <token>' with a token from POST /v1.0/token.";

            string? error;
            string scheme;
            if (sessionToken != null)
            {
                scheme = "token";
                string? sessionId = _Protector.Unprotect(_TokenPurpose, sessionToken);
                error = sessionId == null ? "The session token is not valid." : await ResumeSessionAsync(context, sessionId, token).ConfigureAwait(false);
            }
            else
            {
                scheme = "access_key";
                error = await AuthenticateCredentialAsync(context, accessKey!, Value(headers["x-secret-key"]), token).ConfigureAwait(false);
            }

            if (error != null)
            {
                context.IsAuthenticated = false;
                return Refuse(scheme, error);
            }

            WinkMetrics.RecordAuth(scheme, "success");
            return null;
        }

        /// <summary>
        /// Sign in and create a session.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="request">Sign-in details.</param>
        /// <param name="userAgent">Caller's user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>New session.</returns>
        /// <exception cref="ApiException">Thrown with status 401 when the details are wrong, and 429 after too many failures.</exception>
        public async Task<TokenResponse> SignInAsync(RequestContext context, TokenRequest request, string? userAgent, CancellationToken token = default)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (request == null) throw new ArgumentNullException(nameof(request));

            bool byPassword = !String.IsNullOrWhiteSpace(request.Email);
            string name = (byPassword ? request.Email : request.AccessKey) ?? String.Empty;
            if (String.IsNullOrWhiteSpace(name)) throw new ArgumentException("Send Email and Password, or AccessKey and SecretKey.");
            EnsureNotLimited(context, name);

            string? error;
            if (byPassword)
            {
                UserAccount? user = await _Database.Users.ReadByEmailAsync(request.Email!, token).ConfigureAwait(false);
                bool matches = SecretHasher.VerifyPassword(request.Password, user?.PasswordHash);
                bool usable = matches && user != null && user.Active;
                if (usable) ApplyUser(context, user!);
                error = usable ? null : "The email address or password is not correct.";
                context.Scheme = AuthSchemeEnum.Password;
            }
            else
            {
                error = await AuthenticateCredentialAsync(context, request.AccessKey!, request.SecretKey, token).ConfigureAwait(false);
            }

            if (error != null)
            {
                RecordFailure(context, name);
                context.IsAuthenticated = false;
                _Audit.Record(context, AuditEventTypeEnum.LoginFailure, AuditOutcomeEnum.Failure, "Sign-in failed for " + name + ".");
                WinkMetrics.RecordAuth(byPassword ? "password" : "access_key", "failure");
                throw new ApiException(ApiErrorEnum.AuthenticationFailed, 401, error);
            }

            _Failures.TryRemove(FailureKey(context, name), out _);
            TokenResponse response = await CreateSessionAsync(context, userAgent, token).ConfigureAwait(false);
            _Audit.Record(context, AuditEventTypeEnum.LoginSuccess, AuditOutcomeEnum.Success, null);
            WinkMetrics.RecordAuth(byPassword ? "password" : "access_key", "success");
            return response;
        }

        /// <summary>
        /// Create a session for a caller that is already authenticated.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="userAgent">Caller's user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>New session.</returns>
        public async Task<TokenResponse> CreateSessionAsync(RequestContext context, string? userAgent, CancellationToken token = default)
        {
            if (context.UserId == null) throw new ArgumentException("Sign in as a user first.");

            AuthSession session = new AuthSession
            {
                UserId = context.UserId,
                CredentialId = context.PrincipalType == PrincipalTypeEnum.Credential ? context.PrincipalId : null,
                PrincipalType = context.PrincipalType,
                Scheme = context.Scheme,
                SourceIp = context.SourceIp,
                UserAgent = userAgent != null && userAgent.Length > 500 ? userAgent.Substring(0, 500) : userAgent,
                ExpiresUtc = DateTime.UtcNow.AddMinutes(_Settings().Security.SessionLifetimeMinutes)
            };
            await _Database.Sessions.CreateAsync(session, token).ConfigureAwait(false);
            context.SessionId = session.Id;
            return new TokenResponse
            {
                Token = _Protector.Protect(_TokenPurpose, session.Id), ExpiresUtc = session.ExpiresUtc, SessionId = session.Id, PrincipalName = context.PrincipalName
            };
        }

        /// <summary>
        /// Fill in the context from a stored session.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="sessionId">Session identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Null on success, or the reason for refusing.</returns>
        public async Task<string?> ResumeSessionAsync(RequestContext context, string sessionId, CancellationToken token = default)
        {
            const string ended = "The session has ended. Sign in again.";
            DateTime now = DateTime.UtcNow;
            AuthSession? session = await _Database.Sessions.ReadAsync(sessionId, token).ConfigureAwait(false);
            if (session == null || !session.Active || session.RevokedUtc != null || session.ExpiresUtc <= now) return ended;

            UserAccount? user = await ActiveUserAsync(session.UserId, token).ConfigureAwait(false);
            if (user == null) return ended;
            if (session.CredentialId != null)
            {
                Credential? credential = await _Database.Credentials.ReadAsync(session.CredentialId, token).ConfigureAwait(false);
                if (!IsUsable(credential)) return ended;
                ApplyCredential(context, credential!, user);
            }
            else ApplyUser(context, user);

            context.Scheme = AuthSchemeEnum.SessionToken;
            context.SessionId = session.Id;
            context.ExpiresUtc = session.ExpiresUtc;
            if (session.LastUsedUtc == null || now - session.LastUsedUtc.Value > _TouchInterval) await _Database.Sessions.SetLastUsedAsync(session.Id, now, token).ConfigureAwait(false);
            return null;
        }

        /// <summary>
        /// Fill in the context for a credential whose secret was checked earlier, such as when a media link was made.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="credentialId">Credential identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Null on success, or the reason for refusing.</returns>
        public async Task<string?> ResumeCredentialAsync(RequestContext context, string credentialId, CancellationToken token = default)
        {
            Credential? credential = await _Database.Credentials.ReadAsync(credentialId, token).ConfigureAwait(false);
            UserAccount? owner = credential == null ? null : await ActiveUserAsync(credential.UserId, token).ConfigureAwait(false);
            if (!IsUsable(credential) || owner == null) return "The access key no longer works.";
            ApplyCredential(context, credential!, owner);
            return null;
        }

        /// <summary>
        /// Forget old failed sign-ins.
        /// </summary>
        public void Sweep()
        {
            foreach (KeyValuePair<string, Queue<DateTime>> kvp in _Failures)
            {
                if (CountRecent(kvp.Value) < 1) _Failures.TryRemove(kvp.Key, out _);
            }
        }

        #endregion

        #region Private-Methods

        private async Task<string?> AuthenticateCredentialAsync(RequestContext context, string accessKey, string? secretKey, CancellationToken token)
        {
            const string wrong = "The access key or secret key is not correct.";
            EnsureNotLimited(context, accessKey);

            Credential? credential = accessKey.Length > 128 ? null : await _Database.Credentials.ReadByAccessKeyAsync(accessKey, token).ConfigureAwait(false);
            bool matches = !String.IsNullOrEmpty(secretKey) && SecretHasher.FixedTimeEquals(SecretHasher.HashKey(secretKey), credential?.SecretHash);
            UserAccount? owner = matches && IsUsable(credential) ? await ActiveUserAsync(credential!.UserId, token).ConfigureAwait(false) : null;
            if (owner == null)
            {
                RecordFailure(context, accessKey);
                return wrong;
            }

            ApplyCredential(context, credential!, owner);
            DateTime now = DateTime.UtcNow;
            if (credential!.LastUsedUtc == null || now - credential.LastUsedUtc.Value > _TouchInterval) await _Database.Credentials.SetLastUsedAsync(credential.Id, now, token).ConfigureAwait(false);
            return null;
        }

        private async Task<UserAccount?> ActiveUserAsync(string userId, CancellationToken token)
        {
            UserAccount? user = await _Database.Users.ReadAsync(userId, token).ConfigureAwait(false);
            if (user == null || !user.Active) return null;
            return user;
        }

        private static bool IsUsable(Credential? credential)
        {
            return credential != null && credential.Active && (credential.ExpiresUtc == null || credential.ExpiresUtc > DateTime.UtcNow);
        }

        private static void ApplyUser(RequestContext context, UserAccount user)
        {
            context.IsAuthenticated = true;
            context.PrincipalType = PrincipalTypeEnum.User;
            context.PrincipalId = user.Id;
            context.PrincipalName = user.Email;
            context.UserId = user.Id;
        }

        private static void ApplyCredential(RequestContext context, Credential credential, UserAccount owner)
        {
            context.IsAuthenticated = true;
            context.Scheme = AuthSchemeEnum.AccessKeySecret;
            context.PrincipalType = PrincipalTypeEnum.Credential;
            context.PrincipalId = credential.Id;
            context.PrincipalName = credential.Name;
            context.UserId = owner.Id;
        }

        private static string Refuse(string scheme, string message)
        {
            WinkMetrics.RecordAuth(scheme, "failure");
            return message;
        }

        private void EnsureNotLimited(RequestContext context, string name)
        {
            // The address alone gets a higher limit, because everyone behind one proxy shares it.
            int limit = _Settings().Security.MaxFailedSignInsPerMinute;
            if (CountRecent(FailureKey(context, name)) < limit && CountRecent(FailureKey(context, String.Empty)) < limit * 5) return;
            WinkMetrics.RecordAuth("any", "rate_limited");
            throw new ApiException(ApiErrorEnum.TooManyRequests, 429, "Too many failed sign-ins. Wait a minute and try again.");
        }

        private void RecordFailure(RequestContext context, string name)
        {
            if (_Failures.Count > _MaxTrackedKeys) Sweep();
            foreach (string key in new string[] { FailureKey(context, name), FailureKey(context, String.Empty) })
            {
                Queue<DateTime> queue = _Failures.GetOrAdd(key, k => new Queue<DateTime>());
                lock (queue) queue.Enqueue(DateTime.UtcNow);
            }
        }

        private int CountRecent(string key)
        {
            Queue<DateTime>? queue;
            return _Failures.TryGetValue(key, out queue) ? CountRecent(queue) : 0;
        }

        private static int CountRecent(Queue<DateTime> queue)
        {
            lock (queue)
            {
                DateTime cutoff = DateTime.UtcNow.AddMinutes(-1);
                while (queue.Count > 0 && queue.Peek() < cutoff) queue.Dequeue();
                return queue.Count;
            }
        }

        private static string FailureKey(RequestContext context, string name)
        {
            return (context.SourceIp ?? "unknown") + "|" + (name.Length > 256 ? name.Substring(0, 256) : name);
        }

        private static string? Bearer(string? header)
        {
            string? value = Value(header);
            if (value == null) return null;
            return value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? Value(value.Substring(7)) : value;
        }

        private static string? Value(string? header)
        {
            return String.IsNullOrWhiteSpace(header) ? null : header.Trim();
        }

        #endregion
    }
}
