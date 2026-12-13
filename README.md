# TSN PowerGuard

Safe automatic shutdown for Windows computers on a basic UPS that has no data connection.

Many low-cost UPS units keep a computer running during a power cut but cannot tell Windows that mains power is gone, so the computer keeps running until the battery is empty and then loses power abruptly. TSN PowerGuard detects the outage indirectly over the local network and shuts the computer down cleanly while the battery still has charge.

## How it works

The network devices that the computer connects through (the modem/router and, optionally, a repeater or access point) are plugged into mains power, **not** into the UPS. When the power goes out, these devices switch off while the computer keeps running on the UPS. PowerGuard pings them at a fixed interval.

Two kinds of devices are monitored:

- **Connection points:** modems, routers, repeaters and access points that the computer connects to the network through, in priority order. The first one is the **primary**. A connection point can be reached over **Wi-Fi** (PowerGuard can switch to it with a saved Wi-Fi profile), over **Ethernet**, or **automatically** (Windows manages the connection; PowerGuard only pings it).
- **Witness devices (optional):** other mains-powered devices such as a camera or a smart plug. They are only pinged.

The rule is simple: **while any connection point or witness responds, mains power is assumed to be on.**

| Situation | Meaning | Action |
|---|---|---|
| The primary connection point responds | Power is on | None |
| The primary does not respond, a backup connection point does | Power is on; the primary is restarting or faulty | None, logged once |
| No connection point responds, a witness does | Power is on | None, logged once |
| Nothing responds | The computer may be cut off, or the power is out | Wi-Fi switch-over, then warning and safe shutdown |

With the default settings:

1. Nothing responds for **15 seconds** → the Wi-Fi connection points that are in range are tried in order (switch-over). If one connects and responds, power is on and nothing else happens. While the outage lasts, the switch-over is repeated every minute.
2. Still nothing responds for **90 seconds** → a full-screen warning appears in the signed-in user's session, with short beeps at normal volume.
3. The warning lasts **60 seconds**. During this time the user can:
   - **report a false alarm:** the warning and the shutdown are paused for a chosen number of minutes. The connection points are still monitored, and switching between them goes on. A pause ends when its time is up or when the computer restarts, whichever comes first; the outage count then starts from zero;
   - **choose "I will shut down myself":** the countdown and the beeps stop and the warning becomes a small window in the bottom-right corner of the screen, so that open work can be saved first. The computer is not shut down automatically. The small window can be moved and minimized, and it closes by itself when the power returns. If it is closed by the user and the outage is still going on **2 minutes** later, the full warning with its countdown is shown again;
   - **shut the computer down at once.**
4. If any device responds during the warning, the shutdown is cancelled.
5. Otherwise the computer shuts down, about 2.5 minutes after the outage started. By default, programs that block the shutdown are closed by force, so that the shutdown cannot stall while the battery runs down.

**Shutdown at the UPS limit (optional, off by default):** after "I will shut down myself", the computer can still be shut down shortly before the UPS runtime is used up. A final warning with a countdown is shown first. It can be stopped; the UPS limit is then no longer applied during that outage.

**Why switch-over matters:** when the computer is connected to the modem's Wi-Fi and the modem loses power, the computer is cut off from the whole network. A repeater that is still powered cannot be reached until the computer connects to the repeater's own Wi-Fi network. PowerGuard makes that connection itself. If the repeater responds, the modem has only restarted or failed, and no shutdown happens.

**Return to the primary:** while the computer is on a backup Wi-Fi connection point, PowerGuard watches for the primary's Wi-Fi network. When it has been in range for **60 seconds** without interruption, PowerGuard connects to it again. The delay prevents constant switching when the power flickers. If the return fails, the computer goes back to the backup and the return is tried again 10 minutes later. This can be turned off.

**Wi-Fi profiles:** PowerGuard never changes the Wi-Fi profiles saved in Windows; it only asks Windows to connect with one of them. It does not depend on the "Connect automatically" option of a profile.

**Local network check:** the computer's own connection is checked before the devices are pinged. If every network adapter used to reach the connection points has been disabled, or is a Wi-Fi adapter whose radio has been turned off (Wi-Fi switch or airplane mode), this is treated as a deliberate action by the user and not as a power outage: the checks are suspended until the connection is turned on again. A Wi-Fi adapter that is on but no longer connected to a network still counts, because that is exactly what happens when the access point loses power. The check is skipped in test mode, so turning Wi-Fi off can be used to simulate an outage.

**Startup protection:** after power returns, the computer may start before the modem. Protection therefore becomes active only when a device responds for the first time, or after a startup delay (default 120 seconds), whichever comes first. This prevents a shutdown loop and still covers a second outage shortly after startup. The same rule applies when the local network is turned on again and when the computer resumes from sleep.

## Supported setups

