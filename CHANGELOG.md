# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.6.1] - 2026-12-31

### Changed

- The terms of use, the privacy texts and the README were revised. The order in which the texts apply is stated in the terms.
- The outage warning says that unsaved data or work can be lost, and the setting for closing programs by force says the same.
- The known risks name four more situations: a warning that cannot be seen because no user is signed in or the screen is locked, answers by every signed-in user, a computer taken away from the home network, and a computer that does not start again by itself.

### Fixed

- After "I will shut down myself", the small window and the event log (`PG1038`) said that the computer would not be shut down automatically. They now say that the warning can return and that the computer is shut down or hibernated if it is not answered.
- The final warning at the UPS limit, its button and the event log (`PG1044`) said that no automatic shutdown would follow after it was stopped. Only the UPS limit is cancelled; the warning returns if the small window is closed.
- After an update, the service does not try to open the application in the Windows session of the services.
## [2.6.0] - 2026-12-23

### Security

- **Data folder:** during an update, another user could create a folder at the place of the data folder in the moment in which its name was free, and the service was then started with that folder. The setup now prepares the new folder under another name and exchanges the two in a single file system transaction. If a folder of another user stays there, the service is not started.
- **Data folder:** the service checks the owner, the permissions and the kind of the folder before it reads or writes it, and creates a missing folder with its final permissions. A folder that fails the check is not used (`PG2207`).
- **Local channel:** a name with half of a two-part character, which even a device name found on the network could contain, could close the application or keep every application from connecting. Such characters are now transferred safely.
- **Local channel:** several connections are accepted at the same time, and the application waits for a free one, so that a program that connects again and again can hardly keep others out.

### Added

- **Nothing to check:** no outage is reported any more only because no device can be checked. This applies when Windows does not allow Wi-Fi scanning and all devices are watched by their Wi-Fi broadcasts, and when the computer is on another network while the home network is still on the air. The new state is shown and logged once (`PG2015`); protection stays active, and an outage that was already measured goes on.
- The settings file is written again from the copy of the service when it is missing (`PG2206`). To reset the settings, both files have to be deleted.
- A message when a change made on **Home** could not be saved, and when the connection to the service is lost before it confirms a change.

### Changed

- The IP address of a device or of an external check must be written in full and belong to a single other host. `192.168.1` was accepted and used as `192.168.0.1`; `127.0.0.1` always answered.
- A number outside its range or a text that is not a number is reported when the settings are saved, instead of being ignored or changed.
- Settings that are too long for the channel to the application are refused; they were saved, but no application could show them.
- The shutdown at the UPS limit is counted from the start of the outage also after a pause. It was counted from the end of the pause, so the battery could be empty before.
- If the setup is cancelled, a service that was stopped before is no longer started. An application that the setup closed is opened again.

### Fixed

