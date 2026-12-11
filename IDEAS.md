# Ideas

Not planned yet; picked up when there's time.

## Asked for

- **"Start with Windows" tick in the tray menu.** A checkable item that flips `start_with_windows` in the config file, so the file stays the one source of truth and the tick follows hand edits too.
- **`--self-check` in the published exe.** Builds every window and menu, lists sessions, parses the config, round-trips the JSON, calls UI Automation, then exits 0 or 1. Run it from CI and `publish.ps1`, so a build that breaks something the unit tests never touch fails before release.

## Known gaps

- Reconnect after a dropped connection has no automated test. A fake local WebSocket server that drops mid-session would cover it.
- "new paragraph" shows as a single line break in Claude Code's input box.
- Pick a target by dragging a crosshair onto a window ("maybe later").

## Suggestions

- **Undo last phrase:** a voice command ("scratch that") or hotkey that deletes the last delivered phrase. Terminals can take backspaces, and the app knows how much it typed.
- **Usage meter:** minutes dictated today and this month in the tray tooltip, so the bill is never a surprise.
- **Start and stop sounds:** a short click, for when you can't see the tray.
- **Language by target:** a profile per target rule, e.g. Polish for one window and English everywhere else.
- **Microphone level in the tray icon,** to catch a muted or wrong mic before a minute of talking is lost.
- **Code signing and a winget package,** to remove the SmartScreen warning and make installing a one-liner.