| Setup | How to configure | Behaviour |
|---|---|---|
| Modem only (Wi-Fi or Ethernet) | One connection point | Works; a modem restart can cause a false alarm (a notice is shown on the Status tab) |
| Modem + repeater with its own Wi-Fi network | Two Wi-Fi connection points, each with its saved profile | Switch-over to the repeater when the modem is off; return to the modem later |
| Modem + access point on another cable | Connection points with "Ethernet" or "Automatic" | Pinged; Windows manages the connection |
| Computer on Ethernet, separate Wi-Fi access point | Ethernet modem first, Wi-Fi access point second | If the modem stops responding, the computer connects to the access point over Wi-Fi |
| Repeater with the same network name as the modem | One Wi-Fi connection point for the shared network name plus the repeater as "Automatic" | Windows roams between them; PowerGuard only pings |
| Any of the above + witnesses | Add witness devices | More protection against false alarms |

A backup connection point is only useful if it keeps working while the primary is off: it must be powered separately (not from the modem's USB port), and it must keep broadcasting its own Wi-Fi network without the modem.

**Which IP address to enter for a connection point:**

- **Repeater or access point:** the address that the primary modem gave it, as shown in the DHCP client list of the modem, not the address on its label (that address is only for the first setup). Reserve the address on the modem (DHCP reservation), or set a fixed address on the device itself.
- **Separate modem with its own network:** its own LAN address. Its network must use a different address range from the primary (for example `192.168.0.x` and `192.168.1.x`). While the computer is on the other network, this modem cannot be reached and appears as "not responding", which is expected; it is pinged after the computer has switched to it. While on the backup network, the computer has a different IP address, and witnesses on the primary network cannot be reached.

## Features

- A Windows service under the LocalSystem account does all the watching and the shutdown: no sign-in is needed for protection, and the service is restarted automatically if it fails.
- An application in the notification area of every signed-in user shows the state with its icon and hosts the manager window and the warnings. The service does not depend on it; when a warning is due and the application is not running, the service starts it in the active session.
- Any number of connection points over Wi-Fi and/or Ethernet, with automatic Wi-Fi switch-over and return to the primary.
- Any number of witness devices, including none.
- Full-screen warning with a countdown, a false-alarm pause of adjustable length, "I will shut down myself" and a "shut down now" button.
- Manager window with three tabs:
  - **Status:** protection state, current Wi-Fi network, each monitored device, active pause, mode, last update of the watcher. Pause or resume checks; test the warning window without shutting down.
  - **Log:** the full event history, refreshed automatically.
  - **Settings:** every setting with a short explanation, editors for connection points and witnesses with an instant ping test, and checks that the timings fit within the UPS runtime.
- Event log with a fixed ID for every event type.
- Test mode: the full flow runs, but the computer is not shut down.
- Settings apply without restarting anything.
- Multilingual user interface (English and Turkish included). The language follows the system language when a language file exists for it, otherwise English.
- Written in C# for .NET Framework 4.8 (WPF) with the Windows Native Wifi API: no third-party libraries, and no network access other than ICMP ping on the local network.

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

On first start the default gateway is added as the first connection point. Running a newer setup updates the program files and keeps the existing settings.

## First steps

1. Connect once in Windows to every Wi-Fi network you want to use as a connection point (for example the modem's network and the repeater's network), so that Windows saves a profile for each.
2. Give every connection point and witness a fixed IP address (DHCP reservation on the router).
3. Open **TSN PowerGuard** from the Start menu or from its icon in the notification area.
4. In **Settings**, turn on **Test mode**.
5. Under **Connection points**, check the first entry (the modem), set its connection type and, for Wi-Fi, select its profile. Add the backup connection points and use **Move up / Move down** to put them in order. Test each one with **Ping selected**.
6. Add witness devices if you have any and test them.
7. Enter your UPS runtime and select **Save**. If the timings do not fit, a warning is shown.
8. On the **Status** tab, select **Test the warning window**.
9. Unplug the modem and watch the Status and Log tabs: with a backup Wi-Fi connection point, the computer should switch to it and no warning should appear. Plug the modem back in and check that the computer returns to it after the return delay.
10. In test mode, turn Wi-Fi off (or unplug every connection point) for about three minutes: the warning should appear, but no shutdown.
11. When everything behaves as expected, turn off **Test mode** and save.

A final check with real power: unplug the UPS from the wall and confirm that the computer shuts down within the expected time.

**Remote desktop:** a Wi-Fi switch-over drops remote desktop connections for a few seconds. They can be reconnected once the computer is on the new network.

## Witness devices

A witness is any device on the local network that is plugged into mains power and not into the UPS, for example a network camera or a smart plug. Witnesses add protection against false alarms.

- **Fixed address:** give every witness a fixed IP address (DHCP reservation on the router). Otherwise its address may change and it will appear as "not responding".
- **Independent of the modem:** a witness should preferably not depend on the modem in any way. It should be connected to the network through another device (for example a repeater or a switch) rather than directly to the modem, and it should not be powered from the modem (for example from its USB port).
- **Reachable:** the computer must be able to reach the witness while the modem is off, usually through a backup connection point.
- **Battery-powered devices:** devices with their own battery stay on during an outage and are not suitable as witnesses.

## Settings

| Setting | Key | Default | Description |
|---|---|---|---|
| Language | `Language` | Automatic | Interface and log language |
| Protection on | `Enabled` | On | Turns all checks on or off |
| Test mode | `TestMode` | Off | Shows the warning but never shuts down; skips the local network check |
| Polling interval | `PollSeconds` | 10 s | How often the devices are checked |
| Ping timeout | `PingTimeoutMs` | 1000 ms | Longest wait for one ping reply |
| Outage threshold | `OutageSeconds` | 90 s | No response for this long starts the warning |
| Warning time | `WarningSeconds` | 60 s | Time from the warning to the shutdown |
| Force programs to close | `ForceCloseApplications` | On | Programs that block the shutdown are closed by force; when off, Windows waits for them |
| Reminder after closing | `ManualReminderSeconds` | 120 s | After "I will shut down myself": the full warning returns this long after the small window is closed, if the outage continues |
| Shut down at the UPS limit | `ForceShutdownAtUpsLimit` | Off | After "I will shut down myself": shut down anyway shortly before the UPS runtime is used up, after a final warning that can be stopped |
| UPS limit margin | `UpsLimitMarginSeconds` | 60 s | The shutdown at the UPS limit takes place this long before the UPS runtime is used up |
| Switch-over delay | `FailoverSeconds` | 15 s | No response for this long starts the Wi-Fi switch-over |
| Connection timeout | `ConnectTimeoutSeconds` | 20 s | Longest wait for one Wi-Fi connection point to connect and respond |
| Return to the primary | `FailbackEnabled` | On | Reconnect to the primary Wi-Fi connection point when it is back |
| Return delay | `FailbackStableSeconds` | 60 s | How long the primary must stay in range before the return |
| Startup delay | `ArmAfterSeconds` | 120 s | Longest wait after startup (or after the local network is turned on again) before protection becomes active |
| UPS runtime | `UpsRuntimeSeconds` | 300 s | Used to check that the timings fit and to time the shutdown at the UPS limit |
| Default pause | `DefaultSuppressMinutes` | 60 min | Suggested pause length for a false alarm |
| Warning sound | `BeepEnabled` | On | Short beeps at normal volume during the warning |
| Beep interval | `BeepIntervalSeconds` | 5 s | Time between beeps |
| Log size limit | `LogMaxKB` | 1024 KB | The log is kept as `log.old.txt` and a new one is started when exceeded |
| Connection points | `Uplinks` | Default gateway | Name, IP address, connection type, Wi-Fi profile and on/off, in priority order |
| Witness devices | `Witnesses` | None | Name, IP address and on/off for each witness |

Settings are stored in `%ProgramData%\TSN.PowerGuard\config.json`. They are changed on the Settings tab; the service checks them, writes the file and applies them at once.

Settings are saved only when every IP address is valid and used only once, every Wi-Fi connection point has a profile, at least one connection point is enabled, and the UPS limit margin is shorter than the UPS runtime. A note is shown, and the settings are still saved, when only one connection point is configured, when trying the Wi-Fi connection points may take longer than the outage threshold, or when the timings do not fit within the UPS runtime.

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

## Files

| Path | Content |
|---|---|
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.Service.exe` | The service |
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.exe` | The application (notification area icon, manager window, warnings) |
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.Core.dll` | Shared library |
| `%ProgramFiles%\TSN PowerGuard\lang\` | Language files |
| `%ProgramData%\TSN.PowerGuard\config.json` | Settings |
| `%ProgramData%\TSN.PowerGuard\log.txt`, `log.old.txt` | Event log (local time, `yyyy-MM-dd HH:mm:ss`) |
| `%ProgramData%\TSN.PowerGuard\state.json` | Active false-alarm pause, if any |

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
- **Wired connections:** an unplugged network cable cannot be told apart from a switch or modem that has lost power; both look like a disconnected cable to Windows. An unplugged cable is therefore treated like a possible outage.
- **Same network name:** when a repeater broadcasts the same Wi-Fi network name as the modem, PowerGuard cannot choose between them; Windows does.
- **Startup delay trade-off:** a shorter startup delay increases the risk that a computer which starts before the modem shuts itself down again. A longer delay increases the risk that protection is not yet active when a second outage follows soon after startup.

## License

[MIT](LICENSE). Copyright (c) 2026 Mustafa Tosun.
