namespace Wink.Relay.Sdk.Test
{
    using System.Collections.Generic;
    using Touchstone.Core;

    /// <summary>
    /// Every SDK suite.
    /// </summary>
    public static class SdkSuites
    {
        /// <summary>
        /// All suites, with new descriptors on each access.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                return new List<TestSuiteDescriptor> { SigningSuite.Create(), ClientSuite.Create(), ErrorSuite.Create() };
            }
        }
    }
}
