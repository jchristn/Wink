namespace Wink.Core.Ai
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using global::PolyPrompt.Clients;
    using global::PolyPrompt.Models;

    /// <summary>
    /// Checks, encrypts, and tests AI connections. It does not store them. Thread safety: safe for concurrent use.
    /// </summary>
    public class AiConnectionService
    {
        #region Public-Members

        /// <summary>
        /// Builds clients from connections.
        /// </summary>
        public AiClientFactory Clients { get; }

        /// <summary>
        /// Longest time a test may take, in milliseconds. Default 20000, minimum 1000, maximum 120000.
        /// </summary>
        public int TestTimeoutMs
        {
            get
            {
                return _TestTimeoutMs;
            }
            set
            {
                _TestTimeoutMs = Math.Clamp(value, 1000, 120000);
            }
        }

        #endregion

        #region Private-Members

        private const int _MaxName = 128;
        private const int _MaxModel = 256;
        private const int _MaxField = 2048;
        private const int _MaxSecret = 8192;
        private const int _MaxSecretText = 32768;
        private const int _MaxSecrets = 50;

        private static readonly Regex _Region = new Regex("^[a-z0-9-]+\\z", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex _Token = new Regex("^[A-Za-z0-9][A-Za-z0-9._:-]*\\z", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private int _TestTimeoutMs = 20000;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="protector">Encrypts the secrets.</param>
        public AiConnectionService(SecretProtector protector)
        {
            Clients = new AiClientFactory(protector);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Build a record from a request body.
        /// </summary>
        /// <param name="body">Request body.</param>
        /// <returns>New record with encrypted secrets, ready to store.</returns>
        /// <exception cref="ArgumentException">Thrown when a value is missing or not valid.</exception>
        public AiConnection Create(AiConnection body)
        {
            ArgumentNullException.ThrowIfNull(body);
            AiConnection connection = new AiConnection { Provider = body.Provider };
            Update(connection, body);
            return connection;
        }

        /// <summary>
        /// Apply a request body to a stored record. Secrets that the body leaves out are kept, unless the provider changes.
        /// </summary>
        /// <param name="connection">Stored record. Left as it was when this method throws.</param>
        /// <param name="body">Request body.</param>
        /// <exception cref="ArgumentException">Thrown when a value is missing or not valid, or when stored secrets would go to a new address.</exception>
        public void Update(AiConnection connection, AiConnection body)
        {
            ArgumentNullException.ThrowIfNull(connection);
            ArgumentNullException.ThrowIfNull(body);

            AiProviderDefinition definition = AiProviderCatalog.Find(body.Provider);
            List<string> errors = new List<string>();
            Dictionary<string, string> secrets = connection.Provider == body.Provider ? Clients.Secrets.Read(connection) : new Dictionary<string, string>(StringComparer.Ordinal);
            List<string> addresses = Addresses(definition, connection.Fields, secrets);
            HashSet<string> kept = new HashSet<string>(secrets.Keys, StringComparer.Ordinal);

            if (body.Name.Length > _MaxName) errors.Add("Name may have at most " + _MaxName + " characters.");
            string? model = Clean(body.Model);
            if (model != null) CheckText("Model", model, _MaxModel, errors);

            Dictionary<string, string> fields = ReadFields(definition, body.Fields, errors);
            foreach (KeyValuePair<string, string?> secret in body.Secrets ?? new Dictionary<string, string?>())
            {
                kept.Remove(secret.Key);
                AiFieldDefinition? field = definition.Fields.Find(f => f.Name == secret.Key && AiProviderCatalog.IsSecret(f));
                if (field == null && !IsVariable(definition, secret.Key)) errors.Add("Secret '" + Shorten(secret.Key) + "' is not known or not allowed for " + definition.Name + ".");
                else if (Clean(secret.Value) == null) secrets.Remove(secret.Key);
                else if (CheckSecret(definition, secret.Key, field, secret.Value!.Trim(), errors)) secrets[secret.Key] = secret.Value.Trim();
            }

            // Fields that do not apply to the chosen sign-in method are not stored.
            foreach (AiFieldDefinition field in definition.Fields.Where(f => !AiProviderCatalog.IsShown(definition, fields, f)).ToList())
            {
                fields.Remove(field.Name);
                secrets.Remove(field.Name);
            }

            foreach (AiFieldDefinition field in definition.Fields.Where(f => f.Required && AiProviderCatalog.IsShown(definition, fields, f)))
            {
                bool present = AiProviderCatalog.IsSecret(field) ? secrets.ContainsKey(field.Name) : AiProviderCatalog.ValueOf(definition, fields, field.Name) != null;
                if (!present && !errors.Exists(e => e.StartsWith(field.Name + " ", StringComparison.Ordinal))) errors.Add(field.Name + " is required.");
            }

            if (secrets.Count > _MaxSecrets) errors.Add("A connection may have at most " + _MaxSecrets + " secrets.");

            // Otherwise anyone who is signed in could point a connection at their own machine and receive the stored key.
            if (errors.Count < 1 && secrets.Keys.Any(s => kept.Contains(s) && !AiEnvironmentName.IsAddress(s)) && !addresses.SequenceEqual(Addresses(definition, fields, secrets), StringComparer.OrdinalIgnoreCase))
                errors.Add("Enter the key again, because the endpoint address changed.");

            // The identity of the server itself goes only to Google.
            if (body.Provider == AiProviderEnum.VertexAi && AiProviderCatalog.ValueOf(definition, fields, "Auth") == "ApplicationDefault" && fields.ContainsKey("Endpoint") && !IsGoogle(fields["Endpoint"]))
                errors.Add("Endpoint must be an https address under googleapis.com when Auth is ApplicationDefault.");

            if (errors.Count > 0) throw new ArgumentException(String.Join(" ", errors));

            connection.Name = body.Name;
            connection.Provider = body.Provider;
            connection.Kind = definition.Kind;
            connection.Model = model;
            connection.Active = body.Active;
            connection.Fields = fields;
            Clients.Secrets.Write(connection, secrets);
            Present(connection);
        }

        /// <summary>
        /// Prepare a record for a response: fill SecretNames and make sure that no secret is included.
        /// </summary>
        /// <param name="connection">Record.</param>
        /// <returns>The same record.</returns>
        public AiConnection Present(AiConnection connection)
        {
            ArgumentNullException.ThrowIfNull(connection);
            connection.Secrets = null;
            connection.SecretNames = Clients.Secrets.Read(connection).Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            return connection;
        }

        /// <summary>
        /// Check that a connection answers and accepts its credentials.
        /// </summary>
        /// <param name="connection">Connection.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result. The message holds no secrets.</returns>
        public async Task<AiTestResult> TestAsync(AiConnection connection, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(connection);
            AiTestResult result = new AiTestResult();
            Stopwatch sw = Stopwatch.StartNew();
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TestTimeoutMs);
                try
                {
                    if (AiProviderCatalog.Find(connection.Provider).Kind == AiConnectionKindEnum.Harness) await TestHarnessAsync(connection, result, timeout.Token).ConfigureAwait(false);
                    else await TestEndpointAsync(connection, result, timeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    result.Success = false;
                    result.Message = "There was no answer within " + (TestTimeoutMs / 1000) + " seconds.";
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    result.Success = false;
                    result.Message = ex.Message;
                }
            }

            result.Message = Clients.Secrets.Redact(connection, result.Message);
            result.DurationMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
            return result;
        }

        #endregion

        #region Private-Methods

        private async Task TestEndpointAsync(AiConnection connection, AiTestResult result, CancellationToken token)
        {
            // The client's own timeout is longer, so that the timeout of the test always decides.
            using (AiEndpoint endpoint = Clients.CreateEndpoint(connection, TestTimeoutMs * 2, CallDetailCapture.Full))
            {
                result.Success = await endpoint.Client.ValidateConnectivityAsync(token).ConfigureAwait(false);
                if (result.Success)
                {
                    result.Message = "The connection works.";
                    return;
                }

                CallDetail? call = endpoint.Client.CallDetails.LastOrDefault();
                int? status = call?.StatusCode;
                if (status == null) result.Message = "No connection could be made." + (call?.Error == null ? String.Empty : " " + call.Error);
                else
                {
                    string meaning = status == 401 || status == 403 ? "The credentials were refused" : status == 404 ? "The URL or model was not found" : status == 429 ? "The provider reports too many requests or no remaining quota" : "The provider returned an error";
                    string? detail = ErrorOf(call!.ResponseBody);
                    result.Message = meaning + " (HTTP " + status + ")." + (detail == null ? String.Empty : " " + detail);
                }
            }
        }

        private async Task TestHarnessAsync(AiConnection connection, AiTestResult result, CancellationToken token)
        {
            using (CliAgentClientBase client = Clients.CreateHarness(connection, TestTimeoutMs * 2))
            {
                if (!Directory.Exists(client.WorkingDirectory))
                {
                    result.Message = "The working folder does not exist on the server.";
                    return;
                }

                CliConnectivityResult check = await client.ValidateConnectivityAsync(token).ConfigureAwait(false);
                result.Success = check.Success;
                result.Message = check.Status == CliConnectivityStatus.NotInstalled ? "The program " + client.Executable + " was not found on the server." : check.Message;
            }
        }

        private static string? ErrorOf(string? body)
        {
            // Only a JSON error message is shown. Anything else could be a page of some other service.
            if (String.IsNullOrWhiteSpace(body)) return null;
            try
            {
                using (JsonDocument document = JsonDocument.Parse(body))
                {
                    JsonElement element = document.RootElement;
                    if (element.ValueKind == JsonValueKind.Array && element.GetArrayLength() > 0) element = element[0];
                    foreach (string name in new string[] { "error", "message", "Message", "detail" })
                    {
                        JsonElement value;
                        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out value)) continue;
                        if (value.ValueKind == JsonValueKind.Object && !value.TryGetProperty("message", out value)) continue;
                        if (value.ValueKind == JsonValueKind.String) return value.GetString();
                    }
                }
            }
            catch (JsonException)
            {
            }

            return null;
        }

        private static Dictionary<string, string> ReadFields(AiProviderDefinition definition, Dictionary<string, string>? values, List<string> errors)
        {
            Dictionary<string, string> fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in values ?? new Dictionary<string, string>())
            {
                AiFieldDefinition? field = definition.Fields.Find(f => f.Name == pair.Key);
                if (field != null && AiProviderCatalog.IsSecret(field) || pair.Key.StartsWith(AiProviderCatalog.EnvironmentPrefix, StringComparison.Ordinal)) errors.Add("'" + Shorten(pair.Key) + "' is a secret. Send it in Secrets.");
                else if (field == null) errors.Add("Field '" + Shorten(pair.Key) + "' is not known for " + definition.Name + ".");
                else if (Clean(pair.Value) != null && CheckField(field, pair.Value.Trim(), errors)) fields[field.Name] = pair.Value.Trim();
            }

            return fields;
        }

        private static bool CheckField(AiFieldDefinition field, string value, List<string> errors)
        {
            if (!CheckText(field.Name, value, _MaxField, errors)) return false;

            string? error = null;
            if (field.Type == AiFieldTypeEnum.Url && !IsUrl(value)) error = "must be an http or https URL without a user name, query, or fragment.";
            else if (field.Type == AiFieldTypeEnum.Choice && !field.Options.Contains(value)) error = "must be one of: " + String.Join(", ", field.Options) + ".";
            else if (field.Name == "Region" && !_Region.IsMatch(value)) error = "may only have lowercase letters, digits, and hyphens.";
            else if ((field.Name == "Project" || field.Name == "AuthName" || field.Name == "AnthropicVersion" || field.Name == "WorkspaceId") && !_Token.IsMatch(value)) error = "may only have letters, digits, and . _ : -";
            else if (field.Name == "WorkingDirectory" && !Path.IsPathFullyQualified(value)) error = "must be a full path.";
            else if (field.Name == "Executable" && !IsProgram(value, field.Default!)) error = "must be " + field.Default + " or the full path of a program with that name.";

            if (error != null) errors.Add(field.Name + " " + error);
            return error == null;
        }

        private static bool CheckSecret(AiProviderDefinition definition, string name, AiFieldDefinition? field, string value, List<string> errors)
        {
            string? error = null;
            int max = field?.Type == AiFieldTypeEnum.SecretText ? _MaxSecretText : _MaxSecret;
            if (value.Length > max) error = "may have at most " + max + " characters.";
            else if (name == "ServiceAccountJson") error = CheckServiceAccount(value);
            else if (definition.Kind == AiConnectionKindEnum.Endpoint && value.Any(c => c <= ' ' || c > '~')) error = "must not contain spaces or special characters.";
            else if (definition.Kind == AiConnectionKindEnum.Endpoint && (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))) error = "looks like a URL.";
            else if (value.Any(Char.IsControl)) error = "must be one line.";
            else if (name.EndsWith("_URL", StringComparison.Ordinal) && !IsUrl(value)) error = "must be an http or https URL without a user name, query, or fragment.";

            if (error != null) errors.Add(name + " " + error);
            return error == null;
        }

        private static string? CheckServiceAccount(string json)
        {
            try
            {
                using (JsonDocument document = JsonDocument.Parse(json))
                using (RSA rsa = RSA.Create())
                {
                    JsonElement email, key;
                    if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("client_email", out email) && email.ValueKind == JsonValueKind.String
                        && document.RootElement.TryGetProperty("private_key", out key) && key.ValueKind == JsonValueKind.String)
                    {
                        rsa.ImportFromPem(key.GetString());
                        return null;
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is CryptographicException)
            {
            }

            return "must be the JSON key file of a service account, with client_email and private_key.";
        }

        private static bool CheckText(string name, string value, int max, List<string> errors)
        {
            string? error = value.Length > max ? "may have at most " + max + " characters." : value.Any(Char.IsControl) ? "must be one line." : value.StartsWith('-') ? "must not start with a hyphen." : null;
            if (error != null) errors.Add(name + " " + error);
            return error == null;
        }

        private static bool IsVariable(AiProviderDefinition definition, string name)
        {
            return definition.Kind == AiConnectionKindEnum.Harness && name.StartsWith(AiProviderCatalog.EnvironmentPrefix, StringComparison.Ordinal) && AiEnvironmentName.IsAllowed(name.Substring(AiProviderCatalog.EnvironmentPrefix.Length));
        }

        private static bool IsProgram(string value, string name)
        {
            if (value == name) return true;
            string file = Path.GetFileName(value);
            return Path.IsPathFullyQualified(value) && (file == name || (OperatingSystem.IsWindows() && (file == name + ".exe" || file == name + ".cmd")));
        }

        private static bool IsUrl(string value)
        {
            Uri? uri;
            return Uri.TryCreate(value, UriKind.Absolute, out uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && uri.Host.Length > 0 && uri.UserInfo.Length < 1 && !value.Contains('?') && !value.Contains('#');
        }

        private static bool IsGoogle(string url)
        {
            Uri uri = new Uri(url);
            return uri.Scheme == Uri.UriSchemeHttps && uri.Host.EndsWith(".googleapis.com", StringComparison.OrdinalIgnoreCase);
        }

        // Where the secrets of a connection are sent.
        private static List<string> Addresses(AiProviderDefinition definition, Dictionary<string, string> fields, Dictionary<string, string> secrets)
        {
            List<string> addresses = definition.Fields.Where(f => f.Type == AiFieldTypeEnum.Url).Select(f => AiProviderCatalog.ValueOf(definition, fields, f.Name) ?? String.Empty).ToList();
            addresses.AddRange(secrets.Where(s => AiEnvironmentName.IsAddress(s.Key)).OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Value));
            return addresses.Select(a => IsUrl(a) ? new Uri(a).GetLeftPart(UriPartial.Authority) : a).ToList();
        }

        private static string Shorten(string value)
        {
            return value.Length > 64 ? value.Substring(0, 64) + "..." : value;
        }

        private static string? Clean(string? value)
        {
            return String.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        #endregion
    }
}
