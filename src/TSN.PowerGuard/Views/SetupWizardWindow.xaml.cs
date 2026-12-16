using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// Guided 3-step first-run setup wizard allowing point-and-click discovery of power devices and internet
    /// networks plus immediate live verification before saving.
    /// </summary>
    internal sealed partial class SetupWizardWindow : Window
    {
        public SetupWizardWindow(AppSession session)
        {
            InitializeComponent();
            _session = session;
            _deviceChoices = new ObservableCollection<WizardChoice>();
            _networkChoices = new ObservableCollection<WizardChoice>();
            _verifyRows = new ObservableCollection<VerifyRow>();
            _deviceChoicesGrid.ItemsSource = _deviceChoices;
            _networkChoicesGrid.ItemsSource = _networkChoices;
            _verifyGrid.ItemsSource = _verifyRows;
            SourceInitialized += OnSourceInitialized;
            LoadDiscovery();
            _session.SaveCompleted += OnSaveCompleted;
            UpdateStepVisuals();
        }



        private const int _totalSteps = 3;
        private const int _secondsPerMinute = 60;

        private readonly AppSession _session;
        private readonly ObservableCollection<WizardChoice> _deviceChoices;
        private readonly ObservableCollection<WizardChoice> _networkChoices;
        private readonly ObservableCollection<VerifyRow> _verifyRows;
        private int _step = 1;
        private bool _awaitingSave;



        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var area = SystemParameters.WorkArea;
            if (Width > area.Width - 24)
                Width = Math.Max(MinWidth, area.Width - 24);
            if (Height > area.Height - 24)
                Height = Math.Max(MinHeight, area.Height - 24);
        }
        private void LoadDiscovery()
        {
            var existing = _session.Settings;
            var gateway = NetworkAdapters.GetDefaultGateway();
            if (!string.IsNullOrEmpty(gateway))
                _deviceChoices.Add(new WizardChoice(true, "Modem", gateway, () => new PowerDevice(null, "Modem", true, true, gateway, string.Empty, false, string.Empty, string.Empty, false, string.Empty)));
            var wlan = new WlanClient();
            var bss = wlan.GetVisibleNetworks();
            if (!bss.AccessDenied)
                foreach (var entry in bss.Entries.GroupBy(x => x.Ssid + "|" + x.Bssid, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderByDescending(x => x.Rssi).First()).OrderByDescending(x => x.Rssi))
                {
                    var selected = _deviceChoices.Count == 0;
                    _deviceChoices.Add(new WizardChoice(selected, entry.Ssid, entry.Ssid + " [" + entry.Bssid + "]", () => new PowerDevice(null, entry.Ssid, true, false, string.Empty, string.Empty, true, entry.Ssid, entry.Bssid, false, string.Empty)));
                }
            foreach (var nic in new NetworkAdapters().GetPhysicalAdapters().Where(x => x.Kind == PhysicalAdapterKind.Ethernet))
                _deviceChoices.Add(new WizardChoice(false, nic.Name, nic.AdapterId, () => new PowerDevice(null, nic.Name, true, false, string.Empty, string.Empty, false, string.Empty, string.Empty, true, nic.AdapterId)));
            var translator = _session.Translator;
            foreach (var profile in WlanClient.GetProfiles())
            {
                var preselect = _networkChoices.Count == 0;
                _networkChoices.Add(new WizardChoice(preselect, profile, translator["networks.kindWifi"], () => new MonitoredNetwork(null, profile, NetworkTargetKind.Wifi, profile, string.Empty, true)));
            }
            foreach (var nic in new NetworkAdapters().GetPhysicalAdapters().Where(x => x.Kind == PhysicalAdapterKind.Ethernet))
                _networkChoices.Add(new WizardChoice(false, nic.Name, translator["networks.kindEthernet"], () => new MonitoredNetwork(null, nic.Name, NetworkTargetKind.Ethernet, string.Empty, nic.AdapterId, true)));
            _wizardUpsMinutes.Text = Math.Max(1, (int)Math.Round(existing.UpsRuntimeSeconds / (double)_secondsPerMinute)).ToString(CultureInfo.InvariantCulture);
            _wizardNotifyRadio.IsChecked = !existing.InternetSwitchEnabled;
            _wizardSwitchRadio.IsChecked = existing.InternetSwitchEnabled;
            _wizardFastRadio.IsChecked = existing.TimingPreset == TimingPreset.Fast;
            _wizardBalancedRadio.IsChecked = existing.TimingPreset != TimingPreset.Fast && existing.TimingPreset != TimingPreset.Cautious;
            _wizardCautiousRadio.IsChecked = existing.TimingPreset == TimingPreset.Cautious;
        }
        private void UpdateStepVisuals()
        {
            _step1Panel.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
            _step2Panel.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
            _step3Panel.Visibility = _step == _totalSteps ? Visibility.Visible : Visibility.Collapsed;
            _backButton.Visibility = _step > 1 ? Visibility.Visible : Visibility.Collapsed;
            _nextButton.Visibility = _step < _totalSteps ? Visibility.Visible : Visibility.Collapsed;
            _finishButton.Visibility = _step == _totalSteps ? Visibility.Visible : Visibility.Collapsed;
            _errorText.Text = string.Empty;
            if (_step == _totalSteps)
                BuildVerificationRows();
        }
        private void BuildVerificationRows()
        {
            _verifyRows.Clear();
            var translator = _session.Translator;
            var notTested = translator["wizard.notTested"];
            foreach (var choice in _deviceChoices.Where(x => x.Selected))
            {
                var dev = choice.CreateDevice();
                _verifyRows.Add(new VerifyRow(dev.Name, choice.Detail, notTested, dev, null));
            }
            _verifyRows.Add(new VerifyRow(translator["home.internetCardTitle"], string.Join(", ", _session.Settings.InternetProbeAddresses), notTested, null, _session.Settings.InternetProbeAddresses.ToArray()));
        }
        private PowerGuardSettings BuildDraftSettings()
        {
            var settings = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            settings.WizardCompleted = true;
            var selectedDevices = _deviceChoices.Where(x => x.Selected).Select(x => x.CreateDevice()).ToArray();
            if (selectedDevices.Length > 0)
                settings.Devices = selectedDevices;
            var selectedNetworks = _networkChoices.Where(x => x.Selected).Select(x => x.CreateNetwork()).ToArray();
            if (selectedNetworks.Length > 0)
                settings.Networks = selectedNetworks;
            settings.InternetSwitchEnabled = _wizardSwitchRadio.IsChecked == true;
            if (int.TryParse(_wizardUpsMinutes.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
                settings.UpsRuntimeSeconds = Math.Max(1, minutes) * _secondsPerMinute;
            settings.TimingPreset = _wizardFastRadio.IsChecked == true ? TimingPreset.Fast : _wizardCautiousRadio.IsChecked == true ? TimingPreset.Cautious : TimingPreset.Balanced;
            return settings;
        }
        private void OnBackClick(object sender, RoutedEventArgs e)
        {
            if (_step > 1)
            {
                _step--;
                UpdateStepVisuals();
            }
        }
        private void OnNextClick(object sender, RoutedEventArgs e)
        {
            if (_step < _totalSteps)
            {
                _step++;
                UpdateStepVisuals();
            }
        }
        private async void OnTestNowClick(object sender, RoutedEventArgs e)
        {
            _testNowButton.IsEnabled = false;
            var translator = _session.Translator;
            var timeout = _session.Settings.PingTimeoutMs;
            try
            {
                foreach (var row in _verifyRows)
                {
                    var found = await Task.Run(() => CheckVerifyRow(row, timeout)).ConfigureAwait(true);
                    row.Result = found != null ? "\u2713 " + translator.Format("wizard.ok", found) : "\u2716 " + translator["wizard.fail"];
                }
            }
            finally
            {
                _testNowButton.IsEnabled = true;
            }
        }
        private void OnFinishClick(object sender, RoutedEventArgs e) => SubmitAndClose(BuildDraftSettings());
        private void OnSkipClick(object sender, RoutedEventArgs e)
        {
            var copy = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            copy.WizardCompleted = true;
            SubmitAndClose(copy);
        }
        private void SubmitAndClose(PowerGuardSettings settings)
        {
            _awaitingSave = true;
            _finishButton.IsEnabled = false;
            _skipButton.IsEnabled = false;
            if (!_session.Send(IpcMessage.SaveSettings(settings)))
            {
                _awaitingSave = false;
                _finishButton.IsEnabled = true;
                _skipButton.IsEnabled = true;
                Close();
            }
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (!_awaitingSave)
                return;
            _awaitingSave = false;
            _finishButton.IsEnabled = true;
            _skipButton.IsEnabled = true;
            if (e.IsSaved)
                Close();
            else
                _errorText.Text = "\u2716 " + string.Join(" ", e.Errors.Select(x => _session.Translator.Format(x)));
        }

        private static string CheckVerifyRow(VerifyRow row, int timeoutMs)
        {
            if (row.ProbeAddresses != null && row.ProbeAddresses.Length > 0)
            {
                var results = new Pinger().Ping(row.ProbeAddresses, timeoutMs, 1);
                for (var i = 0; i < results.Count; i++)
                    if (results[i])
                        return row.ProbeAddresses[i];
                return null;
            }
            var device = row.Device;
            if (device == null)
                return null;
            if (device.HasDirectCable)
            {
                var nic = new NetworkAdapters().GetPhysicalAdapters().FirstOrDefault(x => string.Equals(x.AdapterId, device.DirectCableAdapterId, StringComparison.OrdinalIgnoreCase));
                if (nic != null && nic.IsEnabled && nic.IsMediaConnected)
                    return nic.Name;
            }
            if (device.HasPing && SettingsValidator.IsValidAddress(device.Address) && new Pinger().Ping(new[] { device.Address }, timeoutMs, 2)[0])
                return device.Address;
            if (device.HasWifi)
            {
                var wlan = new WlanClient();
                wlan.StartScan();
                System.Threading.Thread.Sleep(2000);
                var hit = wlan.GetVisibleNetworks().Entries.FirstOrDefault(x => string.Equals(x.Ssid, device.WifiSsid, StringComparison.OrdinalIgnoreCase) && (string.IsNullOrEmpty(device.WifiBssid) || string.Equals(x.Bssid, device.WifiBssid, StringComparison.OrdinalIgnoreCase)));
                if (hit != null)
                    return hit.Ssid;
            }
            return null;
        }

        protected override void OnClosed(EventArgs e)
        {
            _session.SaveCompleted -= OnSaveCompleted;
            base.OnClosed(e);
        }



        private sealed class WizardChoice
        {
            public WizardChoice(bool selected, string name, string detail, Func<PowerDevice> createDevice)
            {
                Selected = selected;
                Name = name;
                Detail = detail;
                _createDevice = createDevice;
            }
            public WizardChoice(bool selected, string name, string detail, Func<MonitoredNetwork> createNetwork)
            {
                Selected = selected;
                Name = name;
                Detail = detail;
                _createNetwork = createNetwork;
            }



            private readonly Func<PowerDevice> _createDevice;
            private readonly Func<MonitoredNetwork> _createNetwork;

            public bool Selected { get; set; }
            public string Name { get; }
            public string Detail { get; }



            public PowerDevice CreateDevice() => _createDevice();
            public MonitoredNetwork CreateNetwork() => _createNetwork();
        }

        private sealed class VerifyRow : INotifyPropertyChanged
        {
            public VerifyRow(string name, string detail, string result, PowerDevice device, string[] probeAddresses)
            {
                Name = name;
                Detail = detail;
                _result = result;
                Device = device;
                ProbeAddresses = probeAddresses;
            }



            private string _result;

            public event PropertyChangedEventHandler PropertyChanged;

            public string Name { get; }
            public string Detail { get; }
            public PowerDevice Device { get; }
            public string[] ProbeAddresses { get; }
            public string Result
            {
                get => _result;
                set
                {
                    _result = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Result)));
                }
            }
        }
    }
}