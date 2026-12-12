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
    /// The log tab: the events of the current log file, newest first. Only the time, the identifier and the values
    /// are taken from the file; the description is built again in the selected language.
    /// </summary>
    internal sealed partial class LogView : UserControl
    {
        public LogView(AppSession session)
        {
            InitializeComponent();
            _session = session;
            _timer = new DispatcherTimer { Interval = _refreshInterval };
            _timer.Tick += OnTick;
            Loaded += OnLoaded;
            Unloaded += (sender, e) => _timer.Stop();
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
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            Load(true);
            _timer.Start();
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

        private static LogRow ToRow(Translator translator, LogEntry entry) => new LogRow(DateTime.TryParseExact(entry.Time, _fileTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? StatusFormatter.FormatDateTime(time) : entry.Time, entry.Id, entry.Describe(translator));



        private sealed class LogRow
        {
            public LogRow(string time, string id, string text)
            {
                Time = time;
                Id = id;
                Text = text;
            }



            public string Time { get; }
            public string Id { get; }
            public string Text { get; }
        }
    }
}