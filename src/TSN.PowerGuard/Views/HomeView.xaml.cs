using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The Home tab: single-sentence summary, master pause/disable controls, and cards for the power watcher and
    /// internet watcher.
    /// </summary>
    internal sealed partial class HomeView : UserControl
    {
        public HomeView(AppSession session, AlertCoordinator alerts, Action<string> openDevice, Action openNetworks, Action openWizard)
        {
            InitializeComponent();
            _session = session;
            _alerts = alerts;
            _openDevice = openDevice;
            _openNetworks = openNetworks;
            _openWizard = openWizard;
            foreach (var preset in _pauseOptions)
                _pauseDuration.Items.Add(preset.ToString(CultureInfo.InvariantCulture));
            _pauseDuration.Text = session.Settings.DefaultSuppressMinutes.ToString(CultureInfo.InvariantCulture);
            _session.StatusChanged += OnChanged;
            _session.SettingsChanged += OnChanged;
            _session.SaveCompleted += OnSaveCompleted;
            Refresh();
        }



        private const string _normalBrush = "NormalBrush";
        private const string _attentionBrush = "AttentionBrush";
        private const string _alarmBrush = "AlertBrush";
        private const string _mutedBrush = "MutedBrush";
        private const string _backupBrush = "AccentBrush";
        private const string _accentButton = "AccentButton";

        private static readonly int[] _pauseOptions = { 15, 60, 240 };
        private static readonly Thickness _answerMargin = new Thickness(0D, 4D, 8D, 4D);

        private readonly AppSession _session;
        private readonly AlertCoordinator _alerts;
        private readonly Action<string> _openDevice;
        private readonly Action _openNetworks;
        private readonly Action _openWizard;
        private string _shownQuestion = string.Empty;
        private string _shownDevices;



        private Brush GetBrush(StatusLevel level)
        {
            switch (level)
            {
                case StatusLevel.Normal:
                    return (Brush)FindResource(_normalBrush);
                case StatusLevel.BackupNetwork:
                    return (Brush)FindResource(_backupBrush);
                case StatusLevel.Attention:
                    return (Brush)FindResource(_attentionBrush);
                case StatusLevel.Alarm:
                    return (Brush)FindResource(_alarmBrush);
                default:
                    return (Brush)FindResource(_mutedBrush);
            }
        }
        private int GetPauseMinutes() => int.TryParse(_pauseDuration.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) && minutes > 0 ? minutes : _session.Settings.DefaultSuppressMinutes;
        private void Refresh()
        {
            var translator = _session.Translator;
            var status = _session.Status;
            var settings = _session.Settings;
            var overall = StatusFormatter.GetLevel(status);
            var overallBrush = GetBrush(overall);
            _summarySymbol.Text = StatusFormatter.GetSymbol(overall);
            _summarySymbol.Foreground = overallBrush;
            _summaryText.Text = StatusFormatter.DescribeOverallSummary(_session);
            _modeText.Text = translator[!settings.PowerWatcherEnabled && !settings.InternetWatcherEnabled ? "mode.off" : settings.TestMode ? "mode.test" : "mode.normal"];
            var powerLevel = StatusFormatter.GetPowerLevel(status);
            var powerBrush = GetBrush(powerLevel);
            _powerSymbol.Text = StatusFormatter.GetSymbol(powerLevel);
            _powerSymbol.Foreground = powerBrush;
            _powerStateText.Text = StatusFormatter.DescribeState(_session);
            _powerStateText.Foreground = powerBrush;
            var internetLevel = StatusFormatter.GetInternetLevel(status);
            var internetBrush = GetBrush(internetLevel);
            _internetSymbol.Text = StatusFormatter.GetSymbol(internetLevel);
            _internetSymbol.Foreground = internetBrush;
            _internetStateText.Text = StatusFormatter.DescribeInternetState(_session);
            _internetStateText.Foreground = internetBrush;
            _internetModeText.Text = translator[settings.InternetSwitchEnabled ? "home.modeAutoSwitch" : "home.modeNotifyOnly"];
            var powerPaused = status != null && status.PausedUntil.HasValue;
            var internetPaused = status != null && status.InternetPausedUntil.HasValue;
            var powerOn = status != null ? status.PowerWatcherEnabled : settings.PowerWatcherEnabled;
            var internetOn = status != null ? status.InternetWatcherEnabled : settings.InternetWatcherEnabled;
            _powerPauseButton.Content = translator[powerPaused ? "home.resumeOne" : "home.pauseOne"];
            _pauseDuration.IsEnabled = _session.CanChange;
            _powerPauseButton.IsEnabled = status != null && powerOn && (_session.CanChange || powerPaused);
            _powerToggleButton.Content = translator[powerOn ? "home.turnOffOne" : "home.turnOnOne"];
            _powerToggleButton.IsEnabled = status != null;
            _internetPauseButton.Content = translator[internetPaused ? "home.resumeOne" : "home.pauseOne"];
            _internetPauseButton.IsEnabled = status != null && internetOn && (_session.CanChange || internetPaused);
            _internetToggleButton.Content = translator[internetOn ? "home.turnOffOne" : "home.turnOnOne"];
            _internetToggleButton.IsEnabled = status != null;
            _pauseBothButton.Content = translator[powerPaused && internetPaused ? "home.resumeBoth" : "home.pauseBoth"];
            _pauseBothButton.IsEnabled = status != null && (powerOn || internetOn) && (_session.CanChange || (powerPaused && internetPaused));
            _toggleBothButton.Content = translator[powerOn || internetOn ? "home.turnOffBoth" : "home.turnOnBoth"];
            _toggleBothButton.IsEnabled = status != null;
            var changeVisibility = _session.CanChange ? Visibility.Visible : Visibility.Collapsed;
            _powerToggleButton.Visibility = changeVisibility;
            _internetToggleButton.Visibility = changeVisibility;
            _toggleBothButton.Visibility = changeVisibility;
            _wizardButton.Visibility = changeVisibility;
            _powerPauseText.Text = powerPaused ? translator.Format("status.pauseUntil", StatusFormatter.FormatTimeOfDay(status.PausedUntil.Value)) : string.Empty;
            _powerPauseText.Visibility = powerPaused ? Visibility.Visible : Visibility.Collapsed;
            _internetPauseText.Text = internetPaused ? translator.Format("status.pauseUntil", StatusFormatter.FormatTimeOfDay(status.InternetPausedUntil.Value)) : string.Empty;
            _internetPauseText.Visibility = internetPaused ? Visibility.Visible : Visibility.Collapsed;
            if (status != null && status.WifiLocationDenied)
            {
                _powerNoticeText.Text = StatusFormatter.GetSymbol(StatusLevel.Attention) + " " + translator["status.locationDenied"];
                _powerNoticeText.Visibility = Visibility.Visible;
            }
            else if (status != null && status.WokenAdaptersActive)
            {
                _powerNoticeText.Text = StatusFormatter.GetSymbol(StatusLevel.Attention) + " " + translator["status.wokenActive"];
                _powerNoticeText.Visibility = Visibility.Visible;
            }
            else
            {
                _powerNoticeText.Visibility = Visibility.Collapsed;
            }
            ShowDevices(status, translator);
            ShowQuestion(status, translator);
            _offlineCard.Visibility = status != null && status.State == MonitorState.LocalNetworkOff && !settings.WakeClosedAdapters ? Visibility.Visible : Visibility.Collapsed;
            _offlineHelp.Text = translator.Format("home.offlineHelp", settings.WakeCheckIntervalSeconds);
            _bootUpdatedText.Text = status != null ? translator["status.updated"] + ": " + StatusFormatter.FormatTimeOfDay(status.Updated) + "\n" + translator["status.boot"] + ": " + StatusFormatter.FormatDateTime(SystemClock.BootTime) : string.Empty;
        }
        private void ShowDevices(MonitorStatus status, Localization.Translator translator)
        {
            var items = status == null ? Array.Empty<DeviceSummaryItem>() : status.Devices.Select(x => CreateDeviceItem(x, translator)).ToArray();
            _noDevicesText.Visibility = _session.Settings.Devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            var content = string.Join("\n", items.Select(x => x.Id + x.Symbol + x.Name + x.Health + x.ActionVisibility));
            if (string.Equals(content, _shownDevices, StringComparison.Ordinal))
                return;
            _shownDevices = content;
            _deviceSummaryList.ItemsSource = items;
        }
        private void ShowQuestion(MonitorStatus status, Localization.Translator translator)
        {
            var network = status?.UnassignedWifiName ?? string.Empty;
            _questionCard.Visibility = network.Length > 0 && _session.Settings.Devices.Count > 0 && _session.CanChange ? Visibility.Visible : Visibility.Collapsed;
            if (network.Length == 0)
                return;
            var suggestedId = status.SuggestedDeviceId;
            var candidates = _session.Settings.Devices.Where(x => x.WifiNetworks.Count > 0 || string.Equals(x.Id, suggestedId, StringComparison.Ordinal) || (x.CheckPing && x.ConnectedToDeviceId.Length == 0)).OrderBy(x => string.Equals(x.Id, suggestedId, StringComparison.Ordinal) ? 0 : x.WifiNetworks.Count > 0 ? 1 : 2).ToArray();
            if (candidates.Length == 0)
                candidates = _session.Settings.Devices.ToArray();
            var content = string.Join("\n", new[] { network, suggestedId }.Concat(candidates.Select(x => x.Id + x.Name)));
            if (string.Equals(content, _shownQuestion, StringComparison.Ordinal))
                return;
            _shownQuestion = content;
            _questionText.Text = translator.Format("home.networkQuestion", network);
            _questionButtons.Children.Clear();
            foreach (var device in candidates)
                AddAnswer(device.Name, string.Equals(device.Id, suggestedId, StringComparison.Ordinal), x => x.Devices = x.Devices.Select(y => string.Equals(y.Id, device.Id, StringComparison.Ordinal) ? WithNetwork(y, network) : y).ToArray());
            AddAnswer(translator["home.networkAtHome"], false, x => x.HomeWifiNames = x.HomeWifiNames.Concat(new[] { network }).ToArray());
            AddAnswer(translator["home.networkNotHome"], false, x => x.OtherWifiNames = x.OtherWifiNames.Concat(new[] { network }).ToArray());
        }
        private void AddAnswer(string text, bool isSuggested, Action<PowerGuardSettings> apply)
        {
            var button = new Button { Content = isSuggested ? _session.Translator.Format("home.networkSuggestion", text) : text, Margin = _answerMargin };
            if (isSuggested)
                button.Style = (Style)FindResource(_accentButton);
            button.Click += (sender, e) => Change(apply);
            _questionButtons.Children.Add(button);
        }
        private void Change(Action<PowerGuardSettings> apply)
        {
            var copy = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            apply(copy);
            ShowSaveError(_session.Save(this, copy) ? string.Empty : _session.DescribeUnsent());
        }
        private void ShowSaveError(string text)
        {
            _saveErrorText.Text = "\u2716 " + text;
            _saveErrorText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (ReferenceEquals(e.Requester, this))
                ShowSaveError(string.Join(Environment.NewLine, e.Errors.Select(x => _session.Translator.Format(x))));
        }
        private DeviceSummaryItem CreateDeviceItem(DeviceStatus device, Localization.Translator translator)
        {
            if (device.Health == DeviceHealth.Working)
            {
                var signalKey = device.Signal == DeviceSignalKind.DirectCable ? "status.signalDirectCable" : device.Signal == DeviceSignalKind.Wifi ? "status.signalWifi" : "status.signalPing";
                return new DeviceSummaryItem(device.Id, "\u25CF", device.Name, translator.Format("status.deviceWorking", translator[signalKey]), (Brush)FindResource(_normalBrush), false);
            }
            if (device.OtherDeviceAnswers)
                return new DeviceSummaryItem(device.Id, StatusFormatter.GetSymbol(StatusLevel.BackupNetwork), device.Name, translator["status.deviceReplaced"], (Brush)FindResource(_attentionBrush), _session.CanChange);
            if (device.Health == DeviceHealth.NoResponse)
                return new DeviceSummaryItem(device.Id, "\u2716", device.Name, translator["status.deviceNoResponse"], (Brush)FindResource(_alarmBrush), false);
            return new DeviceSummaryItem(device.Id, "\u25C6", device.Name, translator["status.deviceUnknown"], (Brush)FindResource(_attentionBrush), false);
        }
        private void SaveWatcherFlags(bool powerEnabled, bool internetEnabled) => Change(x =>
        {
            x.PowerWatcherEnabled = powerEnabled;
            x.InternetWatcherEnabled = internetEnabled;
        });
        private void OnChanged(object sender, EventArgs e) => Refresh();
        private void OnPauseBothClick(object sender, RoutedEventArgs e)
        {
            var status = _session.Status;
            if (status != null && status.PausedUntil.HasValue && status.InternetPausedUntil.HasValue)
                _session.Send(IpcMessage.ResumeBoth());
            else
                _session.Send(IpcMessage.PauseBoth(GetPauseMinutes()));
        }
        private void OnToggleBothClick(object sender, RoutedEventArgs e)
        {
            var powerOn = _session.Status?.PowerWatcherEnabled ?? _session.Settings.PowerWatcherEnabled;
            var internetOn = _session.Status?.InternetWatcherEnabled ?? _session.Settings.InternetWatcherEnabled;
            var enable = !(powerOn || internetOn);
            SaveWatcherFlags(enable, enable);
        }
        private void OnPausePowerClick(object sender, RoutedEventArgs e)
        {
            var status = _session.Status;
            if (status != null && status.PausedUntil.HasValue)
                _session.Send(IpcMessage.Resume());
            else
                _session.Send(IpcMessage.Pause(GetPauseMinutes()));
        }
        private void OnTogglePowerClick(object sender, RoutedEventArgs e)
        {
            var powerOn = _session.Status?.PowerWatcherEnabled ?? _session.Settings.PowerWatcherEnabled;
            var internetOn = _session.Status?.InternetWatcherEnabled ?? _session.Settings.InternetWatcherEnabled;
            SaveWatcherFlags(!powerOn, internetOn);
        }
        private void OnPauseInternetClick(object sender, RoutedEventArgs e)
        {
            var status = _session.Status;
            if (status != null && status.InternetPausedUntil.HasValue)
                _session.Send(IpcMessage.ResumeInternet());
            else
                _session.Send(IpcMessage.PauseInternet(GetPauseMinutes()));
        }
        private void OnToggleInternetClick(object sender, RoutedEventArgs e)
        {
            var powerOn = _session.Status?.PowerWatcherEnabled ?? _session.Settings.PowerWatcherEnabled;
            var internetOn = _session.Status?.InternetWatcherEnabled ?? _session.Settings.InternetWatcherEnabled;
            SaveWatcherFlags(powerOn, !internetOn);
        }
        private void OnCheckWhileOfflineClick(object sender, RoutedEventArgs e) => Change(x => x.WakeClosedAdapters = true);
        private void OnTrustDeviceClick(object sender, RoutedEventArgs e) => _session.Send(IpcMessage.TrustDevice((string)((FrameworkElement)sender).Tag));
        private void OnChooseDeviceClick(object sender, RoutedEventArgs e) => _openDevice((string)((FrameworkElement)sender).Tag);
        private void OnOpenDevicesClick(object sender, RoutedEventArgs e) => _openDevice(null);
        private void OnOpenNetworksClick(object sender, RoutedEventArgs e) => _openNetworks();
        private void OnOpenWizardClick(object sender, RoutedEventArgs e) => _openWizard();
        private void OnTestAlertClick(object sender, RoutedEventArgs e) => _alerts.ShowTrial();

        private static PowerDevice WithNetwork(PowerDevice device, string network) => new PowerDevice(device.Id, device.Name, device.Enabled, device.CheckPing, device.Address, device.ConnectedToDeviceId, true, device.WifiNetworks.Concat(new[] { new DeviceWifiNetwork(network, null) }), device.CheckDirectCable, device.DirectCableAdapterId);

        public void Detach()
        {
            _session.StatusChanged -= OnChanged;
            _session.SettingsChanged -= OnChanged;
            _session.SaveCompleted -= OnSaveCompleted;
        }



        private sealed class DeviceSummaryItem
        {
            public DeviceSummaryItem(string id, string symbol, string name, string health, Brush brush, bool isReplaced)
            {
                Id = id;
                Symbol = symbol;
                Name = name;
                Health = health;
                Brush = brush;
                ActionVisibility = isReplaced ? Visibility.Visible : Visibility.Collapsed;
            }



            public string Id { get; }
            public string Symbol { get; }
            public string Name { get; }
            public string Health { get; }
            public Brush Brush { get; }
            public Visibility ActionVisibility { get; }
        }
    }
}