- The priority of a network adapter that was changed for a backup network could stay changed for good: when the adapter was unplugged, when the service stopped, or when `state.json` could not be read. The original priority is now written to the disk first, kept until it is restored (`PG2111`), and restored to the right adapter also after a restart, when the service stops and when the program is removed.
- A Wi-Fi backup network was tested before it had assigned an address, and was then skipped.
- Pausing or saving settings while the internet watcher was switching left the computer on a network that had not been tested.
- With **Temporarily turn on closed connections**, the watcher could wait up to an hour before it noticed that a connection was on again, and one adapter that could not be opened made it forget the ones it had opened.
- The shutdown could be skipped if sending the status to the applications failed at that moment.
- A warning stayed open without effect when the network was turned off during an outage and could not be turned on again for checking.
- A connection that was turned on for checking and could not be turned off again at once was forgotten and stayed on.
- The final warning before the UPS limit could be shown some seconds late.
- After hibernation, the computer could be shut down at once if the watcher ran before Windows reported the wake-up.
- The settings and the state are on the disk before they replace the previous file, so that a power failure cannot damage them.
- Settings saved from two applications at the same time could leave the watchers with other values than the file.
- A pause and the list of open applications were lost when the service was restarted after daylight saving time had begun or ended. During a pause, `state.json` was written again at almost every check.
- A text for the shutdown message that ends with a backslash no longer turns off closing programs by force.
- The manager window stayed locked when the service was restarted while settings were being saved.
- Going back and forward in the setup wizard during a test closed the application.
- The setup wizard opened from **Settings** with a change that was being saved showed and saved the previous timings. It could also add a device twice after a lost connection.
- Changes made while a save was running, or on another tab after a save had failed, could be lost without a question. The window now stays open until the answer to a save has arrived.
- The text of the notification area icon names a problem of the internet connection when the icon shows one.
- Starting the application while an instance started as administrator was running ended with an error.
- **Install** could be clicked again while an update was being downloaded or installed.
- After an update, the application was not started again for a user who was signed in while another user was at the computer.
- The networks of a device that was removed before saving were added to **My Networks** all the same.
- The UPS runtime was rounded to whole minutes, and a language whose file was missing was replaced by the automatic choice, whenever any setting was saved.
- The test in the setup wizard uses the current address of a device.
- The symbol showed "off" while only the internet watcher was on and working, and the mark of the active network was given by name.
- On Windows 7, TLS 1.2 is now requested for the update check.
- An unexpected answer of GitHub to the update check can no longer close the application.
- Screen readers read the entries of the drop-down lists as they are shown.
- Devices are found also when the list of hardware addresses grows while it is read, and an IPv6 link-local address is assigned to one adapter only.
- The last page of the setup named a button in Turkish that is not there.
- The release workflow can be started by hand on a branch whose name contains a slash.

### Removed

- Texts that no part of the program used any more, and an unused reference to a system library.

## [2.5.1] - 2026-12-22

### Security

- **Data folder:** the setup no longer repairs an existing data folder. It creates a new one with the final permissions, copies the settings, the state and the event log into it and removes the old one, so that a program that still holds the old folder open has no access to the new one. Other files in the old folder are kept there, and the setup names the folder.
- **Settings:** the service keeps a copy of the settings that only the system and administrators can open. If the settings file cannot be read when the service starts, for example because another program keeps it locked, protection continues with this copy (`PG2205`).
- **Updates:** the verified setup file is started from its real path, so that a link on the way to it cannot lead to another file.
- **Releases:** only a pushed version tag produces an attestation; the release workflow started by hand does not.

### Changed

- The **Donate** button opens the GitHub Sponsors page directly instead of the README section.
- A failed update check or installation is explained by a translated message for its cause instead of the error text of Windows. **Copy details** includes the type and code of the last update error.
- A failure to save the settings is shown without the error text of Windows, which is now written to the event log (`PG2204`).
- The choice for watching any transmitter of a Wi-Fi name is no longer marked as recommended.

### Fixed

- An update check that received no answer in time left "Checking GitHub Releases..." on the screen.
- The service could end with an error if it was stopped while it was trying to read the settings file again.

## [2.5.0] - 2026-12-22

### Security

- **Local channel:** the service limits the connections and messages of each Windows session, so that one program cannot slow it down for everyone.
- **Local channel:** the service uses its pipe only if it owns it, and keeps the name in use for as long as it runs. If the pipe cannot be opened, this is logged (`PG2301`, `PG2302`).
- **Event log:** events that cannot be written at once are kept and written later; if too many wait, the number of lost events is logged (`PG2304`). Repeated refused requests are logged as one count per minute (`PG2303`).
- **Device search:** announcements are followed only if they come from a device that the search found on the local network.
- **Releases:** the setup file is built and attested in jobs that are separate from the tests and their packages.

### Added

- A **Donate** button in the **About** tab. It opens the new README section **Support the project** in the web browser.
- README: a note under **Limitations** on how far the detection relies on the local network.

### Changed

- If another program keeps the file of the service open during an update, the setup says so instead of reporting that the service could not be stopped.
- The terms of this version name the reliance on the local network as a known risk.

### Fixed

- If the event log was held open by another program when it reached its size limit, the old log was deleted and new events were not written.
- If an update was cancelled or failed after it had stopped the service, the service stayed stopped until the next start of Windows.
- After an update, the application is started again also in the active sessions of the other signed-in users in which it was running. This takes effect with the update that follows this version.

