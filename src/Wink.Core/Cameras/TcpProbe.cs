namespace Wink.Core.Cameras
{
    using System;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Opens a TCP port, sends a short text, and reads the start of the answer. A search meets hundreds of addresses
    /// where nothing answers, so failures and timeouts are ordinary results here and raise no exceptions.
    /// </summary>
    public static class TcpProbe
    {
        #region Private-Members

        private const int _MaxAnswerBytes = 4096;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Connect, send a request, and read the answer headers.
        /// </summary>
        /// <param name="address">Address.</param>
        /// <param name="port">Port.</param>
        /// <param name="request">Request, or null only to see whether the port is open.</param>
        /// <param name="connectTimeoutMs">Milliseconds to wait for the connection.</param>
        /// <param name="answerTimeoutMs">Milliseconds to wait for the answer.</param>
        /// <param name="token">Cancellation token. Cancellation ends the wait, and the result is null or the part received so far.</param>
        /// <returns>At most 4096 characters, up to the first empty line when there is one. Empty when the port is open but silent. Null when it is closed.</returns>
        public static async Task<string?> AskAsync(IPAddress address, int port, string? request, int connectTimeoutMs, int answerTimeoutMs, CancellationToken token = default)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));

            try
            {
                using (Socket socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true })
                using (SocketAsyncEventArgs args = new SocketAsyncEventArgs { RemoteEndPoint = new IPEndPoint(address, port) })
                {
                    args.Completed += OnCompleted;
                    if (!await RunAsync(socket, args, socket.ConnectAsync, connectTimeoutMs, token).ConfigureAwait(false)) return null;
                    if (request == null) return String.Empty;

                    byte[] outgoing = Encoding.ASCII.GetBytes(request);
                    args.SetBuffer(outgoing, 0, outgoing.Length);
                    if (!await RunAsync(socket, args, socket.SendAsync, answerTimeoutMs, token).ConfigureAwait(false)) return String.Empty;

                    byte[] incoming = new byte[_MaxAnswerBytes];
                    int length = 0;
                    long deadline = Environment.TickCount64 + answerTimeoutMs;
                    while (length < incoming.Length)
                    {
                        args.SetBuffer(incoming, length, incoming.Length - length);
                        int left = (int)(deadline - Environment.TickCount64);
                        if (left < 1 || !await RunAsync(socket, args, socket.ReceiveAsync, left, token).ConfigureAwait(false) || args.BytesTransferred < 1) break;
                        length += args.BytesTransferred;
                        if (Encoding.ASCII.GetString(incoming, 0, length).Contains("\r\n\r\n", StringComparison.Ordinal)) break;
                    }

                    return Encoding.ASCII.GetString(incoming, 0, length);
                }
            }
            catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException)
            {
                return null;
            }
        }

        #endregion

        #region Private-Methods

        private static async Task<bool> RunAsync(Socket socket, SocketAsyncEventArgs args, Func<SocketAsyncEventArgs, bool> start, int timeoutMs, CancellationToken token)
        {
            TaskCompletionSource<SocketError> done = new TaskCompletionSource<SocketError>(TaskCreationOptions.RunContinuationsAsynchronously);
            args.UserToken = done;
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                // Closing the socket completes the operation with an error code instead of an exception.
                using (timeout.Token.Register(socket.Dispose))
                {
                    timeout.CancelAfter(timeoutMs);
                    if (!start(args)) return args.SocketError == SocketError.Success;
                    return await done.Task.ConfigureAwait(false) == SocketError.Success;
                }
            }
        }

        private static void OnCompleted(object? sender, SocketAsyncEventArgs args)
        {
            ((TaskCompletionSource<SocketError>)args.UserToken!).TrySetResult(args.SocketError);
        }

        #endregion
    }
}
