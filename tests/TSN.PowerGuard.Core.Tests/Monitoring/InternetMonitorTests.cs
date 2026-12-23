using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Logging;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class InternetMonitorTests
    {
        private const string _probe1 = "1.1.1.1";
        private const string _probe2 = "8.8.8.8";
        private const string _primarySsid = "HomeFiber";
        private const string _backupSsid = "BackupWifi";
        private const string _ethId = "{33333333-3333-3333-3333-333333333333}";

        private static PowerGuardSettings CreateSettings(bool switchEnabled) => new PowerGuardSettings
        {
            InternetWatcherEnabled = true,
            InternetSwitchEnabled = switchEnabled,
            PollSeconds = 10,
            ConnectTimeoutSeconds = 10,
            InternetProbeAddresses = new[] { _probe1, _probe2 },
            Networks = new[]
            {
                new MonitoredNetwork("n1", "Fiber", NetworkTargetKind.Wifi, _primarySsid, null, true),
                new MonitoredNetwork("n2", "Backup", NetworkTargetKind.Wifi, _backupSsid, null, true)
            }
        };

        [TestMethod]
        public void Tick_NotifyOnlyModeOnInternetLoss_DoesNotSwitchNetworks()
        {
            using (var env = new InternetEnv(CreateSettings(false)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.ConnectedSsid = _primarySsid;
                env.ProbeUp.Add(_probe1);
                env.RunUntil(0);
                Assert.AreEqual(InternetState.Online, env.Status.State);
                env.ProbeUp.Clear();
                env.RunUntil(30);
                Assert.AreEqual(InternetState.Offline, env.Status.State);
                Assert.AreEqual(0, env.ConnectCalls.Count);
                Assert.AreEqual(1, env.Count("PG2101"));
            }
        }
        [TestMethod]
        public void Tick_InternetLostWithSwitchEnabled_SwitchesToBackupWithInternetAndDoesNotAutoReturnWhenPrimaryReturns()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.ConnectedSsid = _primarySsid;
                env.ProbeUp.Add(_probe1);
                env.RunUntil(0);
                Assert.AreEqual(InternetState.Online, env.Status.State);
                env.TakeEvents();
                env.ProbeUp.Clear();
                env.BssSsids.Add(_primarySsid);
                env.BssSsids.Add(_backupSsid);
                env.WorkingProfiles.Add(_backupSsid);
                env.RunUntil(30);
                Assert.IsFalse(env.ConnectCalls.Contains(_primarySsid));
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
                Assert.IsTrue(env.Status.OnBackupNetwork);
                Assert.AreEqual("Backup", env.Status.ActiveNetworkName);
                Assert.AreEqual(1, env.Count("PG2104"));
                env.WorkingProfiles.Add(_primarySsid);
                env.ConnectCalls.Clear();
                env.RunUntil(120);
                Assert.AreEqual(0, env.ConnectCalls.Count);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
                Assert.IsTrue(env.Status.OnBackupNetwork);
            }
        }
        [TestMethod]
        public void Tick_OneOrTwoProbesFail_ReportsNoLossAndDoesNotSwitch()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.BssSsids.Add(_backupSsid);
                env.ProbeUp.Add(_probe1);
                env.RunUntil(9);
                env.ProbeUp.Clear();
                env.RunUntil(14);
                Assert.AreEqual(InternetState.Checking, env.Status.State);
                env.ProbeUp.Add(_probe1);
                env.RunUntil(60);
                Assert.AreEqual(InternetState.Online, env.Status.State);
                Assert.AreEqual(0, env.Events.Count);
                Assert.AreEqual(0, env.ConnectCalls.Count);
            }
        }
        [TestMethod]
        public void Tick_InternetReturnsDuringTheScan_StaysOnTheCurrentNetwork()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.BssSsids.Add(_backupSsid);
                env.OnScan = () => env.ProbeUp.Add(_probe1);
                env.RunUntil(30);
                Assert.AreEqual(InternetState.Online, env.Status.State);
                Assert.AreEqual(0, env.ConnectCalls.Count);
                Assert.AreEqual(0, env.Count("PG2103"));
            }
        }
        [TestMethod]
        public void Tick_OnlyTheActiveNetworkIsConfigured_DoesNotReportSwitchingToIt()
        {
            var settings = CreateSettings(true);
            settings.Networks = new[] { new MonitoredNetwork("n1", "Fiber", NetworkTargetKind.Wifi, _primarySsid, null, true) };
            using (var env = new InternetEnv(settings))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.BssSsids.Add(_primarySsid);
                env.RunUntil(40);
                Assert.AreEqual(InternetState.Offline, env.Status.State);
                CollectionAssert.AreEqual(new[] { "PG2101", "PG2106|Fiber|1" }, env.Events);
                env.ProbeUp.Add(_probe1);
                env.RunUntil(60);
                Assert.AreEqual("PG2102|Fiber", env.Events.Last());
                Assert.AreEqual(0, env.ConnectCalls.Count);
            }
        }
        [TestMethod]
        public void Tick_WifiDropsAndNoNetworkIsVisible_LogsThatNoNetworkIsConnectedInsteadOfTheAdapterName()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.RouteStaysOnWifi = true;
                env.RunUntil(40);
                CollectionAssert.AreEqual(new[] { "PG2101", "PG2110|1" }, env.Events);
            }
        }
        [TestMethod]
        public void Tick_NoOtherNetworkHasInternet_ReturnsToTheOriginalNetworkThatIsNotInTheList()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = "Unlisted";
                env.BssSsids.Add(_primarySsid);
                env.BssSsids.Add(_backupSsid);
                env.RunUntil(40);
                CollectionAssert.AreEqual(new[] { _primarySsid, _backupSsid, "Unlisted" }, env.ConnectCalls);
                Assert.AreEqual(1, env.Count("PG2106|Unlisted"));
            }
        }
        [TestMethod]
        public void Tick_ScanAccessIsDenied_StillTriesTheOtherSavedNetworks()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.ScanOutcome = WifiScanOutcome.AccessDenied;
                env.WorkingProfiles.Add(_backupSsid);
                env.RunUntil(40);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
            }
        }
        [TestMethod]
        public void Tick_ScanIsDeferredWhileConnecting_WaitsInsteadOfFailingTheRound()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.BssSsids.Add(_backupSsid);
                env.WorkingProfiles.Add(_backupSsid);
                env.ScanOutcome = WifiScanOutcome.Deferred;
                env.RunUntil(12);
                Assert.AreEqual(0, env.Count("PG2106"));
                env.ScanOutcome = WifiScanOutcome.Started;
                env.RunUntil(30);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
            }
        }
        [TestMethod]
        public void Tick_CableHasNoInternet_PrefersTheWifiRouteUntilThatWifiDisconnects()
        {
            var settings = CreateSettings(true);
            settings.Networks = new[]
            {
                new MonitoredNetwork("n1", "Cable", NetworkTargetKind.Ethernet, null, _ethId, true),
                new MonitoredNetwork("n2", "Backup", NetworkTargetKind.Wifi, _backupSsid, null, true)
            };
            using (var env = new InternetEnv(settings))
            {
                env.EthernetMediaConnected = true;
                env.BssSsids.Add(_backupSsid);
                env.WorkingAdapters.Add(InternetEnv.WifiId.ToString("B"));
                env.RunUntil(30);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
                Assert.AreEqual("Backup", env.Status.ActiveNetworkName);
                Assert.AreEqual(InternetEnv.WifiId.ToString("B"), env.PersistedMetric.AdapterId);
                env.WifiConnected = false;
                env.BssSsids.Clear();
                env.RunUntil(60);
                Assert.IsNull(env.PersistedMetric);
                Assert.AreEqual("Cable", env.Status.ActiveNetworkName);
            }
        }
        [TestMethod]
        public void Tick_UserSelectedWorkingNetworkNotFirst_NeverLeavesWorkingNetwork()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _backupSsid;
                env.ConnectedSsid = _backupSsid;
                env.ProbeUp.Add(_probe2);
                env.RunUntil(60);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
                Assert.AreEqual(0, env.ConnectCalls.Count);
            }
        }
        [TestMethod]
        public void Tick_AllNetworksLackInternet_StaysOnHighestPriorityConnectableAndBacksOff1_5_15Minutes()
        {
            var settings = CreateSettings(true);
            settings.Networks = new[]
            {
                new MonitoredNetwork("n0", "OutOfRange", NetworkTargetKind.Wifi, "AbsentWifi", null, true),
                new MonitoredNetwork("n1", "Fiber", NetworkTargetKind.Wifi, _primarySsid, null, true),
                new MonitoredNetwork("n2", "Backup", NetworkTargetKind.Wifi, _backupSsid, null, true)
            };
            using (var env = new InternetEnv(settings))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.BssSsids.Add(_primarySsid);
                env.BssSsids.Add(_backupSsid);
                env.RunUntil(20);
                Assert.AreEqual(InternetState.Offline, env.Status.State);
                Assert.AreEqual(_primarySsid, env.ConnectedProfile);
                Assert.AreEqual(1, env.Events.Count(x => x == "PG2106|Fiber|1"));
                var callsAfterFirst = env.ConnectCalls.Count;
                env.RunUntil(70);
                Assert.AreEqual(callsAfterFirst, env.ConnectCalls.Count);
                env.RunUntil(90);
                Assert.IsTrue(env.ConnectCalls.Count > callsAfterFirst);
                Assert.AreEqual(1, env.Events.Count(x => x == "PG2106|Fiber|5"));
                var callsAfterSecond = env.ConnectCalls.Count;
                env.RunUntil(350);
                Assert.AreEqual(callsAfterSecond, env.ConnectCalls.Count);
                env.RunUntil(400);
                Assert.IsTrue(env.ConnectCalls.Count > callsAfterSecond);
                Assert.AreEqual(1, env.Events.Count(x => x == "PG2106|Fiber|15"));
            }
        }
        [TestMethod]
        public void Tick_WiredBackupChosen_AppliesTemporaryMetricAndRestoresOnStartupOrDisable()
        {
            var settings = CreateSettings(true);
            settings.Networks = new[]
            {
                new MonitoredNetwork("n1", "Fiber", NetworkTargetKind.Wifi, _primarySsid, null, true),
                new MonitoredNetwork("n2", "WiredBackup", NetworkTargetKind.Ethernet, null, _ethId, true)
            };
            using (var env = new InternetEnv(settings))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.EthernetMediaConnected = true;
                env.WorkingAdapters.Add(_ethId);
                env.RunUntil(20);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
                Assert.IsTrue(env.Status.OnBackupNetwork);
                Assert.IsNotNull(env.PersistedMetric);
                Assert.AreEqual(_ethId, env.PersistedMetric.AdapterId);
                settings.InternetWatcherEnabled = false;
                env.ApplySettings(settings);
                Assert.AreEqual(InternetState.Disabled, env.Status.State);
                Assert.IsNull(env.PersistedMetric);
                Assert.AreEqual(1, env.Count("PG2108"));
            }
            var leftover = new MetricOverrideRecord(_ethId, 11, true, 25);
            using (var startup = new InternetEnv(settings, leftover))
            {
                startup.RunUntil(0);
                Assert.IsNull(startup.PersistedMetric);
                Assert.AreEqual(1, startup.Count("PG2108"));
                Assert.IsTrue(startup.RestoredMetrics.Count == 1);
            }
        }
        private static PowerGuardSettings CreateWiredBackupSettings()
        {
            var settings = CreateSettings(true);
            settings.Networks = new[]
            {
                new MonitoredNetwork("n1", "Fiber", NetworkTargetKind.Wifi, _primarySsid, null, true),
                new MonitoredNetwork("n2", "WiredBackup", NetworkTargetKind.Ethernet, null, _ethId, true)
            };
            return settings;
        }
        private static InternetEnv StartOnWiredBackup()
        {
            var env = new InternetEnv(CreateWiredBackupSettings()) { WifiConnected = true, ConnectedProfile = _primarySsid, EthernetMediaConnected = true };
            env.WorkingAdapters.Add(_ethId);
            env.RunUntil(20);
            Assert.AreEqual(_ethId, env.PreferredAdapter);
            return env;
        }
        [TestMethod]
        public void Tick_PreferredAdapterIsUnpluggedAndReturns_GetsItsOriginalPriorityBackThen()
        {
            using (var env = StartOnWiredBackup())
            {
                env.EthernetMediaConnected = false;
                env.RestoreFails = true;
                env.WorkingAdapters.Clear();
                env.ProbeUp.Add(_probe1);
                env.RunUntil(60);
                Assert.IsNotNull(env.PersistedMetric);
                env.EthernetMediaConnected = true;
                env.RestoreFails = false;
                env.RunUntil(80);
                CollectionAssert.AreEqual(new[] { new MetricOverrideRecord(_ethId, 11, true, 25) }, env.RestoredMetrics);
                Assert.IsNull(env.PersistedMetric);
                Assert.AreEqual(1, env.Count("PG2108"));
            }
        }
        [TestMethod]
        public void Tick_AdapterWhosePriorityCouldNotBeRestoredIsPreferredAgain_KeepsItsOriginalPriority()
        {
            using (var env = StartOnWiredBackup())
            {
                env.RestoreFails = true;
                env.EthernetMediaConnected = false;
                env.RunUntil(40);
                env.EthernetMediaConnected = true;
                env.RunUntil(400);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
                Assert.AreEqual(new MetricOverrideRecord(_ethId, 11, true, 25), env.PersistedMetric);
            }
        }
        [TestMethod]
        public void Tick_LeftoverPriorityCannotBeReadAtStartup_IsRestoredAsSoonAsItCan()
        {
            using (var env = new InternetEnv(CreateSettings(true), new MetricOverrideRecord(_ethId, 11, true, 25)) { StoreFails = true, WifiConnected = true, ConnectedProfile = _primarySsid })
            {
                env.ProbeUp.Add(_probe1);
                env.RunUntil(20);
                Assert.AreEqual(0, env.RestoredMetrics.Count);
                env.StoreFails = false;
                env.RunUntil(40);
                Assert.AreEqual(1, env.RestoredMetrics.Count);
                Assert.IsNull(env.PersistedMetric);
            }
        }
        [TestMethod]
        public void Tick_OriginalPriorityCannotBeStored_DoesNotChangeThePriority()
        {
            using (var env = new InternetEnv(CreateWiredBackupSettings()) { WifiConnected = true, ConnectedProfile = _primarySsid, EthernetMediaConnected = true })
            {
                env.RunUntil(0);
                env.StoreFails = true;
                env.WorkingAdapters.Add(_ethId);
                env.RunUntil(30);
                Assert.IsNull(env.PreferredAdapter);
            }
        }
        [TestMethod]
        public void Run_StoppedWhileAnotherAdapterIsPreferred_RestoresItsPriority()
        {
            using (var env = StartOnWiredBackup())
            {
                env.Stop();
                Assert.IsNull(env.PreferredAdapter);
                Assert.IsNull(env.PersistedMetric);
            }
        }
        [TestMethod]
        public void Tick_BackupNetworkAssignsTheAddressLate_IsTestedOnlyAfterThat()
        {
            using (var env = new InternetEnv(CreateSettings(true)) { WifiConnected = true, ConnectedProfile = _primarySsid, GatewayDelay = 4 })
            {
                env.BssSsids.Add(_backupSsid);
                env.WorkingProfiles.Add(_backupSsid);
                env.RunUntil(30);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
                Assert.AreEqual(0, env.Count("PG2105"));
            }
        }
        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void PauseOrApplySettings_WhileSwitching_ReturnsToThePreviousNetwork(bool pause)
        {
            using (var env = new InternetEnv(CreateSettings(true)) { WifiConnected = true, ConnectedProfile = _primarySsid, GatewayDelay = 60 })
            {
                env.BssSsids.Add(_backupSsid);
                env.RunUntil(12);
                Assert.AreEqual(_backupSsid, env.ConnectCalls.Last());
                if (pause)
                    env.Pause(TimeSpan.FromMinutes(5));
                else
                    env.ApplySettings(CreateSettings(true));
                Assert.AreEqual(_primarySsid, env.ConnectCalls.Last());
                env.RunUntil(20);
                Assert.AreEqual(_primarySsid, env.ConnectCalls.Last());
            }
        }
        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void PauseOrApplySettings_ReturningToThePreviousNetworkFails_StillAppliesTheRequest(bool pause)
        {
            using (var env = new InternetEnv(CreateSettings(true)) { WifiConnected = true, ConnectedProfile = _primarySsid, GatewayDelay = 60 })
            {
                env.BssSsids.Add(_backupSsid);
                env.RunUntil(12);
                env.ConnectFailure = new InvalidOperationException();
                if (pause)
                    env.Pause(TimeSpan.FromMinutes(5));
                else
                    env.ApplySettings(new PowerGuardSettings { InternetWatcherEnabled = false });
                env.ConnectFailure = null;
                env.RunUntil(40);
                Assert.AreEqual(pause ? InternetState.Paused : InternetState.Disabled, env.Status.State);
            }
        }
        [TestMethod]
        public void Tick_BackupNetworkNeverAssignsAnAddress_IsNotReportedAsActiveWhenAnotherConnectionWorks()
        {
            using (var env = new InternetEnv(CreateSettings(true)) { WifiConnected = true, ConnectedProfile = _primarySsid, GatewayDelay = 1000 })
            {
                env.BssSsids.Add(_backupSsid);
                env.RunUntil(12);
                Assert.AreEqual(_backupSsid, env.ConnectCalls.Last());
                env.ProbeUp.Add(_probe1);
                env.RunUntil(35);
                Assert.AreEqual(0, env.Count("PG2104"));
            }
        }
        [TestMethod]
        public void Pause_InternetWatcher_SuspendsSwitchingWithoutChangingPowerState()
        {
            using (var env = new InternetEnv(CreateSettings(true)))
            {
                env.WifiConnected = true;
                env.ConnectedProfile = _primarySsid;
                env.BssSsids.Add(_backupSsid);
                env.WorkingProfiles.Add(_backupSsid);
                env.Pause(TimeSpan.FromMinutes(10));
                env.RunUntil(30);
                Assert.AreEqual(InternetState.Paused, env.Status.State);
                Assert.AreEqual(0, env.ConnectCalls.Count);
                env.Resume();
                env.RunUntil(50);
                Assert.AreEqual(InternetState.BackupOnline, env.Status.State);
            }
        }



        private sealed class InternetEnv : IClock, IPinger, IWifiClient, INetworkAdapters, IEventLog, IMetricStateStore, IDisposable
        {
            public InternetEnv(PowerGuardSettings settings) : this(settings, null) { }
            public InternetEnv(PowerGuardSettings settings, MetricOverrideRecord initialMetric)
            {
                PersistedMetric = initialMetric;
                PreferredAdapter = initialMetric?.AdapterId;
                _monitor = new InternetMonitor(settings, this, this, this, this, this, this);
            }

            public static readonly Guid WifiId = new Guid("11111111-1111-1111-1111-111111111111");
            public static readonly DateTime Start = new DateTime(2026, 3, 9, 12, 0, 0, DateTimeKind.Local);
            public static readonly DateTime StartUtc = new DateTime(2026, 3, 9, 9, 0, 0, DateTimeKind.Utc);

            private readonly InternetMonitor _monitor;
            private TimeSpan _elapsed;
            private TimeSpan _nextTick;
            private TimeSpan _gatewayAt;

            public InternetStatus Status => _monitor.Status;
            public HashSet<string> ProbeUp { get; } = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> WorkingProfiles { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> WorkingAdapters { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> BssSsids { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public List<string> Events { get; } = new List<string>();
            public List<string> ConnectCalls { get; } = new List<string>();
            public List<MetricOverrideRecord> RestoredMetrics { get; } = new List<MetricOverrideRecord>();
            public MetricOverrideRecord PersistedMetric { get; set; }
            public string PreferredAdapter { get; set; }
            public bool RestoreFails { get; set; }
            public bool StoreFails { get; set; }
            public Exception ConnectFailure { get; set; }
            public double GatewayDelay { get; set; }
            public bool WifiConnected { get; set; }
            public bool RouteStaysOnWifi { get; set; }
            public string ConnectedProfile { get; set; } = string.Empty;
            public string ConnectedSsid { get; set; } = string.Empty;
            public bool EthernetMediaConnected { get; set; }
            public WifiScanOutcome ScanOutcome { get; set; } = WifiScanOutcome.Started;
            public Action OnScan { get; set; }
            public DateTime Now => Start + _elapsed;
            public DateTime UtcNow => StartUtc + _elapsed;
            public TimeSpan Elapsed => _elapsed;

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
            public void ApplySettings(PowerGuardSettings settings)
            {
                _monitor.ApplySettings(settings);
                _nextTick = _elapsed;
                RunUntil(_elapsed.TotalSeconds);
            }
            public void Pause(TimeSpan duration)
            {
                _monitor.Pause(duration);
                _nextTick = _elapsed;
                RunUntil(_elapsed.TotalSeconds);
            }
            public void Stop()
            {
                using (var cancellation = new CancellationTokenSource())
                {
                    cancellation.Cancel();
                    _monitor.Run(cancellation.Token);
                }
            }
            public void Resume()
            {
                _monitor.Resume();
                _nextTick = _elapsed;
                RunUntil(_elapsed.TotalSeconds);
            }
            public int Count(string id) => Events.Count(x => x == id || x.StartsWith(id + "|", StringComparison.Ordinal));
            public void TakeEvents() => Events.Clear();
            public IReadOnlyList<bool> Ping(IReadOnlyList<string> addresses, int timeoutMilliseconds, int attempts)
            {
                var working = (WifiConnected && WorkingProfiles.Contains(ConnectedProfile) && _elapsed >= _gatewayAt) || (PreferredAdapter != null && WorkingAdapters.Contains(PreferredAdapter));
                return addresses.Select(x => ProbeUp.Contains(x) || working).ToArray();
            }
            public IReadOnlyList<WifiAdapterState> GetAdapters() => new[] { new WifiAdapterState(WifiId, true, true, WifiConnected, ConnectedProfile, ConnectedSsid, string.Empty) };
            public WifiScanOutcome StartScan()
            {
                OnScan?.Invoke();
                return ScanOutcome;
            }
            public WifiBssResult GetVisibleNetworks() => new WifiBssResult(BssSsids.Select((s, i) => new WifiBssEntry(WifiId, s, "AA:BB:CC:DD:EE:0" + i, -50, 2412000, UtcNow.AddSeconds(1))).ToArray(), ScanOutcome == WifiScanOutcome.AccessDenied);
            public bool SetSoftwareRadio(Guid interfaceId, bool turnOn) => false;
            public bool Connect(string profile)
            {
                if (ConnectFailure != null)
                    throw ConnectFailure;
                ConnectCalls.Add(profile);
                WifiConnected = true;
                ConnectedProfile = profile;
                ConnectedSsid = profile;
                _gatewayAt = _elapsed + TimeSpan.FromSeconds(GatewayDelay);
                return true;
            }
            public string GetProfileSsid(string profile) => profile ?? string.Empty;
            public string FindAdapter(string address) => PreferredAdapter ?? (EthernetMediaConnected && WorkingAdapters.Contains(WifiId.ToString("B")) ? _ethId : WifiConnected || RouteStaysOnWifi ? WifiId.ToString("B") : EthernetMediaConnected ? _ethId : null);
            public bool IsUsable(string adapterId) => true;
            public bool IsAddressOnAdapterSubnet(string address, string adapterId) => false;
            public IReadOnlyList<PhysicalAdapterInfo> GetPhysicalAdapters() => new[] { new PhysicalAdapterInfo(WifiId.ToString("B"), "Wi-Fi", PhysicalAdapterKind.Wifi, true, WifiConnected), new PhysicalAdapterInfo(_ethId, "Ethernet", PhysicalAdapterKind.Ethernet, true, EthernetMediaConnected) };
            public bool SetAdapterEnabled(string adapterId, bool enabled) => false;
            public bool TryReadMetric(string adapterId, out MetricOverrideRecord record)
            {
                record = string.Equals(PreferredAdapter, adapterId, StringComparison.OrdinalIgnoreCase) ? new MetricOverrideRecord(adapterId, 11, false, 5) : new MetricOverrideRecord(adapterId, 11, true, 25);
                return true;
            }
            public bool TryApplyLowMetric(string adapterId)
            {
                Assert.AreEqual(adapterId, PersistedMetric?.AdapterId);
                PreferredAdapter = adapterId;
                return true;
            }
            public bool TryRestoreMetric(MetricOverrideRecord state)
            {
                if (RestoreFails)
                    return false;
                RestoredMetrics.Add(state);
                PreferredAdapter = null;
                return true;
            }
            public IReadOnlyList<ArpNeighborInfo> GetLanNeighbors() => Array.Empty<ArpNeighborInfo>();
            public string GetGatewayAddress(string adapterId) => _elapsed >= _gatewayAt ? "192.168.1.1" : null;
            public void Write(string eventId, params object[] values) => Events.Add(string.Join("|", new[] { eventId }.Concat(values.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)))));
            public bool TryLoadMetricOverrides(out IReadOnlyList<MetricOverrideRecord> records)
            {
                records = !StoreFails && PersistedMetric != null ? new[] { PersistedMetric } : Array.Empty<MetricOverrideRecord>();
                return !StoreFails;
            }
            public bool TrySaveMetricOverrides(IReadOnlyList<MetricOverrideRecord> records)
            {
                if (!StoreFails)
                    PersistedMetric = records.SingleOrDefault();
                return !StoreFails;
            }
            public void Dispose() => _monitor.Dispose();
        }
    }
}