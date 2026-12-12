using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The status tab: what the watcher sees right now, and the buttons to pause it, resume it and try the warning.
    /// </summary>
    internal sealed partial class StatusView : UserControl
    {
        public StatusView(AppSession session, AlertCoordinator alerts)
        {
            InitializeComponent();
            _session = session;
            _alerts = alerts;
            _timer = new DispatcherTimer { Interval = _staleCheckInterval };
            _timer.Tick += (sender, e) => Refresh();
            _boot.Text = StatusFormatter.FormatDateTime(SystemClock.BootTime);
            _minutes.Text = session.Settings.DefaultSuppressMinutes.ToString(CultureInfo.CurrentCulture);
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }



        private const string _noDataKey = "status.noData";
        private const string _incompatibleKey = "status.incompatible";
        private const string _staleKey = "status.stale";
        private const string _wifiProfileKey = "status.wifiProfile";
        private const string _noWifiKey = "status.noWifi";
        private const string _deviceUpKey = "status.deviceUp";
        private const string _deviceDownKey = "status.deviceDown";
        private const string _primaryTagKey = "status.uplinkPrimaryTag";
        private const string _uplinkTagKey = "status.uplinkTag";
        private const string _witnessTagKey = "status.witnessTag";
        private const string _allDownSinceKey = "status.allDownSince";
        private const string _notPollingKey = "status.notPolling";
        private const string _noticeNoneKey = "status.noticeNone";
        private const string _singleUplinkKey = "notice.singleUplink";
        private const string _pauseNoneKey = "status.pauseNone";
        private const string _pauseUntilKey = "status.pauseUntil";
        private const string _modeOffKey = "mode.off";
        private const string _modeTestKey = "mode.test";
        private const string _modeNormalKey = "mode.normal";
        private const string _deviceFormat = "{0} ({1}){2}: {3}";
        private const string _empty = "-";
        private const int _maximumPauseMinutes = 10080;
        private const int _staleSeconds = 60;
        private const int _stalePolls = 4;

        private static readonly TimeSpan _staleCheckInterval = TimeSpan.FromSeconds(5);
        private static readonly string[] _levelBrushes = { "MutedBrush", "NormalBrush", "AttentionBrush", "AlertBrush" };

        private readonly AppSession _session;
        private readonly AlertCoordinator _alerts;
        private readonly DispatcherTimer _timer;



        private Brush GetBrush(StatusLevel level) => (Brush)FindResource(_levelBrushes[(int)level]);
        private DeviceRow ToRow(Translator translator, DeviceStatus device) => new DeviceRow(string.Format(CultureInfo.CurrentCulture, _deviceFormat, device.Name, device.Address, device.Role == DeviceRole.Witness ? translator[_witnessTagKey] : device.Index == 0 ? translator[_primaryTagKey] : translator.Format(_uplinkTagKey, device.Index + 1), translator[device.IsUp ? _deviceUpKey : _deviceDownKey]), GetBrush(device.IsUp ? StatusLevel.Normal : StatusLevel.Alarm));
        private void Refresh()
        {
            var translator = _session.Translator;
            var settings = _session.Settings;
            var status = _session.Status;
            var isPolling = status != null && status.State != MonitorState.None && status.State != MonitorState.Disabled && status.State != MonitorState.NotConfigured && status.State != MonitorState.LocalNetworkOff;
            _protection.Text = status != null ? StatusFormatter.DescribeState(_session) : translator[_session.IsIncompatible ? _incompatibleKey : _noDataKey];
            _protection.Foreground = GetBrush(status == null ? StatusLevel.Alarm : StatusFormatter.GetLevel(status));
            _connection.Text = status == null ? _empty : status.WifiProfile.Length > 0 ? translator.Format(_wifiProfileKey, status.WifiProfile) : translator[_noWifiKey];
            _devices.ItemsSource = status?.Devices.Select(x => ToRow(translator, x)).ToArray();
            _devicesNote.Text = status == null ? _empty : !isPolling ? translator[_notPollingKey] : status.DownSince.HasValue ? translator.Format(_allDownSinceKey, StatusFormatter.FormatDateTime(status.DownSince.Value)) : string.Empty;
            _devicesNote.Visibility = _devicesNote.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _notice.Text = translator[settings.GetMonitoredUplinks().Count == 1 ? _singleUplinkKey : _noticeNoneKey];
            _pauseState.Text = status != null && status.PausedUntil.HasValue ? translator.Format(_pauseUntilKey, StatusFormatter.FormatDateTime(status.PausedUntil.Value)) : translator[_pauseNoneKey];
            _mode.Text = translator[!settings.Enabled ? _modeOffKey : settings.TestMode ? _modeTestKey : _modeNormalKey];
            _updated.Text = status == null ? _empty : StatusFormatter.FormatDateTime(status.Updated) + (isPolling && (DateTime.Now - status.Updated).TotalSeconds > Math.Max(_staleSeconds, _stalePolls * settings.PollSeconds) ? translator[_staleKey] : string.Empty);
            _pause.IsEnabled = status != null;
            _resume.IsEnabled = status != null && status.PausedUntil.HasValue;
        }
        private void OnChanged(object sender, EventArgs e) => Refresh();
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _session.StatusChanged += OnChanged;
            _session.SettingsChanged += OnChanged;
            _timer.Start();
            Refresh();
        }
        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _session.StatusChanged -= OnChanged;
            _session.SettingsChanged -= OnChanged;
            _timer.Stop();
        }
        private void OnPauseClick(object sender, RoutedEventArgs e) => _session.Send(IpcMessage.Pause(int.TryParse(_minutes.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var minutes) && minutes > 0 ? Math.Min(minutes, _maximumPauseMinutes) : _session.Settings.DefaultSuppressMinutes));
        private void OnResumeClick(object sender, RoutedEventArgs e) => _session.Send(IpcMessage.Resume());
        private void OnTestAlertClick(object sender, RoutedEventArgs e) => _alerts.ShowTrial();



        private sealed class DeviceRow
        {
            public DeviceRow(string text, Brush brush)
            {
                Text = text;
                Brush = brush;
            }



            public string Text { get; }
            public Brush Brush { get; }
        }
    }
}