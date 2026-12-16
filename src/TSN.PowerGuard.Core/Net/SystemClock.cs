using System;
using System.Diagnostics;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Net
{
    /// <summary>
    /// The clock of the computer.
    /// </summary>
    public sealed class SystemClock : IClock
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

        /// <summary>Gets the time since the computer started.</summary>
        public static TimeSpan Uptime => TimeSpan.FromMilliseconds(NativeMethods.GetTickCount64());
        /// <summary>Gets the local time at which the computer started.</summary>
        public static DateTime BootTime => DateTime.Now - Uptime;
        /// <inheritdoc/>
        public DateTime Now => DateTime.Now;
        /// <inheritdoc/>
        public DateTime UtcNow => DateTime.UtcNow;
        /// <inheritdoc/>
        public TimeSpan Elapsed => _stopwatch.Elapsed;
    }
}