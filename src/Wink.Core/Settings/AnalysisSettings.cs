namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// AI descriptions of motion events. Off by default: when on, snapshots are sent to the configured endpoint.
    /// </summary>
    public class AnalysisSettings
    {
        #region Public-Members

        /// <summary>
        /// True to allow AI descriptions. Each camera must also turn them on.
        /// </summary>
        public bool Enable { get; set; } = false;

        /// <summary>
        /// AI connection that describes the pictures. Add one on the AI page of the dashboard.
        /// </summary>
        public string? ConnectionId { get; set; } = null;

        /// <summary>
        /// Model that can see pictures, or null for the model of the connection.
        /// </summary>
        public string? Model { get; set; } = null;

        /// <summary>
        /// Instruction sent with each snapshot.
        /// </summary>
        public string Prompt
        {
            get
            {
                return _Prompt;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Prompt));
                _Prompt = value;
            }
        }

        /// <summary>
        /// Milliseconds to wait for the model, 1000 to 600000. Default 120000.
        /// </summary>
        public int TimeoutMs
        {
            get
            {
                return _TimeoutMs;
            }
            set
            {
                _TimeoutMs = Math.Clamp(value, 1000, 600000);
            }
        }

        /// <summary>
        /// Most tokens in a description, 16 to 8192. Default 512.
        /// </summary>
        public int MaxOutputTokens
        {
            get
            {
                return _MaxOutputTokens;
            }
            set
            {
                _MaxOutputTokens = Math.Clamp(value, 16, 8192);
            }
        }

        #endregion

        #region Private-Members

        private string _Prompt = "You are watching a home security camera. In one or two short sentences, describe the people, vehicles, animals, and activity in this image. If nothing stands out, say so.";
        private int _TimeoutMs = 120000;
        private int _MaxOutputTokens = 512;

        #endregion
    }
}
