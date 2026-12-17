using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Media;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The full-screen warning with the countdown to the shutdown. It shows the warning of an outage, the final
    /// warning at the UPS limit, or a trial that shuts nothing down.
    /// </summary>
    /// <remarks>
    /// The countdown and the shutdown belong to the service; the window only shows them and sends the answer of the
    /// user. It is closed when the status sent by the service no longer asks for it, so it cannot be closed from
    /// the keyboard. A trial runs on its own for a fixed time.
    /// </remarks>
    internal sealed partial class AlertWindow : Window
    {
        public AlertWindow(AppSession session, AlertMode mode)
        {
            InitializeComponent();
            _session = session;
            _mode = mode;
            _trialEnd = DateTime.Now + _trialLength;
            var translator = session.Translator;
            var settings = session.Settings;
            _title.Text = translator[mode == AlertMode.Test ? _testTitleKey : mode == AlertMode.Final ? _finalTitleKey : _titleKey];
            _minutes.Text = settings.DefaultSuppressMinutes.ToString(CultureInfo.CurrentCulture);
            _pausePanel.Visibility = _manual.Visibility = mode == AlertMode.Final ? Visibility.Collapsed : Visibility.Visible;
            _stop.Visibility = mode == AlertMode.Final ? Visibility.Visible : Visibility.Collapsed;
            _refreshTimer = new DispatcherTimer { Interval = _refreshInterval };
            _refreshTimer.Tick += (sender, e) => Refresh();
            _beepTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(1, settings.BeepIntervalSeconds)) };
            _beepTimer.Tick += (sender, e) => Beep();
            _session.StatusChanged += OnStatusChanged;
            Loaded += (sender, e) => Activate();
            Refresh();
            _refreshTimer.Start();
            if (settings.BeepEnabled)
            {
                Beep();
                _beepTimer.Start();
            }
        }



        private const string _titleKey = "alert.title";
        private const string _testTitleKey = "alert.titleTest";
        private const string _finalTitleKey = "alert.finalTitle";
        private const string _infoKey = "alert.info";
        private const string _finalInfoKey = "alert.finalInfo";
        private const string _countdownKey = "alert.countdown";
        private const string _testSuffixKey = "alert.testSuffix";
        private const string _finalStopKey = "alert.finalStop";
        private const string _shutdownNowKey = "alert.shutdownNow";
        private const int _beepFrequency = 880;
        private const int _beepMilliseconds = 200;
        private const int _maximumPauseMinutes = 10080;

        private static readonly TimeSpan _refreshInterval = TimeSpan.FromMilliseconds(250);
        private static readonly TimeSpan _trialLength = TimeSpan.FromSeconds(30);

        private readonly AppSession _session;
        private readonly AlertMode _mode;
        private readonly DateTime _trialEnd;
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _beepTimer;
        private bool _closing;

        public event EventHandler ManualChosen;



        private void Refresh()
        {
            var translator = _session.Translator;
            var settings = _session.Settings;
            var status = _session.Status;
            var seconds = StatusFormatter.GetSecondsUntil(_mode == AlertMode.Test ? _trialEnd : status?.ShutdownAt);
            if (_mode == AlertMode.Test && seconds == 0)
            {
                CloseWindow();
                return;
            }
            _info.Text = _mode == AlertMode.Final ? translator[StatusFormatter.GetActionKey(_session, _finalInfoKey)] : _mode == AlertMode.Test || status == null ? translator.Format(_infoKey, settings.GetMonitoredDevices().Count, settings.OutageSeconds) : translator.Format(_infoKey, status.Devices.Count, status.DownSince.HasValue ? Math.Max(0, (int)(DateTime.Now - status.DownSince.Value).TotalSeconds) : settings.OutageSeconds);
            _countdown.Text = translator.Format(StatusFormatter.GetActionKey(_session, _countdownKey), seconds) + (_mode == AlertMode.Test || (status != null && status.TestMode) ? translator[StatusFormatter.GetActionKey(_session, _testSuffixKey)] : string.Empty);
            _stop.Content = translator[StatusFormatter.GetActionKey(_session, _finalStopKey)];
            _shutdownNow.Content = translator[StatusFormatter.GetActionKey(_session, _shutdownNowKey)];
        }
        private void Send(IpcMessage message) => _buttons.IsEnabled = !_session.Send(message);
        private void OnStatusChanged(object sender, EventArgs e) => _buttons.IsEnabled = true;
        private void OnPauseClick(object sender, RoutedEventArgs e)
        {
            if (_mode == AlertMode.Test)
                CloseWindow();
            else
                Send(IpcMessage.Pause(int.TryParse(_minutes.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var minutes) && minutes > 0 ? Math.Min(minutes, _maximumPauseMinutes) : _session.Settings.DefaultSuppressMinutes));
        }
        private void OnManualClick(object sender, RoutedEventArgs e)
        {
            if (_mode != AlertMode.Test)
            {
                Send(IpcMessage.Answer(AlertAnswer.Manual));
                return;
            }
            CloseWindow();
            ManualChosen?.Invoke(this, EventArgs.Empty);
        }
        private void OnStopClick(object sender, RoutedEventArgs e) => Send(IpcMessage.Answer(AlertAnswer.StopFinal));
        private void OnShutdownClick(object sender, RoutedEventArgs e)
        {
            if (_mode == AlertMode.Test)
                CloseWindow();
            else
                Send(IpcMessage.Answer(AlertAnswer.ShutdownNow));
        }

        private static void Beep() => Task.Run(() =>
        {
            try
            {
                Console.Beep(_beepFrequency, _beepMilliseconds);
            }
            catch (IOException)
            {
                SystemSounds.Beep.Play();
            }
        });

        protected override void OnClosing(CancelEventArgs e)
        {
            e.Cancel = !_closing;
            base.OnClosing(e);
        }
        protected override void OnClosed(EventArgs e)
        {
            _refreshTimer.Stop();
            _beepTimer.Stop();
            _session.StatusChanged -= OnStatusChanged;
            base.OnClosed(e);
        }

        public void CloseWindow()
        {
            _closing = true;
            Close();
        }
    }
}