## [2.4.3] - 2026-12-22

### Security

- **Data folder:** the setup now creates `%ProgramData%\TSN.PowerGuard` with its final permissions before anything is written to it, and removes every other permission from an existing one. A folder that does not belong to an administrator, or that is a link to another place, is renamed and not used. Installing this version also restores the permissions of existing installations, so updating is recommended.
- **Program folder:** the program is installed only in `%ProgramFiles%\TSN PowerGuard`, where standard users cannot change its files. An installation in another folder is moved there by the update; the setup then names the earlier folder, which is not deleted.
- **Pauses:** a user who is not an administrator can pause only while a warning is open, and such a pause always ends when the power returns.
- **Updates:** the application installs an update only if it was signed by the developer. Every release now contains a signature file next to the setup file, and the key is not kept on GitHub. Before, the setup file was compared only with the hash shown on the release page.
- **Updates:** the downloaded setup file is kept locked from its verification until it has started.

### Fixed

- If the settings file could not be read when the service started, for example because another program held it open, the service ran without any device to watch until it was restarted. It now logs this (`PG2202`) and tries the file again every 5 seconds until it can be read (`PG2203`).
- Two devices with the same identifier in the settings file no longer keep the power watcher from working.
- An update is not started if an outage begins while it is being downloaded, and a download that stops responding ends after 3 minutes with a message.
- Closing the update check for a user who is not an administrator could end the application.

### Changed

- The copyright notice contains the website of the developer.

## [2.4.2] - 2026-12-18

### Fixed

- When the Wi-Fi connection was lost together with the internet, for example in a power cut, the log named the wireless adapter ("Wi-Fi") as the network the computer stays on. It now writes that the computer is not connected to any network (`PG2110`).

## [2.4.1] - 2026-12-18

### Fixed

- After a false alarm, the log message that power had returned (`PG1010`) now counts the length of the outage from its first detection (`PG2007`). Before, the pause restarted the count, so it could report much less than the real outage. The wait before the warning and the shutdown are not changed.

### Changed

- While an outage is going on, the checks follow each other after 3 seconds instead of the check interval (10 seconds by default), so that returning power is noticed sooner. Nothing changes while power is on.
- The README describes the battery budget (detection, wait, countdown and the shutdown or hibernation itself) and that the warning appears about the wait plus 25–35 seconds after the power is cut.

## [2.4.0] - 2026-12-17

### Added

- **Check for a new version** (`UpdateCheck`, in **Settings** → **General**): the application looks for a new version on its own at every start (default) or once a week, and announces each new version once in the notification area; clicking the notice opens the **About** tab, where the update can be installed. It can be turned off. Only administrators are asked and see the notice, and nothing is downloaded until the update is installed. The time of the last check and the last announced version are kept per user in `%LOCALAPPDATA%\TSN.PowerGuard\update.json`.
- README section **Before relying on it**, with a trial of the program on the own setup.

### Changed

- A pause given for a false alarm in a warning ends as soon as a watched device confirms mains power again (`PG1051`). Before, it lasted its full time (60 minutes by default), so that a real outage soon after, for example after a modem restart, was not acted upon. Pauses given on **Home** or in the notification area still last their full time.
- If the computer is still running and no watched device responds after a shutdown or hibernation was requested (2 minutes, or 30 seconds when Windows refused the shutdown), the outage count no longer starts again: the shutdown is requested again at once, programs are closed by force even when **Force programs to close** is off, and hibernation is not tried again (`PG1050`).
- An unexpected error in a check no longer stops the power or the internet watcher: it is logged once (`PG1052`, `PG2109`) and the check is repeated shortly.
- The README explains what the UPS runtime is used for and that the startup delay is not part of the warning in **Settings**.
## [2.3.2] - 2026-12-17

### Fixed

- In the **About** tab, the check box for accepting the terms of a new version showed "System.Windows.Controls.TextBlock" instead of its text.

## [2.3.1] - 2026-12-17

### Changed

