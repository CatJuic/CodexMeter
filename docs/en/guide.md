# Codex Meter user guide

Windows 11 x64 · v1.1.0 · English portable edition

Pin a conversation in the Codex desktop app, start Codex Meter and click the two numbers on your taskbar to see the details. All screenshots in this guide use sample data.

## 01  Download and launch

1. Sign in to the packaged Windows Codex desktop app. Open a local conversation and pin it. To compare projects, pin the conversations you use for each project.
2. Open the [GitHub release](https://github.com/CatJuic/CodexMeter/releases/tag/v1.1.0) and download **CodexMeter-v1.1.0-win-x64-en.zip** under Assets. The Source code archives are for developers.
3. Right-click the ZIP, choose **Extract All** and select a dedicated folder where you have write access. Running from inside the archive can cause settings to be lost.
4. Double-click **CodexMeter.exe**. You do not need administrator privileges or a separate API key. On first launch the app starts in the taskbar. Start at sign-in is off by default.

This build is unsigned. To check the ZIP before opening it, open PowerShell in the download folder and run this command. Compare the complete hash with the English ZIP entry in SHA256SUMS.txt on the release page. If the values differ, stop and download it again from the repository.

```powershell
Get-FileHash -Algorithm SHA256 .\CodexMeter-v1.1.0-win-x64-en.zip
```

## 02  Choose a taskbar position

<img src="taskbar.png" width="116" alt="Taskbar ring with 76% weekly quota left and 165M total tokens">

The top line shows your remaining weekly quota. The bottom line counts tokens across current and past pins. Switching views in the panel leaves these readings unchanged.

1. **Right-click the two readings** to open Settings. If you use the floating widget, right-click the tray icon and choose **Show usage in taskbar** first.
2. Under **Position**, choose **Left of Start** or **Left of tray**. Scroll down on smaller screens.
3. The readings move immediately. Settings stays in place so you can compare positions. Click the checkmark to return. The meter saves your choice for the next sign-in.

- **Left of Start** works well with centered taskbar icons and a speed or temperature widget on the right. The meter follows Start. If Start is at the left edge or space runs out, the meter looks for another gap.
- **Left of tray** is the default for new users and upgrades from v1.0.x. The meter follows the network speed widget. It may briefly make room for a microphone icon, then closes the extra gap.
- **In a narrow gap**, the ring gets smaller and labels shorten or disappear to keep both readings and the ring visible. If no safe gap remains, use the tray icon to open the panel.

- **Click** the numbers to open or close the panel. **Right-click** for settings. Hover to see details and reset time.
- **No room on the taskbar?** Look under the **∧** button by the clock. Click the tray icon to restore the panel or right-click to switch to the floating widget. Running the same executable again also restores the panel.
- **To quit**, right-click the tray icon and select **Exit Codex Meter**. By default the × button just hides the panel.

## 03  Read the numbers

<img src="panel.png" width="366" alt="Weekly quota and six sample conversations, including a former pin">

The sample account has 76% of its weekly allowance left. Reset times use your computer's local time. A second quota window may appear below the reset time. Click the quota card to open the [official Codex usage page](https://chatgpt.com/codex/settings/usage). Check that your browser is signed in to the same account.

In this example, 165M means 165,000,000 tokens. K means thousand, M means million and B means billion. Hover over the total for the full number. Click a row for input, cached input and output. Cached input is part of input and should only be counted once. Bar lengths are relative to the highest value in the current list.

- **Today** shows the increase since local midnight for currently pinned conversations. Unpinning a thread removes it from Today.
- **Pinned** shows lifetime usage for current pins, including usage before you pinned them.
- **Total** includes current pins and saved readings from former pins. For example, unpinning an 8M thread and pinning a 2M thread gives a Pinned value of 2M and a Total of 10M. Repinning the old thread updates its existing entry.

Previously pinned threads retain the last observed count. On first launch Codex Meter also checks migration records for older pins, where available. Missing history cannot always be recovered. Branches can include overlapping context. Local totals cover the threads this computer can read. They do not represent account-wide billing or predict quota usage.

Local counts refresh about every five seconds and account quota about once a minute. Click the circular arrow at the bottom right to refresh manually. Use the official account page for the latest quota information.

## 04  Customize the widget

<img src="compact.png" width="240" alt="Drag the left side or expand from the right side">

Turn off **Show usage in the taskbar** or right-click the tray icon and choose **Switch to floating widget**. To go back, choose **Show usage in taskbar** in the tray menu.

- Drag the ring or percentage on the left to reposition the widget without expanding it.
- Hover over the right side for about a quarter of a second, or click it to expand.
- Click empty desktop space to collapse. Turn off **Auto-hide** to keep the panel open when the pointer leaves.
- The pushpin controls whether the window stays on top. Pin conversations in Codex itself.

<img src="settings.png" width="366" alt="Settings showing six themes, motion controls, taskbar mode and sign-in options">

Click the sliders at the top or right-click the taskbar numbers to open Settings. Click the check mark to return. Scroll within Settings on smaller screens.

- **Appearance** offers six themes. Enable **Reduce motion** for fewer animations. **Hide after** offers 0.6, 1.2 or 2.5 seconds.
- **Start at sign-in** creates a Codex Meter shortcut in your Windows user's Startup folder. The next sign-in starts the meter in taskbar mode, even if you last used the floating widget. Turning it off leaves the current session running.
- **Close button hides the panel** or **Close button sends to tray** is on by default. Turn it off to make × quit the app. Desktop mode can also show a regular taskbar icon.

## 05  Troubleshooting

**Weekly quota is blank but tokens work.** Check your connection and sign-in in the packaged Codex desktop app. Click refresh. The taskbar shows a percentage only when the account reports a weekly window. Other windows can appear in the panel. A tilde (~) or Last indicates an older reading. A standalone CLI installation may not support quota lookup.

**The list is empty or some entries are excluded.** Pin local conversations in Codex and wait for usage to appear. Missing logs, archival, synchronization or format changes can cause gaps. Saved readings are used where possible. Keep the Codex databases intact.

**Local data unavailable.** Make sure the app folder is writable, both apps run under the same Windows account and Codex has already started once. If you set CODEX_HOME, use the same location for both. The meter retries when the database is busy.

**The app does not start at sign-in.** Check Windows Settings → Apps → Startup. If a shortcut conflicts, turn off startup in the old copy and exit before enabling it in the new copy. An unrelated shortcut with the same name is left untouched.

**The taskbar numbers disappeared.** Limited space, auto-hide, custom taskbars and Windows updates can affect placement. Try the floating widget from the tray menu. When [reporting an issue](https://github.com/CatJuic/CodexMeter/issues), include Windows and Codex versions, display scaling and steps to reproduce. Hide personal details in screenshots.

## 06  Back up, update or switch languages

Codex Meter reads local Codex settings, thread indexes and logs. Conversation titles are visible on screen. Keep this in mind during screen sharing. Quota requests run through the Codex desktop app's bundled executable using your signed-in session. The meter has no separate telemetry server and does not send your conversations to the author.

- **position.txt** stores display preferences, position and theme.
- **usage-history.json** and its optional **.bak** backup contain thread IDs and counters. They exclude titles and messages. A **.new** file may appear during writes. Avoid sharing these files or your entire app folder.
- **Changing accounts** does not segregate history automatically. Use separate Codex data locations and app folders to keep histories separate. Exit one copy before starting another.
- **To update**, right-click the tray icon and choose **Exit Codex Meter**. Back up the settings, history and any .bak file. Extract the same language edition into the existing folder, replace the program and guide, then run CodexMeter.exe. Your sign-in shortcut keeps working at the same path. Before moving the app or switching languages, turn off Start at sign-in in the old edition and exit. Replace the executable with the one from the desired ZIP, then enable startup again if needed. Both editions use the same settings and history format.
- **To uninstall**, disable Start at sign-in and quit from the tray. Back up any history you want to keep and delete the dedicated meter folder. Leave the Codex app and its data in place.

## 07  License and project

Codex Meter is an independent project by CatJuic. Individuals and companies may use it for free at work, including paid work. You may modify and share it for free under the license. Resale, paid bundles and charging for access to the original or modified software require written permission. See LICENSE.txt in the ZIP or the [repository license](https://github.com/CatJuic/CodexMeter/blob/main/LICENSE).

[Changelog](https://github.com/CatJuic/CodexMeter/blob/v1.1.0/CHANGELOG.en.md) · [Source code](https://github.com/CatJuic/CodexMeter) · [Other releases](https://github.com/CatJuic/CodexMeter/releases)
