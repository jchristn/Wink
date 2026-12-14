namespace Wink.Relay.Core.Settings
{
    using System;

    /// <summary>
    /// Limits that keep one server, one device, or one address from using the relay up. Counted in memory, seeded from the
    /// pushes table when the relay starts. Changes apply live.
    /// </summary>
    public class LimitSettings
    {
        #region Public-Members

        /// <summary>
        /// Pushes one server may send in an hour, counted per device. Past it the whole request answers 429. Default 600.
        /// Minimum 1, maximum 1000000.
        /// </summary>
        public int PushesPerServerPerHour
        {
            get
            {
                return _PushesPerServerPerHour;
            }
            set
            {
                _PushesPerServerPerHour = Math.Clamp(value, 1, 1000000);
            }
        }

        /// <summary>
        /// Pushes one device may receive in an hour. Past it that device's result is RateLimited. Default 120. Minimum 1,
        /// maximum 100000.
        /// </summary>
        public int PushesPerDevicePerHour
        {
            get
            {
                return _PushesPerDevicePerHour;
            }
            set
            {
                _PushesPerDevicePerHour = Math.Clamp(value, 1, 100000);
            }
        }

        /// <summary>
        /// Devices one server may register. When full, the oldest inactive device makes room; with none inactive, registration
        /// answers 409. Default 25. Minimum 1, maximum 10000.
        /// </summary>
        public int DevicesPerServer
        {
            get
            {
                return _DevicesPerServer;
            }
            set
            {
                _DevicesPerServer = Math.Clamp(value, 1, 10000);
            }
        }

        /// <summary>
        /// Server registrations from one source address in an hour. Past it registration answers 429. Default 5. Minimum 1,
        /// maximum 10000.
        /// </summary>
        public int RegistrationsPerIpPerHour
        {
            get
            {
                return _RegistrationsPerIpPerHour;
            }
            set
            {
                _RegistrationsPerIpPerHour = Math.Clamp(value, 1, 10000);
            }
        }

        /// <summary>
        /// Devices per notification request. Default 50. Minimum 1, maximum 100 (Expo takes at most 100 messages a request).
        /// </summary>
        public int MaxBatch
        {
            get
            {
                return _MaxBatch;
            }
            set
            {
                _MaxBatch = Math.Clamp(value, 1, 100);
            }
        }

        #endregion

        #region Private-Members

        private int _PushesPerServerPerHour = 600;
        private int _PushesPerDevicePerHour = 120;
        private int _DevicesPerServer = 25;
        private int _RegistrationsPerIpPerHour = 5;
        private int _MaxBatch = 50;

        #endregion
    }
}
