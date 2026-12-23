using System;
using System.Globalization;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Turns the status sent by the service into plain-language texts and shape symbols shown to the user. Times use
    /// the regional format of the system.
    /// </summary>
    internal static class StatusFormatter
    {
        private const string _powerStatePrefix = "state.";
        private const string _internetStatePrefix = "internetState.";
        private const string _manualLimitKey = "state.manualLimit";
        private const string _hibernateSuffix = ".hibernate";
        private const string _noServiceKey = "status.noService";
        private const string _incompatibleKey = "status.incompatible";
        private const string _summaryAllOkKey = "home.summaryAllOk";
        private const string _summaryPowerOnlyKey = "home.summaryPowerOnly";
        private const string _summaryBackupKey = "home.summaryBackup";
        private const string _summaryOffKey = "home.summaryOff";
        private const string _trayBackupPrefixKey = "tray.backupPrefix";
        private const string _timeOfDayFormat = "T";
        private const string _dateTimeFormat = "G";
        private const string _durationFormat = "{0}:{1:00}";



        public static string FormatTimeOfDay(DateTime time) => time.ToString(_timeOfDayFormat, CultureInfo.CurrentCulture);
        public static string FormatDateTime(DateTime time) => time.ToString(_dateTimeFormat, CultureInfo.CurrentCulture);
        public static string FormatDuration(TimeSpan duration) => string.Format(CultureInfo.CurrentCulture, _durationFormat, (int)Math.Max(0D, Math.Floor(duration.TotalMinutes)), Math.Max(0, duration.Seconds));
        public static int GetSecondsUntil(DateTime? time) => time.HasValue ? Math.Max(0, (int)Math.Ceiling((time.Value - DateTime.Now).TotalSeconds)) : 0;
        /// <summary>Returns the key of the text that names hibernation instead of shutdown when the computer is to be hibernated.</summary>
        public static string GetActionKey(AppSession session, string key) => session.Status?.Hibernates ?? session.Settings.HibernateInsteadOfShutdown ? key + _hibernateSuffix : key;
        public static string GetSymbol(StatusLevel level)
        {
            switch (level)
            {
                case StatusLevel.Normal:
                    return "\u25CF";
                case StatusLevel.BackupNetwork:
                    return "\u25B2";
                case StatusLevel.Attention:
                    return "\u275A\u275A";
                case StatusLevel.Alarm:
                    return "\u2716";
                default:
                    return "\u25A0";
            }
        }
        public static StatusLevel GetLevel(MonitorStatus status)
        {
            if (status == null)
                return StatusLevel.None;
            switch (status.State)
            {
                case MonitorState.Warning:
                case MonitorState.FinalWarning:
                case MonitorState.ShuttingDown:
                    return StatusLevel.Alarm;
                case MonitorState.AllDown:
                case MonitorState.Manual:
                case MonitorState.Paused:
                case MonitorState.Checking:
                case MonitorState.Arming:
                case MonitorState.UnknownNetwork:
                case MonitorState.NotTestable:
                case MonitorState.LocalNetworkOff:
                    return StatusLevel.Attention;
                case MonitorState.None:
                case MonitorState.Disabled:
                    return status.InternetState == InternetState.Checking ? StatusLevel.Normal : GetInternetLevel(status);
            }
            if (status.OnBackupNetwork && status.InternetWatcherEnabled && status.InternetState == InternetState.BackupOnline)
                return StatusLevel.BackupNetwork;
            if (status.InternetWatcherEnabled && (status.InternetState == InternetState.Offline || status.InternetState == InternetState.Paused || status.InternetState == InternetState.Switching))
                return StatusLevel.Attention;
            return StatusLevel.Normal;
        }
        public static StatusLevel GetPowerLevel(MonitorStatus status)
        {
            if (status == null)
                return StatusLevel.None;
            switch (status.State)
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
        public static StatusLevel GetInternetLevel(MonitorStatus status)
        {
            if (status == null)
                return StatusLevel.None;
            switch (status.InternetState)
            {
                case InternetState.None:
                case InternetState.Disabled:
                    return StatusLevel.None;
                case InternetState.Online:
                    return StatusLevel.Normal;
                case InternetState.BackupOnline:
                    return StatusLevel.BackupNetwork;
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
            var key = _powerStatePrefix + status.State.ToCode();
            switch (status.State)
            {
                case MonitorState.Paused when status.PausedUntil.HasValue:
                    return translator.Format(key, FormatTimeOfDay(status.PausedUntil.Value));
                case MonitorState.Manual when status.ShutdownAt.HasValue:
                    return translator.Format(GetActionKey(session, _manualLimitKey), FormatTimeOfDay(status.ShutdownAt.Value));
                case MonitorState.FinalWarning when status.ShutdownAt.HasValue:
                    return translator.Format(GetActionKey(session, key), FormatTimeOfDay(status.ShutdownAt.Value));
                case MonitorState.ShuttingDown:
                    return translator[GetActionKey(session, key)];
                case MonitorState.Switching:
                case MonitorState.Switched:
                case MonitorState.UnknownNetwork:
                    return translator.Format(key, status.StateArgument);
                default:
                    return translator[key];
            }
        }
        public static string DescribeInternetState(AppSession session)
        {
            var translator = session.Translator;
            var status = session.Status;
            if (status == null)
                return translator[session.IsIncompatible ? _incompatibleKey : _noServiceKey];
            var key = _internetStatePrefix + status.InternetState.ToCode();
            switch (status.InternetState)
            {
                case InternetState.Paused when status.InternetPausedUntil.HasValue:
                    return translator.Format(key, FormatTimeOfDay(status.InternetPausedUntil.Value));
                case InternetState.Online:
                case InternetState.BackupOnline:
                case InternetState.Switching:
                    return translator.Format(key, string.IsNullOrEmpty(status.ActiveNetworkName) ? status.InternetStateArgument : status.ActiveNetworkName);
                default:
                    return translator[key];
            }
        }
        public static string DescribeOverallSummary(AppSession session)
        {
            var translator = session.Translator;
            var status = session.Status;
            if (status == null)
                return translator[session.IsIncompatible ? _incompatibleKey : _noServiceKey];
            if (!status.PowerWatcherEnabled && !status.InternetWatcherEnabled)
                return translator[_summaryOffKey];
            if (status.State != MonitorState.Normal && status.PowerWatcherEnabled)
                return DescribeState(session);
            if (status.InternetWatcherEnabled && status.OnBackupNetwork && status.InternetState == InternetState.BackupOnline)
                return translator.Format(_summaryBackupKey, status.ActiveNetworkName);
            if (status.InternetWatcherEnabled && status.InternetState != InternetState.Online && status.InternetState != InternetState.Checking)
                return translator.Format(_summaryPowerOnlyKey, DescribeInternetState(session));
            return translator[_summaryAllOkKey];
        }
        public static string DescribeTrayTooltip(AppSession session)
        {
            var translator = session.Translator;
            var status = session.Status;
            if (status == null)
                return DescribeState(session);
            var isPowerOff = status.State == MonitorState.None || status.State == MonitorState.Disabled;
            var internetLevel = status.InternetState == InternetState.Checking ? StatusLevel.Normal : GetInternetLevel(status);
            if (!status.InternetWatcherEnabled || internetLevel == StatusLevel.None || !(isPowerOff || (status.State == MonitorState.Normal && internetLevel != StatusLevel.Normal)))
                return DescribeState(session);
            return internetLevel == StatusLevel.BackupNetwork ? translator[_trayBackupPrefixKey] + ": " + status.ActiveNetworkName : DescribeInternetState(session);
        }
    }
}