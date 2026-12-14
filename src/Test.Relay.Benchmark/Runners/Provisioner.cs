namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Client;

    /// <summary>
    /// Registers servers and devices through the relay's public routes. Every run registers new servers, named after the
    /// dataset, corpus, and run, so runs never share state; the relay keeps the old ones until its database is reset with
    /// "docker compose -f benchmarks/docker/compose.yaml down -v". Every failure is recorded so the run can be marked
    /// incomplete.
    /// </summary>
    public static class Provisioner
    {
        /// <summary>
        /// Check that the relay and the stub answer.
        /// </summary>
        /// <param name="context">Benchmark context.</param>
        /// <returns>Null when both answer, otherwise what is wrong.</returns>
        public static async Task<string?> CheckStackAsync(BenchmarkContext context)
        {
            RelayCall<HealthBody> health = await context.Relay.HealthAsync(context.Token).ConfigureAwait(false);
            if (!health.Ok) return "The relay at " + context.RelayUrl + " does not answer its health route (" + (health.Error ?? "status " + health.StatusCode) + "). Start the bench stack with benchmarks/start-bench-server.sh or .bat.";
            if (!await context.Stub.IsHealthyAsync(context.Token).ConfigureAwait(false)) return "The Expo stub at " + context.StubUrl + " does not answer. Start the bench stack with benchmarks/start-bench-server.sh or .bat.";
            return null;
        }

        /// <summary>
        /// Register a server and its devices.
        /// </summary>
        /// <param name="context">Benchmark context.</param>
        /// <param name="name">Server name shown at the relay.</param>
        /// <param name="devices">Device ID, platform, and token, in order.</param>
        /// <param name="failures">Receives every setup failure.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was registered.</returns>
        public static async Task<ProvisionedServer> ProvisionAsync(BenchmarkContext context, string name, IReadOnlyList<string[]> devices, List<string> failures, CancellationToken token)
        {
            ProvisionedServer server = new ProvisionedServer { Name = name };
            RelayCall<RegisteredServerBody> registered = await context.Relay.RegisterServerAsync(name, token).ConfigureAwait(false);
            if (!registered.Ok || registered.Value == null)
            {
                failures.Add("Registering server '" + name + "' failed: " + Describe(registered.StatusCode, registered.Error, registered.Body));
                return server;
            }

            server.Credentials = new ServerCredentials { ServerId = registered.Value.ServerId, AccessKey = registered.Value.AccessKey, SecretKey = registered.Value.SecretKey };
            foreach (string[] device in devices)
            {
                RelayCall<DeviceBody> call = await context.Relay.RegisterDeviceAsync(server.Credentials, device[1], device[2], token).ConfigureAwait(false);
                if (!call.Ok || call.Value == null || String.IsNullOrEmpty(call.Value.Id))
                {
                    failures.Add("Registering device '" + device[0] + "' of '" + name + "' failed: " + Describe(call.StatusCode, call.Error, call.Body));
                    continue;
                }

                server.DeviceIds[device[0]] = call.Value.Id;
                server.Tokens[device[0]] = device[2];
            }

            return server;
        }

        /// <summary>
        /// A short description of a failed call.
        /// </summary>
        /// <param name="status">HTTP status.</param>
        /// <param name="error">Transport error.</param>
        /// <param name="body">Body.</param>
        /// <returns>Text.</returns>
        public static string Describe(int status, string? error, string body)
        {
            if (status == 0) return error ?? "no answer";
            string text = body.Length > 200 ? body.Substring(0, 200) : body;
            return "status " + status + " " + text.Replace('\n', ' ');
        }
    }
}
