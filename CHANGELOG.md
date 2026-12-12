# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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

[1.0.0]: ../../releases/tag/v1.0.0
