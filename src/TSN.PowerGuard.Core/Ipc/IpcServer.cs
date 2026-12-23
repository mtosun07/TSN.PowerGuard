using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// Access over the network is denied. The number of connections and messages of each Windows session is limited;
    /// a connection beyond the limits is closed. While the server runs there is always an instance of the pipe, so no
    /// other program can take its name. The events are raised on thread pool threads.
    /// </remarks>
    public sealed class IpcServer : IDisposable
    {
        /// <summary>Initializes the service end of a named pipe. Nothing is accepted before <see cref="Start"/> is called.</summary>
        /// <param name="pipeName">The name of the pipe.</param>
        /// <exception cref="ArgumentNullException"><paramref name="pipeName"/> is <see langword="null"/>.</exception>
        public IpcServer(string pipeName) : this(pipeName, IpcLimits.Default)
        {
        }
        internal IpcServer(string pipeName, IpcLimits limits)
        {
            _pipeName = pipeName ?? throw new ArgumentNullException(nameof(pipeName));
            _limits = limits;
            _clock = Stopwatch.StartNew();
            _budgets = new Dictionary<int, MessageBudget>();
            _channels = new List<IpcChannel>();
            _cancellation = new CancellationTokenSource();
        }



        private const int _bufferSize = 65536;
        private const int _failuresBeforeFault = 3;
        /// <summary>The number of pipe instances that wait at the same time, so that a program that connects again and again cannot take every free one.</summary>
        private const int _waitingInstances = 8;
        private const string _nameTaken = "another account uses the name of the channel";

        private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(1);
        /// <summary>The wait after clients that left before they were accepted. It limits the processor time that a program can use up by connecting again and again, and must stay short, because it also delays the other applications.</summary>
        private static readonly TimeSpan _lostClientDelay = TimeSpan.FromMilliseconds(10);

        private readonly string _pipeName;
        private readonly IpcLimits _limits;
        private readonly Stopwatch _clock;
        private readonly Dictionary<int, MessageBudget> _budgets;
        private readonly List<IpcChannel> _channels;
        private readonly CancellationTokenSource _cancellation;
        private volatile string _fault;
        private int _started;

        /// <summary>The name of the pipe of the installed service.</summary>
        public const string DefaultPipeName = "TSN.PowerGuard";

        /// <summary>Occurs when a message that uses the current version of the protocol was received. A message of another version is answered with <see cref="IpcMessageTypes.Incompatible"/> and not reported.</summary>
        public event EventHandler<IpcMessageEventArgs> MessageReceived;
        /// <summary>Occurs when <see cref="Fault"/> has changed.</summary>
        public event EventHandler FaultChanged;

        /// <summary>Gets the reason why no application can connect, or <see langword="null"/> while the pipe is open. It is set after several failed attempts to open the pipe, for example because another program uses its name; the attempts go on.</summary>
        public string Fault => _fault;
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
        /// <summary>Opens an instance of the pipe. If the name already belongs to a pipe of another account, Windows can add the instance to that pipe without an error, with the access rights the other account chose; such an instance is not used.</summary>
        private WaitingInstance TryOpenInstance(out string reason)
        {
            NamedPipeServerStream stream = null;
            reason = null;
            try
            {
                stream = CreateStream();
                if (PipeIdentity.IsServerTrusted(stream))
                {
                    var instance = new WaitingInstance(stream, TryWaitAsync(stream));
                    stream = null;
                    return instance;
                }
                reason = _nameTaken;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                reason = ex.Message.Trim();
            }
            finally
            {
                stream?.Dispose();
            }
            return null;
        }
        private void SetFault(string fault)
        {
            if (string.Equals(_fault, fault, StringComparison.Ordinal))
                return;
            _fault = fault;
            FaultChanged?.Invoke(this, EventArgs.Empty);
        }
        private bool TryTakeMessage(int sessionId)
        {
            var now = _clock.Elapsed;
            lock (_channels)
            {
                if (!_budgets.TryGetValue(sessionId, out var budget))
                {
                    foreach (var unused in _budgets.Where(x => x.Value.IsFull(now)).Select(x => x.Key).ToArray())
                        _budgets.Remove(unused);
                    budget = new MessageBudget(_limits.MessageBurst, _limits.MessagesPerSecond, now);
                    _budgets.Add(sessionId, budget);
                }
                return budget.TryTake(now);
            }
        }
        private bool IsWithinLimits(int sessionId)
        {
            lock (_channels)
                return !_cancellation.IsCancellationRequested && TryTakeMessage(sessionId) && _channels.Count <= _limits.Connections && _channels.Count(x => x.SessionId == sessionId) <= _limits.ConnectionsPerSession;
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
            }, _limits.FirstMessage);
            channel.MessageReceived += OnMessageReceived;
            channel.Closed += OnClosed;
            lock (_channels)
                _channels.Add(channel);
            if (IsWithinLimits(channel.SessionId))
                channel.Start();
            else
                channel.Dispose();
        }
        private void OnMessageReceived(object sender, IpcMessageEventArgs e)
        {
            if (!TryTakeMessage(e.Channel.SessionId))
                e.Channel.Dispose();
            else if (e.Message.Version == IpcMessage.ProtocolVersion)
                MessageReceived?.Invoke(this, e);
            else
                e.Channel.Send(IpcMessage.Incompatible());
        }
        private void OnClosed(object sender, EventArgs e)
        {
            lock (_channels)
                _channels.Remove((IpcChannel)sender);
        }
        /// <summary>Accepts the applications. Windows connects each of them to the oldest waiting instance, so handling the instances in the order in which they were opened handles the applications in the order in which they came.</summary>
        private async Task AcceptAsync()
        {
            var token = _cancellation.Token;
            var waiting = new List<WaitingInstance>();
            var stopped = Task.Delay(Timeout.Infinite, token);
            var failures = 0;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (!TryFill(waiting, out var reason))
                    {
                        if (++failures >= _failuresBeforeFault)
                            SetFault(_fault ?? reason);
                        await Task.Delay(_retryDelay, token).ConfigureAwait(false);
                        continue;
                    }
                    failures = 0;
                    SetFault(null);
                    await Task.WhenAny(waiting.Select(x => (Task)x.Connection).Concat(new[] { stopped })).ConfigureAwait(false);
                    if (token.IsCancellationRequested)
                        return;
                    var taken = waiting.Where(x => x.Connection.IsCompleted).ToArray();
                    waiting.RemoveAll(taken.Contains);
                    TryFill(waiting, out _);
                    var isAnyConnected = false;
                    foreach (var instance in taken)
                        if (await instance.Connection.ConfigureAwait(false))
                        {
                            isAnyConnected = true;
                            Add(instance.Stream);
                        }
                        else
                            instance.Stream.Dispose();
                    if (!isAnyConnected)
                        await Task.Delay(_lostClientDelay, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                foreach (var instance in waiting)
                    instance.Stream.Dispose();
            }
        }
        /// <summary>Opens instances until enough of them wait.</summary>
        /// <returns><see langword="true"/> if at least one instance waits; otherwise <see langword="false"/>.</returns>
        private bool TryFill(List<WaitingInstance> waiting, out string reason)
        {
            reason = null;
            while (waiting.Count < _waitingInstances)
            {
                var instance = TryOpenInstance(out reason);
                if (instance == null)
                    break;
                waiting.Add(instance);
            }
            return waiting.Count > 0;
        }

        /// <summary>Waits for an application. Disposing the instance ends the wait; a cancellation token is not used, because it would act on instances that are disposed at the same moment.</summary>
        private static async Task<bool> TryWaitAsync(NamedPipeServerStream stream)
        {
            try
            {
                await stream.WaitForConnectionAsync().ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException)
            {
                return false;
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



        private sealed class WaitingInstance
        {
            public WaitingInstance(NamedPipeServerStream stream, Task<bool> connection)
            {
                Stream = stream;
                Connection = connection;
            }



            public NamedPipeServerStream Stream { get; }
            public Task<bool> Connection { get; }
        }
    }
}