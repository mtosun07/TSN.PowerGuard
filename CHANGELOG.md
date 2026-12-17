# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.1.0] - 2026-12-17

### Added

- Home network recognition: a network reply counts as a sign of mains power only while the computer is on the home network. On an unknown network, protection waits until a watched device responds (`PG2010`), and the user is asked once which device broadcasts that network.
- Device identity by hardware (MAC) address, learned by the service and kept in `devices.json`. A device that receives a new IP address is found again on the local network and its address is updated (`PG2008`); another device answering at a watched address is not counted as a sign of mains power (`PG2009`).
- Device names from Windows, the modem's DNS, mDNS and UPnP. Devices that do not announce a name are shown with their IP and MAC address.
- Several Wi-Fi broadcasts per device (for example the 2.4 GHz and 5 GHz networks of one modem).
- **About** tab: application and service versions, developer, source code, license, terms of use, privacy statement, problem report link, folder of settings and logs, and details to copy into a problem report. The update check moved here from **Settings**.
- Terms of use in English and Turkish (`TERMS.md`, `TERMS.tr.md`), shown for acceptance by the setup and installed with the program. A privacy statement in the terms, the README, the **About** tab and the first step of the setup wizard.
- A question about unsaved changes when leaving a tab, closing the window or exiting from the notification area.
- Clear warnings that a modem or repeater on the UPS, or a battery-powered device, hides an outage.

### Changed

- The setup wizard and **Add device** share one device picker; running the wizard again adds devices instead of replacing the existing ones.
- **My Networks** lists only the Wi-Fi networks saved in Windows, and says so.
- `PG2007` is written only after the second check in a row without a power signal; the outage still counts from the first.
- A Wi-Fi scan that Windows postpones no longer counts as a missing signal (at most 15 seconds in a row).
- The internet watcher reports a lost connection after three failed checks 3 seconds apart, checks the active network once more before switching, and returns to the starting network when no other network has internet access.
- Setup waits up to 30 seconds for the service to stop and stops without changes if it does not.

### Fixed

- Turning off Wi-Fi while an unrelated network cable was plugged in, or disconnecting from Wi-Fi by hand while Wi-Fi stayed on, could raise a false outage warning.
## [2.0.0] - 2026-12-16

### Added

- Independent **Power watcher** and **Internet watcher** loops running in the service without blocking each other, each with separate pause, resume and disable controls.
- Multi-signal mains-power detection per watched device: network reply, fresh Wi-Fi broadcast (`ullHostTimestamp` UTC freshness check and optional BSSID matching), and user-confirmed directly connected Ethernet cable link.
- Optional temporary waking of closed Wi-Fi software radios (without turning off Airplane Mode on Windows 8.1/10/11 via `IMediaRadioManager`, with a Windows 7 SP1 fallback) or disabled physical adapters when no power signal is available, with crash-safe state persistence and startup restoration (`state.json`).
- Separate priority-ordered **My Networks** list supporting Wi-Fi profiles and wired Ethernet adapters (with temporary IPv4 interface metric adjustment), "notify only" default or optional switching, `1 -> 5 -> 15 min` retry backoff, and an "On backup network" badge in the window and notification area icon.
- Redesigned 5-tab management window (**Home**, **My Devices**, **My Networks**, **History**, **Settings** with collapsible **Advanced**), 3-step first-run setup wizard with a live **Try now** button, timing presets (**Fast**, **Balanced**, **Cautious**, **Custom**), non-color-only status shapes, and a manually triggered GitHub Releases update checker with SHA-256 installer verification.
- Event IDs `PG2001`–`PG2007`, `PG2101`–`PG2108`, and `PG2201`, plus lossless migration and automatic backup (`config.v1.bak.json`) from version 1.0 settings.

### Changed

- Switching the computer to another Wi-Fi network no longer causes false outage alarms: the power watcher never switches networks and confirms power from any single positive signal after completing a full check.
- IPC protocol bumped to version `2`.

### Removed

- Automatic return to the primary network (`FailbackEnabled`, `FailbackStableSeconds`, and `FailoverSeconds`): while internet access works on the current network, PowerGuard stays on it.

## [1.0.0] - 2026-12-13

First public release.

### Added

- Windows service under the LocalSystem account that pings the configured connection points and witness devices and shuts the computer down safely when none of them responds.
- Automatic Wi-Fi switch-over to backup connection points with saved Windows profiles, and return to the primary connection point when it is back in range.
- Local network check: a disabled adapter or a Wi-Fi radio that is turned off is not treated as a power outage.
- Startup protection: protection becomes active when a device responds for the first time or after the startup delay, also after the computer resumes from sleep.
- Full-screen warning with a countdown and beeps, a false-alarm pause of adjustable length, "I will shut down myself" with a small reminder window, and "shut down now".
- Optional shutdown at the UPS limit with a final warning that can be stopped.
- Application in the notification area with a manager window: status, event log and settings with validation.
- Test mode in which the full flow runs without shutting the computer down.
- Event log with a fixed ID for every event type, and log rotation.
- English and Turkish user interface with separate language files.
- Setup program in English and Turkish for Windows 7 SP1, Windows 8.1, Windows 10 and Windows 11.

[2.1.0]: ../../releases/tag/v2.1.0
[2.0.0]: ../../releases/tag/v2.0.0
[1.0.0]: ../../releases/tag/v1.0.0
