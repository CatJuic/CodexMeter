# Codex Meter

This page covers the English edition v1.1.0. [Chinese edition v1.2.0](README.md) adds adjustable frosted glass and token ranking.

[简体中文](README.md) · **English**

See how much weekly Codex quota you have left in the Windows taskbar. Click the numbers to compare token usage across pinned conversations, or switch to a compact floating widget.

[**Download for Windows x64 · English**](https://github.com/CatJuic/CodexMeter/releases/download/v1.1.0/CodexMeter-v1.1.0-win-x64-en.zip) · [Illustrated guide](docs/en/guide.md) · [Changelog](CHANGELOG.en.md) · [Releases](https://github.com/CatJuic/CodexMeter/releases) · [License](LICENSE)

<p>
  <img src="docs/en/taskbar.png" width="116" alt="Weekly quota left and total tokens in the taskbar">
  &nbsp;&nbsp;
  <img src="docs/en/compact.png" width="240" alt="Compact desktop widget with a quota ring and total tokens">
</p>

**v1.1.0** lets you place the meter beside Start or the system tray. It keeps the ring visible in tight spaces and closes the extra gap beside network speed widgets. [What changed and how to update](CHANGELOG.en.md)

## Get started

1. On Windows 11 x64, sign in to the packaged Codex desktop app. Pin the conversations you want to track.
2. Download **CodexMeter-v1.1.0-win-x64-en.zip**. Extract it to a permanent folder you can write to.
3. Run **CodexMeter.exe**. Click the taskbar numbers for details or right-click for settings. If space is tight, look under the **∧** button next to the clock for the tray icon.

No API key entry is required. This build is unsigned. Check the ZIP against the SHA-256 checksum on the [release page](https://github.com/CatJuic/CodexMeter/releases/tag/v1.1.0). The ZIP includes an offline guide.

## What the numbers mean

<img src="docs/en/panel.png" width="366" alt="Sample data for five pinned conversations and one former pin">

*Illustration with sample data.*

| View | What it shows |
| --- | --- |
| Quota | Remaining percentage and reset time from your account, plus a shorter window if available. Click to open the official usage page. |
| Today | Usage since local midnight for currently pinned threads. |
| Pinned | Lifetime totals for currently pinned threads. |
| Total | Current and past pins. Unpinning keeps the last reading. Repinning updates the same entry. |

Local counts refresh about every five seconds. Account quota refreshes about once a minute. Token totals include cached input. Each conversation appears separately, even within the same project. Token counts do not directly predict subscription quota or cost.

## Make it yours

- Right-click the readings. Under **Position**, choose **Left of Start** or **Left of tray**. The default is **Left of tray**. Your choice is saved.
- Turn on **Start at sign-in** to start in the taskbar with no pop-up. It is off by default.
- Turn off **Show usage in the taskbar** to use the floating widget. Drag the left half to move it, hover over the right half to expand, and click empty desktop space to collapse.
- Pick one of six themes, reduce motion, or adjust the hide delay. To quit, right-click the tray icon and choose **Exit Codex Meter**.

[Read the full guide, including switching languages, troubleshooting and uninstalling](docs/en/guide.md)

## Compatibility and privacy

Tested on Windows 11 x64 with .NET Framework 4.8 or later in the 4.x family and the packaged Windows Codex app. Codex Meter reads local Codex databases and logs in read-only mode. It calls the desktop app's bundled Codex binary to request quota using your existing login. The request requires network access. There is no separate telemetry or upload service.

The app saves settings, thread IDs and counts in its own folder. Avoid sharing that folder after running the app. History can span accounts that use the same local data and program folder. Changes to the Windows taskbar or Codex's local formats may affect compatibility.

## Build from source

Run these commands in the repository root on Windows. The build uses the x64 .NET Framework compiler and requires no NuGet packages.

```bat
build.cmd en test
build.cmd test
```

The first command builds the English edition in `build\en` and the second builds the Chinese edition in `build`. Omit `test` to build only the app. Tests use sample threads and temporary shortcuts, generate preview images, and leave the real Startup folder and Codex sessions alone.

[Report an issue](https://github.com/CatJuic/CodexMeter/issues) with Windows and Codex versions, display scaling and steps to reproduce. Redact personal information.

## License

**Source available. Free for individuals and companies to use at work. No resale or paid packaging.** You may modify and share the software free of charge under the [license](LICENSE). Selling copies or modified versions, bundling with paid products, or selling access as a service requires written permission. These terms restrict resale and fall outside the OSI Open Source Definition.

Codex Meter is an independent tool by CatJuic. It is unaffiliated with OpenAI.

## Support the author

If these tools save you time, you can [leave a voluntary tip via WeChat](https://github.com/CatJuic/CodexMeter/blob/main/SUPPORT.md). All features remain free.