- When **Hibernate instead of shutting down** is on and Windows can hibernate, the warnings, buttons and status texts say that the computer will be hibernated instead of shut down. The help texts of **Shut down at the UPS limit** and **Force programs to close** explain how they work together with hibernation.

## [2.3.0] - 2026-12-17

### Added

- Before an update is downloaded from the **About** tab, a link to the terms of use of the new version (the text of its release tag, in the language of the program) is shown, and they must be accepted with a check box; the download button stays disabled until then.
- A clear notice, at the top of the terms of use and of the README, that the program should not be used in critical systems.

### Changed

- For users who are not administrators, the **Open folder** button of the **History** tab, the button that opens the data folder and the update check in the **About** tab are hidden. The data folder could already only be read by them, and an update cannot be installed without administrator rights.
- The terms of a version are complete on their own and are not changed later. The general terms still apply to every version in their current form; if they conflict, the LICENSE file prevails, then the terms of the version, then the general terms.
- The general terms state that the program is not offered in the course of a commercial activity, and that liability which the law does not allow to be limited remains unaffected.
- The privacy texts state which names and addresses are read (including Wi-Fi signal strength and the Wi-Fi networks saved on the computer), what is kept on the computer, who can read it, and which servers see the public IP address. The address sweep is described exactly: no new ping is started after 10 seconds.

## [2.2.1] - 2026-12-17

### Fixed

- Read-only view for users who are not administrators: the settings, devices and networks tabs are now disabled as a whole (the advanced settings stay readable), the Reload and Defaults buttons are hidden with the Save button, the pause duration box on the home page is disabled, and the question about an unassigned network is not shown. Before, these controls could be edited or clicked although nothing could be saved. The service already refused the changes; only the display was misleading.

## [2.2.0] - 2026-12-17

### Added

- **Hibernate instead of shutting down** (`HibernateInsteadOfShutdown`, off by default): open programs and unsaved documents are kept on the disk. When hibernation is not turned on in Windows or cannot be started, the computer is shut down instead (`PG2012`–`PG2014`).
- Builds on GitHub Actions: every push and pull request is built and tested, and the setup file of a release is built from the version tag with a build provenance attestation that can be checked with `gh attestation verify`.
- README sections on building from source, the security model, measuring the UPS runtime, the reminders after "I will shut down myself" and hibernation.

### Changed

- After "I will shut down myself", the full warning returns every `ManualReminderSeconds` while the outage goes on, also when the small window stays open. A reminder that nobody answers ends in a shutdown.
- Only members of the Administrators group can save the settings, pause protection outside a warning or confirm a changed device; every user can still view the state and answer a warning. Refused requests are logged (`PG2011`), and the manager window shows a read-only notice to other users.
- The application connects to the service only when the local channel is owned by the system account, the Administrators group or the signed-in user.
- The terms of use are split into general terms (`TERMS.md`, `TERMS.tr.md`) that apply to every version in their current form, and terms of each version (`installer/VersionTerms*.txt`) that the setup shows for acceptance and installs. The general terms prevail if they conflict.
- The privacy statement in the README, the terms of this version, the **About** tab and the setup wizard now describes the local network sweep that finds a device whose address has changed: at most 254 addresses, 64 at a time, for at most 10 seconds.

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

[2.6.1]: ../../releases/tag/v2.6.1
[2.6.0]: ../../releases/tag/v2.6.0
[2.5.1]: ../../releases/tag/v2.5.1
[2.5.0]: ../../releases/tag/v2.5.0
[2.4.3]: ../../releases/tag/v2.4.3
[2.4.2]: ../../releases/tag/v2.4.2
[2.4.1]: ../../releases/tag/v2.4.1
[2.4.0]: ../../releases/tag/v2.4.0
[2.3.2]: ../../releases/tag/v2.3.2
[2.3.1]: ../../releases/tag/v2.3.1
[2.3.0]: ../../releases/tag/v2.3.0
[2.2.1]: ../../releases/tag/v2.2.1
[2.2.0]: ../../releases/tag/v2.2.0
[2.1.0]: ../../releases/tag/v2.1.0
[2.0.0]: ../../releases/tag/v2.0.0
[1.0.0]: ../../releases/tag/v1.0.0
