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
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The My Devices tab: adds devices that were found nearby, edits how each one is checked and tries it at once.
    /// </summary>
    internal sealed partial class DevicesView : UserControl, IEditorView
    {
        public DevicesView(AppSession session)
        {
            InitializeComponent();
            _session = session;
            _items = new ObservableCollection<DeviceItem>();
            _rows = new List<NetworkRow>();
            _profilesToAdd = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _deviceList.ItemsSource = _items;
            LoadFromSettings(session.Settings);
            _session.SettingsChanged += OnSettingsChanged;
            _session.StatusChanged += OnStatusChanged;
            _session.SaveCompleted += OnSaveCompleted;
            IsVisibleChanged += OnVisibleChanged;
        }



        private const string _normalBrush = "NormalBrush";
        private const string _alarmBrush = "AlertBrush";
        private const string _attentionBrush = "AttentionBrush";
        private const int _strongSignal = -65;

        private readonly AppSession _session;
        private readonly ObservableCollection<DeviceItem> _items;
        private readonly List<NetworkRow> _rows;
        /// <summary>The names of the saved Wi-Fi profiles to add to the networks of the internet watcher, and of the network that each of them connects to.</summary>
        private readonly Dictionary<string, string> _profilesToAdd;
        private NetworkSurvey _survey;
        private bool _surveying;
        private bool _editsAddress;
        private bool _updatingFields;
        private bool _awaitingSave;
        private bool _dirty;
        private int _changes;
        private int _sentChanges;

        /// <inheritdoc/>
        public bool HasUnsavedChanges => _dirty && !_awaitingSave;



        private DeviceStatus FindStatus(DeviceItem item) => _session.FindStatus(item.Id, item.Address);
        private string GetCurrentAddress(DeviceItem item) => _session.GetCurrentAddress(item.ToModel());
        private async Task SurveyAsync()
        {
            if (_surveying)
                return;
            _surveying = true;
            try
            {
                _survey = await Task.Run(() => NetworkSurvey.TakeQuick()).ConfigureAwait(true);
                BindSelected(_deviceList.SelectedItem as DeviceItem);
            }
            finally
            {
                _surveying = false;
            }
        }
        private void LoadFromSettings(PowerGuardSettings settings)
        {
            var selectedId = (_deviceList.SelectedItem as DeviceItem)?.Id;
            _items.Clear();
            foreach (var device in settings.Devices)
                _items.Add(new DeviceItem(device));
            _profilesToAdd.Clear();
            _dirty = false;
            _deviceList.SelectedItem = _items.FirstOrDefault(x => string.Equals(x.Id, selectedId, StringComparison.Ordinal)) ?? _items.FirstOrDefault();
            if (_items.Count == 0)
                BindSelected(null);
        }
        private void ShowParents(DeviceItem selected)
        {
            var parents = new List<Choice<string>> { new Choice<string>(string.Empty, _session.Translator["devices.parentNone"]) };
            parents.AddRange(_items.Where(x => !string.Equals(x.Id, selected.Id, StringComparison.Ordinal)).Select(x => new Choice<string>(x.Id, x.Name)));
            _parentCombo.ItemsSource = parents;
            _parentCombo.SelectedValue = selected.ConnectedToDeviceId;
            if (_parentCombo.SelectedIndex < 0)
                _parentCombo.SelectedIndex = 0;
        }
        private void ShowAdapters(DeviceItem selected)
        {
            var adapters = _survey == null ? new List<Choice<string>>() : _survey.WiredAdapters.Select(x => new Choice<string>(x.AdapterId, x.Name)).ToList();
            if (selected.DirectCableAdapterId.Length > 0 && !adapters.Any(x => string.Equals(x.Key, selected.DirectCableAdapterId, StringComparison.OrdinalIgnoreCase)))
                adapters.Add(new Choice<string>(selected.DirectCableAdapterId, selected.DirectCableAdapterId));
            _adapterCombo.ItemsSource = adapters;
            _adapterCombo.SelectedIndex = adapters.FindIndex(x => string.Equals(x.Key, selected.DirectCableAdapterId, StringComparison.OrdinalIgnoreCase));
        }
        private bool IsBroadcastBySameDevice(DeviceItem item, string ssid)
        {
            var own = _survey.Networks.Where(x => item.Networks.Any(y => string.Equals(y.Ssid, x.Ssid, StringComparison.OrdinalIgnoreCase))).Select(x => x.Bssid).ToList();
            var address = item.CheckPing ? GetCurrentAddress(item) : string.Empty;
            own.AddRange(_survey.Neighbors.Where(x => string.Equals(x.IpAddress, address, StringComparison.OrdinalIgnoreCase)).Select(x => x.MacAddress));
            return _survey.Networks.Any(x => string.Equals(x.Ssid, ssid, StringComparison.OrdinalIgnoreCase) && own.Any(y => MacAddress.AreSameDevice(x.Bssid, y)));
        }
        private DeviceItem FindOwner(DeviceItem item, string ssid) => _items.FirstOrDefault(x => x != item && x.CheckWifi && x.Networks.Any(y => string.Equals(y.Ssid, ssid, StringComparison.OrdinalIgnoreCase)));
        private string DescribeNetwork(DeviceItem item, string ssid)
        {
            var owner = FindOwner(item, ssid);
            if (owner != null)
                return _session.Translator.Format("picker.existing", owner.Name);
            var seen = _survey == null ? Array.Empty<WifiBssEntry>() : _survey.Networks.Where(x => string.Equals(x.Ssid, ssid, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (seen.Length == 0)
                return _survey == null || _survey.AccessDenied ? string.Empty : _session.Translator["devices.networkNotVisible"];
            if (!item.Networks.Any(x => string.Equals(x.Ssid, ssid, StringComparison.OrdinalIgnoreCase)) && IsBroadcastBySameDevice(item, ssid))
                return _session.Translator["devices.sameDeviceHint"];
            if (seen.All(_survey.MayBePhone))
                return _session.Translator["picker.hintPhoneNetwork"];
            return _survey.IsSaved(ssid) || IsBroadcastBySameDevice(item, ssid) ? _session.Translator["devices.networkVisible"] : _session.Translator["picker.hintNeighbor"];
        }
        private NetworkRow CreateRow(DeviceItem item, string ssid, string bssid, bool isSelected)
        {
            var translator = _session.Translator;
            var transmitters = _survey?.GetTransmitters(ssid) ?? Array.Empty<WifiBssEntry>();
            var options = new List<Choice<string>> { new Choice<string>(string.Empty, translator["devices.transmitterAny"]) };
            options.AddRange(transmitters.Select(x => new Choice<string>(x.Bssid, translator.Format(x.Rssi >= _strongSignal ? "devices.transmitterNear" : "devices.transmitterFar", x.Bssid))));
            if (bssid.Length > 0 && !options.Any(x => string.Equals(x.Key, bssid, StringComparison.OrdinalIgnoreCase)))
                options.Add(new Choice<string>(bssid, translator.Format("devices.transmitterSaved", bssid)));
            var row = new NetworkRow(ssid, options.First(x => string.Equals(x.Key, bssid, StringComparison.OrdinalIgnoreCase)).Key, DescribeNetwork(item, ssid), options, transmitters.Count > 1, isSelected);
            row.PropertyChanged += OnNetworkChanged;
            return row;
        }
        private void ShowNetworks(DeviceItem item)
        {
            foreach (var row in _rows)
                row.PropertyChanged -= OnNetworkChanged;
            _rows.Clear();
            _rows.AddRange(item.Networks.Select(x => CreateRow(item, x.Ssid, x.Bssid, true)));
            var others = _survey == null ? Array.Empty<string>() : _survey.Networks.Select(x => x.Ssid).Distinct(StringComparer.OrdinalIgnoreCase).Where(x => !item.Networks.Any(y => string.Equals(x, y.Ssid, StringComparison.OrdinalIgnoreCase))).ToArray();
            var related = others.Where(x => IsBroadcastBySameDevice(item, x)).ToArray();
            if (item.Networks.Count == 0 && related.Length == 0)
                related = others.Where(x => _survey.IsSaved(x) && FindOwner(item, x) == null).ToArray();
            _rows.AddRange(related.Select(x => CreateRow(item, x, string.Empty, false)));
            _networkList.ItemsSource = _rows.ToArray();
            var rest = others.Except(related, StringComparer.OrdinalIgnoreCase).Select(x => CreateRow(item, x, string.Empty, false)).ToArray();
            _rows.AddRange(rest);
            _otherNetworkList.ItemsSource = rest;
            _otherNetworks.Header = _session.Translator.Format("devices.otherNetworks", rest.Length);
        }
        private void ShowAddress(DeviceItem item)
        {
            var showsEditor = _editsAddress || item.Address.Length == 0;
            _addressSummary.Visibility = ToVisibility(!showsEditor);
            _addressEditor.Visibility = ToVisibility(showsEditor);
            _editAddressButton.Visibility = ToVisibility(!showsEditor);
            var status = FindStatus(item);
            _addressText.Text = status != null && status.OtherDeviceAnswers ? StatusFormatter.GetSymbol(StatusLevel.Attention) + " " + _session.Translator.Format("devices.addressTaken", status.Address) : _session.Translator.Format("devices.addressSummary", GetCurrentAddress(item));
        }
        private void ShowSections(DeviceItem item)
        {
            _pingDetails.Visibility = ToVisibility(item.CheckPing);
            _wifiDetails.Visibility = ToVisibility(item.CheckWifi);
            _cableDetails.Visibility = ToVisibility(item.CheckDirectCable);
            _parentQuestion.Visibility = ToVisibility(!item.CheckWifi && !item.CheckDirectCable && _items.Count > 1);
            _wifiOnlyNote.Visibility = ToVisibility(!item.CheckPing && !item.CheckDirectCable);
        }
        private void BindSelected(DeviceItem item)
        {
            _updatingFields = true;
            try
            {
                _emptyEditorNote.Visibility = ToVisibility(item == null);
                _editorPanel.Visibility = ToVisibility(item != null);
                _removeButton.IsEnabled = item != null;
                if (item == null)
                    return;
                _nameBox.Text = item.Name;
                _enabledCheck.IsChecked = item.Enabled;
                _pingCheck.IsChecked = item.CheckPing;
                _addressBox.Text = item.Address;
                _wifiCheck.IsChecked = item.CheckWifi;
                _cableCheck.IsChecked = item.CheckDirectCable;
                ShowParents(item);
                ShowAdapters(item);
                ShowNetworks(item);
                ShowAddress(item);
                ShowSections(item);
            }
            finally
            {
                _updatingFields = false;
            }
        }
        private void MarkChanged()
        {
            _dirty = true;
            _changes++;
            _saveMessage.Visibility = Visibility.Collapsed;
        }
        private void CommitEditorToItem()
        {
            if (_updatingFields || !(_deviceList.SelectedItem is DeviceItem item))
                return;
            item.Name = _nameBox.Text ?? string.Empty;
            item.Enabled = _enabledCheck.IsChecked == true;
            item.CheckPing = _pingCheck.IsChecked == true;
            item.Address = (_addressBox.Text ?? string.Empty).Trim();
            item.ConnectedToDeviceId = (_parentCombo.SelectedValue as string) ?? string.Empty;
            item.CheckWifi = _wifiCheck.IsChecked == true;
            item.Networks = _rows.Where(x => x.IsSelected).Select(x => new DeviceWifiNetwork(x.Ssid, x.Bssid)).ToArray();
            item.CheckDirectCable = _cableCheck.IsChecked == true;
            item.DirectCableAdapterId = (_adapterCombo.SelectedValue as string) ?? string.Empty;
            item.Refresh();
            MarkChanged();
        }
        private void Add(DeviceItem item)
        {
            _items.Add(item);
            _deviceList.SelectedItem = item;
            _deviceList.ScrollIntoView(item);
            MarkChanged();
        }
        private void NameUnnamedDevices()
        {
            foreach (var item in _items.Where(x => string.IsNullOrWhiteSpace(x.Name)))
            {
                item.Name = item.CheckWifi && item.Networks.Count > 0 ? _session.Translator.Format("picker.transmitterName", item.Networks[0].Ssid) : _session.Translator.Format("device.defaultName", _items.IndexOf(item) + 1);
                item.Refresh();
            }
            BindSelected(_deviceList.SelectedItem as DeviceItem);
        }
        private PowerDevice[] GetDevices() => _items.Select(x => x.ToModel()).ToArray();
        private void ShowSaveMessage(string text, string brushKey)
        {
            _saveMessage.Text = text;
            _saveMessage.Foreground = (Brush)FindResource(brushKey);
            _saveMessage.Visibility = Visibility.Visible;
        }
        private async void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
                await SurveyAsync().ConfigureAwait(true);
        }
        private void OnSelectedDeviceChanged(object sender, SelectionChangedEventArgs e)
        {
            _editsAddress = false;
            _testResult.Text = string.Empty;
            _otherNetworks.IsExpanded = false;
            _editorScroll.ScrollToTop();
            BindSelected(_deviceList.SelectedItem as DeviceItem);
        }
        private void OnFieldEdited(object sender, RoutedEventArgs e) => CommitEditorToItem();
        private void OnNetworkChanged(object sender, PropertyChangedEventArgs e) => CommitEditorToItem();
        private void OnMethodToggled(object sender, RoutedEventArgs e)
        {
            if (_updatingFields || !(_deviceList.SelectedItem is DeviceItem item))
                return;
            CommitEditorToItem();
            ShowSections(item);
        }
        private void OnEditAddressClick(object sender, RoutedEventArgs e)
        {
            if (!(_deviceList.SelectedItem is DeviceItem item))
                return;
            _editsAddress = true;
            ShowAddress(item);
            _addressBox.Focus();
        }
        private void OnChooseAddressClick(object sender, RoutedEventArgs e)
        {
            if (!(_deviceList.SelectedItem is DeviceItem item))
                return;
            var window = new AddDeviceWindow(_session, GetDevices().Where(x => !string.Equals(x.Id, item.Id, StringComparison.Ordinal)).ToArray(), true) { Owner = Window.GetWindow(this) };
            if (window.ShowDialog() != true)
                return;
            _editsAddress = false;
            _addressBox.Text = window.Address;
            ShowAddress(item);
        }
        private void OnAddNetworkClick(object sender, RoutedEventArgs e)
        {
            var name = _networkNameBox.Text.Trim();
            if (name.Length == 0 || !(_deviceList.SelectedItem is DeviceItem item))
                return;
            if (!item.Networks.Any(x => string.Equals(x.Ssid, name, StringComparison.OrdinalIgnoreCase)))
            {
                item.Networks = item.Networks.Concat(new[] { new DeviceWifiNetwork(name, null) }).ToArray();
                item.Refresh();
                MarkChanged();
            }
            _networkNameBox.Text = string.Empty;
            BindSelected(item);
        }
        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            var window = new AddDeviceWindow(_session, GetDevices(), false) { Owner = Window.GetWindow(this) };
            if (window.ShowDialog() != true)
                return;
            if (window.IsManual)
                Add(new DeviceItem(new PowerDevice(null, _session.Translator.Format("device.defaultName", _items.Count + 1), true, true, string.Empty, null, false, null, false, null)));
            foreach (var device in window.Devices)
                Add(new DeviceItem(device));
            foreach (var profile in window.Profiles)
                _profilesToAdd[profile.Key] = profile.Value;
        }
        private void OnRemoveClick(object sender, RoutedEventArgs e)
        {
            if (!(_deviceList.SelectedItem is DeviceItem item))
                return;
            var index = _items.IndexOf(item);
            foreach (var child in _items.Where(x => string.Equals(x.ConnectedToDeviceId, item.Id, StringComparison.Ordinal)))
                child.ConnectedToDeviceId = string.Empty;
            _items.Remove(item);
            MarkChanged();
            _deviceList.SelectedIndex = Math.Min(index, _items.Count - 1);
            if (_items.Count == 0)
                BindSelected(null);
        }
        private async void OnTestNowClick(object sender, RoutedEventArgs e)
        {
            if (!(_deviceList.SelectedItem is DeviceItem item))
                return;
            var device = item.ToModel();
            var status = FindStatus(item);
            var address = GetCurrentAddress(item);
            var timeout = _session.Settings.PingTimeoutMs;
            var translator = _session.Translator;
            _testButton.IsEnabled = false;
            _testResult.Text = translator["devices.testing"];
            _testResult.Foreground = (Brush)FindResource(_attentionBrush);
            try
            {
                var result = await Task.Run(() => DeviceTester.TestAsync(device, address, timeout)).ConfigureAwait(true);
                if (!ReferenceEquals(_deviceList.SelectedItem, item))
                    return;
                var isOther = result != null && status != null && status.OtherDeviceAnswers && string.Equals(result, address, StringComparison.OrdinalIgnoreCase);
                _testResult.Text = isOther ? StatusFormatter.GetSymbol(StatusLevel.Attention) + " " + translator.Format("devices.addressTaken", address) : result != null ? "✓ " + translator.Format("devices.testWorking", result) : "✖ " + translator["devices.testFailed"];
                _testResult.Foreground = (Brush)FindResource(isOther ? _attentionBrush : result != null ? _normalBrush : _alarmBrush);
            }
            finally
            {
                _testButton.IsEnabled = true;
            }
        }
        private void OnSaveClick(object sender, RoutedEventArgs e) => Save();
        private void OnReloadClick(object sender, RoutedEventArgs e) => Discard();
        private void OnSettingsChanged(object sender, EventArgs e)
        {
            if (!_dirty && !_awaitingSave)
                LoadFromSettings(_session.Settings);
        }
        private void OnStatusChanged(object sender, EventArgs e)
        {
            if (IsVisible && !_editsAddress && _deviceList.SelectedItem is DeviceItem item)
                ShowAddress(item);
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (!ReferenceEquals(e.Requester, this))
                return;
            _awaitingSave = false;
            _saveButton.IsEnabled = true;
            var translator = _session.Translator;
            if (e.IsSaved)
            {
                _dirty &= _changes != _sentChanges;
                if (!_dirty)
                {
                    _editsAddress = false;
                    LoadFromSettings(_session.Settings);
                }
                var lines = new[] { "✓ " + translator["devices.saveSuccess"] }.Concat(e.Notes.Select(x => "▲ " + translator.Format(x)));
                ShowSaveMessage(string.Join(Environment.NewLine, lines), e.Notes.Count > 0 ? _attentionBrush : _normalBrush);
            }
            else
            {
                ShowSaveMessage("✖ " + string.Join(Environment.NewLine, e.Errors.Select(x => translator.Format(x))), _alarmBrush);
            }
        }

        private static Visibility ToVisibility(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Selects a device in the list.</summary>
        /// <param name="deviceId">The identifier of the device, or <see langword="null"/> to keep the selection.</param>
        public void Select(string deviceId)
        {
            var item = _items.FirstOrDefault(x => string.Equals(x.Id, deviceId, StringComparison.Ordinal));
            if (item != null)
                _deviceList.SelectedItem = item;
        }
        /// <inheritdoc/>
        public bool Save()
        {
            NameUnnamedDevices();
            var copy = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            copy.Devices = GetDevices();
            copy.Networks = copy.Networks.Concat(_profilesToAdd.Where(x => copy.Devices.Any(y => y.HasWifi && y.WifiNetworks.Any(z => string.Equals(z.Ssid, x.Value, StringComparison.OrdinalIgnoreCase)))).Select(x => x.Key).Where(x => !copy.Networks.Any(y => string.Equals(y.WifiProfile, x, StringComparison.OrdinalIgnoreCase))).Select(x => new MonitoredNetwork(null, x, NetworkTargetKind.Wifi, x, string.Empty, true))).ToArray();
            _awaitingSave = true;
            _sentChanges = _changes;
            _saveButton.IsEnabled = false;
            if (_session.Save(this, copy))
                return true;
            _awaitingSave = false;
            _saveButton.IsEnabled = true;
            ShowSaveMessage("✖ " + _session.DescribeUnsent(), _alarmBrush);
            return false;
        }
        /// <inheritdoc/>
        public void Discard()
        {
            _editsAddress = false;
            LoadFromSettings(_session.Settings);
            _saveMessage.Visibility = Visibility.Collapsed;
        }
        /// <inheritdoc/>
        public void SetReadOnly(bool readOnly)
        {
            _saveBar.Visibility = readOnly ? Visibility.Collapsed : Visibility.Visible;
            _listButtons.IsEnabled = !readOnly;
            _editorPanel.IsEnabled = !readOnly;
        }
        public void Detach()
        {
            _session.SettingsChanged -= OnSettingsChanged;
            _session.StatusChanged -= OnStatusChanged;
            _session.SaveCompleted -= OnSaveCompleted;
        }



        private sealed class NetworkRow : INotifyPropertyChanged
        {
            public NetworkRow(string ssid, string bssid, string hint, IReadOnlyList<Choice<string>> transmitters, bool hasSeveralTransmitters, bool isSelected)
            {
                Ssid = ssid;
                Hint = hint;
                Transmitters = transmitters;
                _bssid = bssid;
                _hasSeveralTransmitters = hasSeveralTransmitters;
                _isSelected = isSelected;
            }



            private readonly bool _hasSeveralTransmitters;
            private string _bssid;
            private bool _isSelected;

            public event PropertyChangedEventHandler PropertyChanged;

            public string Ssid { get; }
            public string Hint { get; }
            public IReadOnlyList<Choice<string>> Transmitters { get; }
            public string Bssid
            {
                get => _bssid;
                set
                {
                    if (value == null || string.Equals(_bssid, value, StringComparison.Ordinal))
                        return;
                    _bssid = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Bssid)));
                }
            }
            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    if (_isSelected == value)
                        return;
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TransmitterVisibility)));
                }
            }
            public Visibility TransmitterVisibility => ToVisibility(_isSelected && _hasSeveralTransmitters);
        }

        private sealed class DeviceItem : INotifyPropertyChanged
        {
            public DeviceItem(PowerDevice device)
            {
                Id = device.Id;
                Name = device.Name;
                Enabled = device.Enabled;
                CheckPing = device.CheckPing;
                Address = device.Address;
                ConnectedToDeviceId = device.ConnectedToDeviceId;
                CheckWifi = device.CheckWifi;
                Networks = device.WifiNetworks;
                CheckDirectCable = device.CheckDirectCable;
                DirectCableAdapterId = device.DirectCableAdapterId;
            }



            public event PropertyChangedEventHandler PropertyChanged;

            public string Id { get; }
            public string Name { get; set; }
            public bool Enabled { get; set; }
            public bool CheckPing { get; set; }
            public string Address { get; set; }
            public string ConnectedToDeviceId { get; set; }
            public bool CheckWifi { get; set; }
            public IReadOnlyList<DeviceWifiNetwork> Networks { get; set; }
            public bool CheckDirectCable { get; set; }
            public string DirectCableAdapterId { get; set; }
            public string DisplayTitle => (Enabled ? "● " : "■ ") + (string.IsNullOrWhiteSpace(Name) ? "-" : Name);
            public string SummaryLine => string.Join(", ", new[] { CheckPing ? Address : null }.Concat(CheckWifi ? Networks.Select(x => x.Ssid) : Enumerable.Empty<string>()).Concat(new[] { CheckDirectCable ? App.Texts["status.signalDirectCable"] : null }).Where(x => !string.IsNullOrWhiteSpace(x)));



            public void Refresh()
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayTitle)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SummaryLine)));
            }
            public PowerDevice ToModel() => new PowerDevice(Id, Name, Enabled, CheckPing, Address, CheckWifi || CheckDirectCable ? string.Empty : ConnectedToDeviceId, CheckWifi, Networks, CheckDirectCable, DirectCableAdapterId);
        }
    }
}