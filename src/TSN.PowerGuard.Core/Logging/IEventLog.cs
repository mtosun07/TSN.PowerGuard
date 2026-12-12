namespace TSN.PowerGuard.Logging
{
    /// <summary>Records events.</summary>
    public interface IEventLog
    {
        /// <summary>Records an event.</summary>
        /// <param name="eventId">The event identifier; one of the constants of <see cref="EventIds"/>.</param>
        /// <param name="values">The values of the event, in the order of the placeholders of its description.</param>
        void Write(string eventId, params object[] values);
    }
}