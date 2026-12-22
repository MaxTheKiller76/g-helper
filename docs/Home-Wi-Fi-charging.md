# Home Wi-Fi charging

Right-click the G-Helper tray icon and choose **Home Wi-Fi charging…**. You can also click the charge limit heading in the main window. Enter your home Wi-Fi names, one per line, enable **Automatic charge limit** and save.

| What Windows reports | What G-Helper does |
| --- | --- |
| A listed Wi-Fi profile | Limits charging to 80% |
| Any other Wi-Fi profile | Allows charging to 100% |
| Wi-Fi disconnected, including Ethernet alone | Keeps the last limit for 45 seconds, then allows 100% |
| Windows cannot read the network | Keeps the last limit and tries again |

G-Helper checks the active Wi-Fi adapter shortly after startup or resume and every 15 seconds while automatic charging is enabled. Roaming between home networks should keep the 80% limit. With no Wi-Fi, allow up to about a minute for the change. VPNs do not count as Wi-Fi. Matching uses the whole Windows network profile name and ignores capitalization. If two locations use the same name they share the same limit.

The heading shows the active limit. **100%** still allows one full charge at home. Click it before unplugging if you want to leave with a full battery. Turn off automatic charging and save to regain manual slider control. The slider starts at the last applied limit.

The cap controls future charging. A battery already above 80% can stay there until used. A higher limit only charges the laptop while it is plugged in. While Windows is off or hibernating the last hardware limit can remain in effect until G-Helper runs again.

Network names are stored in `%LOCALAPPDATA%\GHelper\home-wifi.json` for the current Windows user. G-Helper queries Windows Network List Manager locally. This feature does not need Wi-Fi passwords, GPS, a calendar or a server. It logs the applied percentage without recording the network name.

## Verification

Run `dotnet run --project tests/HomeCharging` on Windows with .NET 10. Add `-- --check-home` to test the saved names and the currently connected home Wi-Fi. These tests read the network and settings without changing the battery limit. Set the MSBuild property `-p:GITHUB_ACTIONS=true` when building the main app to leave an existing tray instance running.
