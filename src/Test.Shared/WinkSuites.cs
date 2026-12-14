namespace Test.Shared
{
    using System.Collections.Generic;
    using Touchstone.Core;

    /// <summary>
    /// Every Wink test suite, used by all test runners.
    /// </summary>
    public sealed class WinkSuites : ITestSuiteProvider
    {
        /// <summary>
        /// All suites, with new descriptors on each access.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor>
                {
                    SecuritySuite.Create(),
                    SettingsSuite.Create(),
                    ServerSuite.Create(),
                    AccessSuite.Create(),
                    CameraSuite.Create(),
                    DiscoverySuite.Create(),
                    DeviceSuite.Create(),
                    AiSuite.Create(),
                    NotificationSenderSuite.Create(),
                    NotificationSuite.Create(),
                    NotificationRouteSuite.Create(),
                    NotificationEndToEndSuite.Create()
                };

                suites.AddRange(DatabaseSuite.Create());
                return suites;
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<TestSuiteDescriptor> Suites
        {
            get
            {
                return All;
            }
        }
    }
}
