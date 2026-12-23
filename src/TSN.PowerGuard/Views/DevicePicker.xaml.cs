using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TSN.PowerGuard.Configuration;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// Lists the devices around this computer so that they can be chosen without typing an address.
    /// </summary>
    /// <remarks>
    /// What Windows already knows is shown at once; the result of a search replaces it a few seconds later and keeps
    /// the choices.
    /// </remarks>
    internal sealed partial class DevicePicker : UserControl
    {
        /// <param name="session">The session that supplies the texts and the status.</param>
        /// <param name="devices">The devices that are already configured.</param>
        /// <param name="isAddressOnly">Whether exactly one device on the local network is to be chosen for its address.</param>
        public DevicePicker(AppSession session, IReadOnlyList<PowerDevice> devices, bool isAddressOnly)
        {
            InitializeComponent();
            _session = session;
            _devices = devices;
            _isAddressOnly = isAddressOnly;
            _items = new List<PickerItem>();
            _addNetworks.Visibility = isAddressOnly ? Visibility.Collapsed : Visibility.Visible;
            _hostExpander.IsExpanded = isAddressOnly;
            Loaded += OnLoaded;
        }



        private readonly AppSession _session;
        private readonly IReadOnlyList<PowerDevice> _devices;
        private readonly bool _isAddressOnly;
        private readonly List<PickerItem> _items;
        private NetworkSurvey _survey;
        private bool _started;

        public event EventHandler SelectionChanged;

        /// <summary>Gets or sets a value indicating whether the saved networks of the chosen devices are to be added to the networks of the internet watcher.</summary>
        public bool AddsNetworks
        {
            get => _addNetworks.IsChecked == true;
            set => _addNetworks.IsChecked = value;
        }
        public bool HasSelection => _items.Any(x => x.CanSelect && x.IsSelected);
        /// <summary>Gets the address of the first chosen device, or an empty string.</summary>
        public string SelectedAddress => _items.FirstOrDefault(x => x.CanSelect && x.IsSelected)?.Device.Address ?? string.Empty;



        private void Show(NetworkSurvey survey)
        {
            var translator = _session.Translator;
            var previous = _items.ToDictionary(x => x.Device.Key, x => x.IsSelected, StringComparer.OrdinalIgnoreCase);
            foreach (var item in _items)
                item.PropertyChanged -= OnItemChanged;
            _items.Clear();
            _survey = survey;
            foreach (var device in DiscoveredDevice.FindAll(survey, translator).Where(x => !_isAddressOnly || x.Address.Length > 0).GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => x.First()))
            {
                var existing = device.FindExisting(_devices, _session.Status);
                var isSelected = existing == null && (previous.TryGetValue(device.Key, out var wasSelected) ? wasSelected : !_isAddressOnly && _devices.Count == 0 && device.Kind == DiscoveredDeviceKind.Router);
                var item = new PickerItem(device, existing == null ? string.Empty : translator.Format("picker.existing", existing.Name), existing != null || isSelected);
                item.PropertyChanged += OnItemChanged;
                _items.Add(item);
            }
            var hosts = _items.Where(x => x.Device.Kind == DiscoveredDeviceKind.Host).ToArray();
            var nearby = _items.Where(x => x.Device.Kind == DiscoveredDeviceKind.NearbyTransmitter).ToArray();
            var main = _items.Except(hosts).Except(nearby).ToArray();
            _mainList.ItemsSource = main;
            _hostList.ItemsSource = hosts;
            _nearbyList.ItemsSource = nearby;
            _hostExpander.Header = translator.Format("picker.hosts", hosts.Length);
            _nearbyExpander.Header = translator.Format("picker.nearby", nearby.Length);
            _hostExpander.Visibility = hosts.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _nearbyExpander.Visibility = nearby.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _denied.Visibility = survey.AccessDenied && !_isAddressOnly ? Visibility.Visible : Visibility.Collapsed;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        private void OnItemChanged(object sender, PropertyChangedEventArgs e)
        {
            var changed = (PickerItem)sender;
            if (_isAddressOnly && changed.IsSelected)
                foreach (var item in _items.Where(x => x.CanSelect && x != changed && x.IsSelected).ToArray())
                    item.IsSelected = false;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_started)
                return;
            _started = true;
            Show(await Task.Run(() => NetworkSurvey.TakeQuick()).ConfigureAwait(true));
            Show(await Task.Run(() => NetworkSurvey.TakeFullAsync()).ConfigureAwait(true));
            _searching.Visibility = Visibility.Collapsed;
            _none.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Creates the settings of the chosen devices.</summary>
        /// <returns>The devices with new identifiers.</returns>
        public IReadOnlyList<PowerDevice> CreateDevices()
        {
            var created = new List<PowerDevice>();
            var routerId = _items.Where(x => x.Device.Kind == DiscoveredDeviceKind.Router).Select(x => x.Device.FindExisting(_devices, _session.Status)?.Id).FirstOrDefault();
            foreach (var item in _items.Where(x => x.CanSelect && x.IsSelected).OrderBy(x => x.Device.Kind))
            {
                var device = item.Device.CreateDevice(routerId);
                if (item.Device.Kind == DiscoveredDeviceKind.Router)
                    routerId = device.Id;
                created.Add(device);
            }
            return created;
        }
        /// <summary>Finds the saved Wi-Fi profiles whose networks are broadcast by devices.</summary>
        /// <param name="devices">The devices.</param>
        /// <returns>The names of the profiles and of their networks.</returns>
        public IReadOnlyList<KeyValuePair<string, string>> FindSavedProfiles(IReadOnlyList<PowerDevice> devices) => _survey == null ? Array.Empty<KeyValuePair<string, string>>() : _survey.SavedProfiles.Where(x => devices.Any(y => y.WifiNetworks.Any(z => string.Equals(z.Ssid, x.Value, StringComparison.OrdinalIgnoreCase)))).ToArray();



        private sealed class PickerItem : INotifyPropertyChanged
        {
            public PickerItem(DiscoveredDevice device, string existing, bool isSelected)
            {
                Device = device;
                Existing = existing;
                _isSelected = isSelected;
            }



            private bool _isSelected;

            public event PropertyChangedEventHandler PropertyChanged;

            public DiscoveredDevice Device { get; }
            public string Name => Device.Name;
            public string Detail => Device.Detail;
            public string Hint => CanSelect ? Device.Hint : string.Empty;
            public string Existing { get; }
            public bool CanSelect => Existing.Length == 0;
            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    if (_isSelected == value)
                        return;
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }
    }
}