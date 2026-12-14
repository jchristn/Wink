namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// HTTP requests to the web interface of a camera, with its Basic or Digest sign-in.
    /// </summary>
    public static class DeviceHttp
    {
        #region Private-Members

        private const long _MaxResponseBytes = 1048576;

        #endregion

        #region Public-Methods

        /// <summary>
        /// A client that signs in to the camera, and only to the camera.
        /// </summary>
        /// <param name="target">Camera.</param>
        /// <returns>Client.</returns>
        public static HttpClient Create(DeviceTarget target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            CredentialCache credentials = new CredentialCache();
            if (!String.IsNullOrEmpty(target.Username))
            {
                Uri root = Root(target);
                NetworkCredential credential = new NetworkCredential(target.Username, target.Password);
                credentials.Add(root, "Digest", credential);
                credentials.Add(root, "Basic", credential);
            }

            SocketsHttpHandler handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, Credentials = credentials, ConnectTimeout = TimeSpan.FromMilliseconds(target.TimeoutMs) };
            return new HttpClient(handler, true) { BaseAddress = Root(target), Timeout = TimeSpan.FromMilliseconds(target.TimeoutMs), MaxResponseContentBufferSize = _MaxResponseBytes };
        }

        /// <summary>
        /// Send a request. Never throws for a camera that does not answer.
        /// </summary>
        /// <param name="http">Client from Create.</param>
        /// <param name="method">Method.</param>
        /// <param name="path">Path and query.</param>
        /// <param name="body">Body, or null.</param>
        /// <param name="contentType">Content type of the body.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Answer.</returns>
        public static async Task<DeviceAnswer> SendAsync(HttpClient http, HttpMethod method, string path, string? body, string contentType, CancellationToken token)
        {
            DeviceAnswer answer = new DeviceAnswer();
            try
            {
                using (HttpRequestMessage request = new HttpRequestMessage(method, path))
                {
                    if (body != null) request.Content = new StringContent(body, Encoding.UTF8, contentType);
                    using (HttpResponseMessage response = await http.SendAsync(request, token).ConfigureAwait(false))
                    {
                        answer.Answered = true;
                        answer.Status = (int)response.StatusCode;
                        answer.Challenge = String.Join(" ", response.Headers.WwwAuthenticate.Select(h => h.ToString()));
                        answer.Text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                    }
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException) when (!token.IsCancellationRequested)
            {
            }

            return answer;
        }

        /// <summary>
        /// Send a GET request.
        /// </summary>
        /// <param name="http">Client from Create.</param>
        /// <param name="path">Path and query.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Answer.</returns>
        public static Task<DeviceAnswer> GetAsync(HttpClient http, string path, CancellationToken token)
        {
            return SendAsync(http, HttpMethod.Get, path, null, "text/plain", token);
        }

        /// <summary>
        /// Address of the camera's own web page.
        /// </summary>
        /// <param name="target">Camera.</param>
        /// <returns>Address.</returns>
        public static Uri Root(DeviceTarget target)
        {
            string host = target.Hostname.Contains(':') ? "[" + target.Hostname.Trim('[', ']') + "]" : target.Hostname;
            return new Uri("http://" + host + (target.WebPort == 80 ? String.Empty : ":" + target.WebPort) + "/");
        }

        /// <summary>
        /// Whether a text names one of the brands.
        /// </summary>
        /// <param name="text">Text, such as a manufacturer.</param>
        /// <param name="brands">Brands.</param>
        /// <returns>True when it does.</returns>
        public static bool Names(string? text, string[] brands)
        {
            return text != null && brands.Any(b => text.Contains(b, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The message for a refused sign-in.
        /// </summary>
        /// <param name="target">Camera.</param>
        /// <returns>Message.</returns>
        public static string RefusedMessage(DeviceTarget target)
        {
            return String.IsNullOrEmpty(target.Username) ? "Sign in to the camera in Wink with its user name and password to use this." : "The camera refused the user name or password.";
        }

        #endregion
    }
}
