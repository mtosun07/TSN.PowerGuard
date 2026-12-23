<div align="center">

<img src="docs/images/icon.png" alt="" width="96" height="96">

# TSN PowerGuard

**Safe automatic shutdown for Windows computers on a basic UPS that has no data connection.**

[![Latest release](https://img.shields.io/github/v/release/mtosun07/TSN.PowerGuard?label=release)](../../releases/latest)
[![Build](https://github.com/mtosun07/TSN.PowerGuard/actions/workflows/build.yml/badge.svg?branch=main)](../../actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows 7 SP1, 8.1, 10 and 11](https://img.shields.io/badge/Windows-7%20SP1%20%7C%208.1%20%7C%2010%20%7C%2011-0078D6)

[**Download**](../../releases/latest) · [Installation](#installation) · [First steps](#first-steps) · [How it works](#how-it-works) · [Settings](#settings) · [Security](#security-model) · [Privacy](#privacy) · [Changelog](CHANGELOG.md)

<img src="docs/images/home.png" alt="The Home tab: both watchers are active, and the modem, the repeater and the camera answer" width="760">

</div>

Many low-cost UPS units keep a computer running during a power cut but cannot tell Windows that mains power is gone, so the computer keeps running until the battery is empty and then loses power abruptly. TSN PowerGuard detects the outage indirectly over the local network and shuts the computer down cleanly while the battery still has charge.

- **No special hardware:** the modem, a repeater, a camera or another device that is plugged into the wall shows whether there is power.
- **Time to react:** a full-screen warning counts down before the shutdown and can be stopped.
- **Works without sign-in:** a Windows service watches and shuts down, also when no user is signed in.
- **Internet watcher:** reports a lost internet connection and, if wanted, switches to a backup network.
- **Private:** no account, no telemetry, no data sent to the developer.
- **English and Turkish**, and other languages can be added with a text file.

> [!WARNING]
> **Not for critical systems.** TSN PowerGuard should not be used where a power loss or an unexpected shutdown could cause injury, death or serious damage, such as medical devices, life support, industrial control or safety systems.

> [!IMPORTANT]
> The watched devices must be plugged into the wall and **not** into the UPS. Before relying on the program, [try it on your own setup](#before-relying-on-it).

**Terms of use and privacy:** each version has its own terms, shown by its setup ([current version](installer/VersionTerms.txt), [Türkçe](installer/VersionTerms.tr.txt)); the [general terms of use](TERMS.md) ([Türkçe](TERMS.tr.md)) apply to every version in their current form. The program sends no data to the developer; see [Privacy](#privacy).

## Contents

- **Getting started:** [Screenshots](#screenshots) · [How it works](#how-it-works) · [Supported setups](#supported-setups) · [Features](#features) · [Requirements](#requirements) · [Installation](#installation) · [First steps](#first-steps)
- **Using it safely:** [Measuring the UPS runtime](#measuring-the-ups-runtime) · [Before relying on it](#before-relying-on-it) · [Choosing the devices to watch](#choosing-the-devices-to-watch) · [Limitations](#limitations)
- **Reference:** [Settings](#settings) · [Event log](#event-log) · [Files](#files) · [Languages](#languages) · [Uninstall](#uninstall)
- **Background:** [Security model](#security-model) · [Building from source](#building-from-source) · [Privacy](#privacy) · [Support the project](#support-the-project) · [License](#license)

## Screenshots

The pictures show sample devices and networks.

**The warning in an outage** covers the whole screen (its middle part is shown here). It can be answered as a false alarm, taken over by the user, or followed by an immediate shutdown:

<img src="docs/images/warning.png" alt="The full-screen warning: power outage detected, a countdown to the shutdown and three buttons" width="760">

After "I will shut down myself", a small window stays in the corner of the screen:

<img src="docs/images/small-warning.png" alt="The small window: save your work and shut the computer down" width="466">

| My Devices | My Networks |
|:---:|:---:|
| <img src="docs/images/devices.png" alt="The My Devices tab with a modem, a repeater and a camera"> | <img src="docs/images/networks.png" alt="The My Networks tab with a home network and a backup network"> |
| **History** | **Settings** |
| <img src="docs/images/history.png" alt="The History tab with an outage, a shutdown and a switch to the backup network"> | <img src="docs/images/settings.png" alt="The Settings tab with the UPS runtime and the timing presets"> |

## How it works

The network devices that the computer connects through (such as the modem/router, a repeater or access point, or a wired camera) are plugged into mains power, **not** into the UPS. When the power goes out, these devices switch off while the computer keeps running on the UPS.

```mermaid
flowchart TD
    M([Mains power]) --> D["Modem, repeater, camera"]
    M --> U[UPS]
    U --> C["Computer with PowerGuard"]
    D -. "network reply or Wi-Fi broadcast" .-> C
    C -->|"no signal for 90 s"| W["60 s warning,<br>then safe shutdown"]
```

PowerGuard runs two independent watchers:

- **Power watcher:** watches the devices in **My Devices** (`Ping`, fresh Wi-Fi broadcasts with optional BSSID matching, and user-confirmed directly connected Ethernet cables) without ever switching networks. **Any single positive signal from any watched device confirms mains power is on.**
- **Internet watcher:** checks configured external IP addresses across the priority-ordered **My Networks** list (Wi-Fi profiles and wired Ethernet connections). By default it notifies only when internet access fails; optionally it tries networks in priority order and stays on the first one with working internet.

| Situation | Meaning | Action |
|---|---|---|
| At least one watched device responds (network, fresh Wi-Fi or direct cable) | Mains power is on | None |
| Computer switched to another Wi-Fi network; a watched device's Wi-Fi broadcast is still seen | Mains power is on | None, logged once (`PG2001`); dependent devices marked "currently unknown" |
| No device can be checked, and nothing points to an outage: devices are watched only by their Wi-Fi broadcasts and Windows does not allow scanning, or the computer is on another network while the home network is still on the air | Unknown | None, logged once (`PG2015`); protection stays active |
| No power signal after a full check (`OutageSeconds`, default `90 s`) | Power outage suspected | Warning window (`WarningSeconds`, default `60 s`) and safe shutdown |
| Internet check fails (when enabled) | Internet access lost | Notify only (default) or try next network in **My Networks** (`1 / 5 / 15 min` backoff if none works) |

### What happens in an outage

With the default **Balanced** settings (`90 s` wait / `60 s` countdown):

1. Fast signals (directly connected Ethernet cables marked as direct and local network replies) are checked first without switching networks. If none confirms power, a live Wi-Fi scan runs (only recent access point broadcasts are accepted, and devices sharing an SSID can be separated by BSSID).
2. If still no signal is found and the optional **Temporarily turn on closed connections** setting is on, disabled physical adapters or software-off Wi-Fi radios are opened briefly and restored afterwards (without turning off Airplane Mode on Windows 8.1 and later).
3. At least one full check must finish, and no signal is seen for **90 seconds** → a full-screen warning appears in the signed-in user's session, with short beeps at normal volume. The wait is counted from the first full check without a signal, which finishes about **25–35 seconds** after the power is cut, so the warning appears about **threshold + 25–35 seconds** (with the defaults, about 2 minutes) after the cut.
4. The warning lasts **60 seconds**. During this time the user can:
   - **report a false alarm:** the warning and the shutdown are paused for a chosen number of minutes. The devices are still watched. The pause ends as soon as a watched device confirms mains power again (`PG1051`), for example when a modem that was restarting is back, so that a real outage later on is acted upon. Otherwise it ends when its time is up or when the computer restarts, whichever comes first; the outage count then starts from zero;
   - **choose "I will shut down myself":** the countdown and the beeps stop and the warning becomes a small window in the bottom-right corner of the screen, so that open work can be saved first. The small window can be moved and minimized, and it closes by itself when the power returns. While the outage goes on, the full warning with its countdown comes back every **2 minutes** (`ManualReminderSeconds`), counted from the choice or from closing the small window, also when the small window is still open. Each reminder can be answered in the same way; a reminder that nobody answers ends in a shutdown, so a forgotten shutdown cannot drain the UPS battery. See [Reminders](#reminders-after-i-will-shut-down-myself);
   - **shut the computer down at once.**
5. If any watched device gives a positive signal during the warning, the shutdown is cancelled.
6. Otherwise the computer shuts down cleanly. By default, programs that block the shutdown are closed by force, so that the shutdown cannot stall while the battery runs down. With **Hibernate instead of shutting down** (off by default), the computer hibernates instead; see [Hibernation](#hibernation).
7. If the computer is still running and no watched device responds 2 minutes after the shutdown or hibernation was requested (30 seconds if Windows refused to start the shutdown), the outage count does not start again: the shutdown is requested again at once, programs are closed by force even when **Force programs to close** is off, and hibernation is not tried again (`PG1050`).

**Shutdown at the UPS limit (optional, off by default):** after "I will shut down myself", the computer can still be shut down shortly before the UPS runtime is used up. A final warning with a countdown is shown first. It can be stopped; the UPS limit is then no longer applied during that outage. The limit is counted from the first sign of the outage, also when a pause was chosen in between.

### Reminders after "I will shut down myself"

- The full warning returns every `ManualReminderSeconds` (default `120 s`, from `30 s` to `3600 s`) while the outage goes on: the first time counted from the choice, later from each new choice or from closing the small window. The small window does not have to be closed for the reminder to come.
- A reminder is a normal warning with its countdown (`PG1040`). Choosing "I will shut down myself" again starts the next interval; leaving it unanswered shuts the computer down when the countdown ends.
- The reminders stop when the power returns (the small window then closes by itself), when the warnings are paused, or when the power watcher is turned off.
- If the final warning of **Shut down at the UPS limit** is stopped, no further reminder comes while the small window stays open; closing the small window starts the interval again.

### Hibernation

**Hibernate instead of shutting down** (`HibernateInsteadOfShutdown`, under **Settings** → **Advanced**, off by default) makes PowerGuard hibernate the computer instead of shutting it down: Windows writes everything that is open to the disk and turns off, and open programs and unsaved documents come back when the computer is started again.

- Hibernation must be turned on in Windows. In a command window opened as administrator: `powercfg /hibernate on`; `powercfg /a` shows whether it is available.
- If hibernation is not available, the computer is shut down instead (`PG2013`). If Windows does not start it, the computer is also shut down (`PG2014`). A successful start is logged as `PG2012`.
- Writing the memory to the disk takes longer than a shutdown, especially on a hard disk and with much memory in use. Leave enough UPS time for it (see [Measuring the UPS runtime](#measuring-the-ups-runtime)), and try it once on battery.
- After the computer resumes, the outage count and the shutdown wait start again from zero, and the startup protection applies.
- If the computer is still running 2 minutes after hibernation was started and no watched device responds, it is shut down instead (`PG1050`).

### Internet watcher and backup networks

When **Switch to next network when internet drops** is turned on, PowerGuard tries networks with signal in **My Networks** from top to bottom (for wired Ethernet connections, by temporarily raising IPv4 interface priority and restoring it automatically). Once internet works, PowerGuard **never returns automatically** to an earlier network when that network recovers, and never leaves a working network selected by the user. When internet runs on a non-first entry in **My Networks**, the window and notification area icon indicate **On backup network**. Internet reachability does not confirm mains power, and network switching never delays power checks.

**Wi-Fi profiles:** PowerGuard never changes the Wi-Fi profiles saved in Windows; it only asks Windows to connect with one of them. It does not depend on the "Connect automatically" option of a profile.

### Turned-off connections and startup

**Local network check:** when no local network signal is usable (every relevant adapter is disabled or Wi-Fi radio is off), checks are suspended (`LocalNetworkOff`) unless the optional **Temporarily turn on closed connections** setting is turned on, or **Test mode** is enabled. Hardware radio switches cannot be overridden by software.

**Startup protection:** after power returns, the computer may start before the modem. Protection therefore becomes active only when a device confirms power for the first time, or after a startup delay (default `120 s`), whichever comes first. This prevents a shutdown loop and still covers a second outage shortly after startup. The same rule applies when the local network is turned on again and when the computer resumes from sleep.

## Supported setups

| Setup | How to configure | Behaviour |
|---|---|---|
| Modem only (Wi-Fi or Ethernet) | One device in **My Devices** | Works; a modem restart can cause a false alarm (a notice is shown) |
| Modem + repeater with its own or shared Wi-Fi network | Add both devices (use BSSID if they share the same SSID) | Either network reply or fresh Wi-Fi broadcast confirms mains power without switching networks |
| Modem + wired device connected directly to the PC | Mark **It is connected directly to this computer by cable** only when no UPS-backed switch sits in between | Link signal confirms power immediately without pinging |
| Dependent devices (for example a camera powered or routed through the modem) | Name the modem under **Which device has to be on for this one to be reached?** | When the computer is on another network and the modem confirms power only over Wi-Fi, dependent devices appear as "currently unknown" rather than false failures |
| Two internet connections (Wi-Fi + Wi-Fi, Wi-Fi + Ethernet, or two Ethernet) | Add both in priority order under **My Networks** | Optionally switches to the backup with working internet and shows **On backup network** without interrupting power monitoring |

> [!CAUTION]
> **Modem or repeater on the UPS:** a watched device must turn off when the power goes out. If the modem or repeater is plugged into the UPS, it keeps working during an outage and the outage is never detected; do not add such a device. A battery-powered device (such as a phone sharing its connection) can also hide an outage, even if the modem is not on the list. The setup wizard, **My Devices** and **Add device** show the same warning.

A backup device or internet link is only useful during a power cut if it keeps working while the primary is off: it must be powered separately (not from a modem's USB port) and not plugged into the UPS.

**Which IP address to enter for a device:**

- **Repeater or access point:** the address that the primary modem gave it, as shown in the DHCP client list of the modem, not the address on its setup label. Reserve the address on the modem (DHCP reservation), or set a fixed address on the device itself.
- **Separate modem with its own network:** its own LAN address. Its network must use a different address range from the primary (for example `192.168.0.x` and `192.168.1.x`). While the computer is on the other network, network replies on the unreached subnet cannot confirm power; fresh Wi-Fi broadcasts can still confirm it.

## Features

- A Windows service under the LocalSystem account does all the watching and the shutdown: no sign-in is needed for protection, and the service is restarted automatically if it fails.
- Independent **Power watcher** and **Internet watcher** loops that can each be turned on, paused or turned off separately, plus one-click master controls to pause or turn off both.
- Multi-signal power detection per device (`Ping`, fresh Wi-Fi broadcast with BSSID support, and user-confirmed direct cable) plus optional temporary waking of closed adapters with crash recovery.
- An application in the notification area of every signed-in user shows the state with distinct icon shapes and hosts the manager window and the warnings. When the computer is on a backup internet network, both the window and tray icon show **On backup network**.
- Settings and pauses can be changed only by administrators; every signed-in user sees the state and can answer a warning.
- Guided 3-step first-run setup wizard with live **Try now** checks.
- Manager window with six tabs (**Home**, **My Devices**, **My Networks**, **History**, **Settings** with collapsible **Advanced**, and **About** with versions, license, terms, privacy and a GitHub Releases update checker with signature verification).
- A notice in the notification area when a new version is published, checked at every start of the application (default), once a week, or never (`UpdateCheck`). It is shown to administrators only; nothing is downloaded until the update is installed from the **About** tab.
- Event log with a fixed ID for every event type (`PG1001`–`PG2304`), test mode, lossless 1.0 settings migration (`config.v1.bak.json`), and instant configuration reloads.
- Multilingual user interface (English and Turkish included). The language follows the system language when a language file exists for it, otherwise English.
- Written in C# for .NET Framework 4.8 (WPF) with Windows Native Wifi, IP Helper, SetupAPI, and Radio Management APIs: no third-party runtime libraries. Network traffic is limited to the local network (pings, Wi-Fi scans, address sweeps and device name lookups), configured external IP address probes while the internet watcher is enabled, and HTTPS requests to GitHub Releases for the update check (automatic as set in `UpdateCheck`, or when **Check for updates** is clicked); see [Privacy](#privacy).

## Requirements

- Windows 7 SP1, Windows 8.1, Windows 10 or Windows 11, 32-bit or 64-bit. Windows 8.0 is not supported, because .NET Framework 4.8 is not available for it.
- .NET Framework 4.8. It is part of Windows 10 (version 1903 and later) and Windows 11; on older systems the setup offers to open the download page.
- Administrator rights for installation. Changing the settings and pausing protection also require an account in the Administrators group; see [Security model](#security-model).
- A UPS that keeps the computer running for at least a few minutes.
- The watched devices must **not** be powered by the UPS. If they are, the outage rule can never be met and no shutdown will happen.
- For Wi-Fi switch-over: a Wi-Fi adapter and a saved Wi-Fi profile for each Wi-Fi network in **My Networks** (connect to each network once in Windows).

## Installation

1. Download `TSN.PowerGuard-<version>-Setup.exe` from the [latest release](../../releases/latest).
2. Run it and follow the steps. The setup is available in English and Turkish.

**"Windows protected your PC":** the setup file is not code-signed, so Microsoft Defender SmartScreen does not know its publisher and may show this notice before the setup starts. To continue, select **More info** and then **Run anyway**.

**Verifying the download:** every release page lists the SHA-256 hash of its setup file. The following command prints the hash of the downloaded file, which must be the same:

```powershell
Get-FileHash .\TSN.PowerGuard-*-Setup.exe -Algorithm SHA256
```

From version 2.2.0, the setup file is built on GitHub Actions from the tagged source and carries a build provenance attestation; see [Verifying a release build](#verifying-a-release-build). The safest way, however, is to [build the program from source](#building-from-source) after reading the code.

The setup:

- copies the program to `%ProgramFiles%\TSN PowerGuard`; another folder cannot be chosen, because the service runs with full rights and its files must be protected from other users,
- creates `%ProgramData%\TSN.PowerGuard` for settings and logs,
- registers and starts the **TSN PowerGuard** service (automatic start, LocalSystem account, restarted after a failure),
- starts the application in the notification area at every sign-in,
- adds a **TSN PowerGuard** shortcut to the Start menu and, if selected, to the desktop.

On first start, the default gateway is pre-populated and the 3-step setup wizard helps select mains-powered devices and internet networks without typing. Version 1.0 `config.json` files are backed up to `config.v1.bak.json` and migrated without data loss. Running a newer setup updates the program files and keeps existing settings. The setup stops the service and closes the application while it replaces the files; afterwards the service runs again, and starts the application in the sessions of the other signed-in users in which it was running, also while another user is at the computer. If the setup is cancelled or fails, the service is started again only if it was running before. Only one setup can run at a time in a Windows session.

## First steps

1. Connect once in Windows to every Wi-Fi network you want to include under **My Networks**, so Windows saves a profile for each.
2. Give pinged devices a fixed IP address (DHCP reservation on the router), or enable **Check whether its Wi-Fi network is visible** for routers and repeaters so mains power is still confirmed when the computer switches to another network.
3. Open **TSN PowerGuard** from the Start menu or from its icon in the notification area and walk through the setup wizard (or review **Home** → **My Devices** / **My Networks** / **Settings**).
4. In **Settings**, turn on **Test mode** and enter your UPS battery runtime in minutes (see [Measuring the UPS runtime](#measuring-the-ups-runtime)).
5. On **Home**, select **Test the warning window**.
6. Under **My Devices**, select each device and click **Try now**. Confirm that turning off a monitored device in **Test mode** shows the outage warning after a full check completes without shutting down.
7. When everything behaves as expected, turn off **Test mode** and save.

A final check with real power: unplug the UPS from the wall and confirm that the computer shuts down within the expected time. The full trial is described under [Before relying on it](#before-relying-on-it).

**Remote desktop:** switching networks drops remote desktop connections for a few seconds until the new network connects.

## Measuring the UPS runtime

A UPS without a data connection cannot report how long its battery lasts, and the runtime on its label is usually given for a different load. PowerGuard only uses the value entered in **Settings** (`UpsRuntimeSeconds`), so it is worth measuring once:

1. Charge the UPS fully (leave it plugged in for several hours).
2. Put the usual load on it: the computer doing its normal work, with the monitor and any other devices that are plugged into the UPS turned on.
3. Turn on **Test mode**, so that PowerGuard does not shut the computer down, and save the open work.
4. Unplug the UPS from the wall and note the time. Watch the computer and stop the test **as soon as the UPS starts to beep continuously or reports a low battery**: plug the UPS back in or shut the computer down by hand. Do not let the battery run empty.
5. Enter **70–80 %** of the measured time as the UPS runtime, rounded down to whole minutes. For example, if the computer ran for 6 minutes, enter 4 minutes.

The margin covers the shutdown itself (or hibernation, which takes longer), a warmer or colder room, and the ageing of the battery. Measure again every year or two, and after replacing the battery. **Settings** shows a warning when the wait, the warning countdown and about 60 seconds for the shutdown together are longer than the UPS runtime.

**Battery budget:** the UPS has to last from the power cut until the computer is off. That is the detection time (about 25–35 s until the first full check without a signal) + the wait `OutageSeconds` + the countdown `WarningSeconds` + the time Windows needs to hibernate or shut down (about 20 s in a trial with hibernation; longer for a shutdown with many programs open). With the defaults this is about 3.5 minutes, so the default UPS runtime of 5 minutes fits, but a shorter UPS needs a shorter wait or countdown. An answer given in the warning, such as "Shut down now", shortens it.

What the UPS runtime is used for: the normal shutdown does **not** depend on it; it follows the wait and the countdown. The runtime is used for the warning in **Settings** and for **Shut down at the UPS limit** after "I will shut down myself". After startup, after resuming from sleep or after the network is turned on again, protection may wait up to the startup delay (`ArmAfterSeconds`, default `120 s`) before the outage count starts, and that warning does not include it. With the default values, an outage that is already going on when the computer wakes up is acted upon after about 4.5 minutes, plus the shutdown itself.

## Before relying on it

Building and unit tests cannot show that PowerGuard works with a given UPS, modem and Wi-Fi adapter. Before relying on it, try it once on your own setup:

1. Watch at least two independent devices that are **not** on the UPS, for example the modem and a repeater, so that one restarting device does not look like an outage.
2. Turn on **Test mode**, then unplug **every watched device** (not the computer) from the wall, for example the power strip of the modem and the repeater. The **History** tab should show `PG2007`, then the warning (`PG1031`) and, at the end of the countdown, `PG1036` instead of a shutdown. Plug the devices back in.
3. Restart the modem from its own menu or button and watch what happens. If the restart takes longer than the wait, a warning appears: choose the **Cautious** timing or add a second device.
4. With **Test mode** off, turn the computer's Wi-Fi off and on again and check that the checks are suspended instead of a warning (`PG1020`, then `PG1021`). In **Test mode** a closed connection is treated as an outage on purpose, so this step only means something with it off.
5. Measure the UPS runtime as described above.
6. If **Hibernate instead of shutting down** is used, try one real hibernation on the battery: turn off **Test mode**, unplug the UPS and let PowerGuard hibernate the computer.
7. Finally, with **Test mode** off and open work saved, unplug the UPS from the wall and confirm that the computer shuts down within the expected time. The warning comes about `OutageSeconds` + 25–35 seconds after the cut, not exactly at `OutageSeconds`; note the time of the cut and compare it with the log.

Repeat the test after changing the modem, the network or the UPS battery.

## Choosing the devices to watch

Every mains-powered device belongs under **My Devices**. Any positive signal confirms power is on.

- **Fixed address:** give pinged devices a fixed IP address (DHCP reservation on the router). Otherwise their address may change and they will stop responding.
- **Dependent devices:** if a device (for example an IP camera) is plugged into or powered through the modem, select that modem under **Which device has to be on for this one to be reached?** That way it is not counted as an independent backup when the modem cannot be reached.
- **Direct wired cable:** only select **It is connected directly to this computer by cable** if the Ethernet cable goes straight to that mains-powered device with no UPS-backed switch in between.
- **Battery-powered or sleeping devices:** devices with their own battery or sleep mode stay reachable or drop inconsistently and should not be selected.

## Settings

<details>
<summary><b>All settings with their keys and defaults</b></summary>

| Setting | Key | Default | Description |
|---|---|---|---|
| Language | `Language` | Automatic | Interface and log language |
| Check for a new version | `UpdateCheck` | `1` (at every start) | `1`: at every start of the application, `2`: once a week, `0`: off. A new version is announced once in the notification area, to administrators only |
| Setup wizard completed | `WizardCompleted` | Off | Marks whether initial setup has been completed |
| Power watcher on | `PowerWatcherEnabled` | On | Turns power outage detection and automatic shutdown on or off |
| Internet watcher on | `InternetWatcherEnabled` | On | Watches external internet connectivity independently |
| Switch to next network when internet drops | `InternetSwitchEnabled` | Off | When off, notifies only; when on, tries networks in **My Networks** in order |
| Test mode | `TestMode` | Off | Runs all checks and warnings without shutting the computer down |
| Timing preset | `TimingPreset` | Balanced | `Fast` (45/30 s), `Balanced` (90/60 s), `Cautious` (150/60 s), or `Custom` |
| Wait before warning | `OutageSeconds` | 90 s | Wait with no power signal (after a full check completes) before warning |
| Warning countdown | `WarningSeconds` | 60 s | Countdown from the warning to shutdown |
| Check interval | `PollSeconds` | 10 s | How often devices and internet connectivity are checked |
| Network reply timeout | `PingTimeoutMs` | 1000 ms | Longest wait for one ICMP reply |
| Temporarily turn on closed connections if no signal | `WakeClosedAdapters` | Off | Temporarily opens off Wi-Fi radios or disabled adapters when no signal is found |
| Return temporarily opened connections to off state | `RestoreWokenAdapters` | On | Returns temporarily opened connections to their off state once done |
| Check interval while connections closed | `WakeCheckIntervalSeconds` | 60 s | Interval for waking closed connections when no signal is present |
| Force programs to close | `ForceCloseApplications` | On | Forces blocking programs to close during shutdown |
| Hibernate instead of shutting down | `HibernateInsteadOfShutdown` | Off | Hibernates instead of shutting down; falls back to a shutdown when hibernation is unavailable or fails ([Hibernation](#hibernation)) |
| Reminder interval | `ManualReminderSeconds` | 120 s | After "I will shut down myself" (or after closing the small window), interval after which the full warning returns while the outage goes on ([Reminders](#reminders-after-i-will-shut-down-myself)) |
| Shut down at the UPS limit | `ForceShutdownAtUpsLimit` | Off | Forces shutdown near the end of UPS runtime after "I will shut down myself" |
| UPS limit margin | `UpsLimitMarginSeconds` | 60 s | Seconds before the UPS runtime expires when the limit shutdown runs |
| Network connection timeout | `ConnectTimeoutSeconds` | 20 s | Longest wait when switching to a Wi-Fi network in **My Networks** |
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

</details>

Settings are stored in `%ProgramData%\TSN.PowerGuard\config.json` (version 2 schema). When a 1.0 file is loaded, it is backed up to `config.v1.bak.json` and migrated automatically. Settings are applied within one check interval without restarting the service.

**Resetting the settings:** if `config.json` is missing, the service writes it again from its copy, `config.last.json` (`PG2206`), so that a lost file does not turn off the protection. To start with new settings, stop the service, delete **both** files and start the service again.

**Addresses:** the IP address of a device or of an external check must be written in full (`192.168.0.10`, not `192.168.10`) and must belong to a single other host. Addresses in other forms that an earlier version saved are still used, but have to be corrected before the settings can be saved again.

## Event log

Every event has a fixed ID. Each line of `log.txt` holds four tab-separated fields:

```
<local time>  <event id>  <values as a JSON array>  <description>
```

The description is written in the language selected at that moment, so the file can be read on its own. The **History** tab reads only the time, the ID and the values, and rebuilds the description in the currently selected language.

<details>
<summary><b>All events</b></summary>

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
| PG1050 | Still running after the shutdown was requested; shutting down again with programs forced to close |
| PG1051 | Mains power confirmed again; the pause given for a false alarm ended |
| PG1052 | Unexpected error in the power watcher; the check is repeated shortly |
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
| PG2011 | A request from a user who is not an administrator was refused |
| PG2012 | The computer is being hibernated |
| PG2013 | Hibernation was chosen but is not turned on in Windows; shutting down instead |
| PG2014 | Hibernation could not be started; shutting down instead |
| PG2015 | No device can be checked, but nothing points to an outage; no warning is given and protection stays active |
| PG2101 | Internet access lost |
| PG2102 | Internet access restored |
| PG2103 | Trying next network in priority list |
| PG2104 | Switched to a network with internet access |
| PG2105 | Network connected but has no internet access |
| PG2106 | No configured network has internet access; backing off |
| PG2107 | Internet watcher paused |
| PG2108 | Temporary network priority restored |
| PG2109 | Unexpected error in the internet watcher; the check is repeated shortly |
| PG2110 | No configured network has internet access and no network is connected; backing off |
| PG2111 | The previous priority of a network adapter could not be restored, for example because it is unplugged; it is tried again until it succeeds |
| PG2201 | Settings from version 1.0 backed up and migrated to version 2.0 |
| PG2202 | The settings file could not be read when the service started, and there is no copy of the last settings; the computer is not protected, and the file is tried again every 5 seconds |
| PG2203 | The settings file was read after all; protection continues with the saved settings |
| PG2204 | The settings could not be saved; the previous settings stay in effect |
| PG2205 | The settings file could not be read when the service started; protection continues with the copy of the last settings, and the file is tried again every 5 seconds |
| PG2206 | The settings file was missing and was written again from the copy of the last settings |
| PG2207 | The data folder is not used, because it does not belong to an administrator, is a link, or can be changed by other users; only the router is watched, and settings are not saved. Also written to the Windows event log (Application) |
| PG2301 | The channel to the application could not be opened, for example because another program uses its name; warnings cannot be shown until it opens, but the computer is still shut down in an outage |
| PG2302 | The channel to the application is open again |
| PG2303 | More requests from users who are not administrators were refused; the count covers one minute |
| PG2304 | Events were lost because the event log could not be written for a long time |

</details>

## Files

| Path | Content |
|---|---|
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.Service.exe` | The service |
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.exe` | The application (notification area icon, manager window, warnings) |
| `%ProgramFiles%\TSN PowerGuard\TSN.PowerGuard.Core.dll` | Shared library |
| `%ProgramFiles%\TSN PowerGuard\lang\` | Language files |
| `%ProgramFiles%\TSN PowerGuard\LICENSE.txt`, `TERMS.txt`, `TERMS.tr.txt` | License and the terms of use of the installed version |
| `%ProgramData%\TSN.PowerGuard\config.json` | Settings (version 2 schema; `config.v1.bak.json` backup if migrated) |
| `%ProgramData%\TSN.PowerGuard\config.last.json` | Copy of the last settings, used by the service when `config.json` cannot be read or is missing |
| `%ProgramData%\TSN.PowerGuard\log.txt`, `log.old.txt` | Event log (local time, `yyyy-MM-dd HH:mm:ss`) |
| `%ProgramData%\TSN.PowerGuard\devices.json` | Learned device identities (hardware address and current IP address), written only by the service |
| `%ProgramData%\TSN.PowerGuard\state.json` | Active pauses (and whether a pause ends when power returns), temporary woken adapter state, and the original priority of network adapters whose priority is changed temporarily |
| `%ProgramData%\TSN.PowerGuard\sessions.json` | While the service is stopped: the Windows sessions in which the application was running, so that it can be started there again after an update |
| `%LOCALAPPDATA%\TSN.PowerGuard\update.json` | Per user: the time of the last automatic update check and the last announced version |

The data folder can be read by every user and written only by the system and by administrators; `config.last.json` can be read only by them as well. At every update, the setup creates a new folder with these permissions, copies the files listed above into it, exchanges the two folders in one step and removes the old one. Other files are not copied; if there are any, the old folder is kept under another name, and the setup shows its name. If the folder or a file in it is open in another program, the setup stops before it changes anything. It also stops if neither `config.json` nor its copy can be taken over, for example because the file is a link, so that no update loses the settings. A folder at that place that does not belong to an administrator, or that is a link to another place, is renamed and not used. The service checks the folder in the same way whenever it reads or writes it, creates it with these permissions if it is missing, and does not use one that fails the check (`PG2207`); running the setup again renews the folder. Changing the permissions of the folder so that other accounts can write to it has the same effect. The application talks to the service over a local named pipe that cannot be reached from the network; who may do what is described under [Security model](#security-model).

All times are local system time. The manager shows dates and times in the system's regional format.

## Languages

Language files are in `src\TSN.PowerGuard.Core\lang` (installed to `%ProgramFiles%\TSN PowerGuard\lang`). Each file is a flat JSON object that maps keys to text, and the file name is the language code.

- **Automatic selection:** the full culture name (for example `pt-BR.json`) is tried first, then the two-letter code (`pt.json`), then English.
- **Fallback:** missing keys fall back to English.
- **Adding a language:** copy `en.json` to `<code>.json`, translate the values (not the keys), set `_language` to the language's own name, and save the file as UTF-8. The new language can be selected in Settings after the service and the application have been restarted. Event descriptions are under the `event.PG####` keys.

Key lookups and language-code comparisons are ordinal and culture-independent, so culture-specific casing rules (such as the Turkish dotted and dotless I) cannot affect them.

## Uninstall

Use **Apps** (or **Programs and Features**) in Windows, and choose **TSN PowerGuard**. This stops and removes the service, the automatic start, the program folder and the shortcuts. A network priority that was changed temporarily is restored. The uninstaller asks whether the settings and the event log are to be removed as well; they are kept by default. Removing them also removes the update check file of the user who runs the uninstaller; the same file of other users stays in their profiles.

## Security model

### Why the service runs as LocalSystem

The service needs rights that only the system account has in practice:

- It starts the application in the session of every signed-in user with `WTSQueryUserToken` and `CreateProcessAsUser`. `WTSQueryUserToken` requires the "Act as part of the operating system" privilege (`SeTcbPrivilege`), which is held by LocalSystem.
- It turns closed network adapters and Wi-Fi radios on for a short time and back off (SetupAPI), and temporarily changes the IPv4 interface metric of wired connections. Both require administrator rights.
- It shuts down or hibernates the computer also when no one is signed in.

Splitting the service into a privileged part and an unprivileged part was considered and rejected: the privileged part would still need every right listed above, so no privilege would be removed, while the second process and the channel between the two parts would add code that can be attacked. The service does not inject code into other processes; it shuts down and hibernates through the `shutdown.exe` tool of Windows.

### Local channel

The application and the service talk over a named pipe. Its access list gives full control to the system account and to the Administrators group, read and write access to users who are signed in at the computer (also over Remote Desktop), and denies every network logon, so the pipe cannot be reached from another computer.

Before it connects, the application checks who owns the pipe: it connects only if the owner is the system account, the Administrators group or the user running the application. A pipe that another standard user created under the same name, for example while the service was stopped, is not used.

The service checks the owner in the same way when it opens the pipe, and keeps the name in use for as long as it runs. If it cannot open the pipe, it logs this (`PG2301`) and tries again every second. Until the pipe is open, no warning can be shown; an outage still shuts the computer down.

To keep a single program from slowing the service down for everyone, each Windows session may have at most 8 connections (64 in total) and may send 256 messages at once and 10 per second after that. A connection that exceeds a limit, sends nothing within 10 seconds or leaves more than 1 MB unread is closed. The application itself needs one connection.

### Who may do what

The service decides from the Windows account of each connection. An account in the **Administrators** group counts as an administrator also when the application runs without elevation (User Account Control).

| Action | Administrators | Other users |
|---|---|---|
| View the status, the devices, the networks and the history | Yes | Yes |
| Answer a warning: pause as a false alarm, "I will shut down myself", shut down now, stop the final warning, close the small window | Yes | Yes |
| Resume protection after a pause | Yes | Yes |
| Change and save the settings (also turning a watcher off and **Test mode**) | Yes | No |
| Pause outside a warning (power watcher, internet watcher or both) | Yes | No |
| Confirm a device whose hardware has changed (**This is the right device**) | Yes | No |

A refused request is logged as `PG2011` with the Windows session number; further ones from the same session are logged as one count per minute (`PG2303`). For other users, the manager window shows a notice, hides **Save**, the setup wizard, the buttons that open the data folder and the update check, and offers pausing only to resume.

Warnings can be answered by everyone on purpose: the person at the computer must be able to stop a shutdown that is a false alarm, or to shut down at once.

### Pauses

A pause lasts at most **1 week** (10080 minutes), also when it is chosen in a warning. It ends when its time is up or when the computer restarts, whichever comes first; it is kept across a restart of the service only. A pause chosen in a warning (a false alarm) also ends as soon as a watched device confirms mains power again; a pause chosen on **Home** or in the notification area does not. While the power watcher is paused, a real outage is **not** acted upon: no warning is shown and the computer is not shut down. Choose short pauses.

### Updates

From version 2.4.3, the application installs an update only if the developer signed it. Next to the setup file, every release contains a signature file (`TSN.PowerGuard-<version>-Setup.exe.sig`) with the version, the file name, the SHA-256 hash of the setup file and an RSA-3072 signature. The public key is part of the program; the private key is not kept on GitHub. A release without a valid signature is not installed by the application, even if someone else was able to publish it. The signature is checked only by the update function of the application: it is not a Windows code signature, so Windows still shows the setup file as coming from an unknown publisher.

## Building from source

The setup file is not code-signed. Building the program yourself from the source code is safer than running a downloaded setup file: the program is made from code that can be read before it is compiled, and no trust is needed in the computer or the account that built the downloaded file. A setup file built on the same computer also carries no "downloaded from the internet" mark, so SmartScreen does not show its notice.

### Requirements

- Windows 10 or Windows 11.
- One of:
  - **Visual Studio 2022** (the free Community edition is enough) with the **.NET desktop development** workload, or
  - **Build Tools for Visual Studio 2022** with the **.NET desktop build tools** workload, together with the **.NET SDK** (8 or later; the releases are built with .NET SDK 10).
- **.NET Framework 4.8 Developer Pack** (targeting pack), from Microsoft's .NET Framework download page or as the **.NET Framework 4.8 targeting pack** component of the Visual Studio Installer.
- **Inno Setup 6.7.4**, from [jrsoftware.org](https://jrsoftware.org/isdl.php), only for the setup file.
- Optionally **Git**; otherwise download the source code archive of a release from its release page.

The build treats every compiler and analyzer warning as an error. A newer .NET SDK than the one used for the releases can bring new analyzer rules and stop the build; the SDK can then be pinned in the source folder, for example with `dotnet new globaljson --sdk-version 10.0.100 --roll-forward latestFeature`.

### Steps

In PowerShell:

```powershell
git clone https://github.com/mtosun07/TSN.PowerGuard.git
cd TSN.PowerGuard
git checkout v2.6.0
dotnet build TSN.PowerGuard.sln -c Release
dotnet test TSN.PowerGuard.sln -c Release --no-build
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer\TSN.PowerGuard.iss
```

- `git checkout` selects the source of a release; leave it out to build the latest source.
- The tests must all pass.
- If Inno Setup was installed for the current user only, `ISCC.exe` is in `%LOCALAPPDATA%\Programs\Inno Setup 6` instead.
- The setup file is written to `installer\Output\TSN.PowerGuard-<version>-Setup.exe`. The compiled program is in `src\TSN.PowerGuard\bin\Release\net48` and `src\TSN.PowerGuard.Service\bin\Release\net48`.

Run the setup file as described under [Installation](#installation). It replaces an installed version and keeps the settings.

### Verifying a release build

From version 2.2.0, the setup file of a release is built by the `Release` workflow on a GitHub-hosted runner when the version tag is pushed. The workflow runs the tests, builds the setup file in a separate job that runs no tests and uses no third-party packages, and records in a third job a signed [build provenance attestation](https://docs.github.com/en/actions/security-guides/using-artifact-attestations-to-establish-provenance-for-builds) for the setup file. With the [GitHub CLI](https://cli.github.com/) (signed in with any GitHub account, `gh auth login`):

```powershell
gh attestation verify .\TSN.PowerGuard-2.6.0-Setup.exe --repo mtosun07/TSN.PowerGuard --signer-workflow mtosun07/TSN.PowerGuard/.github/workflows/release.yml
```

A successful check shows that the file is exactly the one that the workflow of this repository built, and from which commit and tag. It does not show that the code is free of faults; that is what reading the code and building it yourself are for. Every push and pull request is also built and tested by the `Build` workflow. Setup files of versions before 2.2.0 were built locally and have no attestation.

### Projects

| Project | Content |
|---|---|
| `src/TSN.PowerGuard.Core` | Settings, localization, event log, network probing, the outage decision engine and the pipe protocol |
| `src/TSN.PowerGuard.Service` | The Windows service |
| `src/TSN.PowerGuard` | The WPF application |
| `tests/TSN.PowerGuard.Core.Tests` | Unit tests (MSTest) |
| `installer` | Setup script |

For development, the service can be run in a console window with `TSN.PowerGuard.Service.exe --console`.

## Limitations

- **Trust in the local network:** a device that is watched only by its network replies counts as without power when the replies do not arrive, whatever the reason. Someone with access to the local network could therefore cause a false alarm, and a shutdown if nobody answers the warning. A second kind of evidence makes this harder: enable **Check whether its Wi-Fi network is visible** for a device with its own Wi-Fi, or watch a device that is directly connected by cable. Use PowerGuard only on a network whose users are trusted.
- **Windows 7 and 8.1:** the program uses only interfaces that exist since Windows 7, but it has not been run on Windows 7 or Windows 8.1. Compatibility with these systems rests on code review.
- **Signed-out sessions:** if no user is signed in, the warning window cannot be shown; the shutdown still happens.
- **Locked screen:** if the screen is locked, the window stays behind the lock screen; the beeps can still be heard.
- **Short outages:** if power returns after the computer has shut down but before the UPS battery runs out, the computer stays off, because its power supply never lost power. The BIOS "restore on AC power loss" option does not help in this case. A scheduled BIOS wake-up (RTC alarm) can be used instead.
- **Wired connections:** an unplugged network cable cannot be told apart from a switch or modem that has lost power; both look like a disconnected cable to Windows. An Ethernet cable should only be marked as direct cable evidence when there is no UPS-powered switch between the device and the computer.
- **Same network name:** devices sharing the same Wi-Fi SSID can be told apart in **My Devices** by choosing the transmitter (BSSID) under **Several devices broadcast this name. Which one should be watched?** With **Any of them**, any transmitter broadcasting that SSID counts.
- **Windows 11 location permissions:** newer Windows 11 builds may require location access for Wi-Fi BSS queries depending on system policy; if denied, PowerGuard logs `PG2002` and relies on network replies and direct cable signals instead. If every device is watched only by its Wi-Fi broadcast, no device can then be checked and an outage cannot be detected (`PG2015`), except when the computer was connected to such a network and loses that connection. If it is then connected again, to whichever network, the outage is taken back, because Windows does not name the network.
- **Leaving home without sleep:** if the computer is carried out of range of the home network while it is awake, this looks like an outage, and the warning is shown. After sleep or hibernation, protection waits for a watched device first.
- **Another network at home:** while the computer is connected to a network that is not the home network, such as a phone, an outage is recognized by the home network going off the air. An access point that runs on the UPS, or a neighbour's network with the same name, hides it.
- **Open data files:** every user can read the settings file and the event log. A program that keeps one of them open and locked delays an update, a change of the settings (`PG2204`) or the writing of events until it closes the file. Protection continues with the settings in effect.
- **State after a crash:** the priority of a network adapter that is changed for a backup network is restored when the service stops or starts. If the adapter is unplugged at that moment, it is restored when the adapter is back and the service runs.
- **Startup delay trade-off:** a shorter startup delay increases the risk that a computer which starts before the modem shuts itself down again. A longer delay increases the risk that protection is not yet active when a second outage follows soon after startup.

## Privacy

TSN PowerGuard sends no data to the developer. There is no account, telemetry or advertising, and the developer runs no server for it.

To work, the program reads the names, IP addresses and hardware (MAC) addresses of devices on the local network, the names, transmitter addresses (BSSID) and signal strength of every Wi-Fi network in range, and the names of the Wi-Fi networks saved on the computer. In some cases this can be personal data. The settings, the selected devices and networks, the learned hardware addresses of the watched devices (with the name and BSSID of the Wi-Fi network on which they were seen, or the adapter identifier of a wired connection) and the event log are kept only on this computer (`%ProgramData%\TSN.PowerGuard`); every user of the computer can read that folder, only administrators can change it. The uninstaller asks whether to delete the folder; a silent uninstall keeps it. Use the program only on networks that you own or are authorised to scan.

The program makes these connections:

- **Local network:** the selected devices are pinged and the Wi-Fi broadcasts in range are scanned. When a watched device whose hardware address has been learned no longer answers at its address, the program looks for it on the local network: it pings every address of the computer's subnet once, **at most 254 addresses** (on a network larger than /24, only the /24 block of the computer's own address), 64 at a time with a 500 ms timeout; no new ping is started after **10 seconds**. Windows learns the hardware addresses of the devices that way, and the device is found again by its hardware address. While the device stays missing, the sweep is repeated after 5 and 15 minutes and then at most once an hour. The same sweep runs when devices are searched in the setup wizard or in **Add device**. To find a device's name, queries are sent to the devices themselves (mDNS, UPnP) and a name query is sent to the modem; Windows is asked as well, but only when every DNS server it uses is on the local network. Whether the modem passes a query on to its own DNS server is outside the program's control.
- **Internet check:** when on, pings to `1.1.1.1` (Cloudflare), `8.8.8.8` (Google) and `9.9.9.9` (Quad9), changeable in Settings. These servers see the public IP address of the connection; no other user information is sent.
- **Updates:** the application of an administrator asks GitHub for the latest release on its own, at every start of the application (default) or once a week, as set in **Check for a new version** (`UpdateCheck`); with the setting off, GitHub is contacted only when **Check for updates** is clicked. The time of the last automatic check and the last announced version are kept per user in `%LOCALAPPDATA%\TSN.PowerGuard\update.json`. The setup file and its signature file are downloaded from GitHub's servers only when the download button is clicked. GitHub sees the public IP address of the connection, the program name and the version; GitHub's own privacy terms apply. The links in the **About** tab open in the web browser.

## Support the project

TSN PowerGuard is free. A donation is voluntary and unlocks no additional features. Donations can be made on [GitHub Sponsors](https://github.com/sponsors/mtosun07). The **Donate** button in the **About** tab opens that page.

## License

[MIT](LICENSE). Copyright (c) 2026 Mustafa Tosun ([www.mustafatosun.net](https://www.mustafatosun.net)).

Each version has its own terms, which the setup shows for acceptance and installs as `TERMS.txt` ([current version](installer/VersionTerms.txt), [Türkçe](installer/VersionTerms.tr.txt)); they list the known risks and the connections of that version and are not changed later. Before an update is installed from the **About** tab, the terms of the new version are linked and must be accepted. The [general terms of use](TERMS.md) ([Türkçe](TERMS.tr.md)) describe the principles shared by every version; they apply to every version in their current form, and checking the current text is the responsibility of the user. None of these texts limits a right that the license grants. If they conflict, the [LICENSE](LICENSE) file prevails, then the terms of the version, then the general terms.
