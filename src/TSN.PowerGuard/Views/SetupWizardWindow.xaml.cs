using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using TSN.PowerGuard.Configuration;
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

        private static readonly SettingDefinition _upsRuntime = SettingCatalog.All.First(x => string.Equals(x.Key, nameof(PowerGuardSettings.UpsRuntimeSeconds), StringComparison.Ordinal));

        private readonly AppSession _session;
        private readonly DevicePicker _picker;
        private readonly List<NetworkChoice> _networkChoices;
        private readonly ObservableCollection<VerifyRow> _verifyRows;
        private IReadOnlyList<PowerDevice> _devices;
        private IReadOnlyList<string> _preferredProfiles = Array.Empty<string>();
        private string _shownUpsMinutes;
        private int _step = 1;
        private bool _isSkipping;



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
            _shownUpsMinutes = Math.Max(1, existing.UpsRuntimeSeconds / _secondsPerMinute).ToString(CultureInfo.InvariantCulture);
            _wizardUpsMinutes.Text = _shownUpsMinutes;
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
        /// <summary>Gets the chosen devices that are not saved yet. After a save whose answer was lost, the settings can already contain them.</summary>
        private IEnumerable<PowerDevice> GetNewDevices() => _devices.Where(x => !_session.Settings.Devices.Any(y => string.Equals(x.Id, y.Id, StringComparison.Ordinal)));
        private static bool IsSameTarget(MonitoredNetwork first, MonitoredNetwork second) => first.Kind == second.Kind && string.Equals(first.Kind == NetworkTargetKind.Wifi ? first.WifiProfile : first.AdapterId, second.Kind == NetworkTargetKind.Wifi ? second.WifiProfile : second.AdapterId, StringComparison.OrdinalIgnoreCase);
        private void BuildVerificationRows()
        {
            _verifyRows.Clear();
            var translator = _session.Translator;
            var notTested = translator["wizard.notTested"];
            foreach (var device in _session.Settings.Devices.Concat(GetNewDevices()).Where(x => x.IsMonitored))
                _verifyRows.Add(new VerifyRow(device.Name, string.Join(", ", new[] { device.HasPing ? _session.GetCurrentAddress(device) : null }.Concat(device.HasWifi ? device.WifiNetworks.Select(x => x.Ssid) : Enumerable.Empty<string>()).Concat(new[] { device.HasDirectCable ? translator["status.signalDirectCable"] : null }).Where(x => !string.IsNullOrEmpty(x))), notTested, device, null));
            _verifyRows.Add(new VerifyRow(translator["home.internetCardTitle"], string.Join(", ", _session.Settings.InternetProbeAddresses), notTested, null, _session.Settings.InternetProbeAddresses.ToArray()));
        }
        private bool TryGetUpsMinutes(out int minutes) => int.TryParse(_wizardUpsMinutes.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) && minutes >= 1 && minutes <= _upsRuntime.Maximum / _secondsPerMinute;
        private PowerGuardSettings BuildDraftSettings()
        {
            var settings = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            settings.WizardCompleted = true;
            settings.Devices = settings.Devices.Concat(GetNewDevices()).ToArray();
            settings.Networks = settings.Networks.Concat(_networkChoices.Where(x => x.CanSelect && x.IsSelected && !settings.Networks.Any(y => IsSameTarget(x.Network, y))).OrderBy(x => x.Network.Kind == NetworkTargetKind.Wifi && _preferredProfiles.Contains(x.Network.WifiProfile, StringComparer.OrdinalIgnoreCase) ? 0 : 1).Select(x => x.Network)).ToArray();
            settings.InternetSwitchEnabled = _wizardSwitchRadio.IsChecked == true;
            if (!string.Equals(_wizardUpsMinutes.Text.Trim(), _shownUpsMinutes, StringComparison.Ordinal) && TryGetUpsMinutes(out var minutes))
                settings.UpsRuntimeSeconds = minutes * _secondsPerMinute;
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
            _preferredProfiles = _picker.AddsNetworks ? _picker.FindSavedProfiles(_session.Settings.Devices.Concat(_devices).ToArray()).Select(x => x.Key).ToArray() : Array.Empty<string>();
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
                foreach (var row in _verifyRows.ToArray())
                {
                    if (!_verifyRows.Contains(row))
                        return;
                    var address = row.Device == null ? null : _session.GetCurrentAddress(row.Device);
                    row.Result = translator["devices.testing"];
                    var found = await Task.Run(() => CheckRowAsync(row, address, timeout)).ConfigureAwait(true);
                    var isOther = found != null && row.Device != null && string.Equals(found, address, StringComparison.OrdinalIgnoreCase) && _session.FindStatus(row.Device.Id, row.Device.Address)?.OtherDeviceAnswers == true;
                    row.Result = isOther ? StatusFormatter.GetSymbol(StatusLevel.Attention) + " " + translator.Format("devices.addressTaken", address) : found != null ? "\u2713 " + translator.Format("wizard.ok", found) : "\u2716 " + translator["wizard.fail"];
                }
            }
            finally
            {
                _testNowButton.IsEnabled = true;
            }
        }
        private void OnFinishClick(object sender, RoutedEventArgs e)
        {
            var translator = _session.Translator;
            if (TryGetUpsMinutes(out _))
                SubmitAndClose(BuildDraftSettings());
            else
                ShowError(translator.Format("settings.invalidNumber", translator["settings.upsRuntimeName"], 1, _upsRuntime.Maximum / _secondsPerMinute));
        }
        private void OnSkipClick(object sender, RoutedEventArgs e)
        {
            var copy = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            copy.WizardCompleted = true;
            _isSkipping = true;
            SubmitAndClose(copy);
        }
        private void SubmitAndClose(PowerGuardSettings settings)
        {
            _finishButton.IsEnabled = false;
            _skipButton.IsEnabled = false;
            if (_session.Save(this, settings))
                return;
            if (_isSkipping)
            {
                Close();
                return;
            }
            _finishButton.IsEnabled = true;
            _skipButton.IsEnabled = true;
            ShowError(_session.DescribeUnsent());
        }
        private void ShowError(string text)
        {
            _errorText.Text = "\u2716 " + text;
            _errorText.Visibility = Visibility.Visible;
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (!ReferenceEquals(e.Requester, this))
                return;
            _finishButton.IsEnabled = true;
            _skipButton.IsEnabled = true;
            if (e.IsSaved || _isSkipping)
                Close();
            else
                ShowError(string.Join(" ", e.Errors.Select(x => _session.Translator.Format(x))));
        }

        private static async Task<string> CheckRowAsync(VerifyRow row, string address, int timeoutMs)
        {
            if (row.Device != null)
                return await DeviceTester.TestAsync(row.Device, address, timeoutMs).ConfigureAwait(false);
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