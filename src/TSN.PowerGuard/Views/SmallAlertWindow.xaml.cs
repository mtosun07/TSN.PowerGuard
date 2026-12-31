using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The small window that replaces the full-screen warning after the user chose to shut the computer down
    /// personally. It opens in the lower right corner, stays on top, and can be moved, minimized and closed.
    /// </summary>
    /// <remarks>
    /// When the user closes it, the service is told, so that the full warning returns if the outage goes on. When
    /// the application closes it because the power is back, nothing is sent.
    /// </remarks>
    internal sealed partial class SmallAlertWindow : Window
    {
        public SmallAlertWindow(AppSession session, bool isTrial)
        {
            InitializeComponent();
            _session = session;
            _isTrial = isTrial;
            _timer = new DispatcherTimer { Interval = _refreshInterval };
            _timer.Tick += (sender, e) => Refresh();
            _session.StatusChanged += OnStatusChanged;
            Loaded += OnLoaded;
            Refresh();
            _timer.Start();
        }



        private const string _limitKey = "alert.manualLimit";
        private const string _noLimitKey = "alert.manualNoLimit";
        private const string _trialKey = "alert.manualTest";
        private const string _testSuffixKey = "alert.testSuffix";
        private const string _shutdownNowKey = "alert.shutdownNow";
        private const double _screenMargin = 16D;

        private static readonly TimeSpan _refreshInterval = TimeSpan.FromMilliseconds(500);

        private readonly AppSession _session;
        private readonly bool _isTrial;
        private readonly DispatcherTimer _timer;
        private bool _closedByApplication;

        public bool IsClosedByUser => !_closedByApplication;



        private void Refresh()
        {
            var translator = _session.Translator;
            var status = _session.Status;
            _limit.Text = _isTrial ? translator[StatusFormatter.GetActionKey(_session, _trialKey)] : (status == null || !status.ShutdownAt.HasValue ? translator[_noLimitKey] : translator.Format(StatusFormatter.GetActionKey(_session, _limitKey), StatusFormatter.FormatDuration(status.ShutdownAt.Value - DateTime.Now))) + (status != null && status.TestMode ? translator[StatusFormatter.GetActionKey(_session, _testSuffixKey)] : string.Empty);
            _shutdownNow.Content = translator[StatusFormatter.GetActionKey(_session, _shutdownNowKey)];
        }
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - _screenMargin;
            Top = area.Bottom - ActualHeight - _screenMargin;
        }
        private void OnStatusChanged(object sender, EventArgs e) => _buttons.IsEnabled = true;
        private void OnShutdownClick(object sender, RoutedEventArgs e)
        {
            if (_isTrial)
                Close();
            else
                _buttons.IsEnabled = !_session.Send(IpcMessage.Answer(AlertAnswer.ShutdownNow));
        }
        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (!e.Cancel && !_closedByApplication && !_isTrial)
                _session.Send(IpcMessage.SmallWindowClosed());
        }
        protected override void OnClosed(EventArgs e)
        {
            _timer.Stop();
            _session.StatusChanged -= OnStatusChanged;
            base.OnClosed(e);
        }

        public void CloseWindow()
        {
            _closedByApplication = true;
            Close();
        }
    }
}