# TSN PowerGuard

Safe automatic shutdown for Windows computers on a basic UPS that has no data connection.

Many low-cost UPS units keep a computer running during a power cut but cannot tell Windows that mains power is gone, so the computer keeps running until the battery is empty and then loses power abruptly. TSN PowerGuard detects the outage indirectly over the local network and shuts the computer down cleanly while the battery still has charge.

**Terms of use and privacy:** see [TERMS.md](TERMS.md) ([Türkçe](TERMS.tr.md)). The program collects no personal data and sends none anywhere; see [Privacy](#privacy).

## How it works

The network devices that the computer connects through (such as the modem/router, a repeater or access point, or a wired camera) are plugged into mains power, **not** into the UPS. When the power goes out, these devices switch off while the computer keeps running on the UPS.

PowerGuard runs two independent watchers:

- **Power watcher:** watches the devices in **My Devices** (`Ping`, fresh Wi-Fi broadcasts with optional BSSID matching, and user-confirmed directly connected Ethernet cables) without ever switching networks. **Any single positive signal from any watched device confirms mains power is on.**
- **Internet watcher:** checks configured external IP addresses across the priority-ordered **My Networks** list (Wi-Fi profiles and wired Ethernet connections). By default it notifies only when internet access fails; optionally it tries networks in priority order and stays on the first one with working internet.

| Situation | Meaning | Action |
|---|---|---|
| At least one watched device responds (network, fresh Wi-Fi or direct cable) | Mains power is on | None |
| Computer switched to another Wi-Fi network; a watched device's Wi-Fi broadcast is still seen | Mains power is on | None, logged once (`PG2001`); dependent devices marked "currently unknown" |
| No power signal after a full check (`OutageSeconds`, default `90 s`) | Power outage suspected | Warning window (`WarningSeconds`, default `60 s`) and safe shutdown |
| Internet check fails (when enabled) | Internet access lost | Notify only (default) or try next network in **My Networks** (`1 / 5 / 15 min` backoff if none works) |

With the default **Balanced** settings (`90 s` wait / `60 s` countdown):

1. Fast signals (directly connected Ethernet cables marked as direct and local network replies) are checked first without switching networks. If none confirms power, a live Wi-Fi scan runs (only recent access point broadcasts are accepted, and devices sharing an SSID can be separated by BSSID).
2. If still no signal is found and the optional **Temporarily turn on closed connections** setting is on, disabled physical adapters or software-off Wi-Fi radios are opened briefly and restored afterwards (without turning off Airplane Mode on Windows 8.1 and later).
3. At least one full check must finish, and no signal is seen for **90 seconds** → a full-screen warning appears in the signed-in user's session, with short beeps at normal volume.
4. The warning lasts **60 seconds**. During this time the user can:
   - **report a false alarm:** the warning and the shutdown are paused for a chosen number of minutes. The devices are still watched. A pause ends when its time is up or when the computer restarts, whichever comes first; the outage count then starts from zero;
   - **choose "I will shut down myself":** the countdown and the beeps stop and the warning becomes a small window in the bottom-right corner of the screen, so that open work can be saved first. The computer is not shut down automatically. The small window can be moved and minimized, and it closes by itself when the power returns. If it is closed by the user and the outage is still going on **2 minutes** later, the full warning with its countdown is shown again;
   - **shut the computer down at once.**
5. If any watched device gives a positive signal during the warning, the shutdown is cancelled.
6. Otherwise the computer shuts down cleanly. By default, programs that block the shutdown are closed by force, so that the shutdown cannot stall while the battery runs down.

**Shutdown at the UPS limit (optional, off by default):** after "I will shut down myself", the computer can still be shut down shortly before the UPS runtime is used up. A final warning with a countdown is shown first. It can be stopped; the UPS limit is then no longer applied during that outage.

**Internet watcher and "On backup network":** when **Switch to next network when internet drops** is turned on, PowerGuard tries networks with signal in **My Networks** from top to bottom (for wired Ethernet connections, by temporarily raising IPv4 interface priority and restoring it automatically). Once internet works, PowerGuard **never returns automatically** to an earlier network when that network recovers, and never leaves a working network selected by the user. When internet runs on a non-first entry in **My Networks**, the window and notification area icon indicate **On backup network**. Internet reachability does not confirm mains power, and network switching never delays power checks.

**Wi-Fi profiles:** PowerGuard never changes the Wi-Fi profiles saved in Windows; it only asks Windows to connect with one of them. It does not depend on the "Connect automatically" option of a profile.

**Local network check:** when no local network signal is usable (every relevant adapter is disabled or Wi-Fi radio is off), checks are suspended (`LocalNetworkOff`) unless the optional **Wake closed adapters** setting is turned on, or **Test mode** is enabled. Hardware radio switches cannot be overridden by software.

**Startup protection:** after power returns, the computer may start before the modem. Protection therefore becomes active only when a device confirms power for the first time, or after a startup delay (default `120 s`), whichever comes first. This prevents a shutdown loop and still covers a second outage shortly after startup. The same rule applies when the local network is turned on again and when the computer resumes from sleep.

## Supported setups

| Setup | How to configure | Behaviour |
|---|---|---|
| Modem only (Wi-Fi or Ethernet) | One device in **My Devices** | Works; a modem restart can cause a false alarm (a notice is shown) |
| Modem + repeater with its own or shared Wi-Fi network | Add both devices (use BSSID if they share the same SSID) | Either network reply or fresh Wi-Fi broadcast confirms mains power without switching networks |
| Modem + wired device connected directly to the PC | Mark **Directly connected to this PC by cable** only when no UPS-backed switch sits in between | Link signal confirms power immediately without pinging |
| Dependent devices (for example a camera powered or routed through the modem) | Set **Connected through** to the parent device | When the computer is on another network and the modem confirms power only over Wi-Fi, dependent devices appear as "currently unknown" rather than false failures |
| Two internet connections (Wi-Fi + Wi-Fi, Wi-Fi + Ethernet, or two Ethernet) | Add both in priority order under **My Networks** | Optionally switches to the backup with working internet and shows **On backup network** without interrupting power monitoring |

**Modem or repeater on the UPS:** a watched device must turn off when the power goes out. If the modem or repeater is plugged into the UPS, it keeps working during an outage and the outage is never detected; do not add such a device. A battery-powered device (such as a phone sharing its connection) can also hide an outage, even if the modem is not on the list. The setup wizard, **My Devices** and **Add device** show the same warning.
 backup device or internet link is only useful during a power cut if it keeps working while the primary is off: it must be powered separately (not from a modem's USB port) and not plugged into the UPS.

**Which IP address to enter for a device:**

- **Repeater or access point:** the address that the primary modem gave it, as shown in the DHCP client list of the modem, not the address on its setup label. Reserve the address on the modem (DHCP reservation), or set a fixed address on the device itself.
- **Separate modem with its own network:** its own LAN address. Its network must use a different address range from the primary (for example `192.168.0.x` and `192.168.1.x`). While the computer is on the other network, network replies on the unreached subnet cannot confirm power; fresh Wi-Fi broadcasts can still confirm it.

## Features

- A Windows service under the LocalSystem account does all the watching and the shutdown: no sign-in is needed for protection, and the service is restarted automatically if it fails.
- Independent **Power watcher** and **Internet watcher** loops that can each be turned on, paused or turned off separately, plus one-click master controls to pause or turn off both.
- Multi-signal power detection per device (`Ping`, fresh Wi-Fi broadcast with BSSID support, and user-confirmed direct cable) plus optional temporary waking of closed adapters with crash recovery.
- An application in the notification area of every signed-in user shows the state with distinct icon shapes and hosts the manager window and the warnings. When the computer is on a backup internet network, both the window and tray icon show **On backup network**.
- Guided 3-step first-run setup wizard with live **Try now** checks.
- Manager window with six tabs (**Home**, **My Devices**, **My Networks**, **History**, **Settings** with collapsible **Advanced**, and **About** with versions, license, terms, privacy and a manually triggered GitHub Releases update checker with SHA-256 verification).
- Event log with a fixed ID for every event type (`PG1001`–`PG2201`), test mode, lossless 1.0 settings migration (`config.v1.bak.json`), and instant configuration reloads.
- Multilingual user interface (English and Turkish included). The language follows the system language when a language file exists for it, otherwise English.
- Written in C# for .NET Framework 4.8 (WPF) with Windows Native Wifi, IP Helper, SetupAPI, and Radio Management APIs: no third-party runtime libraries. Network traffic is limited to the local network (pings, Wi-Fi scans and device name lookups), configured external IP address probes while the internet watcher is enabled, and optional HTTPS requests to GitHub Releases only when the user manually clicks **Check for updates**; see [Privacy](#privacy).

## Requirements

- Windows 7 SP1, Windows 8.1, Windows 10 or Windows 11, 32-bit or 64-bit. Windows 8.0 is not supported, because .NET Framework 4.8 is not available for it.
- .NET Framework 4.8. It is part of Windows 10 (version 1903 and later) and Windows 11; on older systems the setup offers to open the download page.
- Administrator rights for installation.
- A UPS that keeps the computer running for at least a few minutes.
- The connection points and witnesses must **not** be powered by the UPS. If they are, the outage rule can never be met and no shutdown will happen.
- For Wi-Fi switch-over: a Wi-Fi adapter and a saved Wi-Fi profile for each Wi-Fi connection point (connect to each network once in Windows).

## Installation

1. Download `TSN.PowerGuard-<version>-Setup.exe` from the [latest release](../../releases/latest).
2. Run it and follow the steps. The setup is available in English and Turkish.

**"Windows protected your PC":** the setup file is not code-signed, so Microsoft Defender SmartScreen does not know its publisher and may show this notice before the setup starts. To continue, select **More info** and then **Run anyway**.

**Verifying the download:** every release page lists the SHA-256 hash of its setup file. The following command prints the hash of the downloaded file, which must be the same:

```powershell
Get-FileHash .\TSN.PowerGuard-*-Setup.exe -Algorithm SHA256
```

The setup:

- copies the program to `%ProgramFiles%\TSN PowerGuard`,
- creates `%ProgramData%\TSN.PowerGuard` for settings and logs,
- registers and starts the **TSN PowerGuard** service (automatic start, LocalSystem account, restarted after a failure),
- starts the application in the notification area at every sign-in,
- adds a **TSN PowerGuard** shortcut to the Start menu and, if selected, to the desktop.

On first start, the default gateway is pre-populated and the 3-step setup wizard helps select mains-powered devices and internet networks without typing. Version 1.0 `config.json` files are backed up to `config.v1.bak.json` and migrated without data loss. Running a newer setup updates the program files and keeps existing settings.

## First steps

1. Connect once in Windows to every Wi-Fi network you want to include under **My Networks**, so Windows saves a profile for each.
2. Give pinged devices a fixed IP address (DHCP reservation on the router), or enable **Check Wi-Fi broadcast** on routers/repeaters so mains power is still confirmed when the computer switches to another network.
3. Open **TSN PowerGuard** from the Start menu or from its icon in the notification area and walk through the setup wizard (or review **Home** → **My Devices** / **My Networks** / **Settings**).
4. In **Settings**, turn on **Test mode** and enter your UPS battery runtime in minutes.
5. On **Home**, select **Test the warning window**.
6. Under **My Devices**, select each device and click **Test now**. Confirm that turning off a monitored device in **Test mode** shows the outage warning after a full check completes without shutting down.
7. When everything behaves as expected, turn off **Test mode** and save.

A final check with real power: unplug the UPS from the wall and confirm that the computer shuts down within the expected time.

**Remote desktop:** switching networks drops remote desktop connections for a few seconds until the new network connects.

## Witness and dependent devices

Every mains-powered device belongs under **My Devices**. Any positive signal confirms power is on.

- **Fixed address:** give pinged devices a fixed IP address (DHCP reservation on the router). Otherwise their address may change and they will stop responding.
- **Connected through:** if a device (for example an IP camera) is plugged into or powered through the modem, select that modem in **Connected through**. That way it is not counted as an independent backup when the modem cannot be reached.
- **Direct wired cable:** only select **Directly connected to this PC by cable** if the Ethernet cable goes straight to that mains-powered device with no UPS-backed switch in between.
- **Battery-powered or sleeping devices:** devices with their own battery or sleep mode stay reachable or drop inconsistently and should not be selected.

## Settings

| Setting | Key | Default | Description |
|---|---|---|---|
| Language | `Language` | Automatic | Interface and log language |
| Setup wizard done | `WizardCompleted` | Off | Marks whether initial setup has been completed |
| Power watcher on | `PowerWatcherEnabled` | On | Turns power outage detection and automatic shutdown on or off |
| Internet watcher on | `InternetWatcherEnabled` | On | Watches external internet connectivity independently |
| Switch on internet loss | `InternetSwitchEnabled` | Off | When off, notifies only; when on, tries networks in **My Networks** in order |
| Test mode | `TestMode` | Off | Runs all checks and warnings without shutting the computer down |
| Timing preset | `TimingPreset` | Balanced | `Fast` (45/30 s), `Balanced` (90/60 s), `Cautious` (150/60 s), or `Custom` |
| Wait before warning | `OutageSeconds` | 90 s | Wait with no power signal (after a full check completes) before warning |
| Warning countdown | `WarningSeconds` | 60 s | Countdown from the warning to shutdown |
| Polling interval | `PollSeconds` | 10 s | How often devices and internet connectivity are checked |
| Ping timeout | `PingTimeoutMs` | 1000 ms | Longest wait for one ICMP reply |
| Wake closed adapters | `WakeClosedAdapters` | Off | Temporarily opens off Wi-Fi radios or disabled adapters when no signal is found |
| Restore woken adapters | `RestoreWokenAdapters` | On | Returns temporarily opened connections to their off state once done |
| Wake check interval | `WakeCheckIntervalSeconds` | 60 s | Interval for waking closed connections when no signal is present |
| Force programs to close | `ForceCloseApplications` | On | Forces blocking programs to close during shutdown |
| Reminder after closing | `ManualReminderSeconds` | 120 s | Delay before repeating full warning if the small window was closed |
| Shut down at the UPS limit | `ForceShutdownAtUpsLimit` | Off | Forces shutdown near the end of UPS runtime after "I will shut down myself" |
| UPS limit margin | `UpsLimitMarginSeconds` | 60 s | Seconds before the UPS runtime expires when the limit shutdown runs |
| Connection timeout | `ConnectTimeoutSeconds` | 20 s | Longest wait when switching to a Wi-Fi network in **My Networks** |
| Startup delay | `ArmAfterSeconds` | 120 s | Longest wait after startup, resume, or adapter enable before arming |
| UPS runtime | `UpsRuntimeSeconds` | 300 s | UPS runtime (edited in minutes in Settings) |
| Default pause | `DefaultSuppressMinutes` | 60 min | Default pause duration |
| Warning sound | `BeepEnabled` | On | Short beeps during the outage warning |
| Beep interval | `BeepIntervalSeconds` | 5 s | Time between warning beeps |
| Log size limit | `LogMaxKB` | 1024 KB | Maximum `log.txt` size before rotating to `log.old.txt` |
| Watched devices | `Devices` | Default gateway | Devices watched for mains power (`Ping`, `Wifi` + `Bssid`, `DirectCable`, `ConnectedToDeviceId`) |
| Monitored networks | `Networks` | None | Priority-ordered Wi-Fi profiles and wired Ethernet adapters for the internet watcher |
| External check addresses | `InternetProbeAddresses` | `1.1.1.1`, `8.8.8.8`, `9.9.9.9` | External IP addresses pinged by the internet watcher |
| Home Wi-Fi networks | `HomeWifiNames` | None | Wi-Fi networks confirmed as reaching the home network although no watched device broadcasts them |
| Other Wi-Fi networks | `OtherWifiNames` | None | Wi-Fi networks declared as not belonging to the home network (for example a phone sharing its connection) |

Settings are stored in `%ProgramData%\TSN.PowerGuard\config.json` (version 2 schema). When a 1.0 file is loaded, it is backed up to `config.v1.bak.json` and migrated automatically. Settings are applied within one check interval without restarting the service.

## Event log

Every event has a fixed ID. Each line of `log.txt` holds four tab-separated fields:

```
<local time>  <event id>  <values as a JSON array>  <description>
```

The description is written in the language selected at that moment, so the file can be read on its own. The Log tab reads only the time, the ID and the values, and rebuilds the description in the currently selected language.

| ID | Event |
|---|---|
| PG1001 | Watcher started |
| PG1002 | Protection armed after a device responded |
| PG1003 | Protection armed after the startup delay |
| PG1004 | No connection point configured |
| PG1005 | Only one connection point configured |
| PG1010 | Devices responding again after an outage |
| PG1011 | Connecting to a Wi-Fi connection point |
| PG1012 | Connected to a Wi-Fi connection point |
| PG1013 | Could not connect to a Wi-Fi connection point |
| PG1014 | Primary not responding, a backup connection point is |
| PG1015 | Primary responding again |
| PG1016 | No connection point responding, a witness is |
| PG1017 | Returning to the primary |
| PG1018 | Returned to the primary |
| PG1019 | Return to the primary failed |
| PG1020 | Local network turned off |
| PG1021 | Local network turned on again |
| PG1022 | Wi-Fi connection point not in range |
| PG1030 | No device responding |
| PG1031 | Outage threshold reached, warning shown |
| PG1032 | Warning window could not be opened |
| PG1033 | False alarm reported, warning and shutdown paused |
| PG1034 | Protection turned off during the warning |
| PG1035 | Device responded during the warning |
| PG1036 | Test mode, no shutdown |
| PG1037 | Shutting down |
| PG1038 | "I will shut down myself" chosen; countdown stopped |
| PG1039 | Time of the shutdown at the UPS limit |
| PG1040 | Outage still going on; full warning shown again |
| PG1041 | UPS limit reached |
| PG1042 | Small warning window closed |
| PG1043 | UPS limit near; final warning shown |
| PG1044 | Final warning stopped by the user |
| PG1045 | Watcher stopped |
| PG1046 | Settings saved |
| PG1047 | Computer resumed from sleep |
| PG1048 | Shutdown could not be started |
| PG1049 | Shutdown requested by the user |
| PG2001 | Mains power confirmed via Wi-Fi broadcast while network probing was unavailable |
| PG2002 | Wi-Fi scan access denied by Windows location permissions |
| PG2003 | Temporarily turning on closed connection(s) to check for power signals |
| PG2004 | Temporarily opened connection(s) restored to their off state |
| PG2005 | Temporarily opened connection(s) kept open during outage suspicion |
| PG2006 | Connection(s) left open from a previous run restored on startup |
| PG2007 | No watched device is responding |
| PG2008 | A device was found at a new address; the address is updated |
| PG2009 | Another device answers at the address of a watched device; the answer is not counted |
| PG2010 | Connected to a network not known to be the home network; protection waits for a watched device |
| PG2101 | Internet access lost |
| PG2102 | Internet access restored |
| PG2103 | Trying next network in priority list |
| PG2104 | Switched to a network with internet access |
| PG2105 | Network connected but has no internet access |
| PG2106 | No configured network has internet access; backing off |
| PG2107 | Internet watcher paused |
| PG2108 | Temporary wired network priority restored |
| PG2201 | Settings from version 1.0 backed up and migrated to version 2.0 |

## Files

| Path | Content |
|---|---|
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.Service.exe` | The service |
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.exe` | The application (notification area icon, manager window, warnings) |
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.Core.dll` | Shared library |
| `%ProgramFiles%\TSN PowerGuard\lang\` | Language files |
| `%ProgramFiles%\TSN PowerGuard\LICENSE.txt`, `TERMS.txt`, `TERMS.tr.txt` | License and terms of use |
| `%ProgramData%\TSN.PowerGuard\config.json` | Settings (version 2 schema; `config.v1.bak.json` backup if migrated) |
| `%ProgramData%\TSN.PowerGuard\log.txt`, `log.old.txt` | Event log (local time, `yyyy-MM-dd HH:mm:ss`) |
| `%ProgramData%\TSN.PowerGuard\devices.json` | Learned device identities (hardware address and current IP address), written only by the service |
| `%ProgramData%\TSN.PowerGuard\state.json` | Active pauses, temporary woken adapter state, and wired metric override state |

The data folder can be read by every user and written only by the system and by administrators. The application talks to the service over a local named pipe that cannot be reached from the network. Every signed-in user can pause the checks, answer a warning and change the settings through the application.

All times are local system time. The manager shows dates and times in the system's regional format.

## Languages

Language files are in `src\TSN.PowerGuard.Core\lang` (installed to `%ProgramFiles%\TSN PowerGuard\lang`). Each file is a flat JSON object that maps keys to text, and the file name is the language code.

- **Automatic selection:** the full culture name (for example `pt-BR.json`) is tried first, then the two-letter code (`pt.json`), then English.
- **Fallback:** missing keys fall back to English.
- **Adding a language:** copy `en.json` to `<code>.json`, translate the values (not the keys), set `_language` to the language's own name, and save the file as UTF-8. The new language can be selected in Settings after the service and the application have been restarted. Event descriptions are under the `event.PG####` keys.

Key lookups and language-code comparisons are ordinal and culture-independent, so culture-specific casing rules (such as the Turkish dotted and dotless I) cannot affect them.

## Uninstall

Use **Apps** (or **Programs and Features**) in Windows, and choose **TSN PowerGuard**. This stops and removes the service, the automatic start, the program folder and the shortcuts. The uninstaller asks whether the settings and the event log are to be removed as well; they are kept by default.

## Building from source

Requirements: Visual Studio 2022 or the .NET SDK with the .NET Framework 4.8 targeting pack, and Inno Setup 6 for the setup file.

```
dotnet build TSN.PowerGuard.sln -c Release
dotnet test TSN.PowerGuard.sln -c Release
iscc installer\TSN.PowerGuard.iss
```

| Project | Content |
|---|---|
| `src/TSN.PowerGuard.Core` | Settings, localization, event log, network probing, the outage decision engine and the pipe protocol |
| `src/TSN.PowerGuard.Service` | The Windows service |
| `src/TSN.PowerGuard` | The WPF application |
| `tests/TSN.PowerGuard.Core.Tests` | Unit tests (MSTest) |
| `installer` | Setup script |

For development, the service can be run in a console window with `TSN.PowerGuard.Service.exe --console`.

## Limitations

- **Windows 7 and 8.1:** the program uses only interfaces that exist since Windows 7, but it has not been run on Windows 7 or Windows 8.1. Compatibility with these systems rests on code review.
- **Signed-out sessions:** if no user is signed in, the warning window cannot be shown; the shutdown still happens.
- **Locked screen:** if the screen is locked, the window stays behind the lock screen; the beeps can still be heard.
- **Short outages:** if power returns after the computer has shut down but before the UPS battery runs out, the computer stays off, because its power supply never lost power. The BIOS "restore on AC power loss" option does not help in this case. A scheduled BIOS wake-up (RTC alarm) can be used instead.
- **Wired connections:** an unplugged network cable cannot be told apart from a switch or modem that has lost power; both look like a disconnected cable to Windows. An Ethernet cable should only be marked as direct cable evidence when there is no UPS-powered switch between the device and the computer.
- **Same network name:** devices sharing the same Wi-Fi SSID can be distinguished by setting the optional **BSSID** field in **My Devices**. When BSSID is left empty, any transmitter broadcasting that SSID counts.
- **Windows 11 location permissions:** newer Windows 11 builds may require location access for Wi-Fi BSS queries depending on system policy; if denied, PowerGuard logs `PG2002` and relies on network replies and direct cable signals instead.
- **Startup delay trade-off:** a shorter startup delay increases the risk that a computer which starts before the modem shuts itself down again. A longer delay increases the risk that protection is not yet active when a second outage follows soon after startup.

## Privacy
 PowerGuard does not collect personal data and does not send personal data or usage information to the developer or anyone else. There is no account, telemetry or advertising, and the developer runs no server for it. Settings and logs are kept only on this computer (`%ProgramData%\TSN.PowerGuard`). The program makes these connections:

- **Local network:** pings and Wi-Fi scans of the selected devices. To find a device's name, queries are sent to the devices themselves (mDNS, UPnP) and a name query is sent to the modem. Whether the modem passes that query on to its own DNS server is outside the program's control.
- **Internet check:** when on, pings to `1.1.1.1`, `8.8.8.8` and `9.9.9.9` (changeable in Settings). They carry no user data; the receiving servers see only the public IP address of the connection.
- **Updates:** only when **Check for updates** is clicked, a request is sent to GitHub; it includes the program name and version. GitHub's own privacy terms apply to that request.

## License

[MIT](LICENSE). Copyright (c) 2026 Mustafa Tosun.
 [terms of use](TERMS.md) ([Türkçe](TERMS.tr.md)) explain how the program is offered and list known risks. They do not limit any right that the license grants; if they conflict, the [LICENSE](LICENSE) file prevails.
