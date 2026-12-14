namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Client;

    /// <summary>
    /// Sends one alert for a load or resilience loop, to the devices of a provisioned server in round-robin order, and fills
    /// in the operation's result. The alert carries no event ID, so the stub counts it without keeping it.
    /// </summary>
    public class LoadOperation
    {
        #region Private-Members

        private readonly RelayClient _Relay;
        private readonly ServerCredentials _Server;
        private readonly List<string> _DeviceIds;
        private readonly int _Batch;
        private readonly CancellationToken _Token;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay client.</param>
        /// <param name="server">Server keys.</param>
        /// <param name="deviceIds">Relay device IDs to cycle through.</param>
        /// <param name="batch">Devices per request.</param>
        /// <param name="token">Cancellation token.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="ArgumentException">Thrown when there are no devices.</exception>
        public LoadOperation(RelayClient relay, ServerCredentials server, List<string> deviceIds, int batch, CancellationToken token)
        {
            _Relay = relay ?? throw new ArgumentNullException(nameof(relay));
            _Server = server ?? throw new ArgumentNullException(nameof(server));
            _DeviceIds = deviceIds ?? throw new ArgumentNullException(nameof(deviceIds));
            if (_DeviceIds.Count < 1) throw new ArgumentException("At least one device is needed.", nameof(deviceIds));
            _Batch = Math.Clamp(batch, 1, _DeviceIds.Count);
            _Token = token;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Send request i.
        /// </summary>
        /// <param name="index">Position in the schedule.</param>
        /// <param name="result">Result to fill in.</param>
        /// <returns>Task.</returns>
        public async Task SendAsync(int index, OperationResult result)
        {
            NotificationBody body = new NotificationBody
            {
                Title = "Motion at Front door",
                Body = "Something moved in front of the camera.",
                TimeToLiveSeconds = 600,
                Data = new NotificationDataBody { CameraId = "cam_load", EventType = "Motion" }
            };

            for (int j = 0; j < _Batch; j++) body.DeviceIds.Add(_DeviceIds[(int)(((long)index * _Batch + j) % _DeviceIds.Count)]);

            RelayCall<NotificationResponseBody> call = await _Relay.SendNotificationAsync(_Server, body, TamperEnum.None, _Token).ConfigureAwait(false);
            result.StatusCode = call.StatusCode;
            result.BodyIsJson = call.BodyIsJson;
            if (call.StatusCode == 0)
            {
                result.ErrorKind = call.Error != null && call.Error.StartsWith("timeout", StringComparison.Ordinal) ? "client timeout" : "no answer";
                return;
            }

            if (call.StatusCode != 200 || call.Value == null)
            {
                result.ErrorKind = "status " + call.StatusCode;
                return;
            }

            result.Outcomes = call.Value.Results.Select(r => r.Outcome).ToList();
            result.Accepted = call.Value.Results.Count(r => r.Outcome == "Accepted");
            result.Success = result.Accepted == call.Value.Results.Count && call.Value.Results.Count > 0;
            if (!result.Success) result.ErrorKind = String.Join("+", result.Outcomes.Where(o => o != "Accepted").Distinct(StringComparer.Ordinal).OrderBy(o => o, StringComparer.Ordinal));
        }

        #endregion
    }
}
