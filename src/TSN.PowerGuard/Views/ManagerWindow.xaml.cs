using System;
using System.Windows;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The management window: the status of the watcher, the event log and the settings, each on its own tab.
    /// </summary>
    internal sealed partial class ManagerWindow : Window
    {
        public ManagerWindow(AppSession session, AlertCoordinator alerts)
        {
            InitializeComponent();
            _settings = new SettingsView(session);
            _statusTab.Content = new StatusView(session, alerts);
            _logTab.Content = new LogView(session);
            _settingsTab.Content = _settings;
        }



        private readonly SettingsView _settings;



        protected override void OnClosed(EventArgs e)
        {
            _settings.Detach();
            base.OnClosed(e);
        }
    }
}