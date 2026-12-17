using System;
using System.Collections.Generic;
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
            _picker = new DevicePicker(session, session.Settings.Devices, false) { AddsNetworks = true };
            _devices = Array.Empty<PowerDevice>();
            _networkChoices = new List<NetworkChoice>();
            _verifyRows = new ObservableCollection<VerifyRow>();
            _pickerHost.Content = _picker;
            _verifyGrid.ItemsSource = _verifyRows;
            SourceInitialized += OnSourceInitialized;
            ShowSavedValues();
            LoadNetworks();
            _session.SaveCompleted += OnSaveCompleted;
            UpdateStepVisuals();
        }



        private const int _totalSteps = 3;
        private const int _secondsPerMinute = 60;

        private readonly AppSession _session;
        private readonly DevicePicker _picker;
        private readonly List<NetworkChoice> _networkChoices;
        private readonly ObservableCollection<VerifyRow> _verifyRows;
        private IReadOnlyList<PowerDevice> _devices;
        private IReadOnlyList<string> _preferredProfiles = Array.Empty<string>();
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
        private void LoadNetworks()
        {
            var translator = _session.Translator;
            var existing = _session.Settings.Networks;
            foreach (var profile in WlanClient.GetProfiles())
            {
                var isExisting = existing.Any(x => x.Kind == NetworkTargetKind.Wifi && string.Equals(x.WifiProfile, profile, StringComparison.OrdinalIgnoreCase));
                _networkChoices.Add(new NetworkChoice(new MonitoredNetwork(null, profile, NetworkTargetKind.Wifi, profile, string.Empty, true), translator[isExisting ? "wizard.networkExisting" : "networks.kindWifi"], isExisting));
            }
            foreach (var adapter in new NetworkAdapters().GetPhysicalAdapters().Where(x => x.Kind == PhysicalAdapterKind.Ethernet))
            {
                var isExisting = existing.Any(x => x.Kind == NetworkTargetKind.Ethernet && string.Equals(x.AdapterId, adapter.AdapterId, StringComparison.OrdinalIgnoreCase));
                _networkChoices.Add(new NetworkChoice(new MonitoredNetwork(null, adapter.Name, NetworkTargetKind.Ethernet, string.Empty, adapter.AdapterId, true), translator[isExisting ? "wizard.networkExisting" : "networks.kindEthernet"], isExisting));
            }
        }
        private void ShowSavedValues()
        {
            var existing = _session.Settings;
            _wizardUpsMinutes.Text = Math.Max(1, (int)Math.Round(existing.UpsRuntimeSeconds / (double)_secondsPerMinute)).ToString(CultureInfo.InvariantCulture);
            _wizardNotifyRadio.IsChecked = !existing.InternetSwitchEnabled;
            _wizardSwitchRadio.IsChecked = existing.InternetSwitchEnabled;
            _wizardFastRadio.IsChecked = existing.TimingPreset == TimingPreset.Fast;
            _wizardBalancedRadio.IsChecked = existing.TimingPreset == TimingPreset.Balanced;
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
            _errorText.Visibility = Visibility.Collapsed;
            if (_step == _totalSteps)
                BuildVerificationRows();
        }
        private void BuildVerificationRows()
        {
            _verifyRows.Clear();
            var translator = _session.Translator;
            var notTested = translator["wizard.notTested"];
            foreach (var device in _session.Settings.Devices.Concat(_devices).Where(x => x.IsMonitored))
                _verifyRows.Add(new VerifyRow(device.Name, string.Join(", ", new[] { device.HasPing ? device.Address : null }.Concat(device.HasWifi ? device.WifiNetworks.Select(x => x.Ssid) : Enumerable.Empty<string>()).Concat(new[] { device.HasDirectCable ? translator["status.signalDirectCable"] : null }).Where(x => !string.IsNullOrEmpty(x))), notTested, device, null));
            _verifyRows.Add(new VerifyRow(translator["home.internetCardTitle"], string.Join(", ", _session.Settings.InternetProbeAddresses), notTested, null, _session.Settings.InternetProbeAddresses.ToArray()));
        }
        private PowerGuardSettings BuildDraftSettings()
        {
            var settings = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            settings.WizardCompleted = true;
            settings.Devices = settings.Devices.Concat(_devices).ToArray();
            settings.Networks = settings.Networks.Concat(_networkChoices.Where(x => x.CanSelect && x.IsSelected).OrderBy(x => x.Network.Kind == NetworkTargetKind.Wifi && _preferredProfiles.Contains(x.Network.WifiProfile, StringComparer.OrdinalIgnoreCase) ? 0 : 1).Select(x => x.Network)).ToArray();
            settings.InternetSwitchEnabled = _wizardSwitchRadio.IsChecked == true;
            if (int.TryParse(_wizardUpsMinutes.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
                settings.UpsRuntimeSeconds = Math.Max(1, minutes) * _secondsPerMinute;
            if (_wizardFastRadio.IsChecked == true)
                settings.TimingPreset = TimingPreset.Fast;
            else if (_wizardBalancedRadio.IsChecked == true)
                settings.TimingPreset = TimingPreset.Balanced;
            else if (_wizardCautiousRadio.IsChecked == true)
                settings.TimingPreset = TimingPreset.Cautious;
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
        private void TakeDevices()
        {
            var previous = _preferredProfiles;
            _devices = _picker.CreateDevices();
            _preferredProfiles = _picker.AddsNetworks ? _picker.FindSavedProfiles(_session.Settings.Devices.Concat(_devices).ToArray()) : Array.Empty<string>();
            foreach (var choice in _networkChoices.Where(x => x.CanSelect && x.Network.Kind == NetworkTargetKind.Wifi))
                if (_preferredProfiles.Contains(choice.Network.WifiProfile, StringComparer.OrdinalIgnoreCase))
                    choice.IsSelected = true;
                else if (previous.Contains(choice.Network.WifiProfile, StringComparer.OrdinalIgnoreCase))
                    choice.IsSelected = false;
            _networkList.ItemsSource = _networkChoices.OrderBy(x => x.IsSelected ? 0 : 1).ToArray();
        }
        private void OnNextClick(object sender, RoutedEventArgs e)
        {
            if (_step == 1)
                TakeDevices();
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
                    row.Result = translator["devices.testing"];
                    var found = await Task.Run(() => CheckRowAsync(row, timeout)).ConfigureAwait(true);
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
                ShowError(_session.Translator["status.noService"]);
            }
        }
        private void ShowError(string text)
        {
            _errorText.Text = "\u2716 " + text;
            _errorText.Visibility = Visibility.Visible;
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
                ShowError(string.Join(" ", e.Errors.Select(x => _session.Translator.Format(x))));
        }

        private static async Task<string> CheckRowAsync(VerifyRow row, int timeoutMs)
        {
            if (row.Device != null)
                return await DeviceTester.TestAsync(row.Device, row.Device.Address, timeoutMs).ConfigureAwait(false);
            var results = new Pinger().Ping(row.ProbeAddresses, timeoutMs, 1);
            for (var i = 0; i < results.Count; i++)
                if (results[i])
                    return row.ProbeAddresses[i];
            return null;
        }

        protected override void OnClosed(EventArgs e)
        {
            _session.SaveCompleted -= OnSaveCompleted;
            base.OnClosed(e);
        }



        private sealed class NetworkChoice
        {
            public NetworkChoice(MonitoredNetwork network, string detail, bool isExisting)
            {
                Network = network;
                Detail = detail;
                CanSelect = !isExisting;
                IsSelected = isExisting;
            }



            public MonitoredNetwork Network { get; }
            public string Name => Network.Name;
            public string Detail { get; }
            public bool CanSelect { get; }
            public bool IsSelected { get; set; }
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