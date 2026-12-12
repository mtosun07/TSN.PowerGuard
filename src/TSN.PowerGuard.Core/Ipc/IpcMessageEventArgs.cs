using System;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// Provides the data of the event that is raised when a message is received.
    /// </summary>
    public sealed class IpcMessageEventArgs : EventArgs
    {
        internal IpcMessageEventArgs(IpcChannel channel, IpcMessage message)
        {
            _channel = channel;
            _message = message;
        }



        private readonly IpcChannel _channel;
        private readonly IpcMessage _message;

        /// <summary>Gets the connection over which the message was received; a reply can be sent over it.</summary>
        public IpcChannel Channel => _channel;
        /// <summary>Gets the message.</summary>
        public IpcMessage Message => _message;
    }
}