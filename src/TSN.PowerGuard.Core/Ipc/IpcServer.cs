using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// The service end of the named pipe: accepts the applications of all signed-in users at the same time.
    /// </summary>
    /// <remarks>
    /// The pipe can be used by the users who are signed in at this computer, by its administrators and by the system.
    /// Access over the network is denied. The events are raised on thread pool threads.
    /// </remarks>
    public sealed class IpcServer : IDisposable
    {
        /// <summary>Initializes the service end of a named pipe. Nothing is accepted before <see cref="Start"/> is called.</summary>
        /// <param name="pipeName">The name of the pipe.</param>
        /// <exception cref="ArgumentNullException"><paramref name="pipeName"/> is <see langword="null"/>.</exception>
        public IpcServer(string pipeName)
        {
            _pipeName = pipeName ?? throw new ArgumentNullException(nameof(pipeName));
            _channels = new List<IpcChannel>();
            _cancellation = new CancellationTokenSource();
        }



        private const int _bufferSize = 65536;

        private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(1);

        private readonly string _pipeName;
        private readonly List<IpcChannel> _channels;
        private readonly CancellationTokenSource _cancellation;
        private int _started;

        /// <summary>The name of the pipe of the installed service.</summary>
        public const string DefaultPipeName = "TSN.PowerGuard";

        /// <summary>Occurs when a message that uses the current version of the protocol was received. A message of another version is answered with <see cref="IpcMessageTypes.Incompatible"/> and not reported.</summary>
        public event EventHandler<IpcMessageEventArgs> MessageReceived;

        /// <summary>Gets the Windows sessions that have at least one connected application.</summary>
        public IReadOnlyList<int> Sessions
        {
            get
            {
                lock (_channels)
                    return _channels.Where(x => x.IsOpen).Select(x => x.SessionId).Distinct().ToArray();
            }
        }



        private NamedPipeServerStream CreateStream()
        {
            var security = new PipeSecurity();
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
            return new NamedPipeServerStream(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, _bufferSize, _bufferSize, security);
        }
        private void Add(NamedPipeServerStream stream)
        {
            var identified = false;
            var isAdministrator = false;
            var channel = new IpcChannel(stream, NativeMethods.GetNamedPipeClientSessionId(stream.SafePipeHandle, out var sessionId) ? (int)sessionId : -1, () =>
            {
                if (!identified)
                {
                    isAdministrator = PipeIdentity.IsClientAdministrator(stream);
                    identified = true;
                }
                return isAdministrator;
            });
            channel.MessageReceived += OnMessageReceived;
            channel.Closed += OnClosed;
            lock (_channels)
                _channels.Add(channel);
            channel.Start();
        }
        private void OnMessageReceived(object sender, IpcMessageEventArgs e)
        {
            if (e.Message.Version == IpcMessage.ProtocolVersion)
                MessageReceived?.Invoke(this, e);
            else
                e.Channel.Send(IpcMessage.Incompatible());
        }
        private void OnClosed(object sender, EventArgs e)
        {
            lock (_channels)
                _channels.Remove((IpcChannel)sender);
        }
        private async Task AcceptAsync()
        {
            var token = _cancellation.Token;
            while (!token.IsCancellationRequested)
            {
                NamedPipeServerStream stream = null;
                try
                {
                    stream = CreateStream();
                    await stream.WaitForConnectionAsync(token).ConfigureAwait(false);
                    Add(stream);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ObjectDisposedException || ex is OperationCanceledException)
                {
                    stream?.Dispose();
                    try
                    {
                        await Task.Delay(_retryDelay, token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
            }
        }

        /// <summary>Starts accepting applications. Calling it again has no effect.</summary>
        public void Start()
        {
            if (Interlocked.Exchange(ref _started, 1) == 0)
                Task.Run(AcceptAsync);
        }
        /// <summary>Queues a message for sending to every connected application.</summary>
        /// <param name="message">The message.</param>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
        public void Broadcast(IpcMessage message)
        {
            if (message == null)
                throw new ArgumentNullException(nameof(message));
            IpcChannel[] channels;
            lock (_channels)
                channels = _channels.ToArray();
            foreach (var channel in channels)
                channel.Send(message);
        }
        /// <summary>Stops accepting applications and closes every connection.</summary>
        public void Dispose()
        {
            if (_cancellation.IsCancellationRequested)
                return;
            _cancellation.Cancel();
            IpcChannel[] channels;
            lock (_channels)
                channels = _channels.ToArray();
            foreach (var channel in channels)
                channel.Dispose();
            _cancellation.Dispose();
        }
    }
}