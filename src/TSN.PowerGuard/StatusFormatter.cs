using System;
using System.Globalization;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Turns the status sent by the service into the texts shown to the user. Times use the regional format of the
    /// system.
    /// </summary>
    internal static class StatusFormatter
    {
        private const string _statePrefix = "state.";
        private const string _manualLimitKey = "state.manualLimit";
        private const string _noServiceKey = "status.noService";
        private const string _incompatibleKey = "status.incompatible";
        private const string _timeOfDayFormat = "T";
        private const string _dateTimeFormat = "G";
        private const string _durationFormat = "{0}:{1:00}";



        public static string FormatTimeOfDay(DateTime time) => time.ToString(_timeOfDayFormat, CultureInfo.CurrentCulture);
        public static string FormatDateTime(DateTime time) => time.ToString(_dateTimeFormat, CultureInfo.CurrentCulture);
        public static string FormatDuration(TimeSpan duration) => string.Format(CultureInfo.CurrentCulture, _durationFormat, (int)Math.Max(0D, Math.Floor(duration.TotalMinutes)), Math.Max(0, duration.Seconds));
        public static int GetSecondsUntil(DateTime? time) => time.HasValue ? Math.Max(0, (int)Math.Ceiling((time.Value - DateTime.Now).TotalSeconds)) : 0;
        public static StatusLevel GetLevel(MonitorStatus status)
        {
            switch (status?.State ?? MonitorState.None)
            {
                case MonitorState.None:
                case MonitorState.Disabled:
                    return StatusLevel.None;
                case MonitorState.Normal:
                    return StatusLevel.Normal;
                case MonitorState.Warning:
                case MonitorState.FinalWarning:
                case MonitorState.ShuttingDown:
                    return StatusLevel.Alarm;
                default:
                    return StatusLevel.Attention;
            }
        }
        public static string DescribeState(AppSession session)
        {
            var translator = session.Translator;
            var status = session.Status;
            if (status == null)
                return translator[session.IsIncompatible ? _incompatibleKey : _noServiceKey];
            var key = _statePrefix + status.State.ToCode();
            switch (status.State)
            {
                case MonitorState.Paused when status.PausedUntil.HasValue:
                    return translator.Format(key, FormatTimeOfDay(status.PausedUntil.Value));
                case MonitorState.Manual when status.ShutdownAt.HasValue:
                    return translator.Format(_manualLimitKey, FormatTimeOfDay(status.ShutdownAt.Value));
                case MonitorState.FinalWarning when status.ShutdownAt.HasValue:
                    return translator.Format(key, FormatTimeOfDay(status.ShutdownAt.Value));
                case MonitorState.Switching:
                case MonitorState.Switched:
                    return translator.Format(key, status.StateArgument);
                default:
                    return translator[key];
            }
        }
    }
}