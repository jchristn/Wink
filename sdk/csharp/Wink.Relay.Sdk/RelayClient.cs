namespace Wink.Relay.Sdk
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Client for the Wink notification relay. Register once to get an access key and a secret key, store both, and the client
    /// signs every later request. The secret key is never sent. Errors throw <see cref="RelayException"/> with the HTTP status
    /// and the relay's error code.
    /// Thread safety: safe for concurrent use, except while the keys change.
    /// </summary>
    public class RelayClient : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Relay URL, such as https://relay.usewink.net, without a trailing slash.
        /// </summary>
        public string BaseUrl { get; }

        /// <summary>
        /// Access key, or null before registration. Set it from storage, or let <see cref="RegisterAsync"/> set it.
        /// </summary>
        public string? AccessKey { get; set; } = null;

        /// <summary>
        /// Secret key, or null before registration. Set it from storage, or let <see cref="RegisterAsync"/> and
        /// <see cref="RotateAsync"/> set it.
        /// </summary>
        public string? SecretKey { get; set; } = null;

        #endregion

        #region Private-Members

        private static readonly JsonSerializerOptions _Json = BuildJsonOptions();

        private readonly HttpClient _Http;
        private readonly bool _OwnsHttp;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate without keys, to register.
        /// </summary>
        /// <param name="baseUrl">Relay URL, such as https://relay.usewink.net.</param>
        /// <param name="httpClient">HTTP client to use, or null to create one that this client disposes.</param>
        /// <exception cref="ArgumentException">Thrown when baseUrl is not an http or https URL.</exception>
        public RelayClient(string baseUrl, HttpClient? httpClient = null)
        {
            if (String.IsNullOrWhiteSpace(baseUrl)) throw new ArgumentNullException(nameof(baseUrl));
            Uri? uri;
            if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
                throw new ArgumentException("The relay URL must be an http or https URL.", nameof(baseUrl));

            BaseUrl = baseUrl.Trim().TrimEnd('/');
            _OwnsHttp = httpClient == null;
            _Http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        }

        /// <summary>
        /// Instantiate with stored keys.
        /// </summary>
        /// <param name="baseUrl">Relay URL, such as https://relay.usewink.net.</param>
        /// <param name="accessKey">Access key.</param>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="httpClient">HTTP client to use, or null to create one that this client disposes.</param>
        /// <exception cref="ArgumentException">Thrown when baseUrl is not an http or https URL.</exception>
        public RelayClient(string baseUrl, string accessKey, string secretKey, HttpClient? httpClient = null) : this(baseUrl, httpClient)
        {
            AccessKey = accessKey;
            SecretKey = secretKey;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register this Wink server. Needs no keys. On success the client keeps the new keys; store them, because the secret
        /// key is shown only once.
        /// </summary>
        /// <param name="name">Name for the publisher to read, 1 to 128 characters.</param>
        /// <param name="version">Wink version, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Identifier and keys.</returns>
        /// <exception cref="RelayException">Thrown with 400 for a bad name and 429 when the address registered too often.</exception>
        public async Task<RegisterServerResponse> RegisterAsync(string name, string? version = null, CancellationToken token = default)
        {
            RegisterServerRequest request = new RegisterServerRequest { Name = name, Version = version };
            RegisterServerResponse response = (await SendAsync<RegisterServerResponse>(HttpMethod.Post, "/v1.0/servers", null, request, false, token).ConfigureAwait(false)).Value!;
            AccessKey = response.AccessKey;
            SecretKey = response.SecretKey;
            return response;
        }

        /// <summary>
        /// Read this server's record.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record and device counts.</returns>
        /// <exception cref="RelayException">Thrown with 401 for wrong keys or a disabled server (Reason ServerDisabled).</exception>
        public async Task<ServerSelf> GetSelfAsync(CancellationToken token = default)
        {
            return (await SendAsync<ServerSelf>(HttpMethod.Get, "/v1.0/servers/self", null, null, true, token).ConfigureAwait(false)).Value!;
        }

        /// <summary>
        /// Get a new secret key. On success the client uses it; store it. The previous one keeps working for a few minutes,
        /// so requests already on the way still succeed.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The new secret key and when the previous one stops working.</returns>
        /// <exception cref="RelayException">Thrown on an error answer.</exception>
        public async Task<RotateResponse> RotateAsync(CancellationToken token = default)
        {
            RotateResponse response = (await SendAsync<RotateResponse>(HttpMethod.Post, "/v1.0/servers/self/rotate", null, null, true, token).ConfigureAwait(false)).Value!;
            SecretKey = response.SecretKey;
            return response;
        }

        /// <summary>
        /// Leave the relay: deletes this server and its devices. The client forgets the keys.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="RelayException">Thrown on an error answer.</exception>
        public async Task DeleteSelfAsync(CancellationToken token = default)
        {
            await SendAsync<object>(HttpMethod.Delete, "/v1.0/servers/self", null, null, true, token).ConfigureAwait(false);
            AccessKey = null;
            SecretKey = null;
        }

        /// <summary>
        /// Register a phone's Expo push token. Registering the same token again returns the same device.
        /// </summary>
        /// <param name="platform">Platform.</param>
        /// <param name="pushToken">Expo push token, such as ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx].</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The device, and whether it is new.</returns>
        /// <exception cref="RelayException">Thrown with 400 for a bad token and 409 when the server has the most devices allowed.</exception>
        public async Task<DeviceRegistration> RegisterDeviceAsync(PlatformEnum platform, string pushToken, CancellationToken token = default)
        {
            RegisterDeviceRequest request = new RegisterDeviceRequest { Platform = platform, Token = pushToken };
            RelayResponse<RelayDevice> response = await SendAsync<RelayDevice>(HttpMethod.Post, "/v1.0/devices", null, request, true, token).ConfigureAwait(false);
            return new DeviceRegistration { Device = response.Value!, Created = response.StatusCode == 201 };
        }

        /// <summary>
        /// List this server's devices, one page at a time. Pass the ContinuationToken of a page in the next query.
        /// </summary>
        /// <param name="query">Paging and filters, or null for the first page.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One page.</returns>
        /// <exception cref="RelayException">Thrown on an error answer.</exception>
        public async Task<EnumerationResult<RelayDevice>> EnumerateDevicesAsync(DeviceQuery? query = null, CancellationToken token = default)
        {
            return (await SendAsync<EnumerationResult<RelayDevice>>(HttpMethod.Get, "/v1.0/devices", QueryString(query ?? new DeviceQuery()), null, true, token).ConfigureAwait(false)).Value!;
        }

        /// <summary>
        /// Remove one of this server's devices.
        /// </summary>
        /// <param name="deviceId">Device identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="RelayException">Thrown with 404 when the server has no such device.</exception>
        public async Task DeleteDeviceAsync(string deviceId, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(deviceId)) throw new ArgumentNullException(nameof(deviceId));
            await SendAsync<object>(HttpMethod.Delete, "/v1.0/devices/" + Uri.EscapeDataString(deviceId), null, null, true, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Send an alert to some of this server's devices. Look at each result: a device whose outcome is Gone should be
        /// forgotten.
        /// </summary>
        /// <param name="request">Devices, title, body, and data.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One result per device.</returns>
        /// <exception cref="RelayException">Thrown with 400 for a bad request and 429 past the server's hourly limit.</exception>
        public async Task<NotificationResponse> SendAsync(NotificationRequest request, CancellationToken token = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            return (await SendAsync<NotificationResponse>(HttpMethod.Post, "/v1.0/notifications", null, request, true, token).ConfigureAwait(false)).Value!;
        }

        /// <summary>
        /// Release the HTTP client when this client created it.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Protected-Methods

        /// <summary>
        /// Release resources.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing && _OwnsHttp) _Http.Dispose();
            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private static JsonSerializerOptions BuildJsonOptions()
        {
            JsonSerializerOptions options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };

            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }

        private async Task<RelayResponse<T>> SendAsync<T>(HttpMethod method, string path, string? query, object? body, bool signed, CancellationToken token) where T : class
        {
            byte[]? bytes = body == null ? null : JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), _Json);
            string url = BaseUrl + path + (String.IsNullOrEmpty(query) ? String.Empty : "?" + query);

            using (HttpRequestMessage request = new HttpRequestMessage(method, url))
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                if (bytes != null)
                {
                    request.Content = new ByteArrayContent(bytes);
                    request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                }

                if (signed)
                {
                    if (String.IsNullOrEmpty(AccessKey) || String.IsNullOrEmpty(SecretKey))
                        throw new InvalidOperationException("Set AccessKey and SecretKey, or call RegisterAsync, first.");
                    // The path is signed exactly as it goes on the wire.
                    string wirePath = new Uri(url).AbsolutePath;
                    SignedHeaders headers = RequestSigner.Sign(AccessKey!, SecretKey!, method.Method, wirePath, query, bytes);
                    request.Headers.TryAddWithoutValidation(RequestSigner.AccessKeyHeader, headers.AccessKey);
                    request.Headers.TryAddWithoutValidation(RequestSigner.DateHeader, headers.Date);
                    request.Headers.TryAddWithoutValidation(RequestSigner.NonceHeader, headers.Nonce);
                    request.Headers.TryAddWithoutValidation(RequestSigner.SignatureHeader, headers.Signature);
                }

                HttpResponseMessage response;
                try
                {
                    response = await _Http.SendAsync(request, token).ConfigureAwait(false);
                }
                catch (HttpRequestException ex)
                {
                    throw new RelayException(0, null, "The relay could not be reached: " + ex.Message, null, null, null, ex);
                }
                catch (TaskCanceledException ex) when (!token.IsCancellationRequested)
                {
                    throw new RelayException(0, null, "The relay did not answer in time.", null, null, null, ex);
                }

                using (response)
                {
                    string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    int status = (int)response.StatusCode;
                    if (status >= 400) throw ToException(response, status, text);

                    RelayResponse<T> result = new RelayResponse<T> { StatusCode = status };
                    if (status != 204 && !String.IsNullOrWhiteSpace(text) && typeof(T) != typeof(object))
                    {
                        try
                        {
                            result.Value = JsonSerializer.Deserialize<T>(text, _Json);
                        }
                        catch (JsonException ex)
                        {
                            throw new RelayException(status, null, "The relay answered with a body this client cannot read: " + ex.Message, null, null, null, ex);
                        }
                    }

                    return result;
                }
            }
        }

        private static RelayException ToException(HttpResponseMessage response, int status, string text)
        {
            int? retryAfter = null;
            RetryConditionHeaderValue? retry = response.Headers.RetryAfter;
            if (retry?.Delta != null) retryAfter = (int)Math.Ceiling(retry.Delta.Value.TotalSeconds);
            else if (retry?.Date != null) retryAfter = Math.Max(0, (int)Math.Ceiling((retry.Date.Value - DateTimeOffset.UtcNow).TotalSeconds));

            RelayErrorResponse? error = null;
            try
            {
                if (!String.IsNullOrWhiteSpace(text)) error = JsonSerializer.Deserialize<RelayErrorResponse>(text, _Json);
            }
            catch (JsonException)
            {
            }

            string message = error != null && !String.IsNullOrEmpty(error.Message) ? error.Message : "The relay answered " + status + ".";
            string? reason = error != null && !String.IsNullOrEmpty(error.Error) ? error.Error : null;
            return new RelayException(status, reason, message, error?.Details, retryAfter, error?.RequestId);
        }

        private static string QueryString(DeviceQuery query)
        {
            List<string> parts = new List<string>();
            Add(parts, "maxResults", query.MaxResults.ToString(CultureInfo.InvariantCulture));
            if (query.Skip > 0) Add(parts, "skip", query.Skip.ToString(CultureInfo.InvariantCulture));
            Add(parts, "continuationToken", query.ContinuationToken);
            Add(parts, "ordering", query.Ordering.ToString());
            if (query.CreatedAfterUtc != null) Add(parts, "createdAfterUtc", query.CreatedAfterUtc.Value.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
            if (query.CreatedBeforeUtc != null) Add(parts, "createdBeforeUtc", query.CreatedBeforeUtc.Value.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
            Add(parts, "search", query.Search);
            if (query.Platform != null) Add(parts, "platform", query.Platform.Value.ToString());
            if (query.Active != null) Add(parts, "active", query.Active.Value ? "true" : "false");
            return String.Join("&", parts);
        }

        private static void Add(List<string> parts, string name, string? value)
        {
            if (String.IsNullOrEmpty(value)) return;
            parts.Add(name + "=" + Uri.EscapeDataString(value));
        }

        #endregion
    }
}
