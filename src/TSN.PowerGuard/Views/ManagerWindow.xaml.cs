using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The management window: Home, My Devices, My Networks, History, Settings and About, sized safely for 125% and 150%
    /// DPI scaling and opening the setup wizard on first launch. Asks before unsaved changes of a tab are left behind.
    /// </summary>
    internal sealed partial class ManagerWindow : Window, IDisposable
    {
        public ManagerWindow(AppSession session, AlertCoordinator alerts)
        {
            InitializeComponent();
            _session = session;
            _home = new HomeView(session, alerts, OpenDevice, () => _tabs.SelectedItem = _networksTab, OpenWizard);
            _devices = new DevicesView(session);
            _networks = new NetworksView(session);
            _settings = new SettingsView(session, OpenWizard);
            _about = new AboutView(session);
            _homeTab.Content = _home;
            _devicesTab.Content = _devices;
            _networksTab.Content = _networks;
            _log = new LogView(session);
            _logTab.Content = _log;
            _settingsTab.Content = _settings;
            _aboutTab.Content = _about;
            _currentTab = _homeTab;
            _tabs.SelectionChanged += OnTabChanged;
            _session.SaveCompleted += OnSaveCompleted;
            _session.SettingsChanged += OnSettingsChanged;
            ApplyAccess();
            _session.StatusChanged += OnStatusChanged;
            SourceInitialized += OnSourceInitialized;
            ContentRendered += OnContentRendered;
        }



        private readonly AppSession _session;
        private readonly HomeView _home;
        private readonly DevicesView _devices;
        private readonly NetworksView _networks;
        private readonly LogView _log;
        private readonly SettingsView _settings;
        private readonly AboutView _about;
        private TabItem _currentTab;
        private TabItem _savingTab;
        private bool _closesAfterSave;
        private bool _skipsQuestions;
        private bool _isLeaving;
        private bool _wizardChecked;
        private bool _opensWizardAfterSave;
        private bool _isRendered;

        /// <summary>Gets a value indicating whether the application is to end when this window is closed.</summary>
        public bool EndsApplication { get; private set; }



        private void OpenDevice(string deviceId)
        {
            _tabs.SelectedItem = _devicesTab;
            _devices.Select(deviceId);
        }
        private void ShowTab(TabItem tab)
        {
            _currentTab = tab;
            _tabs.SelectedItem = tab;
        }
        private bool TryLeaveCurrentTab(bool isClosing)
        {
            if (!(_currentTab.Content is IEditorView view) || !view.HasUnsavedChanges)
                return true;
            if (!_session.CanChange)
            {
                view.Discard();
                return true;
            }
            switch (UnsavedChangesWindow.Ask(this, _session.Translator, (string)_currentTab.Header))
            {
                case UnsavedChoice.Save:
                    _savingTab = _currentTab;
                    _closesAfterSave = isClosing;
                    if (view.Save())
                        return !isClosing;
                    _savingTab = null;
                    return false;
                case UnsavedChoice.Discard:
                    view.Discard();
                    return true;
                default:
                    return false;
            }
        }
        private void LeaveFor(TabItem target)
        {
            try
            {
                if (TryLeaveCurrentTab(false))
                    ShowTab(target);
            }
            finally
            {
                _isLeaving = false;
            }
        }
        private void OnTabChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, _tabs) || ReferenceEquals(_tabs.SelectedItem, _currentTab))
                return;
            var target = (TabItem)_tabs.SelectedItem;
            if (!(_currentTab.Content is IEditorView view) || !view.HasUnsavedChanges)
            {
                _currentTab = target;
                return;
            }
            _tabs.SelectedItem = _currentTab;
            if (_isLeaving)
                return;
            _isLeaving = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => LeaveFor(target)));
        }
        /// <summary>Lets the window close after the answer to a save that is still open, so that a refusal can be seen. A second attempt closes it at once.</summary>
        private bool WaitForSave()
        {
            var tab = _tabs.Items.OfType<TabItem>().FirstOrDefault(x => ReferenceEquals(x.Content, _session.PendingSaveRequester));
            if (tab == null || (_savingTab != null && _closesAfterSave))
                return false;
            _savingTab = tab;
            _closesAfterSave = true;
            return true;
        }
        /// <summary>Asks about the unsaved changes of every tab before the window closes; a save that failed can leave changes on a tab that is not shown.</summary>
        private bool TryLeaveAllTabs()
        {
            foreach (var tab in new[] { _currentTab }.Concat(_tabs.Items.OfType<TabItem>()).Distinct().ToArray())
            {
                if (!(tab.Content is IEditorView view) || !view.HasUnsavedChanges)
                    continue;
                ShowTab(tab);
                if (!TryLeaveCurrentTab(true))
                    return false;
            }
            return true;
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (_opensWizardAfterSave && _session.PendingSaveRequester == null)
            {
                _opensWizardAfterSave = false;
                if (e.IsSaved)
                    Dispatcher.BeginInvoke(new Action(ShowWizard));
            }
            if (_savingTab == null || !ReferenceEquals(e.Requester, _savingTab.Content))
                return;
            var tab = _savingTab;
            _savingTab = null;
            if (!e.IsSaved)
            {
                EndsApplication = false;
                ShowTab(tab);
            }
            else if (_closesAfterSave)
                Dispatcher.BeginInvoke(new Action(Close));
        }
        private void ApplyAccess()
        {
            var readOnly = !_session.CanChange;
            _readOnlyBanner.Visibility = readOnly ? Visibility.Visible : Visibility.Collapsed;
            _devices.SetReadOnly(readOnly);
            _networks.SetReadOnly(readOnly);
            _settings.SetReadOnly(readOnly);
            _log.SetReadOnly(readOnly);
            _about.SetReadOnly(readOnly);
        }
        private void OnSettingsChanged(object sender, EventArgs e) => ApplyAccess();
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
        /// <summary>Opens the wizard at the first start. The service tells whether the user may change the settings before it sends the first status.</summary>
        private void CheckFirstStart()
        {
            var status = _session.Status;
            if (_wizardChecked || !_isRendered || status == null)
                return;
            _wizardChecked = true;
            if (_session.CanChange && !_session.Settings.WizardCompleted && status.Alert == AlertKind.None)
                Dispatcher.BeginInvoke(new Action(OpenWizard));
        }
        private void OnContentRendered(object sender, EventArgs e)
        {
            _isRendered = true;
            CheckFirstStart();
        }
        private void OnStatusChanged(object sender, EventArgs e) => CheckFirstStart();
        /// <summary>Opens the setup wizard. It copies the settings when it opens, so it waits for the answer to a save that is still open.</summary>
        private void OpenWizard()
        {
            if (!_session.CanChange || !TryLeaveCurrentTab(false))
                return;
            if (_session.PendingSaveRequester == null)
                ShowWizard();
            else
                _opensWizardAfterSave = true;
        }
        private void ShowWizard()
        {
            if (!IsVisible || !_session.CanChange)
                return;
            var wizard = new SetupWizardWindow(_session) { Owner = this };
            wizard.ShowDialog();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (!e.Cancel && !_skipsQuestions && (WaitForSave() || !TryLeaveAllTabs()))
                e.Cancel = true;
        }
        protected override void OnClosed(EventArgs e)
        {
            Dispose();
            base.OnClosed(e);
        }

        /// <summary>Closes this window, after the question about unsaved changes, and ends the application with it.</summary>
        public void EndApplication()
        {
            EndsApplication = true;
            Close();
            if (IsVisible && (_savingTab == null || !_closesAfterSave))
                EndsApplication = false;
        }
        /// <summary>Closes without asking about unsaved changes from now on, so that Windows can shut down.</summary>
        public void SkipQuestions() => _skipsQuestions = true;
        /// <summary>Opens the About tab and looks for the new version there, so that it can be installed.</summary>
        public void ShowUpdate()
        {
            if (!ReferenceEquals(_currentTab, _aboutTab) && !TryLeaveCurrentTab(false))
                return;
            ShowTab(_aboutTab);
            _about.CheckForUpdates();
        }
        public void Dispose()
        {
            _session.SaveCompleted -= OnSaveCompleted;
            _session.SettingsChanged -= OnSettingsChanged;
            _session.StatusChanged -= OnStatusChanged;
            _home.Detach();
            _devices.Detach();
            _networks.Detach();
            _settings.Dispose();
            _about.Dispose();
        }
    }
}