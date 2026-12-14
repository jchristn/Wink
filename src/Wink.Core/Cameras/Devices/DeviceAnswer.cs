namespace Wink.Core.Cameras.Devices
{
    using System;

    /// <summary>
    /// A camera's answer to an HTTP request.
    /// </summary>
    public class DeviceAnswer
    {
        /// <summary>
        /// Whether the camera answered at all.
        /// </summary>
        public bool Answered { get; set; } = false;

        /// <summary>
        /// HTTP status, or 0 when the camera did not answer.
        /// </summary>
        public int Status { get; set; } = 0;

        /// <summary>
        /// Body.
        /// </summary>
        public string Text { get; set; } = String.Empty;

        /// <summary>
        /// The WWW-Authenticate header of a refusal, or an empty string.
        /// </summary>
        public string Challenge { get; set; } = String.Empty;

        /// <summary>
        /// Whether the request succeeded.
        /// </summary>
        public bool Ok
        {
            get
            {
                return Status >= 200 && Status < 300;
            }
        }

        /// <summary>
        /// Whether the camera wants a sign-in, or refused the one it got.
        /// </summary>
        public bool Refused
        {
            get
            {
                return Status == 401 || Status == 403;
            }
        }
    }
}
