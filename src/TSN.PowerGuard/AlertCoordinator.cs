using System;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Views;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Opens and closes the warning windows so that they match the status sent by the service: the full-screen
    /// warning, the small window after the user chose to shut the computer down personally, and the final warning
    /// at the UPS limit. A trial of the warning runs apart from the status and gives way to a real warning.
    /// </summary>
    internal sealed class AlertCoordinator : IDisposable
    {
        public AlertCoordinator(AppSession session)
        {
            _session = session;
            _session.StatusChanged += OnStatusChanged;
        }



        private readonly AppSession _session;
        private AlertWindow _full;
        private AlertMode _shownMode;
        private SmallAlertWindow _small;
        private bool _smallDismissed;
        private AlertWindow _trial;
        private SmallAlertWindow _smallTrial;



        private void CloseTrial()
        {
            _trial?.CloseWindow();
            _smallTrial?.CloseWindow();
        }
        private void CloseAlerts()
        {
            _full?.CloseWindow();
            _full = null;
            _small?.CloseWindow();
        }
        private void OnSmallClosed(object sender, EventArgs e)
        {
            _smallDismissed = _small.IsClosedByUser;
            _small = null;
        }
        private void OnTrialManualChosen(object sender, EventArgs e)
        {
            _smallTrial = new SmallAlertWindow(_session, true);
            _smallTrial.Closed += (window, args) => _smallTrial = null;
            _smallTrial.Show();
        }
        private void OnStatusChanged(object sender, EventArgs e)
        {
            var alert = _session.Status?.Alert ?? AlertKind.None;
            var mode = alert == AlertKind.Warning ? AlertMode.Warning : alert == AlertKind.FinalWarning ? AlertMode.Final : AlertMode.None;
            if (_full != null && _shownMode != mode)
            {
                _full.CloseWindow();
                _full = null;
            }
            if (alert != AlertKind.Manual)
            {
                _small?.CloseWindow();
                _smallDismissed = false;
            }
            if (mode != AlertMode.None && _full == null)
            {
                CloseTrial();
                _shownMode = mode;
                _full = new AlertWindow(_session, mode);
                _full.Show();
            }
            if (alert == AlertKind.Manual && _small == null && !_smallDismissed)
            {
                CloseTrial();
                _small = new SmallAlertWindow(_session, false);
                _small.Closed += OnSmallClosed;
                _small.Show();
            }
        }

        public void ShowTrial()
        {
            if (_full != null || _small != null || _trial != null || _smallTrial != null)
                return;
            _trial = new AlertWindow(_session, AlertMode.Test);
            _trial.ManualChosen += OnTrialManualChosen;
            _trial.Closed += (sender, e) => _trial = null;
            _trial.Show();
        }
        public void Dispose()
        {
            _session.StatusChanged -= OnStatusChanged;
            CloseTrial();
            CloseAlerts();
        }
    }
}