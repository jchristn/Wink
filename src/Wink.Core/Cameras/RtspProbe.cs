namespace Wink.Core.Cameras
{
    using System;
    using System.Globalization;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Asks whether a device speaks RTSP, the protocol that network cameras send video with.
    /// </summary>
    public static class RtspProbe
    {
        #region Public-Methods

        /// <summary>
        /// Whether RTSP answers on a port. An open port is not enough, because Docker Desktop accepts connections for addresses where no device exists.
        /// </summary>
        /// <param name="address">Address.</param>
        /// <param name="port">Port.</param>
        /// <param name="connectTimeoutMs">Milliseconds to wait for the connection.</param>
        /// <param name="answerTimeoutMs">Milliseconds to wait for the answer.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when an RTSP server answers.</returns>
        public static async Task<bool> AnswersAsync(IPAddress address, int port, int connectTimeoutMs, int answerTimeoutMs, CancellationToken token = default)
        {
            string url = "rtsp://" + address + ":" + port.ToString(CultureInfo.InvariantCulture) + "/";
            return Status(await TcpProbe.AskAsync(address, port, Request("OPTIONS", url, null), connectTimeoutMs, answerTimeoutMs, token).ConfigureAwait(false)) > 0;
        }

        /// <summary>
        /// Whether a stream refuses to open without a user name and password.
        /// </summary>
        /// <param name="url">Stream URL without credentials.</param>
        /// <param name="timeoutMs">Milliseconds to wait for each step.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the camera asks for a sign-in. False when it does not, or when that could not be found out.</returns>
        public static async Task<bool> NeedsSignInAsync(string url, int timeoutMs, CancellationToken token = default)
        {
            Uri parsed = StreamUrl.Parse(url);
            IPAddress? address = NetworkRange.ParseAddress(parsed.Host);
            if (parsed.Scheme != "rtsp" || address == null) return false;
            int status = Status(await TcpProbe.AskAsync(address, parsed.Port > 0 ? parsed.Port : 554, Request("DESCRIBE", url, "Accept: application/sdp"), timeoutMs, timeoutMs, token).ConfigureAwait(false));
            return status == 401 || status == 403;
        }

        /// <summary>
        /// Read the status code of an RTSP answer.
        /// </summary>
        /// <param name="answer">Answer.</param>
        /// <returns>Status code, or 0 when the text is not an RTSP answer.</returns>
        public static int Status(string? answer)
        {
            if (answer == null || !answer.StartsWith("RTSP/", StringComparison.Ordinal)) return 0;
            string[] parts = answer.Split(new char[] { ' ', '\r', '\n' }, 3);
            int status;
            return parts.Length > 1 && Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out status) && status >= 100 && status <= 999 ? status : 0;
        }

        #endregion

        #region Private-Methods

        private static string Request(string method, string url, string? header)
        {
            return method + " " + url + " RTSP/1.0\r\nCSeq: 1\r\nUser-Agent: Wink\r\n" + (header == null ? String.Empty : header + "\r\n") + "\r\n";
        }

        #endregion
    }
}
