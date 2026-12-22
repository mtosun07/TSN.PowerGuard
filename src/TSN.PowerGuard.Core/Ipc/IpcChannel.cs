using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// One connection between the service and an application. Each message is a frame: its length as four bytes,
    /// least significant first, followed by its JSON text in UTF-8.
    /// </summary>
    /// <remarks>
    /// Sending never blocks: the messages are queued and written in order. A connection whose other end does not
    /// read, sends something that is not a message, sends nothing at first, or goes away, is closed. The events are
    /// raised on thread pool threads.
    /// </remarks>
    public sealed class IpcChannel : IDisposable
    {
        internal IpcChannel(PipeStream stream, int sessionId, Func<bool> identifyClient, TimeSpan firstMessage)
        {
            _stream = stream;
            _sessionId = sessionId;
            _identifyClient = identifyClient;
            _gate = new object();
            _writes = Task.CompletedTask;
            _firstMessage = firstMessage;
            _deadline = new Timer(x => Close());
        }



        private const int _maximumPending = 256;
        private const int _maximumPendingBytes = 1048576;

        private readonly PipeStream _stream;
        private readonly int _sessionId;
        private readonly Func<bool> _identifyClient;
        private volatile bool _isAdministrator;
        private readonly object _gate;
        private readonly TimeSpan _firstMessage;
        private readonly Timer _deadline;
        private Task _writes;
        private int _pending;
        private int _pendingBytes;
        private int _closed;

        /// <summary>Occurs when a message was received.</summary>
        public event EventHandler<IpcMessageEventArgs> MessageReceived;
        /// <summary>Occurs once, when the connection was closed by either end.</summary>
        public event EventHandler Closed;

        /// <summary>Gets the Windows session of the application at the other end of a connection accepted by the service, or the session of the current process for a connection made by the application.</summary>
        public int SessionId => _sessionId;
        /// <summary>Gets a value indicating whether the connection is open.</summary>
        public bool IsOpen => Volatile.Read(ref _closed) == 0;
        /// <summary>Gets a value indicating whether the user of the application at the other end of a connection accepted by the service is a member of the Administrators group. It is known before the first message is reported; it is always <see langword="false"/> for a connection made by the application.</summary>
        public bool IsAdministrator => _isAdministrator;



        private void Close()
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0)
                return;
            _deadline.Dispose();
            _stream.Dispose();
            Closed?.Invoke(this, EventArgs.Empty);
        }
        private async Task ReadAsync()
        {
            try
            {
                for (var message = await IpcFraming.ReadAsync(_stream).ConfigureAwait(false); message != null; message = await IpcFraming.ReadAsync(_stream).ConfigureAwait(false))
                {
                    _deadline.Dispose();
                    if (_identifyClient != null)
                        _isAdministrator = _identifyClient();
                    MessageReceived?.Invoke(this, new IpcMessageEventArgs(this, message));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is OperationCanceledException)
            {
            }
            finally
            {
                Close();
            }
        }
        private async Task WriteAsync(Task previous, byte[] frame)
        {
            await previous.ConfigureAwait(false);
            try
            {
                await _stream.WriteAsync(frame, 0, frame.Length).ConfigureAwait(false);
                Interlocked.Decrement(ref _pending);
                Interlocked.Add(ref _pendingBytes, -frame.Length);
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is OperationCanceledException)
            {
                Close();
            }
        }

        internal void Start()
        {
            try
            {
                _deadline.Change(_firstMessage, Timeout.InfiniteTimeSpan);
            }
            catch (ObjectDisposedException)
            {
            }
            Task.Run(ReadAsync);
        }

        /// <summary>Queues a message for sending.</summary>
        /// <param name="message">The message.</param>
        /// <returns><see langword="true"/> if the message was queued; <see langword="false"/> if the connection is closed or the message is too long. A connection that has too many messages or too much data waiting is closed.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
        public bool Send(IpcMessage message)
        {
            var frame = IpcFraming.Encode(message ?? throw new ArgumentNullException(nameof(message)));
            if (frame == null || !IsOpen)
                return false;
            if (Interlocked.Increment(ref _pending) > _maximumPending || Interlocked.Add(ref _pendingBytes, frame.Length) > _maximumPendingBytes)
            {
                Close();
                return false;
            }
            lock (_gate)
                _writes = WriteAsync(_writes, frame);
            return true;
        }
        /// <summary>Closes the connection.</summary>
        public void Dispose() => Close();
    }
}