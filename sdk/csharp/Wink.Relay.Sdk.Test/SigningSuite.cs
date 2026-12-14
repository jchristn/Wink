namespace Wink.Relay.Sdk.Test
{
    using System;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using RelaySignature = Wink.Relay.Core.Security.RequestSignature;

    /// <summary>
    /// The SDK signs exactly as the relay checks.
    /// </summary>
    public static class SigningSuite
    {
        private const string _Id = "SdkSigning";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "SDK signing", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "KnownVector", "A fixed request signs to a known value", KnownVectorAsync),
                new TestCaseDescriptor(_Id, "MatchesRelay", "Canonical requests and signatures match the relay's for many inputs", MatchesRelayAsync),
                new TestCaseDescriptor(_Id, "Headers", "Nonces are random and dates are RFC 3339 UTC", HeadersAsync)
            });
        }

        private static Task KnownVectorAsync(CancellationToken ct)
        {
            string canonical = RequestSigner.Canonicalize("post", "/v1.0/notifications", null, "2026-12-14T21:14:00Z", "AAAAAAAAAAAAAAAAAAAAAA", Encoding.UTF8.GetBytes("{}"));
            Check.Equal("POST\n/v1.0/notifications\n\n2026-12-14T21:14:00Z\nAAAAAAAAAAAAAAAAAAAAAA\n44136fa355b3678a1146ad16f7e8649e94fb4fc21fe77e8310c060f61caaff8a", canonical, "canonical request");
            Check.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", RequestSigner.BodyHash(null), "empty body hash");
            string signature = RequestSigner.Signature("secret_example", canonical);
            Check.Equal(RelaySignature.Sign("secret_example", canonical), signature, "signature matches the relay");
            Check.True(!signature.Contains('=') && !signature.Contains('+') && !signature.Contains('/') && signature.Length == 43, "base64url without padding");
            return Task.CompletedTask;
        }

        private static Task MatchesRelayAsync(CancellationToken ct)
        {
            string[] queries = new string[] { "", "a=1", "b=2&a=1", "a=2&a=1", "search=a+b", "search=a%20b", "x=%2F%3F%26", "flag", "c=&b=x&a", "token=AbC%2B%2F%3D", "unicode=%C3%A9t%C3%A9" };
            string[] bodies = new string[] { "", "{}", "{\"Title\":\"Café\"}" };
            foreach (string query in queries)
            {
                Check.Equal(RelaySignature.CanonicalQuery(query), RequestSigner.CanonicalQuery(query), "canonical query '" + query + "'");
                foreach (string body in bodies)
                {
                    byte[]? bytes = body.Length == 0 ? null : Encoding.UTF8.GetBytes(body);
                    string sdk = RequestSigner.Canonicalize("GET", "/v1.0/devices", query, "2026-01-01T00:00:00Z", "nonce-nonce-nonce-nonce", bytes);
                    string relay = RelaySignature.Canonicalize("GET", "/v1.0/devices", query, "2026-01-01T00:00:00Z", "nonce-nonce-nonce-nonce", bytes);
                    Check.Equal(relay, sdk, "canonical request for '" + query + "' and '" + body + "'");
                    Check.Equal(RelaySignature.Sign("secret_k", relay), RequestSigner.Signature("secret_k", sdk), "signature");
                }
            }

            return Task.CompletedTask;
        }

        private static Task HeadersAsync(CancellationToken ct)
        {
            SignedHeaders first = RequestSigner.Sign("access_a", "secret_b", "GET", "/v1.0/servers/self", null, null);
            SignedHeaders second = RequestSigner.Sign("access_a", "secret_b", "GET", "/v1.0/servers/self", null, null);
            Check.True(first.Nonce != second.Nonce && first.Nonce.Length >= 22, "random nonces");
            Check.True(first.Date.EndsWith("Z", StringComparison.Ordinal) && DateTime.TryParse(first.Date, out _), "date");
            Check.Equal("2026-12-14T21:14:05Z", RequestSigner.FormatDate(new DateTime(2026, 12, 14, 21, 14, 5, DateTimeKind.Utc)), "date format");
            return Task.CompletedTask;
        }
    }
}
