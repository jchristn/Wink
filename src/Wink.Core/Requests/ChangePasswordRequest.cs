namespace Wink.Core.Requests
{
    using System;

    /// <summary>
    /// Changes the password of the signed-in user.
    /// </summary>
    public class ChangePasswordRequest
    {
        /// <summary>
        /// Current password.
        /// </summary>
        public string CurrentPassword { get; set; } = String.Empty;

        /// <summary>
        /// New password, at least 8 characters.
        /// </summary>
        public string NewPassword { get; set; } = String.Empty;
    }
}
