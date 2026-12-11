<p align="center"><img src="assets/icon.png" width="96" alt=""></p>

# TrayDictate

**Press F7, talk, and your words appear, punctuated, in the terminal pane or window you chose, while you keep using your mouse and keyboard for something else.**

A small Windows tray app for dictation, built for terminal tools like [Claude Code](https://claude.com/claude-code) but useful anywhere. Speech is transcribed live by [ElevenLabs Scribe](https://elevenlabs.io/speech-to-text), so you get real punctuation and capitals, and text arrives a phrase at a time as you pause.

- **One `.exe`.** No installer and no runtime to install. Lives in the tray.
- **Types into a terminal in the background.** Pin a Windows Terminal pane (even one half of a split tab), then switch to your browser: text keeps landing in the pane.
- **Never sends your message.** It never presses Enter unless you explicitly allow it.
- **Spoken formatting.** "next item" starts a `- ` list, "new line", "italics on/off", quotes, brackets… These only count when you pause around them, so "a new line of products" stays as words.
- **Fillers** (um, uh) removed, or turned into `—` / `…` if you prefer.
- **One text config file**, `sshd_config` style: every option is listed, commented out, with its default.

## Get started

1. Download `TrayDictate.exe` from [Releases](../../releases) and put it anywhere (e.g. `C:\Tools`).
2. Run it. Windows SmartScreen may warn about an unsigned app: **More info → Run anyway**.
3. A **Set API key** dialog opens. Create a key at [elevenlabs.io → API keys](https://elevenlabs.io/app/settings/api-keys). Giving it access to **Speech to Text only** is enough. Paste it and click **Test & save**.
4. Click into a window or terminal, press **F7**, talk, and press **F7** again to stop.

The key is stored encrypted in **Windows Credential Manager** (as `TrayDictate/ElevenLabs`), never in the config file. You can also set it from a terminal with `cmdkey /generic:TrayDictate/ElevenLabs /user:elevenlabs /pass`, or put it in the `ELEVENLABS_API_KEY` environment variable.

## Using it

| Key | Does |
|---|---|
| **F7** | Start / stop dictation (or hold to talk, with `mode = hold`) |
| **Ctrl+F7** | Pin the pane or window you're in as the target |
| **Ctrl+Shift+F7** | Unpin |

All three are configurable, and mouse side buttons (`Mouse4`, `Mouse5`) work too.

**Tray icon:** grey = idle · red = recording · yellow = finishing · red with "!" = error (hover for details).

**Right-click menu:** Choose target ▸ · Set API key… · Configure… · Help / About · Exit.

### Where the text goes

In order of priority:

1. **The pinned target**, if any. Pin with **Ctrl+F7** while you're in the pane, or from the tray menu: **Choose target ▸ Pin a pane or window…** (a hint bar appears; click the pane), or pick a session from the list there. Pins are remembered as *program + folder*, so they survive restarts and pick up the next Claude Code session in the same folder.
2. **The `target` rule** in the config, e.g. `target = process:claude & folder:C:\code\myproject`.
3. **The window in front** when you pressed F7.

Terminals (Windows Terminal panes, classic consoles) are typed into **directly, in the background**. Other windows get the text pasted with Ctrl+V, which needs them in front, so TrayDictate brings them forward and restores your clipboard afterwards.

### Voice commands

Say these **with a short pause before and after**. Say **"literal"** first to type the words instead ("literal new line").

| Say | You get |
|---|---|
| new line | line break (Ctrl+J in Claude Code, Shift+Enter in PowerShell: never sends) |
| new paragraph | blank line |
| next item / next element / bullet point | new line + `- ` |
| numbered item | new line + `1. `, `2. `, … |
| open quote … close quote | `"…"` |
| open paren … close paren / open bracket … close bracket | `(…)` / `[…]` |
| italics on/off · bold on/off · code on/off | `*…*` · `**…**` · `` `…` `` |
| code block | ```` ``` ```` |

Punctuation comes from how you speak, so there's no need to say "comma". Add your own commands, or switch any of these off, in the `[commands]` section of the config.

### Costs and safety limits

ElevenLabs bills for the audio streamed while you dictate (see their pricing page). To avoid surprises, TrayDictate stops by itself after **5 minutes** (`max_duration`; set `0` for no limit) and after **60 s without speech**. A TV or video playing in the background counts as speech, which is why the hard limit exists.

## Configuration

**Configure…** in the tray menu opens `%APPDATA%\TrayDictate\tray-dictate.conf` in your editor. Every setting is listed, commented out at its default. Uncomment a line and change it, then **save: it applies immediately**. If a line is invalid, a notification shows the line number and the previous settings stay in use. Delete the file to get the defaults back.

<!-- default-config:start -->
```ini
# TrayDictate configuration
# Every setting is shown at its default value, commented out.
# Uncomment a line and change it to override. Save: it applies immediately.
# Full reference: https://github.com/fjasik/tray-dictate#configuration

[general]
# Which [profile NAME] section to apply on top of these settings.
# active_profile = default

# Start TrayDictate when you log in to Windows.
# start_with_windows = no

# Keep the tray icon always visible instead of in the hidden "^" overflow.
# pin_tray_icon = yes

# Play a short chime when dictation starts and stops.
# sounds = yes

# Write transcript text to the log file (for debugging). Off = only events.
# log_transcripts = no

[elevenlabs]
# The API key is NOT set here: use the tray menu "Set API key…" (stored in
# Windows Credential Manager), or the ELEVENLABS_API_KEY environment variable.

# Speech-to-text model.
# model = scribe_v2_realtime

# Main language as a code (en, pl, de, …) or auto to detect it.
# language = en

# Another language you sometimes mix in, e.g. pl. Empty = none.
# secondary_language = 

# How long a pause ends a phrase, i.e. when text gets typed. 0.2s – 3s.
# phrase_pause = 0.6s

# Type what you have after this long even without a pause (keeps background noise
# from holding text back). 3s – 30s.
# max_phrase = 10s

[hotkeys]
# Key names: F1–F24, Pause, ScrollLock, Insert, Mouse4, Mouse5, letters/digits,
# with modifiers like Ctrl+Alt+D. The keys are swallowed: the app in front never sees them.
# dictate = F7

# Pin the pane or window you are in right now as the target.
# pin_target = Ctrl+F7

# Forget the pinned target.
# unpin_target = Ctrl+Shift+F7

# toggle = press to start, press to stop.  hold = talk while the key is held.
# mode = toggle

[recording]
# Microphone name (or part of it). Empty = the Windows default input device.
# microphone = 

# Hard limit for one dictation, whatever is heard (a TV never counts as silence,
# so this is the safety net against a forgotten hotkey). 0 = unlimited.
# max_duration = 5m

# Stop automatically after this long without speech (avoids paying for silence).
# 0 = never.
# auto_stop_after_silence = 60s

[output]
# Where text goes when nothing is pinned. Rules can be combined with "&":
#   active          = the window/pane in front when you press the dictate key
#   process:NAME    = a console running NAME           e.g. process:claude
#   title:PATTERN   = console title matches (* ?)      e.g. title:*huddle*
#   folder:PATH     = console's working folder         e.g. folder:C:\code\huddle
# Several matches -> the one used most recently. No match -> active.
# target = active

# How a line break is typed into terminals.
#   auto        = Ctrl+J for Claude Code, Shift+Enter for PowerShell
#   ctrl_j      = Ctrl+J
#   shift_enter = Shift+Enter (NOT safe in Claude Code: it sends the message)
#   enter       = plain Enter (needs allow_enter = yes)
# newline = auto

# Allow the tool to press a plain Enter at all. With "no" it can never send a message.
# allow_enter = no

# Put your clipboard back after a clipboard-paste delivery.
# restore_clipboard = yes

[text]
# What to do with filler sounds (um, uh, erm, mm):
#   remove | keep | dash (" — ") | ellipsis ("…")
# fillers = remove

# Lowercase a phrase's first word when it continues the previous sentence.
# smart_case = yes

[voice_commands]
# Spoken phrases that produce formatting instead of words (the phrases live in [commands]).
# Only counted when said with a short pause before and after, like Dragon.
# Say the escape word first to type the words instead, e.g. "literal new line".

# Turn voice commands on or off.
# enabled = yes

# Minimum pause before a command phrase.
# pause_before = 200ms

# Minimum pause after it (punctuation or the end of a phrase also counts).
# pause_after = 100ms

# Say this before a command phrase to type the words instead.
# escape_word = literal

[commands]
# phrase = action.  Actions: text:"...", newline, paragraph, bullet, numbered,
#                            wrap:"*" (on/off pairs), key:Tab, key:Esc, off (disables a default)
# new line      = newline
# new paragraph = paragraph
# next item     = bullet
# next element  = bullet
# bullet point  = bullet
# numbered item = numbered
# open quote    = text:"\""
# close quote   = text:"\""
# open paren    = text:"("
# close paren   = text:")"
# open bracket  = text:"["
# close bracket = text:"]"
# italics on    = wrap:"*"
# italics off   = wrap:"*"
# bold on       = wrap:"**"
# bold off      = wrap:"**"
# code on       = wrap:"`"
# code off      = wrap:"`"
# code block    = text:"```"

# Profiles override any setting as section.key; pick one with active_profile.
# [profile polish]
# elevenlabs.language = pl
# text.fillers = ellipsis

[keyterms]
# Words to recognise better (names, jargon). One per line, no quotes.
# This section must stay last: every line below it is part of the word list.
# ElevenLabs
# Claude
```
<!-- default-config:end -->

## Good to know

- **Windows running as administrator** can't receive TrayDictate's hotkeys or text. This is a Windows security boundary, and TrayDictate doesn't work around it.
- **Plain `cmd.exe`** has no multi-line input: a dictated line break there would run the line, so use PowerShell or Claude Code.
- **Polish and other languages:** set `language = pl`, or keep `en` and add `secondary_language = pl`.
- **Pane detection** in Windows Terminal reads the focused pane's text through Windows' accessibility interface and matches it to the right console. If it can't tell two panes apart, pick the session from the tray menu.
- Logs are in `%APPDATA%\TrayDictate\logs` (kept 7 days) and contain no transcript text unless you turn on `log_transcripts`.

## Build from source

Requires the .NET 9 SDK.

```powershell
dotnet test tests/TrayDictate.Tests
./publish.ps1          # → publish/TrayDictate.exe (self-contained, single file)
```

[PLAN.md](PLAN.md) has the design; [spikes/RESULTS.md](spikes/RESULTS.md) records the experiments behind it.

## License

[MIT](LICENSE)
