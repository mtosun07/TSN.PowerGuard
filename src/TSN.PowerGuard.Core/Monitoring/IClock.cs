using System;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Supplies the time to the watcher.
    /// </summary>
    public interface IClock
    {
        /// <summary>Gets the current local time. It is used only for the event log and for display.</summary>
        DateTime Now { get; }
        /// <summary>Gets the current UTC time. It is used to verify Wi-Fi scan freshness and persist state timestamps.</summary>
        DateTime UtcNow { get; }
        /// <summary>Gets the time that has passed since an arbitrary fixed moment. It never goes backwards and does not follow changes of the system clock; all durations are measured with it.</summary>
        TimeSpan Elapsed { get; }
    }
}