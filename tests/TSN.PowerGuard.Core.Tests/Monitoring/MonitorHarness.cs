using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Logging;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    internal sealed class MonitorHarness : IClock, IPinger, IWifiClient, INetworkAdapters, IEventLog, ISystemShutdown, IAlertPresenter, IAdapterStateStore, ILearnedDeviceStore, ILanSweeper, IDisposable
    {
        public MonitorHarness(PowerGuardSettings settings) : this(settings, TimeSpan.Zero, null) { }
        public MonitorHarness(PowerGuardSettings settings, TimeSpan uptime) : this(settings, uptime, null) { }
        public MonitorHarness(PowerGuardSettings settings, TimeSpan uptime, IReadOnlyList<WokenAdapterRecord> initialWoken, params LearnedDevice[] learned)
        {
            _events = new List<string>();
            _statuses = new List<MonitorStatus>();
            _up = new HashSet<string>(StringComparer.Ordinal);
            _routes = new Dictionary<string, string>(StringComparer.Ordinal);
            _unusable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _offSubnetAdapters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _bssEntries = new List<WifiBssEntry>();
            _persistedWoken = initialWoken != null ? new List<WokenAdapterRecord>(initialWoken) : new List<WokenAdapterRecord>();
            _wokenSaves = new List<IReadOnlyList<WokenAdapterRecord>>();
            _shutdownRequests = new List<bool>();
            _adapterCalls = new List<string>();
            _profileSsids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _macByIp = new Dictionary<string, string>(StringComparer.Ordinal);
            Learned = learned;
            WifiSoftwareOn = true;
            WifiHardwareOn = true;
            WifiAdapterEnabled = true;
            EthernetEnabled = true;
            _monitor = new PowerMonitor(settings, this, this, this, this, this, this, this, this, this, this, uptime);
            _monitor.StatusChanged += (sender, e) => _statuses.Add(_monitor.Status);
        }



        public static readonly Guid WifiInterfaceId = new Guid("11111111-1111-1111-1111-111111111111");
        public static readonly string WifiAdapterId = WifiInterfaceId.ToString("B");
        public const string EthernetAdapterId = "{22222222-2222-2222-2222-222222222222}";
        public static readonly DateTime Start = new DateTime(2026, 3, 9, 12, 0, 0, DateTimeKind.Local);
        public static readonly DateTime StartUtc = new DateTime(2026, 3, 9, 9, 0, 0, DateTimeKind.Utc);

        private readonly PowerMonitor _monitor;
        private readonly List<string> _events;
        private readonly List<MonitorStatus> _statuses;
        private readonly HashSet<string> _up;
        private readonly Dictionary<string, string> _routes;
        private readonly HashSet<string> _unusable;
        private readonly HashSet<string> _offSubnetAdapters;
        private readonly List<WifiBssEntry> _bssEntries;
        private readonly List<WokenAdapterRecord> _persistedWoken;
        private readonly List<IReadOnlyList<WokenAdapterRecord>> _wokenSaves;
        private readonly List<bool> _shutdownRequests;
        private readonly List<string> _adapterCalls;
        private readonly Dictionary<string, string> _profileSsids;
        private readonly Dictionary<string, string> _macByIp;
        private TimeSpan _elapsed;
        private TimeSpan _nextTick;

        public PowerMonitor Monitor => _monitor;
        public MonitorStatus Status => _monitor.Status;
        public List<MonitorStatus> Statuses => _statuses;
        public HashSet<string> Up => _up;
        public Dictionary<string, string> Routes => _routes;
        public HashSet<string> Unusable => _unusable;
        public HashSet<string> OffSubnetAdapters => _offSubnetAdapters;
        public List<WifiBssEntry> BssEntries => _bssEntries;
        public List<WokenAdapterRecord> PersistedWoken => _persistedWoken;
        public List<IReadOnlyList<WokenAdapterRecord>> WokenSaves => _wokenSaves;
        public List<bool> ShutdownRequests => _shutdownRequests;
        public List<string> AdapterCalls => _adapterCalls;
        public Dictionary<string, string> ProfileSsids => _profileSsids;
        public Dictionary<string, string> MacByIp => _macByIp;
        public IReadOnlyList<LearnedDevice> Learned { get; private set; }
        public string Gateway { get; set; }
        public int SweepCount { get; private set; }
        public Action<MonitorHarness> OnSweep { get; set; }
        public TimeSpan ClockShift { get; set; }
        public bool WifiSoftwareOn { get; set; }
        public bool WifiHardwareOn { get; set; }
        public bool WifiAdapterEnabled { get; set; }
        public bool WifiConnected { get; set; }
        public string ConnectedProfile { get; set; } = string.Empty;
        public string ConnectedSsid { get; set; } = string.Empty;
        public string ConnectedBssid { get; set; } = string.Empty;
        public bool EthernetEnabled { get; set; }
        public bool EthernetMediaConnected { get; set; }
        public bool DenyScanAccess { get; set; }
        public bool DeferScan { get; set; }
        public bool FailWakeOperations { get; set; }
        public HashSet<string> FailedAdapters { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool HasWifiHardware { get; set; } = true;
        public Action<MonitorHarness> OnScan { get; set; }
        public Action<MonitorHarness> OnWake { get; set; }
        public string ShutdownError { get; set; }
        public Exception PingFailure { get; set; }
        public bool CanHibernate { get; set; }
        public string HibernateError { get; set; }
        public int HibernateRequests { get; private set; }
        public string PresentError { get; set; }
        public int ScanCount { get; private set; }
        public int PresentCount { get; private set; }
        public int PingCount { get; private set; }
        public int LastTimeout { get; private set; }
        public int LastAttempts { get; private set; }
        public MonitorState StateAtShutdown { get; private set; }
        public DateTime Now => Start + _elapsed + ClockShift;
        public DateTime UtcNow => StartUtc + _elapsed;
        public TimeSpan Elapsed => _elapsed;



        private void Signal()
        {
            _nextTick = _elapsed;
            RunUntil(_elapsed.TotalSeconds);
        }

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
        /// <summary>Lets time pass without a step, as while the computer sleeps, and then performs the step that was due.</summary>
        public void Sleep(double seconds)
        {
            _elapsed += TimeSpan.FromSeconds(seconds);
            Signal();
        }
        public void Pause(TimeSpan duration)
        {
            _monitor.Pause(duration);
            Signal();
        }
        public void PauseWarning(params TimeSpan[] durations)
        {
            foreach (var duration in durations)
                _monitor.PauseWarning(duration);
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
        public void TrustDevice(string deviceId)
        {
            _monitor.TrustDevice(deviceId);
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
            if (PingFailure != null)
                throw PingFailure;
            LastTimeout = timeoutMilliseconds;
            LastAttempts = attempts;
            return addresses.Select(x => _up.Contains(x)).ToArray();
        }
        public IReadOnlyList<WifiAdapterState> GetAdapters() => WifiAdapterEnabled ? new[] { new WifiAdapterState(WifiInterfaceId, WifiSoftwareOn, WifiHardwareOn, WifiConnected, ConnectedProfile, ConnectedSsid, ConnectedBssid) } : Array.Empty<WifiAdapterState>();
        public WifiScanOutcome StartScan()
        {
            ScanCount++;
            if (DenyScanAccess)
                return WifiScanOutcome.AccessDenied;
            if (!WifiAdapterEnabled || !WifiSoftwareOn || !WifiHardwareOn)
                return WifiScanOutcome.NoUsableAdapter;
            if (DeferScan)
                return WifiScanOutcome.Deferred;
            OnScan?.Invoke(this);
            return WifiScanOutcome.Started;
        }
        public WifiBssResult GetVisibleNetworks() => new WifiBssResult(DenyScanAccess ? Array.Empty<WifiBssEntry>() : _bssEntries.ToArray(), DenyScanAccess);
        public bool SetSoftwareRadio(Guid interfaceId, bool turnOn)
        {
            _adapterCalls.Add((turnOn ? "RadioOn:" : "RadioOff:") + interfaceId.ToString("D"));
            if (FailWakeOperations || interfaceId != WifiInterfaceId || !WifiHardwareOn)
                return false;
            WifiSoftwareOn = turnOn;
            if (turnOn)
                OnWake?.Invoke(this);
            return true;
        }
        public bool Connect(string profile)
        {
            _adapterCalls.Add("Connect:" + profile);
            return !string.IsNullOrEmpty(profile) && WifiAdapterEnabled && WifiSoftwareOn && WifiHardwareOn;
        }
        public string GetProfileSsid(string profile) => !string.IsNullOrEmpty(profile) && _profileSsids.TryGetValue(profile, out var ssid) ? ssid : profile ?? string.Empty;
        public bool TryReadMetric(string adapterId, out MetricOverrideRecord record)
        {
            record = null;
            return false;
        }
        public bool TryApplyLowMetric(string adapterId) => false;
        public bool TryRestoreMetric(MetricOverrideRecord record) => false;
        public IReadOnlyList<ArpNeighborInfo> GetLanNeighbors() => _macByIp.Select(x => new ArpNeighborInfo(x.Key, x.Value, FindAdapter(x.Key))).ToArray();
        public string GetGatewayAddress(string adapterId) => Gateway;
        public IReadOnlyList<LearnedDevice> LoadLearnedDevices() => Learned;
        public void SaveLearnedDevices(IReadOnlyList<LearnedDevice> devices) => Learned = devices;
        public bool TryStart(string adapterId)
        {
            SweepCount++;
            OnSweep?.Invoke(this);
            return true;
        }
        public string FindAdapter(string address)
        {
            if (_routes.TryGetValue(address, out var adapter))
                return adapter;
            if (WifiAdapterEnabled && WifiSoftwareOn && WifiHardwareOn && !_unusable.Contains(WifiAdapterId))
                return WifiAdapterId;
            if (EthernetEnabled && EthernetMediaConnected && !_unusable.Contains(EthernetAdapterId))
                return EthernetAdapterId;
            return null;
        }
        public bool IsUsable(string adapterId)
        {
            if (_unusable.Contains(adapterId))
                return false;
            if (string.Equals(adapterId, WifiAdapterId, StringComparison.OrdinalIgnoreCase))
                return WifiAdapterEnabled && WifiSoftwareOn && WifiHardwareOn;
            if (string.Equals(adapterId, EthernetAdapterId, StringComparison.OrdinalIgnoreCase))
                return EthernetEnabled;
            return true;
        }
        public bool IsAddressOnAdapterSubnet(string address, string adapterId) => !string.IsNullOrEmpty(adapterId) && IsUsable(adapterId) && !_offSubnetAdapters.Contains(adapterId);
        public IReadOnlyList<PhysicalAdapterInfo> GetPhysicalAdapters() => new[]
        {
            new PhysicalAdapterInfo(WifiAdapterId, "Wi-Fi", PhysicalAdapterKind.Wifi, WifiAdapterEnabled, WifiConnected),
            new PhysicalAdapterInfo(EthernetAdapterId, "Ethernet", PhysicalAdapterKind.Ethernet, EthernetEnabled, EthernetMediaConnected)
        }.Where(x => HasWifiHardware || x.Kind != PhysicalAdapterKind.Wifi).ToArray();
        public bool SetAdapterEnabled(string adapterId, bool enabled)
        {
            _adapterCalls.Add((enabled ? "Enable:" : "Disable:") + adapterId);
            if (FailWakeOperations || FailedAdapters.Contains(adapterId))
                return false;
            if (string.Equals(adapterId, EthernetAdapterId, StringComparison.OrdinalIgnoreCase))
            {
                EthernetEnabled = enabled;
                if (enabled)
                    OnWake?.Invoke(this);
                return true;
            }
            if (string.Equals(adapterId, WifiAdapterId, StringComparison.OrdinalIgnoreCase))
            {
                WifiAdapterEnabled = enabled;
                if (enabled)
                    OnWake?.Invoke(this);
                return true;
            }
            return false;
        }
        public IReadOnlyList<WokenAdapterRecord> LoadWokenAdapters() => _persistedWoken.ToArray();
        public void SaveWokenAdapters(IReadOnlyList<WokenAdapterRecord> adapters)
        {
            _adapterCalls.Add("SaveWoken:" + adapters.Count);
            _persistedWoken.Clear();
            _persistedWoken.AddRange(adapters);
            _wokenSaves.Add(adapters.ToArray());
        }
        public void Write(string eventId, params object[] values) => _events.Add(string.Join("|", new[] { eventId }.Concat(values.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)))));
        public bool TryShutdown(bool forceCloseApplications, out string reason)
        {
            _shutdownRequests.Add(forceCloseApplications);
            StateAtShutdown = _monitor.Status.State;
            reason = ShutdownError;
            return reason == null;
        }
        public bool TryHibernate(out string reason)
        {
            HibernateRequests++;
            reason = HibernateError;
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