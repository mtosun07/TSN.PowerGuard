using System.ServiceProcess;

namespace TSN.PowerGuard.Service
{
    /// <summary>
    /// The Windows service. It runs under the local system account, so the computer is watched and can be shut down
    /// when no user is signed in.
    /// </summary>
    internal sealed class PowerGuardService : ServiceBase
    {
        public PowerGuardService()
        {
            ServiceName = Name;
            CanStop = true;
            CanShutdown = true;
            CanHandlePowerEvent = true;
            AutoLog = true;
        }



        private ServiceHost _host;

        internal const string Name = "TSN.PowerGuard";



        private void Close()
        {
            _host?.Dispose();
            _host = null;
        }

        protected override void OnStart(string[] args)
        {
            _host = new ServiceHost();
            _host.Start();
        }
        protected override void OnStop() => Close();
        protected override void OnShutdown() => Close();
        protected override bool OnPowerEvent(PowerBroadcastStatus powerStatus)
        {
            if (powerStatus == PowerBroadcastStatus.ResumeAutomatic)
                _host?.NotifyResumed();
            return true;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                Close();
            base.Dispose(disposing);
        }
    }
}