using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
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
    /// The My Devices tab: discovers local/nearby devices for selection-first addition, configures multi-signal detection
    /// with contextual warnings, and runs immediate device checks.
    /// </summary>
    internal sealed partial class DevicesView : UserControl
    {
        public DevicesView(AppSession session)
        {
            InitializeComponent();
            _session = session;
            _items = new ObservableCollection<DeviceItem>();
            _discoveredBss = new List<WifiBssEntry>();
            _physicalAdapters = new List<PhysicalAdapterInfo>();
            _deviceList.ItemsSource = _items;
            RefreshDiscovery();
            LoadFromSettings(session.Settings);
            _session.SettingsChanged += OnSettingsChanged;
            _session.SaveCompleted += OnSaveCompleted;
        }



        private const string _normalBrush = "NormalBrush";
        private const string _alarmBrush = "AlertBrush";
        private const string _attentionBrush = "AttentionBrush";

        private readonly AppSession _session;
        private readonly ObservableCollection<DeviceItem> _items;
        private readonly List<WifiBssEntry> _discoveredBss;
        private readonly List<PhysicalAdapterInfo> _physicalAdapters;
        private bool _updatingFields;
        private bool _awaitingSave;
        private bool _dirty;



        private void RefreshDiscovery()
        {
            var wlan = new WlanClient();
            var adapters = new NetworkAdapters();
            _discoveredBss.Clear();
            var bss = wlan.GetVisibleNetworks();
            if (!bss.AccessDenied)
                _discoveredBss.AddRange(bss.Entries);
            _physicalAdapters.Clear();
            _physicalAdapters.AddRange(adapters.GetPhysicalAdapters().Where(x => x.Kind == PhysicalAdapterKind.Ethernet));
            var translator = _session.Translator;
            var discovered = new List<DiscoveredOption>();
            var gateway = NetworkAdapters.GetDefaultGateway();
            if (!string.IsNullOrEmpty(gateway))
                discovered.Add(new DiscoveredOption(translator.Format("devices.discoveryGateway", gateway), () => new DeviceItem(new PowerDevice(null, "Modem", true, true, gateway, string.Empty, false, string.Empty, string.Empty, false, string.Empty))));
            foreach (var entry in _discoveredBss.GroupBy(x => x.Ssid + "|" + x.Bssid, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderByDescending(x => x.Rssi).First()).OrderByDescending(x => x.Rssi))
                discovered.Add(new DiscoveredOption(translator.Format("devices.discoveryWifi", entry.Ssid, entry.Bssid), () => new DeviceItem(new PowerDevice(null, entry.Ssid, true, false, string.Empty, string.Empty, true, entry.Ssid, entry.Bssid, false, string.Empty))));
            foreach (var nic in _physicalAdapters)
                discovered.Add(new DiscoveredOption(translator.Format("devices.discoveryCable", nic.Name), () => new DeviceItem(new PowerDevice(null, nic.Name, true, false, string.Empty, string.Empty, false, string.Empty, string.Empty, true, nic.AdapterId))));
            _discoveryCombo.ItemsSource = discovered;
            if (discovered.Count > 0)
                _discoveryCombo.SelectedIndex = 0;
            var ssids = WlanClient.GetProfiles().Concat(_discoveredBss.Select(x => x.Ssid)).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            _ssidCombo.ItemsSource = ssids;
            _adapterCombo.ItemsSource = new[] { new KeyValuePair<string, string>(string.Empty, string.Empty) }.Concat(_physicalAdapters.Select(x => new KeyValuePair<string, string>(x.AdapterId, x.Name))).ToArray();
        }
        private void LoadFromSettings(PowerGuardSettings settings)
        {
            _items.Clear();
            foreach (var device in settings.Devices)
                _items.Add(new DeviceItem(device));
            _dirty = false;
            if (_items.Count > 0)
                _deviceList.SelectedIndex = 0;
            else
                BindSelected(null);
        }
        private void RefreshParentList(DeviceItem selected)
        {
            var parents = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(string.Empty, _session.Translator["devices.parentNone"]) };
            foreach (var item in _items)
                if (selected == null || !string.Equals(item.Id, selected.Id, StringComparison.Ordinal))
                    parents.Add(new KeyValuePair<string, string>(item.Id, item.Name));
            _parentCombo.ItemsSource = parents;
        }
        private void RefreshBssidList(string ssid)
        {
            var bssids = new List<string> { string.Empty };
            if (!string.IsNullOrWhiteSpace(ssid))
                bssids.AddRange(_discoveredBss.Where(x => string.Equals(x.Ssid, ssid.Trim(), StringComparison.OrdinalIgnoreCase)).Select(x => x.Bssid).Distinct(StringComparer.OrdinalIgnoreCase));
            _bssidCombo.ItemsSource = bssids;
        }
        private void UpdateParentWarning(DeviceItem selected)
        {
            var parentId = _parentCombo.SelectedValue as string;
            var parent = string.IsNullOrEmpty(parentId) ? null : _items.FirstOrDefault(x => string.Equals(x.Id, parentId, StringComparison.Ordinal));
            if (parent == null || _pingCheck.IsChecked != true)
            {
                _parentWarning.Visibility = Visibility.Collapsed;
                return;
            }
            _parentWarning.Text = StatusFormatter.GetSymbol(StatusLevel.Attention) + " " + _session.Translator.Format("devices.parentWarning", parent.Name);
            _parentWarning.Visibility = Visibility.Visible;
        }
        private void BindSelected(DeviceItem item)
        {
            _updatingFields = true;
            try
            {
                if (item == null)
                {
                    _editorPanel.Visibility = Visibility.Collapsed;
                    _emptyEditorNote.Visibility = Visibility.Visible;
                    return;
                }
                _emptyEditorNote.Visibility = Visibility.Collapsed;
                _editorPanel.Visibility = Visibility.Visible;
                RefreshParentList(item);
                _nameBox.Text = item.Name;
                _enabledCheck.IsChecked = item.Enabled;
                _pingCheck.IsChecked = item.CheckPing;
                _addressBox.Text = item.Address;
                _parentCombo.SelectedValue = item.ConnectedToDeviceId;
                _wifiCheck.IsChecked = item.CheckWifi;
                _ssidCombo.Text = item.WifiSsid;
                RefreshBssidList(item.WifiSsid);
                _bssidCombo.Text = item.WifiBssid;
                _cableCheck.IsChecked = item.CheckDirectCable;
                _adapterCombo.SelectedValue = item.DirectCableAdapterId;
                _pingDetails.Visibility = item.CheckPing ? Visibility.Visible : Visibility.Collapsed;
                _wifiDetails.Visibility = item.CheckWifi ? Visibility.Visible : Visibility.Collapsed;
                _cableDetails.Visibility = item.CheckDirectCable ? Visibility.Visible : Visibility.Collapsed;
                _testResult.Text = string.Empty;
                UpdateParentWarning(item);
            }
            finally
            {
                _updatingFields = false;
            }
        }
        private void CommitEditorToItem()
        {
            if (_updatingFields || !(_deviceList.SelectedItem is DeviceItem item))
                return;
            item.Name = _nameBox.Text ?? string.Empty;
            item.Enabled = _enabledCheck.IsChecked == true;
            item.CheckPing = _pingCheck.IsChecked == true;
            item.Address = _addressBox.Text ?? string.Empty;
            item.ConnectedToDeviceId = (_parentCombo.SelectedValue as string) ?? string.Empty;
            item.CheckWifi = _wifiCheck.IsChecked == true;
            item.WifiSsid = _ssidCombo.Text ?? string.Empty;
            item.WifiBssid = _bssidCombo.Text ?? string.Empty;
            item.CheckDirectCable = _cableCheck.IsChecked == true;
            item.DirectCableAdapterId = (_adapterCombo.SelectedValue as string) ?? string.Empty;
            _dirty = true;
        }
        private void OnSelectedDeviceChanged(object sender, SelectionChangedEventArgs e) => BindSelected(_deviceList.SelectedItem as DeviceItem);
        private void OnFieldEdited(object sender, RoutedEventArgs e) => CommitEditorToItem();
        private void OnMethodToggled(object sender, RoutedEventArgs e)
        {
            if (_updatingFields)
                return;
            _pingDetails.Visibility = _pingCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            _wifiDetails.Visibility = _wifiCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            _cableDetails.Visibility = _cableCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            CommitEditorToItem();
            UpdateParentWarning(_deviceList.SelectedItem as DeviceItem);
        }
        private void OnParentChanged(object sender, SelectionChangedEventArgs e)
        {
            CommitEditorToItem();
            UpdateParentWarning(_deviceList.SelectedItem as DeviceItem);
        }
        private void OnSsidSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingFields)
                return;
            var ssid = _ssidCombo.SelectedItem as string ?? _ssidCombo.Text;
            RefreshBssidList(ssid);
            CommitEditorToItem();
        }
        private void OnRefreshDiscoveryClick(object sender, RoutedEventArgs e) => RefreshDiscovery();
        private void OnAddDiscoveredClick(object sender, RoutedEventArgs e)
        {
            if (!(_discoveryCombo.SelectedItem is DiscoveredOption option))
                return;
            var item = option.Create();
            _items.Add(item);
            _deviceList.SelectedItem = item;
            _dirty = true;
        }
        private void OnAddCustomClick(object sender, RoutedEventArgs e)
        {
            var item = new DeviceItem(new PowerDevice(null, _session.Translator.Format("device.defaultName", _items.Count + 1), true, true, string.Empty, string.Empty, false, string.Empty, string.Empty, false, string.Empty));
            _items.Add(item);
            _deviceList.SelectedItem = item;
            _dirty = true;
        }
        private void OnRemoveClick(object sender, RoutedEventArgs e)
        {
            if (!(_deviceList.SelectedItem is DeviceItem item))
                return;
            _items.Remove(item);
            _dirty = true;
            if (_items.Count > 0)
                _deviceList.SelectedIndex = 0;
            else
                BindSelected(null);
        }
        private async void OnTestNowClick(object sender, RoutedEventArgs e)
        {
            if (!(_deviceList.SelectedItem is DeviceItem item))
                return;
            CommitEditorToItem();
            var device = item.ToModel();
            var timeout = _session.Settings.PingTimeoutMs;
            _testButton.IsEnabled = false;
            try
            {
                var result = await Task.Run(() => ProbeDevice(device, timeout)).ConfigureAwait(true);
                if (result != null)
                {
                    _testResult.Text = "\u2713 " + _session.Translator.Format("devices.testWorking", result);
                    _testResult.Foreground = (Brush)FindResource(_normalBrush);
                }
                else
                {
                    _testResult.Text = "\u2716 " + _session.Translator["devices.testFailed"];
                    _testResult.Foreground = (Brush)FindResource(_alarmBrush);
                }
            }
            finally
            {
                _testButton.IsEnabled = true;
            }
        }
        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            CommitEditorToItem();
            var copy = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            copy.Devices = _items.Select(x => x.ToModel()).ToArray();
            _awaitingSave = true;
            _saveButton.IsEnabled = false;
            if (!_session.Send(IpcMessage.SaveSettings(copy)))
            {
                _awaitingSave = false;
                _saveButton.IsEnabled = true;
                ShowSaveMessage(_session.Translator["status.noService"], _alarmBrush);
            }
        }
        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            LoadFromSettings(_session.Settings);
            _saveMessage.Visibility = Visibility.Collapsed;
        }
        private void OnSettingsChanged(object sender, EventArgs e)
        {
            if (!_dirty && !_awaitingSave)
                LoadFromSettings(_session.Settings);
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (!_awaitingSave)
                return;
            _awaitingSave = false;
            _saveButton.IsEnabled = true;
            var translator = _session.Translator;
            if (e.IsSaved)
            {
                _dirty = false;
                var lines = new[] { "\u2713 " + translator["devices.saveSuccess"] }.Concat(e.Notes.Select(x => "\u25B2 " + translator.Format(x)));
                ShowSaveMessage(string.Join(Environment.NewLine, lines), e.Notes.Count > 0 ? _attentionBrush : _normalBrush);
            }
            else
            {
                ShowSaveMessage("\u2716 " + string.Join(Environment.NewLine, e.Errors.Select(x => translator.Format(x))), _alarmBrush);
            }
        }
        private void ShowSaveMessage(string text, string brushKey)
        {
            _saveMessage.Text = text;
            _saveMessage.Foreground = (Brush)FindResource(brushKey);
            _saveMessage.Visibility = Visibility.Visible;
        }

        private static string ProbeDevice(PowerDevice device, int timeoutMs)
        {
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
                System.Threading.Thread.Sleep(2500);
                var matched = wlan.GetVisibleNetworks().Entries.FirstOrDefault(x => string.Equals(x.Ssid, device.WifiSsid, StringComparison.OrdinalIgnoreCase) && (string.IsNullOrEmpty(device.WifiBssid) || string.Equals(x.Bssid, device.WifiBssid, StringComparison.OrdinalIgnoreCase)));
                if (matched != null)
                    return matched.Ssid;
            }
            return null;
        }

        public void Detach()
        {
            _session.SettingsChanged -= OnSettingsChanged;
            _session.SaveCompleted -= OnSaveCompleted;
        }



        private sealed class DiscoveredOption
        {
            public DiscoveredOption(string label, Func<DeviceItem> create)
            {
                Label = label;
                Create = create;
            }



            public string Label { get; }
            public Func<DeviceItem> Create { get; }
        }

        private sealed class DeviceItem : INotifyPropertyChanged
        {
            public DeviceItem(PowerDevice device)
            {
                _id = device.Id;
                _name = device.Name;
                _enabled = device.Enabled;
                _checkPing = device.CheckPing;
                _address = device.Address;
                _connectedToDeviceId = device.ConnectedToDeviceId;
                _checkWifi = device.CheckWifi;
                _wifiSsid = device.WifiSsid;
                _wifiBssid = device.WifiBssid;
                _checkDirectCable = device.CheckDirectCable;
                _directCableAdapterId = device.DirectCableAdapterId;
            }



            private readonly string _id;
            private string _name;
            private bool _enabled;
            private bool _checkPing;
            private string _address;
            private string _connectedToDeviceId;
            private bool _checkWifi;
            private string _wifiSsid;
            private string _wifiBssid;
            private bool _checkDirectCable;
            private string _directCableAdapterId;

            public event PropertyChangedEventHandler PropertyChanged;

            public string Id => _id;
            public string Name
            {
                get => _name;
                set
                {
                    _name = value;
                    Notify();
                }
            }
            public bool Enabled
            {
                get => _enabled;
                set
                {
                    _enabled = value;
                    Notify();
                }
            }
            public bool CheckPing
            {
                get => _checkPing;
                set
                {
                    _checkPing = value;
                    Notify();
                }
            }
            public string Address
            {
                get => _address;
                set
                {
                    _address = value;
                    Notify();
                }
            }
            public string ConnectedToDeviceId
            {
                get => _connectedToDeviceId;
                set
                {
                    _connectedToDeviceId = value;
                    Notify();
                }
            }
            public bool CheckWifi
            {
                get => _checkWifi;
                set
                {
                    _checkWifi = value;
                    Notify();
                }
            }
            public string WifiSsid
            {
                get => _wifiSsid;
                set
                {
                    _wifiSsid = value;
                    Notify();
                }
            }
            public string WifiBssid
            {
                get => _wifiBssid;
                set
                {
                    _wifiBssid = value;
                    Notify();
                }
            }
            public bool CheckDirectCable
            {
                get => _checkDirectCable;
                set
                {
                    _checkDirectCable = value;
                    Notify();
                }
            }
            public string DirectCableAdapterId
            {
                get => _directCableAdapterId;
                set
                {
                    _directCableAdapterId = value;
                    Notify();
                }
            }
            public string DisplayTitle => (_enabled ? "\u25CF " : "\u25A0 ") + (string.IsNullOrWhiteSpace(_name) ? "-" : _name);
            public string SummaryLine => string.Join(" / ", new[] { _checkPing ? _address : null, _checkWifi ? _wifiSsid : null, _checkDirectCable ? "\u2713" : null }.Where(x => !string.IsNullOrWhiteSpace(x)));



            private void Notify()
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayTitle)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SummaryLine)));
            }

            public PowerDevice ToModel() => new PowerDevice(_id, _name, _enabled, _checkPing, _address, _connectedToDeviceId, _checkWifi, _wifiSsid, _wifiBssid, _checkDirectCable, _directCableAdapterId);
        }
    }
}