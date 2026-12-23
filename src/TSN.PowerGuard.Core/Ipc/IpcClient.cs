using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// The application end of the named pipe. It keeps trying to reach the service and connects again when the
    /// connection is lost, so the application can be started before the service and survives its restart.
    /// </summary>
    /// <remarks>
    /// After each connection <see cref="IpcMessageTypes.Hello"/> is sent, to which the service answers with the
    /// settings and the status. The events are raised on thread pool threads.
    /// </remarks>
    public sealed class IpcClient : IDisposable
    {
        /// <summary>Initializes the application end of a named pipe. Nothing is connected before <see cref="Start"/> is called.</summary>
        /// <param name="pipeName">The name of the pipe.</param>
        /// <exception cref="ArgumentNullException"><paramref name="pipeName"/> is <see langword="null"/>.</exception>
        public IpcClient(string pipeName)
        {
            _pipeName = pipeName ?? throw new ArgumentNullException(nameof(pipeName));
            _cancellation = new CancellationTokenSource();
        }



        private const string _localComputer = ".";
        private const string _pipePrefix = @"\\.\pipe\";
        private const uint _busyWaitMilliseconds = 1000;

        private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan _busyLimit = TimeSpan.FromSeconds(3);

        private readonly string _pipeName;
        private readonly CancellationTokenSource _cancellation;
        private volatile IpcChannel _channel;
        private int _started;

        /// <summary>Occurs when a message was received from the service.</summary>
        public event EventHandler<IpcMessageEventArgs> MessageReceived;
        /// <summary>Occurs when <see cref="IsConnected"/> has changed.</summary>
        public event EventHandler ConnectionChanged;

        /// <summary>Gets a value indicating whether the service is connected.</summary>
        public bool IsConnected => _channel != null;



        /// <summary>Connects to the service. While all of its instances are taken for a moment, Windows is asked to wait for the next free one, and another program can still be faster; without a service Windows answers at once.</summary>
        private NamedPipeClientStream TryConnect()
        {
            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < _busyLimit && !_cancellation.IsCancellationRequested && NativeMethods.WaitNamedPipeW(_pipePrefix + _pipeName, _busyWaitMilliseconds))
            {
                var stream = TryOpen(out var isBusy);
                if (stream != null || !isBusy)
                    return stream;
            }
            return null;
        }
        /// <param name="isBusy">When the method returns <see langword="null"/>, <see langword="true"/> if another program took the free instance; <see langword="false"/> if the pipe is not that of the service or refuses this user.</param>
        private NamedPipeClientStream TryOpen(out bool isBusy)
        {
            isBusy = false;
            var stream = new NamedPipeClientStream(_localComputer, _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
            try
            {
                stream.Connect(0);
                if (PipeIdentity.IsServerTrusted(stream))
                    return stream;
                stream.Dispose();
                return null;
            }
            catch (Exception ex) when (ex is TimeoutException || ex is IOException || ex is UnauthorizedAccessException)
            {
                isBusy = !(ex is UnauthorizedAccessException);
                stream.Dispose();
                return null;
            }
        }
        private async Task ServeAsync(NamedPipeClientStream stream, CancellationToken token)
        {
            var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (var channel = new IpcChannel(stream, Process.GetCurrentProcess().SessionId, null, Timeout.InfiniteTimeSpan))
            using (token.Register(channel.Dispose))
            {
                channel.MessageReceived += (sender, e) => MessageReceived?.Invoke(this, e);
                channel.Closed += (sender, e) => closed.TrySetResult(true);
                _channel = channel;
                channel.Start();
                channel.Send(IpcMessage.Hello());
                ConnectionChanged?.Invoke(this, EventArgs.Empty);
                await closed.Task.ConfigureAwait(false);
                _channel = null;
                ConnectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        private async Task RunAsync()
        {
            var token = _cancellation.Token;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var stream = TryConnect();
                    if (stream != null)
                        await ServeAsync(stream, token).ConfigureAwait(false);
                    await Task.Delay(_retryDelay, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        /// <summary>Starts connecting to the service. Calling it again has no effect.</summary>
        public void Start()
        {
            if (Interlocked.Exchange(ref _started, 1) == 0)
                Task.Run(RunAsync);
        }
        /// <summary>Queues a message for sending to the service.</summary>
        /// <param name="message">The message.</param>
        /// <returns><see langword="true"/> if the message was queued; <see langword="false"/> if the service is not connected.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
        public bool Send(IpcMessage message)
        {
            if (message == null)
                throw new ArgumentNullException(nameof(message));
            var channel = _channel;
            return channel != null && channel.Send(message);
        }
        /// <summary>Closes the connection and stops connecting.</summary>
        public void Dispose()
        {
            if (_cancellation.IsCancellationRequested)
                return;
            _cancellation.Cancel();
            _channel?.Dispose();
            _cancellation.Dispose();
        }
    }
}