Terms of Use
============

TSN PowerGuard - general terms for every version.

These terms explain how TSN PowerGuard ("the Software") is offered. "The developer" is the copyright holder named in the LICENSE file. These terms are read together with the MIT License in the LICENSE file and do not limit any right that license grants.

IMPORTANT: The Software should not be used in systems where a power loss or an unexpected shutdown could cause injury, death or serious damage. Examples are medical devices, life support, industrial control and safety systems.

1. Scope and order: These terms apply to every version of the Software, however and whenever it was obtained. Each version also comes with its own terms, shown by its setup and installed with it, which describe that version: in particular its known risks and the connections it makes. If there is a conflict, the LICENSE file prevails, then the terms delivered with the version, then these terms.

2. Current text: The current text of these terms is the one published in the repository at https://github.com/mtosun07/TSN.PowerGuard/blob/main/TERMS.md. It may be updated at any time and then applies in its updated form. Earlier texts can be seen in the history of the repository. Checking the current text, before installing and while using the Software, is the responsibility of the user.

3. Free and in the public interest: The Software is offered free of charge, in the public interest. It is not offered in the course of a commercial activity; there is no paid version and no paid support.

4. Purpose: The main purpose of publishing the Software is to share its source code and its method, and to show that the approach works, rather than to distribute a finished product.

5. Authorship and rights: The logic, algorithms, architecture and source code of the Software were created by the developer. The rights in them belong to the developer to the extent the law recognises such rights. Permission to use, copy, modify, distribute and build on the Software is granted under the conditions of the MIT License.

6. Warranty and liability: The Software is provided "as is", without warranty of any kind. To the fullest extent permitted by applicable law, the developer and the contributors are not liable for any damage, loss or claim arising from the use of the Software or the inability to use it. Liability and rights that the law does not allow to be limited remain unaffected; examples are liability for intent and gross negligence, and the mandatory rights of consumers.

7. Open source, review before use: The source code is public. Reviewing it, or having it reviewed, is recommended before relying on the Software. Building the Software from its source code is safer than running a downloaded setup file; the README explains how.

8. Own judgement: Each user knows their own hardware, power and network setup, data and legal situation best, and decides on that basis whether to use the Software.

9. Known risks: Including, but not limited to:
   - The Software can raise a false alarm or miss a real outage, for example when a watched device is plugged into the UPS, its address has changed, or the network setup has changed.
   - During shutdown, programs that block the shutdown can be closed by force; unsaved work in them is lost.
   - The UPS runtime entered is an estimate and becomes shorter as the battery ages. The shutdown may come too late.
   - While protection is paused or turned off, an outage is not acted upon.
   - The Software depends on Windows, on network devices and on their settings; updates or changed settings can affect its behaviour.

   Before relying on the Software, test mode should be used, followed by a real test with the UPS unplugged from the wall.

10. Privacy: The Software sends no data to the developer. There is no account, telemetry or advertising, and the developer runs no server for it.
   - What is read: To work, the Software reads the names, IP addresses and hardware (MAC) addresses of devices on the local network, and the names and transmitter addresses of the Wi-Fi networks in range. In some cases this information can be personal data.
   - What is kept: What is needed is kept, together with settings and logs, only on the computer where the Software runs.
   - Internet: When a version uses the internet, the servers it contacts see the public IP address of the user, as with any internet connection. The connections that a version makes are listed in the terms of that version and in its README.
   - Devices of other people: The Software should be used only on networks that belong to the user or that the user is authorised to scan. A person or organisation that uses the Software at work, or on a network with devices of other people, is responsible for handling this information lawfully.

11. Severability: If any part of these terms is found invalid, the remaining parts stay in effect.

Questions and problem reports: https://github.com/mtosun07/TSN.PowerGuard/issues

Türkçe sürüm: TERMS.tr.md
