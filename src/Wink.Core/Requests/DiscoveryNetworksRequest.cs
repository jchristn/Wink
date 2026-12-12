namespace Wink.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Networks to search for cameras.
    /// </summary>
    public class DiscoveryNetworksRequest
    {
        #region Public-Members

        /// <summary>
        /// Networks in CIDR form, such as 192.168.1.0/24. Replaces the stored list. Never null.
        /// </summary>
        public List<string> Networks
        {
            get
            {
                return _Networks;
            }
            set
            {
                _Networks = value ?? new List<string>();
            }
        }

        #endregion

        #region Private-Members

        private List<string> _Networks = new List<string>();

        #endregion
    }
}
