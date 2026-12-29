# Changelog

[简体中文](CHANGELOG.md) · **English** · [User guide](docs/en/guide.md)

## [v1.1.0](https://github.com/CatJuic/CodexMeter/releases/tag/v1.1.0) · 2026-12-29

### Taskbar position and spacing

- Right-click the readings and choose **Left of Start** or **Left of tray** under **Position**. Both new installations and upgrades from v1.0.x start by the tray. The choice persists across restarts.
- In **Left of Start**, the meter uses the Start button's click area to keep clear of it. If there is too little room, the meter uses another available gap.
- Fixed an extra icon-sized gap beside network speed widgets. The meter briefly makes room for incoming tray icons and follows the widget as it moves.
- The ring scales down in tight spaces. Labels shorten or disappear to keep the ring, weekly percentage and token total visible.

### Updating from v1.0.x

Choose **Exit Codex Meter** in the tray menu. Back up position.txt, usage-history.json and any .bak file. Extract the same language edition into the current folder, replace the executable and guide, then run CodexMeter.exe. The app reads your existing history and settings. An existing sign-in shortcut continues to work at the same path.

## [v1.0.1](https://github.com/CatJuic/CodexMeter/releases/tag/v1.0.1) · 2026-12-29

### Taskbar overlap and position fixes

- Fixed a brief overlap between the token count and a neighboring network speed meter when voice input adds a microphone icon to the system tray. The meter reserves space for a tray icon and responds as soon as the tray starts moving.
- Fixed the meter jumping between opposite ends of the taskbar when a gap was just too narrow. The meter now hides the icon and shortens labels first. In tighter spaces it shows just the percentage and token count. The tray menu remains available if neither line can fit.
- When space opens up, the meter waits about 1.1 seconds for the layout to settle before expanding smoothly. **Reduce motion** skips the animation.
- Fixed a timing issue where an older background measurement could override the current layout. Added tests for repeated microphone toggles, two tray icons appearing in succession, narrow gaps and multiple display scales.

### Updating

Right-click the tray icon and choose **Exit Codex Meter**. Back up `position.txt`, `usage-history.json` and any existing `.bak` file in the app folder. Extract the same language edition into that folder, replace the executable and run `CodexMeter.exe`. The settings and history formats are unchanged. An existing sign-in shortcut continues to work at the same path.

## [v1.0.0](https://github.com/CatJuic/CodexMeter/releases/tag/v1.0.0) · 2026-12-29

First portable Windows x64 release in English and Simplified Chinese. Features include a two-line taskbar meter, a floating widget, weekly quota, daily and historical usage for pinned threads, six themes and optional startup at sign-in.
