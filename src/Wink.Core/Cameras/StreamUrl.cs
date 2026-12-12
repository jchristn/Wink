namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Validates camera stream URLs and keeps credentials out of stored values and logs.
    /// </summary>
    public static class StreamUrl
    {
        #region Private-Members

        private static readonly Regex _UserInfo = new Regex(@"(?<scheme>[a-z][a-z0-9+.-]*://)[^/\s@]*@", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Parse a stream URL.
        /// </summary>
        /// <param name="url">URL.</param>
        /// <returns>Parsed URL.</returns>
        /// <exception cref="ArgumentException">Thrown when the URL is malformed or its scheme is not rtsp, rtsps, http, or https.</exception>
        public static Uri Parse(string? url)
        {
            Uri? parsed;
            if (String.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out parsed) || String.IsNullOrEmpty(parsed.Host))
                throw new ArgumentException("The stream URL must be absolute, for example rtsp://192.168.1.20:554/stream1.");
            if (parsed.Scheme != "rtsp" && parsed.Scheme != "rtsps" && parsed.Scheme != "http" && parsed.Scheme != "https")
                throw new ArgumentException("The stream URL must start with rtsp, rtsps, http, or https.");
            return parsed;
        }

        /// <summary>
        /// Remove the user name and password from a URL.
        /// </summary>
        /// <param name="uri">URL.</param>
        /// <returns>URL without credentials.</returns>
        public static string WithoutCredentials(Uri uri)
        {
            if (uri == null) throw new ArgumentNullException(nameof(uri));
            return _UserInfo.Replace(uri.OriginalString, "${scheme}", 1);
        }

        /// <summary>
        /// Add a user name and password to a URL.
        /// </summary>
        /// <param name="url">URL.</param>
        /// <param name="username">User name, or null for none.</param>
        /// <param name="password">Password, or null for none.</param>
        /// <returns>URL for ffmpeg. Never log this value.</returns>
        public static string WithCredentials(string url, string? username, string? password)
        {
            string clean = WithoutCredentials(Parse(url));
            if (String.IsNullOrEmpty(username)) return clean;
            int start = clean.IndexOf("://", StringComparison.Ordinal) + 3;
            return clean.Substring(0, start) + Uri.EscapeDataString(username) + ":" + Uri.EscapeDataString(password ?? String.Empty) + "@" + clean.Substring(start);
        }

        /// <summary>
        /// Remove credentials from any URL inside a text, such as an ffmpeg error.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Text without credentials.</returns>
        public static string Redact(string? text)
        {
            return String.IsNullOrEmpty(text) ? String.Empty : _UserInfo.Replace(text, "${scheme}");
        }

        /// <summary>
        /// ffmpeg arguments that open a stream. Protocols are limited to network ones, so a hostile playlist cannot make ffmpeg read local files.
        /// </summary>
        /// <param name="urlWithCredentials">URL.</param>
        /// <returns>Arguments, ending with the input.</returns>
        public static List<string> InputArguments(string urlWithCredentials)
        {
            bool rtsp = urlWithCredentials.StartsWith("rtsp", StringComparison.OrdinalIgnoreCase);
            List<string> args = new List<string> { "-protocol_whitelist", "rtsp,rtsps,rtp,srtp,http,https,tcp,tls,udp,crypto" };
            if (rtsp) args.AddRange(new string[] { "-rtsp_transport", "tcp", "-timeout", "10000000" });
            else args.AddRange(new string[] { "-rw_timeout", "10000000" });
            args.AddRange(new string[] { "-i", urlWithCredentials });
            return args;
        }

        #endregion
    }
}
