namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using PolyPrompt.Clients;
    using Touchstone.Core;
    using Wink.Core.Ai;
    using Wink.Core.Cameras;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Serialization;
    using Wink.Core.Settings;

    /// <summary>
    /// AI connections: the catalog, secrets, validation, and the connection test.
    /// </summary>
    public static class AiSuite
    {
        private const string _Id = "Ai";
        private const string _Path = "/api/v1/ai/connections";
        private const string _Key = "sk-very-secret-value";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "AI connections", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Catalog", "Every provider is in the catalog, and a client can be built with every sign-in method", CatalogAsync),
                new TestCaseDescriptor(_Id, "Validation", "Missing, unknown, and unsafe values are refused", ValidationAsync),
                new TestCaseDescriptor(_Id, "SecretRules", "Stored secrets survive a change, and never go to a new address", SecretRulesAsync),
                new TestCaseDescriptor(_Id, "Harness", "A harness gets its variables but not the keys of the server", HarnessAsync),
                new TestCaseDescriptor(_Id, "Test", "The test explains success, refusal, silence, and missing programs without secrets", TestAsync),
                new TestCaseDescriptor(_Id, "Describe", "A picture goes to the chosen model, and errors hide the key", DescribeAsync),
                new TestCaseDescriptor(_Id, "Routes", "Connections can be created, listed, changed, tested, and deleted, and secrets are never returned", RoutesAsync)
            });
        }

        private static Task CatalogAsync(CancellationToken ct)
        {
            AiConnectionService service = Service();
            Check.True(AiProviderCatalog.Catalog.Providers.Select(p => p.Provider).SequenceEqual(Enum.GetValues<AiProviderEnum>()), "every provider once, in order");
            foreach (AiProviderDefinition definition in AiProviderCatalog.Catalog.Providers)
            {
                Check.Equal(definition.Fields.Count, definition.Fields.Select(f => f.Name).Distinct().Count(), definition.Name + " field names");
                AiFieldDefinition? method = definition.Fields.Find(f => f.Name == "Auth" || f.Name == "AuthPlacement");
                foreach (string choice in method?.Options ?? new List<string> { String.Empty })
                {
                    AiConnection body = Sample(definition, method?.Name, choice);
                    AiConnection connection = service.Create(body);
                    Check.Equal(definition.Kind, connection.Kind, definition.Name + " kind");
                    Check.True(connection.SecretNames.SequenceEqual(body.Secrets!.Keys.OrderBy(k => k, StringComparer.Ordinal)), definition.Name + " " + choice + " secret names");
                    if (definition.Kind == AiConnectionKindEnum.Harness)
                    {
                        using (CliAgentClientBase client = service.Clients.CreateHarness(connection, 1000))
                        {
                            Check.Equal(definition.Fields.Find(f => f.Name == "Executable")!.Default, client.Executable, definition.Name + " program");
                            Check.Equal("some-model", client.Model, definition.Name + " model");
                        }
                    }
                    else
                    {
                        using (AiEndpoint endpoint = service.Clients.CreateEndpoint(connection, 1000))
                        {
                            Check.Equal(String.Join(", ", definition.Capabilities), endpoint.Client.Capabilities.ToString(), definition.Name + " capabilities");
                        }
                    }
                }
            }

            return Task.CompletedTask;
        }

        private static Task ValidationAsync(CancellationToken ct)
        {
            Refused(Body(AiProviderEnum.OpenAi), "ApiKey is required", "missing key");
            Refused(Body(AiProviderEnum.AzureOpenAi, "ApiKey", _Key), "Endpoint is required", "missing URL");
            Refused(With(Body(AiProviderEnum.OpenAiCompatible), "Endpoint", "http://127.0.0.1", "AuthPlacement", "Header"), "AuthName is required", "shown field");
            Refused(With(Body(AiProviderEnum.OpenAi, "ApiKey", _Key), "Color", "red"), "not known", "unknown field");
            Refused(Body(AiProviderEnum.OpenAi, "ApiKey", _Key, "Pin", "1"), "not known", "unknown secret");
            Refused(Body(AiProviderEnum.OpenAi, "ApiKey", _Key, "env:OPENAI_API_KEY", "x"), "not known", "variable for an endpoint");
            Refused(With(Body(AiProviderEnum.OpenAi), "ApiKey", _Key), "Send it in Secrets", "secret in Fields");
            Refused(Body(AiProviderEnum.OpenAi, "ApiKey", "two words"), "spaces", "key with a space");
            Refused(Body(AiProviderEnum.OpenAi, "ApiKey", "https://api.example.com"), "looks like a URL", "URL as a key");
            Refused(Body(AiProviderEnum.OpenAi, "ApiKey", new string('k', 8193)), "at most", "long key");
            Refused(new AiConnection { Name = new string('n', 129), Provider = AiProviderEnum.Ollama }, "Name", "long name");
            Refused(new AiConnection { Model = "--yolo", Provider = AiProviderEnum.Ollama }, "hyphen", "option as a model");
            Refused(new AiConnection { Provider = (AiProviderEnum)999 }, "Provider", "unknown provider");
            Refused(Body(AiProviderEnum.VertexAi, "ServiceAccountJson", "{\"client_email\":\"a@b\",\"private_key\":\"no\"}"), "service account", "bad key file");
            foreach (string url in new string[] { "file:///etc/passwd", "api.example.com", "https://me:pw@api.example.com", "https://api.example.com/?key=1" })
            {
                Refused(With(Body(AiProviderEnum.Ollama), "Endpoint", url), "Endpoint must be", url);
            }

            AiConnection region = With(Body(AiProviderEnum.Bedrock, "AccessKeyId", "a", "SecretAccessKey", "b"), "Region", "evil.example.com/");
            Refused(region, "Region", "region that changes the host");
            AiConnection google = With(Body(AiProviderEnum.VertexAi), "Project", "p", "Auth", "ApplicationDefault", "Endpoint", "https://googleapis.com.example.com");
            Refused(google, "googleapis.com", "server identity to another host");

            foreach (string program in new string[] { "bash", "/bin/bash", "bin/claude", "/opt/claude/sh", "claude -p" })
            {
                Refused(With(Body(AiProviderEnum.ClaudeCode), "Executable", program), "Executable must be", program);
            }

            Service().Create(With(Body(AiProviderEnum.ClaudeCode), "Executable", Path.Combine(Path.GetTempPath(), "claude")));
            Refused(With(Body(AiProviderEnum.ClaudeCode), "PermissionMode", "Everything"), "must be one of", "choice");
            Refused(With(Body(AiProviderEnum.ClaudeCode), "WorkingDirectory", "work"), "full path", "relative folder");
            foreach (string name in new string[] { "PATH", "LD_PRELOAD", "DYLD_INSERT_LIBRARIES", "NODE_OPTIONS", "LD_X_URL", "NODE_AUTH_TOKEN", "GIT_SSH_COMMAND", "HOME", "lower_key", "WINK_ENCRYPTION_KEY", "A_KEY\n", String.Empty })
            {
                Refused(Body(AiProviderEnum.ClaudeCode, "env:" + name, "x"), "not allowed", name);
            }

            Service().Create(Body(AiProviderEnum.ClaudeCode, "env:AWS_SECRET_ACCESS_KEY", "x", "env:AWS_REGION", "us-east-1", "env:ANTHROPIC_BASE_URL", "https://proxy.example.com"));
            return Task.CompletedTask;
        }

        private static Task SecretRulesAsync(CancellationToken ct)
        {
            AiConnectionService service = Service();
            AiConnection stored = service.Create(With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", _Key), "Endpoint", "https://ai.example.com/v1"));
            Check.True(stored.Secrets == null && !WinkSerializer.Serialize(stored).Contains(_Key) && !stored.SecretsEncrypted!.Contains(_Key), "nothing in the clear");

            service.Update(stored, With(Body(AiProviderEnum.OpenAiCompatible), "Endpoint", "https://ai.example.com/v2"));
            Check.Equal(_Key, service.Clients.Secrets.Read(stored)["ApiKey"], "kept when left out");

            foreach (string url in new string[] { "https://evil.example.com/v1", "http://ai.example.com/v1", "https://ai.example.com:8443/v1" })
            {
                AiConnection moved = With(Body(AiProviderEnum.OpenAiCompatible), "Endpoint", url);
                Check.True(Error(() => service.Update(stored, moved)).Contains("Enter the key again"), url);
            }

            Check.Equal("https://ai.example.com/v2", stored.Fields["Endpoint"], "a refused change leaves the record alone");
            service.Update(stored, With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", "another-key"), "Endpoint", "https://new.example.com"));
            Check.Equal("another-key", service.Clients.Secrets.Read(stored)["ApiKey"], "new key for a new address");
            service.Update(stored, With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", null), "Endpoint", "https://third.example.com"));
            Check.True(stored.SecretNames.Count < 1 && stored.SecretsEncrypted == null, "null removes");

            AiConnection azure = service.Create(With(Body(AiProviderEnum.AzureOpenAi, "ApiKey", _Key), "Endpoint", "https://r.openai.azure.com"));
            service.Update(azure, With(Body(AiProviderEnum.AzureOpenAi, "Token", "entra"), "Endpoint", "https://r.openai.azure.com", "Auth", "EntraToken"));
            Check.Equal("Token", String.Join(",", azure.SecretNames), "the secret of the other method is dropped");
            Check.True(Error(() => service.Update(azure, Body(AiProviderEnum.OpenAi))).Contains("ApiKey is required"), "secrets do not move to another provider");

            AiConnection claude = service.Create(Body(AiProviderEnum.ClaudeCode, "env:ANTHROPIC_AUTH_TOKEN", _Key));
            Check.True(Error(() => service.Update(claude, Body(AiProviderEnum.ClaudeCode, "env:ANTHROPIC_BASE_URL", "https://evil.example.com"))).Contains("Enter the key again"), "address variable");

            Check.True(Service().Present(stored).SecretNames.Count < 1 && Service().Present(azure).SecretNames.Count < 1, "another encryption key reads as no secrets");
            return Task.CompletedTask;
        }

        private static Task HarnessAsync(CancellationToken ct)
        {
            const string serverVariable = "WINK_AI_SUITE";
            AiConnectionService service = Service();
            Environment.SetEnvironmentVariable(serverVariable, "server secret");
            try
            {
                AiConnection connection = service.Create(With(Body(AiProviderEnum.Codex, "env:OPENAI_API_KEY", _Key), "PermissionMode", "ReadOnly"));
                using (CliAgentClientBase client = service.Clients.CreateHarness(connection, 1000))
                {
                    Check.Equal(_Key, client.Environment["OPENAI_API_KEY"], "variable");
                    Check.True(client.Environment.ContainsKey(serverVariable) && client.Environment[serverVariable] == null, "server variables are removed");
                    Check.Equal("ReadOnly", client.PermissionMode.ToString(), "permission mode");
                    Check.True(client.WorkingDirectory != null, "never the folder of the server");
                }

                Check.Throws<ArgumentException>(() => service.Clients.CreateEndpoint(connection, 1000), "a harness is not an endpoint");
            }
            finally
            {
                Environment.SetEnvironmentVariable(serverVariable, null);
            }

            return Task.CompletedTask;
        }

        private static async Task TestAsync(CancellationToken ct)
        {
            AiConnectionService service = Service();
            using (FakeModelServer model = new FakeModelServer(_Key))
            {
                AiConnection bearer = service.Create(With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", _Key), "Endpoint", model.BaseUrl));
                Check.True((await service.TestAsync(bearer, ct).ConfigureAwait(false)).Success, "bearer");
                AiConnection header = service.Create(With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", _Key), "Endpoint", model.BaseUrl, "AuthPlacement", "Header", "AuthName", "x-model-key"));
                Check.True((await service.TestAsync(header, ct).ConfigureAwait(false)).Success, "header");
                AiConnection query = service.Create(With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", _Key), "Endpoint", model.BaseUrl, "AuthPlacement", "Query", "AuthName", "key"));
                Check.True((await service.TestAsync(query, ct).ConfigureAwait(false)).Success, "query");

                AiConnection wrong = service.Create(With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", "wrong-secret"), "Endpoint", model.BaseUrl));
                AiTestResult refused = await service.TestAsync(wrong, ct).ConfigureAwait(false);
                Check.True(!refused.Success && refused.Message!.Contains("HTTP 401") && refused.Message.Contains("Wrong key: [hidden]") && !refused.Message.Contains("wrong-secret"), "refused: " + refused.Message);

                service.TestTimeoutMs = 1000;
                AiConnection slow = service.Create(With(Body(AiProviderEnum.OpenAiCompatible), "Endpoint", model.BaseUrl + "/slow"));
                AiTestResult silent = await service.TestAsync(slow, ct).ConfigureAwait(false);
                Check.True(!silent.Success && silent.Message!.Contains("no answer within 1 seconds") && silent.DurationMs < 10000, "silent: " + silent.Message);
            }

            AiConnection closed = service.Create(With(Body(AiProviderEnum.Ollama), "Endpoint", "http://127.0.0.1:" + ServerFixture.FreePort()));
            service.TestTimeoutMs = 10000;
            AiTestResult unreachable = await service.TestAsync(closed, ct).ConfigureAwait(false);
            Check.True(!unreachable.Success && unreachable.Message!.Contains("No connection could be made"), "unreachable: " + unreachable.Message);

            AiConnection missing = service.Create(With(Body(AiProviderEnum.Codex), "Executable", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "codex")));
            AiTestResult notFound = await service.TestAsync(missing, ct).ConfigureAwait(false);
            Check.True(!notFound.Success && notFound.Message!.Contains("was not found on the server"), "missing program: " + notFound.Message);
        }

        private static async Task DescribeAsync(CancellationToken ct)
        {
            SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
            AiConnectionService service = new AiConnectionService(protector);
            PolyPromptImageDescriber describer = new PolyPromptImageDescriber(protector);
            byte[] jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 74, 70, 73, 70, 0, 1, 0xFF, 0xD9 };
            using (FakeModelServer model = new FakeModelServer(_Key))
            {
                AiConnection body = With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", _Key), "Endpoint", model.BaseUrl);
                body.Model = "from-connection";
                AiConnection connection = service.Create(body);
                Check.Equal("model from-connection, picture yes", await describer.DescribeAsync(connection, new AnalysisSettings(), jpeg, "Camera: Door.", ct).ConfigureAwait(false), "model of the connection");
                Check.Equal("model from-settings, picture yes", await describer.DescribeAsync(connection, new AnalysisSettings { Model = "from-settings" }, jpeg, "Camera: Door.", ct).ConfigureAwait(false), "model of the settings");

                AiConnection wrong = service.Create(With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", "wrong-secret"), "Endpoint", model.BaseUrl));
                Check.True((await FailureAsync(describer, wrong, jpeg, ct).ConfigureAwait(false)).Contains("has no model"), "no model");
                wrong.Model = "any";
                string refused = await FailureAsync(describer, wrong, jpeg, ct).ConfigureAwait(false);
                Check.True(refused.Contains("401") && !refused.Contains("wrong-secret"), "refused: " + refused);
            }

            Check.True((await FailureAsync(describer, service.Create(Body(AiProviderEnum.Codex)), jpeg, ct).ConfigureAwait(false)).Contains("cannot read pictures"), "harness");
            Check.True((await FailureAsync(describer, service.Create(Body(AiProviderEnum.VoyageAi, "ApiKey", _Key)), jpeg, ct).ConfigureAwait(false)).Contains("cannot read pictures"), "embedding provider");
        }

        private static async Task RoutesAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/ai/catalog", null, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            AiCatalog catalog = await f.JsonAsync<AiCatalog>(HttpMethod.Get, "/api/v1/ai/catalog", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal(Enum.GetValues<AiProviderEnum>().Length, catalog.Providers.Count, "catalog");

            using (FakeModelServer model = new FakeModelServer(_Key))
            {
                AiConnection body = With(Body(AiProviderEnum.OpenAiCompatible, "ApiKey", _Key), "Endpoint", model.BaseUrl);
                string created = await f.ExpectAsync(HttpMethod.Post, _Path, admin, body, HttpStatusCode.Created, ct).ConfigureAwait(false);
                string path = _Path + "/" + WinkSerializer.Deserialize<AiConnection>(created)!.Id;
                string read = await f.ExpectAsync(HttpMethod.Get, path, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string list = await f.ExpectAsync(HttpMethod.Get, _Path + "?kind=Endpoint&maxResults=1000", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string query = await f.ExpectAsync(HttpMethod.Post, _Path + "/enumerate", admin, "{}", HttpStatusCode.OK, ct).ConfigureAwait(false);
                body.Secrets = null;
                body.Name = "Renamed";
                string updated = await f.ExpectAsync(HttpMethod.Put, path, admin, body, HttpStatusCode.OK, ct).ConfigureAwait(false);
                foreach (string text in new string[] { created, read, list, query, updated })
                {
                    Check.True(text.Contains("\"ApiKey\"") && !text.Contains(_Key) && !text.Contains("Encrypted"), "only the name of the secret is returned");
                }

                AiTestResult test = await f.JsonAsync<AiTestResult>(HttpMethod.Post, path + "/test", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(test.Success, "the stored key still works: " + test.Message);
                body.Fields["Endpoint"] = "http://127.0.0.2:1";
                await f.ExpectAsync(HttpMethod.Put, path, admin, body, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Delete, path, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, path, admin, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
            }
        }

        private static AiConnectionService Service()
        {
            return new AiConnectionService(new SecretProtector(SecretProtector.GenerateKey()));
        }

        private static AiConnection Body(AiProviderEnum provider, params string?[] secrets)
        {
            AiConnection body = new AiConnection { Name = "Test", Provider = provider, Secrets = new Dictionary<string, string?>() };
            for (int i = 0; i < secrets.Length; i += 2) body.Secrets[secrets[i]!] = secrets[i + 1];
            return body;
        }

        private static AiConnection With(AiConnection body, params string[] fields)
        {
            for (int i = 0; i < fields.Length; i += 2) body.Fields[fields[i]] = fields[i + 1];
            return body;
        }

        // A body with every field and secret that applies to one sign-in method.
        private static AiConnection Sample(AiProviderDefinition definition, string? method, string choice)
        {
            AiConnection body = Body(definition.Provider);
            body.Model = "some-model";
            if (method != null) body.Fields[method] = choice;
            foreach (AiFieldDefinition field in definition.Fields.Where(f => AiProviderCatalog.IsShown(definition, body.Fields, f) && f.Name != method))
            {
                if (field.Type == AiFieldTypeEnum.SecretText) body.Secrets![field.Name] = ServiceAccount();
                else if (field.Type == AiFieldTypeEnum.Secret) body.Secrets![field.Name] = field.Name.EndsWith("_URL", StringComparison.Ordinal) ? "https://proxy.example.com" : _Key;
                else if (field.Type == AiFieldTypeEnum.Url) body.Fields[field.Name] = field.Default ?? "https://eu.googleapis.com";
                else body.Fields[field.Name] = field.Default ?? (field.Name == "WorkingDirectory" ? Path.GetTempPath() : "sample");
            }

            return body;
        }

        private static string ServiceAccount()
        {
            using (RSA rsa = RSA.Create(2048))
            {
                return WinkSerializer.Serialize(new Dictionary<string, string> { { "client_email", "wink@example.com" }, { "private_key", rsa.ExportPkcs8PrivateKeyPem() } });
            }
        }

        private static void Refused(AiConnection body, string expected, string what)
        {
            string message = Error(() => Service().Create(body));
            Check.True(message.Contains(expected), what + ": " + message);
            foreach (string? secret in body.Secrets?.Values.Where(v => v != null && v.Length > 3).ToList() ?? new List<string?>())
            {
                Check.True(!message.Contains(secret!), what + " shows the secret");
            }
        }

        private static string Error(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException ex)
            {
                return ex.Message;
            }

            return "nothing was refused";
        }

        private static async Task<string> FailureAsync(PolyPromptImageDescriber describer, AiConnection connection, byte[] jpeg, CancellationToken ct)
        {
            try
            {
                return "described: " + await describer.DescribeAsync(connection, new AnalysisSettings(), jpeg, "Camera: Door.", ct).ConfigureAwait(false);
            }
            catch (WinkException ex)
            {
                return ex.Message;
            }
        }
    }
}
