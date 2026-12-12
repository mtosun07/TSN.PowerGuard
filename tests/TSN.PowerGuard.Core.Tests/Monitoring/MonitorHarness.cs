using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Logging;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    internal sealed class MonitorHarness : IClock, IPinger, IWifiClient, INetworkAdapters, IEventLog, ISystemShutdown, IAlertPresenter, IDisposable
    {
        public MonitorHarness(PowerGuardSettings settings) : this(settings, TimeSpan.Zero) { }
        public MonitorHarness(PowerGuardSettings settings, TimeSpan uptime)
        {
            _events = new List<string>();
            _statuses = new List<MonitorStatus>();
            _up = new HashSet<string>(StringComparer.Ordinal);
            _networks = new Dictionary<string, string>(StringComparer.Ordinal);
            _inRange = new HashSet<string>(StringComparer.Ordinal);
            _unjoinable = new HashSet<string>(StringComparer.Ordinal);
            _connectRequests = new List<string>();
            _routes = new Dictionary<string, string>(StringComparer.Ordinal);
            _unusable = new HashSet<string>(StringComparer.Ordinal);
            _shutdownRequests = new List<bool>();
            _monitor = new PowerMonitor(settings, this, this, this, this, this, this, this, uptime);
            _monitor.StatusChanged += (sender, e) => _statuses.Add(_monitor.Status);
        }



        private const double _joinSeconds = 3;

        private readonly PowerMonitor _monitor;
        private readonly List<string> _events;
        private readonly List<MonitorStatus> _statuses;
        private readonly HashSet<string> _up;
        private readonly Dictionary<string, string> _networks;
        private readonly HashSet<string> _inRange;
        private readonly HashSet<string> _unjoinable;
        private readonly List<string> _connectRequests;
        private readonly Dictionary<string, string> _routes;
        private readonly HashSet<string> _unusable;
        private readonly List<bool> _shutdownRequests;
        private TimeSpan _elapsed;
        private TimeSpan _nextTick;
        private TimeSpan _joinAt;
        private string _joining;
        private string _profile;

        public static readonly DateTime Start = new DateTime(2026, 3, 9, 12, 0, 0, DateTimeKind.Local);

        public PowerMonitor Monitor => _monitor;
        public MonitorStatus Status => _monitor.Status;
        public List<MonitorStatus> Statuses => _statuses;
        public HashSet<string> Up => _up;
        public Dictionary<string, string> Networks => _networks;
        public HashSet<string> InRange => _inRange;
        public HashSet<string> Unjoinable => _unjoinable;
        public List<string> ConnectRequests => _connectRequests;
        public Dictionary<string, string> Routes => _routes;
        public HashSet<string> Unusable => _unusable;
        public List<bool> ShutdownRequests => _shutdownRequests;
        public TimeSpan ClockShift { get; set; }
        public bool IsAvailable { get; set; } = true;
        public bool AcceptConnect { get; set; } = true;
        public string ShutdownError { get; set; }
        public string PresentError { get; set; }
        public int ScanCount { get; private set; }
        public int PresentCount { get; private set; }
        public int PingCount { get; private set; }
        public int LastTimeout { get; private set; }
        public int LastAttempts { get; private set; }
        public MonitorState StateAtShutdown { get; private set; }
        public DateTime Now => Start + _elapsed + ClockShift;
        public TimeSpan Elapsed => _elapsed;
        public string CurrentProfile
        {
            get
            {
                if (_joining != null && _elapsed >= _joinAt)
                {
                    _profile = _joining;
                    _joining = null;
                }
                return _profile;
            }
            set
            {
                _profile = value;
                _joining = null;
            }
        }



        private void Signal()
        {
            _nextTick = _elapsed;
            RunUntil(_elapsed.TotalSeconds);
        }
        private bool IsReachable(string address) => _up.Contains(address) && (!_networks.TryGetValue(address, out var profile) || string.Equals(profile, CurrentProfile, StringComparison.Ordinal));

        public void RunUntil(double seconds)
        {
            var end = TimeSpan.FromSeconds(seconds);
            while (_nextTick <= end)
            {
                _elapsed = _nextTick;
                _nextTick = _elapsed + _monitor.Tick();
            }
            _elapsed = end;
        }
        public void Pause(TimeSpan duration)
        {
            _monitor.Pause(duration);
            Signal();
        }
        public void Resume()
        {
            _monitor.Resume();
            Signal();
        }
        public void Answer(AlertAnswer answer)
        {
            _monitor.Answer(answer);
            Signal();
        }
        public void CloseSmallWindow()
        {
            _monitor.NotifySmallWindowClosed();
            Signal();
        }
        public void NotifyResumed()
        {
            _monitor.NotifyResumed();
            Signal();
        }
        public void ApplySettings(PowerGuardSettings settings)
        {
            _monitor.ApplySettings(settings);
            Signal();
        }
        public int Count(string eventId) => _events.Count(x => x == eventId || x.StartsWith(eventId + "|", StringComparison.Ordinal));
        public string[] TakeEvents()
        {
            var events = _events.ToArray();
            _events.Clear();
            return events;
        }
        public IReadOnlyList<bool> Ping(IReadOnlyList<string> addresses, int timeoutMilliseconds, int attempts)
        {
            PingCount++;
            LastTimeout = timeoutMilliseconds;
            LastAttempts = attempts;
            return addresses.Select(IsReachable).ToArray();
        }
        public void Scan() => ScanCount++;
        public bool IsProfileInRange(string profile) => _inRange.Contains(profile);
        public bool Connect(string profile)
        {
            _connectRequests.Add(profile);
            if (!AcceptConnect)
                return false;
            if (_inRange.Contains(profile) && !_unjoinable.Contains(profile))
            {
                _joining = profile;
                _joinAt = _elapsed + TimeSpan.FromSeconds(_joinSeconds);
            }
            return true;
        }
        public string FindAdapter(string address) => _routes.TryGetValue(address, out var adapter) ? adapter : null;
        public bool IsUsable(string adapterId) => !_unusable.Contains(adapterId);
        public void Write(string eventId, params object[] values) => _events.Add(string.Join("|", new[] { eventId }.Concat(values.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)))));
        public bool TryShutdown(bool forceCloseApplications, out string reason)
        {
            _shutdownRequests.Add(forceCloseApplications);
            StateAtShutdown = _monitor.Status.State;
            reason = ShutdownError;
            return reason == null;
        }
        public bool TryPresent(out string reason)
        {
            PresentCount++;
            reason = PresentError;
            return reason == null;
        }
        public void Dispose() => _monitor.Dispose();
    }
}