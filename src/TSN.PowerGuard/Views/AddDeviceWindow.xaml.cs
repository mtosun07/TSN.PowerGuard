using System;
using System.Collections.Generic;
using System.Windows;
using TSN.PowerGuard.Configuration;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// Lets the user choose devices to watch, or one device on the local network whose address is to be used.
    /// </summary>
    internal sealed partial class AddDeviceWindow : Window
    {
        /// <param name="session">The session that supplies the texts and the status.</param>
        /// <param name="devices">The devices that are already configured.</param>
        /// <param name="isAddressOnly">Whether exactly one device on the local network is to be chosen for its address.</param>
        public AddDeviceWindow(AppSession session, IReadOnlyList<PowerDevice> devices, bool isAddressOnly)
        {
            InitializeComponent();
            var translator = session.Translator;
            _picker = new DevicePicker(session, devices, isAddressOnly);
            _picker.SelectionChanged += (sender, e) => _acceptButton.IsEnabled = _picker.HasSelection;
            _host.Content = _picker;
            Title = translator[isAddressOnly ? "devices.chooseAddress" : "device.add"];
            _help.Text = translator[isAddressOnly ? "devices.chooseAddressHelp" : "devices.permanentNote"];
            _acceptButton.Content = translator[isAddressOnly ? "btn.choose" : "devices.addSelected"];
            _manualButton.Visibility = isAddressOnly ? Visibility.Collapsed : Visibility.Visible;
            _upsNote.Visibility = _manualButton.Visibility;
            Devices = Array.Empty<PowerDevice>();
            Profiles = Array.Empty<KeyValuePair<string, string>>();
            Address = string.Empty;
        }



        private readonly DevicePicker _picker;

        /// <summary>Gets a value indicating whether the user wants to describe a device by hand.</summary>
        public bool IsManual { get; private set; }
        public IReadOnlyList<PowerDevice> Devices { get; private set; }
        /// <summary>Gets the Wi-Fi profiles that are also to be added to the networks of the internet watcher, with the names of their networks.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> Profiles { get; private set; }
        public string Address { get; private set; }



        private void OnAcceptClick(object sender, RoutedEventArgs e)
        {
            Address = _picker.SelectedAddress;
            Devices = _picker.CreateDevices();
            if (_picker.AddsNetworks)
                Profiles = _picker.FindSavedProfiles(Devices);
            DialogResult = true;
        }
        private void OnManualClick(object sender, RoutedEventArgs e)
        {
            IsManual = true;
            DialogResult = true;
        }
    }
}