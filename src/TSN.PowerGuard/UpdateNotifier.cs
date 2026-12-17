using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Looks for a new version on its own, as <see cref="PowerGuardSettings.UpdateCheck"/> says, and announces every
    /// new version once. Only users who may install an update (administrators) are asked; nothing is downloaded.
    /// </summary>
    /// <remarks>
    /// The first check waits a little after the service is reached, so that it does not compete with the sign-in. A
    /// check that fails, or that would fall into a power warning, is tried again an hour later.
    /// </remarks>
    internal sealed class UpdateNotifier : IDisposable
    {
        public UpdateNotifier(AppSession session, Action<ReleaseAssetInfo> announce)
        {
            _session = session;
            _announce = announce;
            _updates = new UpdateService();
            _cancellation = new CancellationTokenSource();
            _timer = new DispatcherTimer { Interval = _firstDelay };
            _timer.Tick += OnTick;
            _session.SettingsChanged += OnSettingsChanged;
        }



        private static readonly TimeSpan _firstDelay = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan _retryDelay = TimeSpan.FromHours(1);

        private readonly AppSession _session;
        private readonly Action<ReleaseAssetInfo> _announce;
        private readonly UpdateService _updates;
        private readonly CancellationTokenSource _cancellation;
        private readonly DispatcherTimer _timer;
        private bool _started;
        private bool _busy;
        private bool _checkedSinceStart;



        private void OnSettingsChanged(object sender, EventArgs e)
        {
            if (_started || !_session.IsConnected)
                return;
            _started = true;
            _timer.Start();
        }
        private async void OnTick(object sender, EventArgs e)
        {
            _timer.Interval = _retryDelay;
            if (_busy || !_session.IsConnected || !_session.CanChange || (_session.Status != null && _session.Status.Alert != AlertKind.None))
                return;
            var path = AppPaths.UpdateNoticeFile;
            var state = UpdateNoticeState.Load(path);
            if (!state.IsDue(_session.Settings.UpdateCheck, _checkedSinceStart, DateTime.UtcNow))
                return;
            _busy = true;
            try
            {
                var result = await _updates.CheckForUpdatesAsync(_cancellation.Token).ConfigureAwait(true);
                if (!result.IsValid)
                    return;
                _checkedSinceStart = true;
                var available = result.IsUpToDate ? null : ReleaseChecker.FormatVersion(result.Release.Version);
                var announce = state.RecordCheck(DateTime.UtcNow, available);
                state.Save(path);
                if (announce && !_cancellation.IsCancellationRequested)
                    _announce(result.Release);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is OperationCanceledException || ex is IOException)
            {
            }
            finally
            {
                _busy = false;
            }
        }

        public void Dispose()
        {
            _session.SettingsChanged -= OnSettingsChanged;
            _timer.Stop();
            _timer.Tick -= OnTick;
            _cancellation.Cancel();
            _cancellation.Dispose();
            _updates.Dispose();
        }
    }
}