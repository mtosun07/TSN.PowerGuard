Terms of Use
============

TSN PowerGuard - applies from version 2.1.0.

These terms explain how TSN PowerGuard ("the Software") is offered. They are read together with the MIT License in the LICENSE file and do not limit any right that license grants. If these terms and the LICENSE file conflict, the LICENSE file prevails.

1. Free and in the public interest: This version of the Software is offered free of charge, in the public interest.

2. Purpose: The main purpose of publishing the Software is to share its source code and its method, and to show that the approach works, rather than to distribute a finished product.

3. Authorship and rights: The logic, algorithms, architecture and source code of the Software were created by the developer. The rights in them belong to the developer to the extent the law recognises such rights. Permission to use, copy, modify, distribute and build on the Software is granted under the conditions of the MIT License.

4. The license comes first: The LICENSE file should be read on its own. These terms add explanations and notices; they do not replace it.

5. No warranty, no liability: The Software is provided "as is", without warranty of any kind. To the fullest extent permitted by applicable law, the developer is not liable for, and has no obligation regarding, any damage, loss or claim arising from the use of the Software or the inability to use it.

6. Open source, review before use: The source code is public. Users should review it, or have it reviewed, before relying on the Software.

7. Own judgement: Each user knows their own hardware, power and network setup, data and legal situation best, and decides on that basis whether to use the Software.

8. Known risks: Including, but not limited to:
   - The Software can raise a false alarm or miss a real outage, for example when a watched device is plugged into the UPS, its address has changed, or the network setup has changed.
   - During shutdown, programs that block the shutdown are closed by force by default; unsaved work in them is lost.
   - The UPS runtime entered is an estimate and becomes shorter as the battery ages. The shutdown may come too late.
   - The Software depends on Windows, on network devices and on their settings; updates or changed settings can affect its behaviour.
   - The Software is not designed for systems where a power loss or an unexpected shutdown could cause injury or serious damage (such as medical devices, life support or industrial control).

   Before relying on the Software, test mode should be used, followed by a real test with the UPS unplugged from the wall.

9. Privacy: The Software does not collect personal data and does not send personal data or usage information to the developer or anyone else. There is no account, telemetry or advertising, and the developer runs no server for it. Settings and logs are kept only on this computer (%ProgramData%\TSN.PowerGuard). The Software makes these connections:
   - Local network: pings and Wi-Fi scans of the selected devices. To find a device's name, queries are sent to the devices themselves (mDNS, UPnP) and a name query is sent to the modem. Whether the modem passes that query on to its own DNS server is outside the Software's control.
   - Internet check: when on, pings to 1.1.1.1, 8.8.8.8 and 9.9.9.9 (changeable in Settings). They carry no user data; the receiving servers see only the public IP address of the connection.
   - Updates: only when "Check for updates" is clicked, a request is sent to GitHub; it includes the program name and version. GitHub's own privacy terms apply to that request.

10. Earlier versions: Versions 1.0.0 and 2.0.0 were published without these terms, under the MIT License; the warranty disclaimer and limitation of liability in that license apply to them. These terms are published here so that users of those versions can read them as well.

11. Changes: These terms may be updated in the repository. A new text applies to versions released after it; the text included with a version applies to that version.

12. Severability: If any part of these terms is found invalid, the remaining parts stay in effect.

Questions and problem reports: https://github.com/mtosun07/TSN.PowerGuard/issues

Türkçe sürüm: TERMS.tr.md
