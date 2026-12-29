# Changelog

[简体中文](CHANGELOG.md) · **English** · [User guide](docs/en/guide.md)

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
