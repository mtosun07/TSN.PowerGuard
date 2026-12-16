using System;
using System.Windows;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The management window: Home, My Devices, My Networks, History and Settings, sized safely for 125% and 150%
    /// DPI scaling and opening the setup wizard on first launch.
    /// </summary>
    internal sealed partial class ManagerWindow : Window, IDisposable
    {
        public ManagerWindow(AppSession session, AlertCoordinator alerts)
        {
            InitializeComponent();
            _session = session;
            _home = new HomeView(session, alerts, () => _tabs.SelectedItem = _devicesTab, () => _tabs.SelectedItem = _networksTab, OpenWizard);
            _devices = new DevicesView(session);
            _networks = new NetworksView(session);
            _settings = new SettingsView(session, OpenWizard);
            _homeTab.Content = _home;
            _devicesTab.Content = _devices;
            _networksTab.Content = _networks;
            _logTab.Content = new LogView(session);
            _settingsTab.Content = _settings;
            SourceInitialized += OnSourceInitialized;
            ContentRendered += OnContentRendered;
        }



        private readonly AppSession _session;
        private readonly HomeView _home;
        private readonly DevicesView _devices;
        private readonly NetworksView _networks;
        private readonly SettingsView _settings;
        private bool _wizardChecked;



        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var area = SystemParameters.WorkArea;
            if (Width > area.Width - 24)
                Width = Math.Max(MinWidth, area.Width - 24);
            if (Height > area.Height - 24)
                Height = Math.Max(MinHeight, area.Height - 24);
            Left = area.Left + Math.Max(0D, (area.Width - Width) * 0.5D);
            Top = area.Top + Math.Max(0D, (area.Height - Height) * 0.5D);
        }
        private void OnContentRendered(object sender, EventArgs e)
        {
            if (_wizardChecked)
                return;
            _wizardChecked = true;
            var status = _session.Status;
            if (!_session.Settings.WizardCompleted && (status == null || status.Alert == AlertKind.None))
                OpenWizard();
        }
        private void OpenWizard()
        {
            var wizard = new SetupWizardWindow(_session) { Owner = this };
            wizard.ShowDialog();
        }

        protected override void OnClosed(EventArgs e)
        {
            Dispose();
            base.OnClosed(e);
        }

        public void Dispose()
        {
            _home.Detach();
            _devices.Detach();
            _networks.Detach();
            _settings.Dispose();
        }
    }
}