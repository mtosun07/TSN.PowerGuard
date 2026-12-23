using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class PowerWatcherSignalTests
    {
        private const string _modemIp = "192.168.1.1";
        private const string _cameraIp = "192.168.1.230";
        private const string _homeSsid = "HomeWifi";
        private const string _hotspotSsid = "PhoneHotspot";
        private const string _modemBssid = "AA:BB:CC:DD:EE:01";
        private const string _otherBssid = "AA:BB:CC:DD:EE:02";



        private static PowerGuardSettings CreateHomeAndCameraSettings() => new PowerGuardSettings
        {
            Devices = new[]
            {
                new PowerDevice("modem", "Modem", true, true, _modemIp, null, true, _homeSsid, _modemBssid, false, null),
                new PowerDevice("cam", "Camera", true, true, _cameraIp, "modem", false, null, null, false, null)
            }
        };

        private static MonitorHarness CreateConnected(PowerGuardSettings settings)
        {
            var harness = new MonitorHarness(settings) { WifiConnected = true, ConnectedSsid = _homeSsid, ConnectedBssid = _modemBssid };
            harness.Up.UnionWith(new[] { _modemIp, _cameraIp });
            return harness;
        }
        private static void Broadcast(MonitorHarness harness, params string[] ssids) => harness.OnScan = h =>
        {
            h.BssEntries.Clear();
            h.BssEntries.AddRange(ssids.Select(x => new WifiBssEntry(MonitorHarness.WifiInterfaceId, x, _modemBssid, -55, 2412000, h.UtcNow.AddSeconds(1))));
        };

        [TestMethod]
        public void Tick_ModemAndRepeaterLosePowerAndComeBack_ShowsTheWarningThenCancelsIt()
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[]
                {
                    new PowerDevice("modem", "Modem", true, true, _modemIp, null, true, _homeSsid, null, false, null),
                    new PowerDevice("repeater", "Repeater", true, true, _cameraIp, null, true, "Repeater_5G", null, false, null)
                }
            };
            using (var harness = CreateConnected(settings))
            {
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.Up.Clear();
                harness.WifiConnected = false;
                Broadcast(harness, "Neighbour");
                harness.RunUntil(95);
                Assert.AreEqual(0, harness.PresentCount);
                harness.RunUntil(115);
                Assert.AreEqual(1, harness.PresentCount);
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                Broadcast(harness, "Neighbour", "Repeater_5G");
                harness.RunUntil(140);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.AreEqual(1, harness.Count("PG1035"));
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_WifiTurnedOffWhileAnUnrelatedCableIsConnected_IsNotTreatedAsAnOutage()
        {
            using (var harness = CreateConnected(CreateHomeAndCameraSettings()))
            {
                harness.OffSubnetAdapters.Add(MonitorHarness.EthernetAdapterId);
                harness.EthernetMediaConnected = true;
                harness.RunUntil(5);
                harness.WifiSoftwareOn = false;
                harness.WifiConnected = false;
                harness.Up.Clear();
                harness.RunUntil(1000);
                Assert.AreEqual(MonitorState.LocalNetworkOff, harness.Status.State);
                Assert.AreEqual(0, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_WiredComputerWithWifiTurnedOffLosesTheModem_StillDetectsTheOutage()
        {
            using (var harness = CreateConnected(CreateHomeAndCameraSettings()))
            {
                harness.WifiSoftwareOn = false;
                harness.WifiConnected = false;
                harness.EthernetMediaConnected = true;
                harness.RunUntil(5);
                harness.EthernetMediaConnected = false;
                harness.Up.Clear();
                harness.RunUntil(115);
                Assert.AreEqual(1, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_UserDisconnectsFromWifiAndNoDeviceHasANetwork_WaitsWhileTheNetworkIsOnTheAir()
        {
            var settings = new PowerGuardSettings { Devices = new[] { new PowerDevice("cam", "Camera", true, true, _cameraIp, null, false, null, null, false, null) } };
            using (var harness = CreateConnected(settings))
            {
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.WifiConnected = false;
                harness.Up.Clear();
                harness.Routes[_cameraIp] = null;
                Broadcast(harness, _homeSsid);
                harness.RunUntil(1000);
                Assert.AreEqual(MonitorState.LocalNetworkOff, harness.Status.State);
                CollectionAssert.AreEqual(new[] { "PG1020" }, harness.TakeEvents());
                Broadcast(harness);
                harness.RunUntil(1130);
                Assert.AreEqual(1, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_StartedWhileDisconnectedFromTheLearnedNetworkOnTheAir_DoesNotWarn()
        {
            var settings = new PowerGuardSettings { Devices = new[] { new PowerDevice("cam", "Camera", true, true, _cameraIp, null, false, null, null, false, null) } };
            var learned = new LearnedDevice("cam", _cameraIp, _cameraIp, new[] { new LearnedHardwareAddress(_modemBssid, _homeSsid, "50:51:52:53:54:55") });
            using (var harness = new MonitorHarness(settings, TimeSpan.Zero, null, learned))
            {
                harness.Routes[_cameraIp] = null;
                Broadcast(harness, _homeSsid);
                harness.RunUntil(1000);
                Assert.AreEqual(MonitorState.LocalNetworkOff, harness.Status.State);
                Assert.AreEqual(0, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_PingOrDirectCableSucceeds_DoesNotTriggerWifiScan()
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[]
                {
                    new PowerDevice("modem", "Modem", true, true, _modemIp, null, true, _homeSsid, null, true, MonitorHarness.EthernetAdapterId)
                }
            };
            using (var harness = new MonitorHarness(settings))
            {
                harness.EthernetMediaConnected = true;
                harness.RunUntil(20);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.AreEqual(DeviceSignalKind.DirectCable, harness.Status.Devices.Single().Signal);
                Assert.AreEqual(0, harness.ScanCount);
                Assert.AreEqual(0, harness.PingCount);
            }
        }
        [TestMethod]
        public void Tick_SwitchedToHotspotWithFreshWifiBeacon_ConfirmsPowerViaWifiAndMarksCameraUnknown()
        {
            using (var harness = new MonitorHarness(CreateHomeAndCameraSettings()))
            {
                harness.WifiConnected = true;
                harness.ConnectedSsid = _homeSsid;
                harness.ConnectedBssid = _modemBssid;
                harness.Up.UnionWith(new[] { _modemIp, _cameraIp });
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.ConnectedSsid = _hotspotSsid;
                harness.ConnectedBssid = _otherBssid;
                harness.OffSubnetAdapters.Add(MonitorHarness.WifiAdapterId);
                harness.Up.Clear();
                harness.OnScan = h => h.BssEntries.Add(new WifiBssEntry(MonitorHarness.WifiInterfaceId, _homeSsid, _modemBssid, -55, 2412000, h.UtcNow.AddSeconds(1)));
                harness.RunUntil(15);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.IsNull(harness.Status.DownSince);
                Assert.AreEqual(0, harness.PresentCount);
                Assert.IsTrue(harness.ScanCount >= 1);
                Assert.AreEqual(1, harness.Count("PG2001"));
                Assert.AreEqual(DeviceHealth.Working, harness.Status.Devices[0].Health);
                Assert.AreEqual(DeviceSignalKind.Wifi, harness.Status.Devices[0].Signal);
                Assert.AreEqual(DeviceHealth.Unknown, harness.Status.Devices[1].Health);
            }
        }
        [TestMethod]
        public void Tick_StaleWifiCacheEntry_IsRejectedAndDoesNotPreventOutageDetection()
        {
            using (var harness = new MonitorHarness(CreateHomeAndCameraSettings()))
            {
                harness.WifiConnected = true;
                harness.ConnectedSsid = _homeSsid;
                harness.ConnectedBssid = _modemBssid;
                harness.Up.Add(_modemIp);
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.ConnectedSsid = _hotspotSsid;
                harness.ConnectedBssid = _otherBssid;
                harness.OffSubnetAdapters.Add(MonitorHarness.WifiAdapterId);
                harness.Up.Clear();
                harness.BssEntries.Add(new WifiBssEntry(MonitorHarness.WifiInterfaceId, _homeSsid, _modemBssid, -55, 2412000, harness.UtcNow.AddSeconds(-20)));
                harness.RunUntil(15);
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                Assert.AreEqual(DeviceHealth.NoResponse, harness.Status.Devices[0].Health);
                Assert.AreEqual(DeviceHealth.Unknown, harness.Status.Devices[1].Health);
                harness.RunUntil(105);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
                Assert.AreEqual(1, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_SameSsidDifferentBssid_IsRejectedAsEvidence()
        {
            using (var harness = new MonitorHarness(CreateHomeAndCameraSettings()))
            {
                harness.WifiConnected = true;
                harness.ConnectedSsid = _homeSsid;
                harness.ConnectedBssid = _modemBssid;
                harness.Up.Add(_modemIp);
                harness.RunUntil(5);
                harness.ConnectedSsid = _hotspotSsid;
                harness.OffSubnetAdapters.Add(MonitorHarness.WifiAdapterId);
                harness.Up.Clear();
                harness.OnScan = h =>
                {
                    h.BssEntries.Clear();
                    h.BssEntries.Add(new WifiBssEntry(MonitorHarness.WifiInterfaceId, _homeSsid, _otherBssid, -60, 2412000, h.UtcNow.AddSeconds(1)));
                };
                harness.RunUntil(15);
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                Assert.AreEqual(DeviceHealth.NoResponse, harness.Status.Devices[0].Health);
            }
        }
        [TestMethod]
        public void Tick_CableConnectedWithoutDirectCableFlag_IsNotTreatedAsPowerProof()
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[]
                {
                    new PowerDevice("modem", "Modem", true, true, _modemIp, null, false, null, null, false, MonitorHarness.EthernetAdapterId)
                }
            };
            using (var harness = new MonitorHarness(settings))
            {
                harness.EthernetMediaConnected = true;
                harness.Routes[_modemIp] = MonitorHarness.EthernetAdapterId;
                harness.Up.Add(_modemIp);
                harness.RunUntil(5);
                harness.Up.Clear();
                harness.RunUntil(10);
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                Assert.AreEqual(DeviceHealth.NoResponse, harness.Status.Devices.Single().Health);
            }
        }
        [TestMethod]
        public void Tick_ShortOutageThresholdLongerThanFullCheck_WaitsUntilFullCheckCompletesBeforeWarning()
        {
            var settings = new PowerGuardSettings
            {
                OutageSeconds = 10,
                WakeClosedAdapters = true,
                Devices = new[]
                {
                    new PowerDevice("modem", "Modem", true, true, _modemIp, null, true, _homeSsid, null, false, null)
                }
            };
            using (var harness = new MonitorHarness(settings))
            {
                harness.WifiSoftwareOn = false;
                harness.EthernetEnabled = false;
                harness.OnWake = h =>
                {
                    if (h.Elapsed.TotalSeconds < 2)
                    {
                        h.WifiConnected = true;
                        h.ConnectedSsid = _homeSsid;
                        h.Up.Add(_modemIp);
                    }
                };
                harness.RunUntil(8);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                harness.Up.Clear();
                harness.WifiConnected = false;
                harness.ConnectedSsid = string.Empty;
                harness.WifiSoftwareOn = false;
                harness.EthernetEnabled = false;
                harness.OnWake = null;
                harness.RunUntil(70);
                Assert.AreEqual(0, harness.PresentCount);
                Assert.AreEqual(MonitorState.Checking, harness.Status.State);
                harness.RunUntil(75);
                Assert.AreEqual(0, harness.PresentCount);
                Assert.AreEqual(MonitorState.Checking, harness.Status.State);
                harness.RunUntil(76);
                Assert.AreEqual(1, harness.PresentCount);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
                Assert.AreEqual(1, harness.Count("PG2005"));
            }
        }
        [TestMethod]
        public void Tick_WakeClosedAdapters_PersistsBeforeOpeningAndRestoresWhenSignalFoundOrOnStartup()
        {
            var settings = new PowerGuardSettings
            {
                WakeClosedAdapters = true,
                RestoreWokenAdapters = true,
                WakeCheckIntervalSeconds = 60,
                Devices = new[]
                {
                    new PowerDevice("modem", "Modem", true, true, _modemIp, null, true, _homeSsid, null, false, null)
                }
            };
            using (var harness = new MonitorHarness(settings))
            {
                harness.WifiSoftwareOn = false;
                harness.EthernetEnabled = false;
                harness.OnWake = h =>
                {
                    h.WifiConnected = true;
                    h.ConnectedSsid = _homeSsid;
                    h.Up.Add(_modemIp);
                };
                harness.RunUntil(6);
                Assert.IsTrue(harness.Status.Armed);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.IsFalse(harness.WifiSoftwareOn);
                Assert.IsFalse(harness.EthernetEnabled);
                Assert.AreEqual(0, harness.PersistedWoken.Count);
                Assert.AreEqual(1, harness.Count("PG2003"));
                Assert.AreEqual(1, harness.Count("PG2004"));
                Assert.AreEqual("SaveWoken:2", harness.AdapterCalls[0]);
                Assert.IsTrue(harness.AdapterCalls[1].StartsWith("Enable:", StringComparison.Ordinal) || harness.AdapterCalls[1].StartsWith("RadioOn:", StringComparison.Ordinal));
            }
            var leftover = new[] { new WokenAdapterRecord(MonitorHarness.WifiInterfaceId.ToString("D"), WokenTargetKind.WifiRadio) };
            using (var startupHarness = new MonitorHarness(settings, TimeSpan.FromMinutes(1), leftover))
            {
                startupHarness.WifiSoftwareOn = true;
                startupHarness.EthernetMediaConnected = true;
                startupHarness.Up.Add(_modemIp);
                startupHarness.RunUntil(0);
                Assert.IsFalse(startupHarness.WifiSoftwareOn);
                Assert.AreEqual(0, startupHarness.PersistedWoken.Count);
                Assert.AreEqual(1, startupHarness.Count("PG2006"));
            }
        }
        [TestMethod]
        public void Tick_UserAlreadyClosedWokenRadio_DoesNotReToggleAndDoesNotForceHardwareOffRadio()
        {
            var settings = new PowerGuardSettings
            {
                WakeClosedAdapters = true,
                RestoreWokenAdapters = true,
                Devices = new[] { new PowerDevice("modem", "Modem", true, false, null, null, true, _homeSsid, null, false, null) }
            };
            using (var harness = new MonitorHarness(settings))
            {
                harness.WifiHardwareOn = false;
                harness.WifiSoftwareOn = false;
                harness.EthernetEnabled = false;
                harness.RunUntil(10);
                Assert.AreEqual(MonitorState.LocalNetworkOff, harness.Status.State);
                Assert.AreEqual(0, harness.AdapterCalls.Count);
            }
            var leftover = new[] { new WokenAdapterRecord(MonitorHarness.WifiInterfaceId.ToString("D"), WokenTargetKind.WifiRadio) };
            var restoreOnlySettings = new PowerGuardSettings
            {
                WakeClosedAdapters = false,
                RestoreWokenAdapters = true,
                Devices = settings.Devices
            };
            using (var userClosedHarness = new MonitorHarness(restoreOnlySettings, TimeSpan.Zero, leftover))
            {
                userClosedHarness.WifiSoftwareOn = false;
                userClosedHarness.RunUntil(0);
                Assert.AreEqual(0, userClosedHarness.AdapterCalls.Count(x => x.StartsWith("Radio", StringComparison.Ordinal)));
                Assert.AreEqual(0, userClosedHarness.PersistedWoken.Count);
            }
        }
        [TestMethod]
        public void Tick_WiredComputerWithoutWifiLosesTheModem_StillDetectsTheOutage()
        {
            var settings = new PowerGuardSettings { Devices = new[] { new PowerDevice("modem", "Modem", true, true, _modemIp, null, false, null, null, false, null) } };
            using (var harness = new MonitorHarness(settings) { HasWifiHardware = false, WifiAdapterEnabled = false, EthernetMediaConnected = true })
            {
                harness.Up.Add(_modemIp);
                harness.RunUntil(5);
                harness.Up.Clear();
                harness.EthernetMediaConnected = false;
                harness.RunUntil(115);
                Assert.AreEqual(1, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_ChannelIsClosedAndWakingIsNotDueYet_LooksAgainAfterThePollInterval()
        {
            var settings = new PowerGuardSettings { WakeClosedAdapters = true, RestoreWokenAdapters = true, WakeCheckIntervalSeconds = 3600, Devices = new[] { new PowerDevice("modem", "Modem", true, true, _modemIp, null, false, null, null, false, null) } };
            using (var harness = new MonitorHarness(settings) { WifiSoftwareOn = false, EthernetEnabled = false })
            {
                harness.OnWake = h => h.Up.Add(_modemIp);
                harness.RunUntil(20);
                Assert.IsFalse(harness.WifiSoftwareOn);
                harness.OnWake = null;
                harness.Up.Clear();
                harness.WifiSoftwareOn = true;
                harness.RunUntil(140);
                Assert.AreEqual(1, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_OneAdapterCannotBeOpenedDuringAnOutage_StillClosesTheOneThatWasOpened()
        {
            var settings = new PowerGuardSettings { WakeClosedAdapters = true, RestoreWokenAdapters = true, Devices = new[] { new PowerDevice("modem", "Modem", true, true, _modemIp, null, false, null, null, false, null) } };
            using (var harness = new MonitorHarness(settings) { WifiSoftwareOn = false, EthernetEnabled = false })
            {
                harness.FailedAdapters.Add(MonitorHarness.EthernetAdapterId);
                harness.RunUntil(200);
                CollectionAssert.AreEqual(new[] { new WokenAdapterRecord(MonitorHarness.WifiInterfaceId.ToString("D"), WokenTargetKind.WifiRadio) }, harness.PersistedWoken);
                Assert.AreEqual(1, harness.Count("PG2003"));
                harness.Up.Add(_modemIp);
                harness.RunUntil(220);
                Assert.IsFalse(harness.WifiSoftwareOn);
                Assert.AreEqual(1, harness.Count("PG2004"));
            }
        }
        [TestMethod]
        public void Tick_WifiOnlyDevicesAndWindowsDeniesScanning_DoesNotStartAnOutageThatWasNeverMeasured()
        {
            var settings = new PowerGuardSettings { Devices = new[] { new PowerDevice("modem", "Modem", true, false, null, null, true, _homeSsid, null, false, null) } };
            using (var harness = new MonitorHarness(settings) { DenyScanAccess = true })
            {
                harness.RunUntil(600);
                Assert.AreEqual(0, harness.PresentCount);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                Assert.IsTrue(harness.Status.Armed);
            }
        }
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Tick_ScanningIsDeniedAndTheConfirmedConnectionIsLost_StartsAnOutageAlsoAfterAPause(bool paused)
        {
            var settings = new PowerGuardSettings { Devices = new[] { new PowerDevice("modem", "Modem", true, false, null, null, true, _homeSsid, null, false, null) } };
            using (var harness = CreateConnected(settings))
            {
                harness.DenyScanAccess = true;
                harness.RunUntil(5);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                harness.WifiConnected = false;
                harness.RunUntil(110);
                Assert.AreEqual(1, harness.PresentCount);
                if (!paused)
                    return;
                harness.PauseWarning(TimeSpan.FromMinutes(5));
                harness.RunUntil(520);
                Assert.AreEqual(2, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_ScanningIsDeniedAndTheConnectionComesBackWithoutItsName_EndsTheOutageThatWasNeverMeasured()
        {
            var settings = new PowerGuardSettings { Devices = new[] { new PowerDevice("modem", "Modem", true, false, null, null, true, _homeSsid, null, false, null) } };
            using (var harness = CreateConnected(settings))
            {
                harness.DenyScanAccess = true;
                harness.RunUntil(5);
                harness.WifiConnected = false;
                harness.RunUntil(110);
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                harness.WifiConnected = true;
                harness.ConnectedSsid = string.Empty;
                harness.ConnectedBssid = string.Empty;
                harness.RunUntil(300);
                Assert.AreEqual(MonitorState.NotTestable, harness.Status.State);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_ChannelIsClosedDuringTheWarningAndCannotBeOpened_EndsTheWarningWithTheChecks()
        {
            var settings = new PowerGuardSettings { WakeClosedAdapters = true, Devices = new[] { new PowerDevice("modem", "Modem", true, true, _modemIp, null, false, null, null, false, null) } };
            using (var harness = CreateConnected(settings))
            {
                harness.RunUntil(5);
                harness.Up.Clear();
                harness.RunUntil(110);
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                harness.FailWakeOperations = true;
                harness.WifiSoftwareOn = false;
                harness.EthernetEnabled = false;
                harness.RunUntil(600);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(MonitorState.LocalNetworkOff, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_WokenRadioCannotBeClosedAtStartup_IsClosedLater()
        {
            var settings = new PowerGuardSettings { WakeClosedAdapters = true, RestoreWokenAdapters = true, Devices = new[] { new PowerDevice("modem", "Modem", true, true, _modemIp, null, false, null, null, false, null) } };
            using (var harness = new MonitorHarness(settings, TimeSpan.Zero, new[] { new WokenAdapterRecord(MonitorHarness.WifiInterfaceId.ToString("D"), WokenTargetKind.WifiRadio) }) { FailWakeOperations = true })
            {
                harness.Up.Add(_modemIp);
                harness.RunUntil(5);
                Assert.IsTrue(harness.WifiSoftwareOn);
                Assert.AreEqual(1, harness.PersistedWoken.Count);
                harness.FailWakeOperations = false;
                harness.RunUntil(30);
                Assert.IsFalse(harness.WifiSoftwareOn);
                Assert.AreEqual(0, harness.PersistedWoken.Count);
            }
        }
        [TestMethod]
        public void Tick_ComputerMovesToAnotherNetworkAtHome_WaitsWhileTheHomeNetworkIsOnTheAir()
        {
            var settings = new PowerGuardSettings { OtherWifiNames = new[] { _hotspotSsid }, Devices = new[] { new PowerDevice("cam", "Camera", true, true, _cameraIp, null, false, null, null, false, null) } };
            using (var harness = CreateConnected(settings))
            {
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.ConnectedSsid = _hotspotSsid;
                harness.ConnectedBssid = _otherBssid;
                harness.Up.Clear();
                Broadcast(harness, _homeSsid, _hotspotSsid);
                harness.RunUntil(1000);
                Assert.AreEqual(0, harness.PresentCount);
                Assert.IsTrue(harness.Status.Armed);
                Assert.AreEqual(1, harness.TakeEvents().Length);
                Broadcast(harness, _hotspotSsid);
                harness.RunUntil(1130);
                Assert.AreEqual(1, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_OutageWasMeasuredBeforeTheComputerMovedToAnotherNetwork_GoesOnAlthoughTheHomeNetworkIsHeard()
        {
            var settings = new PowerGuardSettings { OtherWifiNames = new[] { _hotspotSsid }, Devices = new[] { new PowerDevice("cam", "Camera", true, true, _cameraIp, null, false, null, null, false, null) } };
            using (var harness = CreateConnected(settings))
            {
                harness.RunUntil(5);
                harness.Up.Clear();
                harness.RunUntil(40);
                harness.ConnectedSsid = _hotspotSsid;
                harness.ConnectedBssid = _otherBssid;
                Broadcast(harness, _homeSsid, _hotspotSsid);
                harness.RunUntil(170);
                Assert.AreEqual(1, harness.PresentCount);
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_WifiLocationAccessDenied_LogsOnceAndMarksStatusWithoutCrashing()
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[] { new PowerDevice("modem", "Modem", true, false, null, null, true, _homeSsid, null, false, null) }
            };
            using (var harness = new MonitorHarness(settings))
            {
                harness.DenyScanAccess = true;
                harness.RunUntil(30);
                Assert.IsTrue(harness.Status.WifiLocationDenied);
                Assert.AreEqual(1, harness.Count("PG2002"));
            }
        }
    }
}