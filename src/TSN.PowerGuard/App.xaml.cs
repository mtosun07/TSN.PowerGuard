using System;
using System.Linq;
using System.Threading;
using System.Windows;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Updates;
using TSN.PowerGuard.Views;

namespace TSN.PowerGuard
{
    /// <summary>
    /// The application of one signed-in user: it stays in the notification area, follows the service over the named
    /// pipe and shows the management window and the warnings.
    /// </summary>
    /// <remarks>
    /// One instance runs in each Windows session. Starting it again opens the management window of the instance
    /// that is already running, unless it was started for the notification area only.
    /// </remarks>
    internal sealed partial class App : Application, IDisposable
    {
        private const string _trayArgument = "--tray";
        private const string _instanceName = @"Local\TSN.PowerGuard.Application";
        private const string _showName = @"Local\TSN.PowerGuard.Application.Show";
        private const string _updateNoticeKey = "tray.updateAvailable";

        private Mutex _instance;
        private EventWaitHandle _show;
        private RegisteredWaitHandle _showWait;
        private AppSession _session;
        private AlertCoordinator _alerts;
        private TrayIcon _tray;
        private UpdateNotifier _updateNotifier;
        private ManagerWindow _manager;

        internal static Translator Texts => ((App)Current)._session.Translator;



        private void ShowManager()
        {
            if (_manager == null)
            {
                _manager = new ManagerWindow(_session, _alerts);
                _manager.Closed += OnManagerClosed;
                _manager.Show();
            }
            if (_manager.WindowState == WindowState.Minimized)
                _manager.WindowState = WindowState.Normal;
            _manager.Activate();
        }
        private void AnnounceUpdate(ReleaseAssetInfo release) => _tray?.ShowNotice(_session.Translator.Format(_updateNoticeKey, ReleaseChecker.FormatVersion(release.Version)), () =>
        {
            ShowManager();
            _manager?.ShowUpdate();
        });
        private void OnManagerClosed(object sender, EventArgs e)
        {
            _manager = null;
            if (((ManagerWindow)sender).EndsApplication)
                Shutdown();
        }
        private void EndApplication()
        {
            if (_manager == null)
                Shutdown();
            else
                _manager.EndApplication();
        }

        /// <summary>Makes this the only instance in the Windows session, or asks the one that is running to show its window. An instance that was started as administrator does not let this one open its objects; it is running all the same.</summary>
        private bool TryBecomeFirstInstance(string suffix, bool trayOnly)
        {
            try
            {
                _show = new EventWaitHandle(false, EventResetMode.AutoReset, _showName + suffix);
                _instance = new Mutex(true, _instanceName + suffix, out var isFirst);
                if (isFirst)
                    return true;
                _instance.Dispose();
                _instance = null;
                if (!trayOnly)
                    _show.Set();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is WaitHandleCannotBeOpenedException)
            {
            }
            return false;
        }

        private static string SanitizePipeName(string pipeName) => new string(pipeName.Select(x => char.IsLetterOrDigit(x) || x == '.' || x == '_' || x == '-' ? x : '_').ToArray());

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            AppPaths.ConfigureFromArguments(e.Args);
            var trayOnly = e.Args.Any(x => string.Equals(x, _trayArgument, StringComparison.OrdinalIgnoreCase));
            var suffix = AppPaths.IsCustomPipe ? "." + SanitizePipeName(AppPaths.PipeName) : string.Empty;
            if (!TryBecomeFirstInstance(suffix, trayOnly))
            {
                Shutdown();
                return;
            }
            UpdateService.PrepareConnections();
            System.Windows.Forms.Application.EnableVisualStyles();
            _session = new AppSession(Dispatcher);
            _alerts = new AlertCoordinator(_session);
            _tray = new TrayIcon(_session, ShowManager, EndApplication);
            _updateNotifier = new UpdateNotifier(_session, AnnounceUpdate);
            _showWait = ThreadPool.RegisterWaitForSingleObject(_show, (state, timedOut) => Dispatcher.BeginInvoke(new Action(ShowManager)), null, Timeout.Infinite, false);
            _session.Start();
            if (!trayOnly)
                ShowManager();
        }
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            _manager?.SkipQuestions();
            base.OnSessionEnding(e);
        }
        protected override void OnExit(ExitEventArgs e)
        {
            Dispose();
            base.OnExit(e);
        }

        public void Dispose()
        {
            _showWait?.Unregister(null);
            _showWait = null;
            _manager?.Dispose();
            _manager = null;
            _updateNotifier?.Dispose();
            _updateNotifier = null;
            _tray?.Dispose();
            _tray = null;
            _alerts?.Dispose();
            _alerts = null;
            _session?.Dispose();
            _session = null;
            _show?.Dispose();
            _show = null;
            if (_instance == null)
                return;
            _instance.ReleaseMutex();
            _instance.Dispose();
            _instance = null;
        }
    }
}