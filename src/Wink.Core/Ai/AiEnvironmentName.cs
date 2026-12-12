namespace Wink.Core.Ai
{
    using System;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Decides which environment variables a harness may be given. Only names that look like credentials, addresses, or
    /// cloud projects are allowed, because variables such as PATH or NODE_OPTIONS can make the server run other code.
    /// </summary>
    public static class AiEnvironmentName
    {
        private static readonly Regex _Allowed = new Regex("^[A-Z][A-Z0-9_]*_(KEY|KEY_ID|TOKEN|SECRET|PASSWORD|CREDENTIALS|URL|ENDPOINT|HOST|REGION|PROJECT|LOCATION)\\z", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly string[] _BlockedPrefixes = new string[]
        {
            "LD_", "DYLD_", "NODE_", "NPM_CONFIG_", "GIT_", "BASH_", "PYTHON", "PERL", "RUBY", "JAVA", "JDK_", "DOTNET_", "CORECLR_", "COR_", "COMPLUS_", "MSBUILD", "DOCKER_", "WINK_"
        };

        /// <summary>
        /// Whether a harness may be given this variable.
        /// </summary>
        /// <param name="name">Name, without "env:".</param>
        /// <returns>True when it is allowed.</returns>
        public static bool IsAllowed(string? name)
        {
            if (String.IsNullOrEmpty(name) || name.Length > 128) return false;
            return _Allowed.IsMatch(name) && !_BlockedPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal));
        }

        /// <summary>
        /// Whether the variable says where the harness sends its credentials.
        /// </summary>
        /// <param name="name">Name, with or without "env:".</param>
        /// <returns>True for addresses.</returns>
        public static bool IsAddress(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            return name.EndsWith("_URL", StringComparison.Ordinal) || name.EndsWith("_ENDPOINT", StringComparison.Ordinal) || name.EndsWith("_HOST", StringComparison.Ordinal);
        }
    }
}
