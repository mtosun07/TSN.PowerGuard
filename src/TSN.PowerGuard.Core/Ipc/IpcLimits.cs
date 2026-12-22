using System;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// What the service accepts from the applications, so that a program of one user cannot exhaust the service for
    /// everyone else. An application needs one connection and a few messages.
    /// </summary>
    internal sealed class IpcLimits
    {
        public IpcLimits(int connectionsPerSession, int connections, TimeSpan firstMessage, int messageBurst, int messagesPerSecond)
        {
            _connectionsPerSession = connectionsPerSession;
            _connections = connections;
            _firstMessage = firstMessage;
            _messageBurst = messageBurst;
            _messagesPerSecond = messagesPerSecond;
        }



        private readonly int _connectionsPerSession;
        private readonly int _connections;
        private readonly TimeSpan _firstMessage;
        private readonly int _messageBurst;
        private readonly int _messagesPerSecond;

        public static readonly IpcLimits Default = new IpcLimits(8, 64, TimeSpan.FromSeconds(10), 256, 10);

        /// <summary>Gets the number of connections one Windows session may have.</summary>
        public int ConnectionsPerSession => _connectionsPerSession;
        /// <summary>Gets the number of connections of all sessions together. It leaves room for other sessions when one uses all of its own.</summary>
        public int Connections => _connections;
        /// <summary>Gets the time within which a new connection must send its first message.</summary>
        public TimeSpan FirstMessage => _firstMessage;
        /// <summary>Gets the number of messages one Windows session may send at once. A new connection counts as a message.</summary>
        public int MessageBurst => _messageBurst;
        /// <summary>Gets the number of messages per second that one Windows session may send after that.</summary>
        public int MessagesPerSecond => _messagesPerSecond;
    }
}