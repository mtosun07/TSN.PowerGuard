using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class DeviceIdentityTests
    {
        private const string _modemIp = "192.168.1.1";
        private const string _cameraIp = "192.168.1.230";
        private const string _modemMac = "AA:BB:CC:DD:EE:00";
        private const string _cameraMac = "10:20:30:40:50:60";
        private const string _otherMac = "20:21:22:23:24:25";
        private const string _homeSsid = "HomeWifi";
        private const string _modemBssid = "AA:BB:CC:DD:EE:01";
        private const string _repeaterSsid = "RepeaterWifi";
        private const string _repeaterBssid = "30:31:32:33:34:35";
        private const string _otherSsid = "PhoneHotspot";
        private const string _otherBssid = "40:41:42:43:44:45";



        private static PowerGuardSettings CreateSettings(params DeviceWifiNetwork[] networks) => new PowerGuardSettings
        {
            Devices = new[]
            {
                new PowerDevice("modem", "Modem", true, true, _modemIp, null, networks.Length > 0, networks, false, null),
                new PowerDevice("cam", "Camera", true, true, _cameraIp, "modem", false, null, false, null)
            }
        };
        private static LearnedDevice Learned(string id, string address, string mac) => new LearnedDevice(id, address, address, new[] { new LearnedHardwareAddress(_modemBssid, _homeSsid, mac) });
        private static MonitorHarness CreateHome(PowerGuardSettings settings)
        {
            var harness = new MonitorHarness(settings, TimeSpan.Zero, null, Learned("modem", _modemIp, _modemMac), Learned("cam", _cameraIp, _cameraMac)) { Gateway = _modemIp };
            Connect(harness, _homeSsid, _modemBssid);
            harness.MacByIp[_modemIp] = _modemMac;
            harness.MacByIp[_cameraIp] = _cameraMac;
            harness.Up.UnionWith(new[] { _modemIp, _cameraIp });
            return harness;
        }
        private static void Connect(MonitorHarness harness, string ssid, string bssid)
        {
            harness.WifiConnected = true;
            harness.ConnectedSsid = ssid;
            harness.ConnectedBssid = bssid;
        }

        [TestMethod]
        public void Tick_DevicesKeepAnswering_LearnsTheirHardwareAddressesAfterSeveralSightings()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                Connect(harness, _homeSsid, _modemBssid);
                harness.MacByIp[_modemIp] = _modemMac;
                harness.Up.Add(_modemIp);
                harness.RunUntil(5);
                Assert.AreEqual(0, harness.Learned.Count);
                harness.RunUntil(25);
                var learned = harness.Learned.Single();
                Assert.AreEqual("modem", learned.DeviceId);
                Assert.AreEqual(_modemMac, learned.HardwareAddresses.Single().Address);
                Assert.AreEqual(_modemBssid, learned.HardwareAddresses.Single().ConnectionId);
            }
        }
        [TestMethod]
        public void Tick_AnotherDeviceTakesTheAddressOfTheCameraDuringAnOutage_IsNotTakenForPower()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.Up.Remove(_modemIp);
                harness.MacByIp[_cameraIp] = _otherMac;
                harness.RunUntil(110);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
                Assert.IsTrue(harness.Status.Devices[1].OtherDeviceAnswers);
                Assert.AreEqual(1, harness.Count("PG2009"));
            }
        }
        [TestMethod]
        public void TrustDevice_DeviceWasReplaced_AcceptsTheNewDeviceAndForgetsTheOldOne()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.MacByIp[_cameraIp] = _otherMac;
                harness.RunUntil(5);
                Assert.AreEqual(DeviceHealth.NoResponse, harness.Status.Devices[1].Health);
                harness.TrustDevice("cam");
                harness.RunUntil(20);
                Assert.AreEqual(DeviceHealth.Working, harness.Status.Devices[1].Health);
                Assert.AreEqual(_otherMac, harness.Learned.Single(x => x.DeviceId == "cam").HardwareAddresses.Single().Address);
            }
        }
        [TestMethod]
        public void Tick_RepeaterReplacesTheHardwareAddresses_CausesNoFalseAlarm()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.RunUntil(5);
                Connect(harness, _repeaterSsid, _repeaterBssid);
                harness.MacByIp[_modemIp] = _repeaterBssid;
                harness.MacByIp[_cameraIp] = _repeaterBssid;
                harness.RunUntil(300);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.IsTrue(harness.Status.Devices.All(x => x.IsUp));
                Assert.IsTrue(harness.Learned.All(x => x.HardwareAddresses.Count == 1));
                Assert.AreEqual(0, harness.Count("PG2007") + harness.Count("PG2009"));
            }
        }
        [TestMethod]
        public void Tick_ModemIsReplacedAtTheGatewayAddress_IsAcceptedAndLearned()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.MacByIp[_modemIp] = _otherMac;
                harness.Up.Remove(_cameraIp);
                harness.RunUntil(60);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.AreEqual(_otherMac, harness.Learned.Single(x => x.DeviceId == "modem").HardwareAddresses.Single().Address);
            }
        }
        [TestMethod]
        public void Tick_CameraGetsANewAddress_IsFoundBySweepAndFollowed()
        {
            const string newIp = "192.168.1.140";
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.Up.Remove(_cameraIp);
                harness.Up.Add(newIp);
                harness.MacByIp.Remove(_cameraIp);
                harness.OnSweep = h => h.MacByIp[newIp] = _cameraMac;
                harness.RunUntil(60);
                var camera = harness.Status.Devices[1];
                Assert.AreEqual(1, harness.SweepCount);
                Assert.AreEqual(DeviceHealth.Working, camera.Health);
                Assert.AreEqual(newIp, camera.Address);
                CollectionAssert.AreEqual(new[] { "PG2008|Camera|" + newIp }, harness.TakeEvents());
                Assert.AreEqual(newIp, harness.Learned.Single(x => x.DeviceId == "cam").CurrentAddress);
            }
        }
        [TestMethod]
        public void Tick_HardwareAddressIsSeenAtSeveralAddresses_DoesNotMoveTheDevice()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.Up.Remove(_cameraIp);
                harness.MacByIp.Remove(_cameraIp);
                harness.MacByIp["192.168.1.140"] = _cameraMac;
                harness.MacByIp["192.168.1.141"] = _cameraMac;
                harness.Up.UnionWith(new[] { "192.168.1.140", "192.168.1.141" });
                harness.RunUntil(60);
                Assert.AreEqual(DeviceHealth.NoResponse, harness.Status.Devices[1].Health);
                Assert.AreEqual(_cameraIp, harness.Status.Devices[1].Address);
            }
        }
        [TestMethod]
        public void Tick_CameraStaysUnreachable_SearchesLessAndLessOften()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.Up.Remove(_cameraIp);
                harness.RunUntil(4 * 3600);
                Assert.IsTrue(harness.SweepCount >= 4 && harness.SweepCount <= 7);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_HotspotUsesTheAddressOfTheModem_DoesNotHideTheOutage()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                harness.RunUntil(5);
                Connect(harness, _otherSsid, _otherBssid);
                harness.MacByIp.Clear();
                harness.MacByIp[_modemIp] = _otherMac;
                harness.Up.Remove(_cameraIp);
                harness.RunUntil(110);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
                Assert.IsTrue(harness.Status.Devices.All(x => x.Health == DeviceHealth.Unknown));
            }
        }
        [TestMethod]
        public void Tick_NetworkIsMarkedAsNotHome_IgnoresAnswersOfUnknownDevicesThere()
        {
            var settings = CreateSettings();
            settings.OtherWifiNames = new[] { _otherSsid };
            using (var harness = CreateHome(settings))
            {
                harness.RunUntil(5);
                Connect(harness, _otherSsid, _otherBssid);
                harness.MacByIp[_modemIp] = _otherMac;
                harness.MacByIp[_cameraIp] = "50:51:52:53:54:55";
                harness.RunUntil(110);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_ConnectedToTheOtherBandOfTheModem_ChecksEveryDeviceThere()
        {
            using (var harness = CreateHome(CreateSettings(new DeviceWifiNetwork(_homeSsid, null))))
            {
                Connect(harness, _homeSsid + "_5G", "AA:BB:CC:DD:EE:05");
                harness.RunUntil(5);
                Assert.IsTrue(harness.Status.Devices.All(x => x.Health == DeviceHealth.Working));
                Assert.AreEqual(_homeSsid + "_5G", harness.Status.UnassignedWifiName);
                Assert.AreEqual("modem", harness.Status.SuggestedDeviceId);
            }
        }
        [TestMethod]
        public void Tick_StartedOnAnUnknownNetworkWhereNothingResponds_WaitsInsteadOfShuttingDown()
        {
            using (var harness = CreateHome(CreateSettings()))
            {
                Connect(harness, _otherSsid, _otherBssid);
                harness.Up.Clear();
                harness.RunUntil(3600);
                Assert.AreEqual(MonitorState.UnknownNetwork, harness.Status.State);
                Assert.AreEqual(_otherSsid, harness.Status.StateArgument);
                Assert.AreEqual(0, harness.PresentCount);
                Assert.AreEqual(1, harness.Count("PG2010"));
                Connect(harness, _homeSsid, _modemBssid);
                harness.RunUntil(3800);
                Assert.AreEqual(1, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_ScanIsDeferredWhileConnecting_DoesNotStartAnOutage()
        {
            using (var harness = CreateHome(CreateSettings(new DeviceWifiNetwork(_homeSsid, _modemBssid))))
            {
                harness.RunUntil(5);
                harness.TakeEvents();
                harness.WifiConnected = false;
                harness.Up.Clear();
                harness.DeferScan = true;
                harness.RunUntil(18);
                Assert.IsNull(harness.Status.DownSince);
                harness.DeferScan = false;
                harness.OnScan = h => h.BssEntries.Add(new WifiBssEntry(MonitorHarness.WifiInterfaceId, _homeSsid, _modemBssid, -55, 2412000, h.UtcNow.AddSeconds(1)));
                harness.RunUntil(40);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.AreEqual(0, harness.Count("PG2007"));
            }
        }
        [TestMethod]
        public void ApplySettings_AddressOfTheDeviceIsChanged_ForgetsWhatWasLearned()
        {
            var settings = CreateSettings();
            using (var harness = CreateHome(settings))
            {
                harness.RunUntil(5);
                settings.Devices = new[] { settings.Devices[0], new PowerDevice("cam", "Camera", true, true, "192.168.1.77", "modem", false, null, false, null) };
                harness.ApplySettings(settings);
                Assert.AreEqual("modem", harness.Learned.Single().DeviceId);
                Assert.AreEqual("192.168.1.77", harness.Status.Devices[1].Address);
            }
        }
    }
}