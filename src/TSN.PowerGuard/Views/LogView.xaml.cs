using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Logging;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The History tab: the events of the current log file, newest first, with non-color-only severity markers.
    /// </summary>
    internal sealed partial class LogView : UserControl
    {
        public LogView(AppSession session)
        {
            InitializeComponent();
            _session = session;
            _timer = new DispatcherTimer { Interval = _refreshInterval };
            _timer.Tick += OnTick;
            IsVisibleChanged += OnVisibleChanged;
        }



        private const string _fileTimeFormat = "yyyy-MM-dd HH:mm:ss";
        private const string _explorer = "explorer.exe";
        private const int _maximumRows = 2000;

        private static readonly TimeSpan _refreshInterval = TimeSpan.FromSeconds(3);

        private readonly AppSession _session;
        private readonly DispatcherTimer _timer;
        private DateTime _loadedWriteTime;
        private long _loadedLength = -1L;



        private void Load(bool force)
        {
            var file = new FileInfo(AppPaths.LogFile);
            var length = file.Exists ? file.Length : 0L;
            var writeTime = file.Exists ? file.LastWriteTimeUtc : default(DateTime);
            if (!force && length == _loadedLength && writeTime == _loadedWriteTime)
                return;
            _loadedLength = length;
            _loadedWriteTime = writeTime;
            var translator = _session.Translator;
            var entries = EventLogFile.Read(AppPaths.LogFile);
            _grid.ItemsSource = entries.Skip(Math.Max(0, entries.Count - _maximumRows)).Reverse().Select(x => ToRow(translator, x)).ToArray();
            _empty.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        private void OnTick(object sender, EventArgs e)
        {
            if (_autoRefresh.IsChecked == true)
                Load(false);
        }
        private void MeasureColumns()
        {
            foreach (var column in _grid.Columns)
            {
                var width = column.Width;
                column.Width = new DataGridLength(0D);
                column.Width = width;
            }
        }
        private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!IsVisible)
            {
                _timer.Stop();
                return;
            }
            Load(true);
            _timer.Start();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(MeasureColumns));
        }
        private void OnRefreshClick(object sender, RoutedEventArgs e) => Load(true);
        private void OnOpenFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                using (Process.Start(_explorer, "\"" + AppPaths.DataDirectory + "\""))
                {
                }
            }
            catch (Win32Exception)
            {
            }
        }

        /// <summary>Hides the button that opens the data folder from a user who is not an administrator.</summary>
        /// <param name="readOnly"><see langword="true"/> for a user who is not an administrator.</param>
        public void SetReadOnly(bool readOnly) => _openFolderButton.Visibility = readOnly ? Visibility.Collapsed : Visibility.Visible;

        private static string GetLevelSymbol(string eventId)
        {
            switch (eventId)
            {
                case EventIds.WarningShown:
                case EventIds.WarningNotShown:
                case EventIds.WarningShownAgain:
                case EventIds.FinalWarningShown:
                case EventIds.ShuttingDown:
                case EventIds.ShutdownFailed:
                case EventIds.ShutdownRetried:
                case EventIds.PowerWatcherError:
                case EventIds.SettingsUnreadable:
                case EventIds.DataFolderRefused:
                case EventIds.SettingsSaveFailed:
                case EventIds.ChannelBlocked:
                case EventIds.UpsLimitReached:
                    return "\u2716";
                case EventIds.AllDown:
                case EventIds.AllDevicesDown:
                case EventIds.InternetConnectionLost:
                case EventIds.InternetAllFailedBackoff:
                case EventIds.InternetAllFailedNoNetwork:
                case EventIds.WifiLocationDenied:
                case EventIds.OtherDeviceAtAddress:
                case EventIds.UnknownNetwork:
                case EventIds.DevicesNotTestable:
                case EventIds.InternetMetricNotRestored:
                case EventIds.SettingsRestored:
                case EventIds.SingleUplink:
                case EventIds.Paused:
                case EventIds.InternetPaused:
                case EventIds.InternetWatcherError:
                case EventIds.EventsLost:
                case EventIds.SettingsCopyUsed:
                    return "\u25B2";
                default:
                    return "\u25CF";
            }
        }
        private static LogRow ToRow(Translator translator, LogEntry entry) => new LogRow(GetLevelSymbol(entry.Id), DateTime.TryParseExact(entry.Time, _fileTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? StatusFormatter.FormatDateTime(time) : entry.Time, entry.Id, entry.Describe(translator));



        private sealed class LogRow
        {
            public LogRow(string levelSymbol, string time, string id, string text)
            {
                LevelSymbol = levelSymbol;
                Time = time;
                Id = id;
                Text = text;
            }



            public string LevelSymbol { get; }
            public string Time { get; }
            public string Id { get; }
            public string Text { get; }
        }
    }
}