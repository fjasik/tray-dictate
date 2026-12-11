# TrayDictate: plan

A Windows tray app for dictation. Press **F7**, talk, and ElevenLabs transcribes it with proper punctuation. Text goes into a window or terminal pane you picked, one phrase at a time, while you keep using the mouse and keyboard elsewhere.

Status: **planning, no code yet.** Open items are marked **Q:**.

---

## 1. Goals and non-goals

**Goals**
- **No setup.** One standalone `.exe` with nothing to install and no runtime required.
- **Settings in one text file.** It ships with every setting listed, commented out at its default, like `sshd_config`. Uncomment a line to change it. The tray menu stays tiny.
- **Good transcription.** ElevenLabs Scribe only, mostly English with occasional Polish. Punctuation is inferred by Scribe from how you speak; you never say "comma".
- **Text appears while you talk.** Each finished phrase is sent as soon as you pause.
- **Doesn't take over the PC.** While dictating, the mouse and keyboard stay free. Terminal targets get text without needing to be in front.
- **Targets a specific pane.** Text can go to one Windows Terminal tab, or one pane of a split tab. Works with any terminal app.
- **Never sends a message by itself.** By default the tool cannot send a plain Enter. Allowing it is a config option.
- **For other people too.** MIT licence, README written for strangers.

**Non-goals (v1)**
- Other speech-to-text providers, a local model, or offline use.
- Editing commands ("scratch that"). Text is sent immediately, so there's nothing to edit.
- An installer, auto-update, macOS or Linux, code signing. The README explains the SmartScreen warning.

---

## 2. What it looks like

### 2.1 Tray icon
| Icon | Meaning |
|---|---|
| Grey | Idle |
| Red | Recording |
| Yellow | Finishing (waiting for the last phrase) |
| Red with "!" | Error. Hover for the message |

Hovering shows: `TrayDictate: Idle · target: claude (WT tab 2, pane 1) · profile: default`.
The icon is set to always show on the taskbar instead of hiding behind the `^` arrow (§7.4). This can be turned off in the config.

### 2.2 Right-click menu
```
TrayDictate: Idle                  (status, greyed out)
Target: claude — huddle (pinned)   (status, greyed out)
───────────────────
Choose target          ▸  (see §7.2)
Configure…
Help / About
Exit
```
- **Choose target ▸** opens the target submenu (§7.2).
- **Configure…** opens the config file in the default editor (Notepad if none). Changes apply **as soon as you save**. If a line is invalid, a balloon shows the line number and the last valid config stays in use.
- **Help / About** opens the GitHub page.
- **Exit** quits.

Everything else is in the config. There's no profile submenu; profiles exist in the config just in case.

### 2.3 Hotkeys (defaults, all configurable)
| Key | Action |
|---|---|
| **F7** | Start/stop dictation (toggle mode), or hold to talk (hold mode) |
| **Ctrl+F7** | Pin the pane or window you're in right now (§7.2) |
| **Ctrl+Shift+F7** | Unpin, going back to the configured default target |

Hotkeys are swallowed, so F7 never reaches the app in front.

### 2.4 First run
1. Run `TrayDictate.exe`. The tray icon appears, and the app writes the default config to `%APPDATA%\TrayDictate\tray-dictate.conf`.
2. No API key yet, so it opens the config with a balloon: "Paste your ElevenLabs API key into `api_key`, then save." `ELEVENLABS_API_KEY` from the environment works too.
3. On save, it checks the key against ElevenLabs. Then: "Ready. Press F7 to dictate."

### 2.5 Everyday use
1. Focus a Claude Code pane (or pin one with Ctrl+F7) and press **F7**. The icon turns red.
2. Talk. About ½–1 s after each pause, the finished phrase appears in the target.
3. Switch to the browser if you like; text keeps landing in the target pane.
4. Press **F7** again. The icon turns yellow while the last phrase arrives, then grey. **No Enter is sent.**

---

## 3. Config file

### 3.1 How it works (the `sshd_config` model)
- **Location:** `%APPDATA%\TrayDictate\tray-dictate.conf`. Written once, if it doesn't exist.
- **Defaults are commented out.** Every setting is listed as `# key = default` with a short comment. Uncommenting and editing a line overrides it. Deleting the whole file brings the defaults back on next start.
- **Defaults live in the code, defined once.** The exe holds one table of settings (name, type, default, allowed values, help text). That table:
  - generates the commented default file,
  - checks every value when loading,
  - generates the settings reference in the README, so docs and code can't drift apart.
- **New version, new settings:** the user's file is never rewritten. New settings just use their defaults. Each start also writes an up-to-date `tray-dictate.conf.defaults` next to it, for reference.
- **Live reload:** the app notices when the file is saved (half-second debounce), reloads, and applies. Changing the hotkey re-binds right away. Changes reach a running dictation only for safe settings, like filler handling; the rest apply from the next dictation.

### 3.2 Syntax
- `[section]` headers and `key = value` lines. `#` starts a comment.
- Value types: `yes`/`no`, numbers, durations (`600ms`, `0.6s`, `60s`), strings (quotes optional, needed for leading or trailing spaces), and lists (comma-separated, or one per line in list sections).
- Unknown keys give a warning balloon and are ignored. A bad value is an error: the whole file is rejected and the last good config stays.

### 3.3 Profiles
- There is always a built-in profile called **`default`**: the commented values plus whatever you uncomment in the normal sections.
- You can add `[profile NAME]` sections that override any `section.key`. For example, a `polish` profile that switches the language and filler handling.
- `active_profile = default` in `[general]` picks one. Switching profiles means editing this line and saving.
- **Q:** a `Profile ▸` submenu in the tray for one-click switching? Left out for now to keep the menu minimal.

### 3.4 Generated default file (draft)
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

# Log transcript text to the log file (for debugging). Off = only events.
# log_transcripts = no

[elevenlabs]
# Your API key. Leave empty to use the ELEVENLABS_API_KEY environment variable.
# api_key =

# scribe_v2_realtime | scribe_v3_live
# model = scribe_v2_realtime

# en | pl | auto
# language = en

# How long a pause ends a phrase, i.e. when text gets sent. 0.2s – 3s.
# phrase_pause = 0.6s

[hotkeys]
# Key names: F1–F24, Pause, ScrollLock, Mouse4, Mouse5, or combos like Ctrl+Alt+D.
# dictate = F7
# pick_target = Ctrl+F7
# unpin_target = Ctrl+Shift+F7

# toggle = press to start, press to stop.  hold = talk while the key is held.
# mode = toggle

[recording]
# Microphone name (or part of it). Empty = Windows default input device.
# microphone =

# Stop automatically after this long without speech (avoids paying for silence).
# auto_stop_after_silence = 60s

[output]
# Where text goes when nothing is pinned. Rules can be combined with "&":
#   active            = the window/pane in front when you press the dictate key
#   process:NAME      = a console running NAME            e.g. process:claude
#   title:PATTERN     = tab/console title matches (* ?)   e.g. title:*huddle*
#   folder:PATH       = console's working folder           e.g. folder:C:\code\huddle
# Several matches -> the one you used most recently.
# target = active

# Remember a pinned target across restarts (as a rule built from the pin).
# remember_pin = yes

# How a line break is typed into terminals.
#   shift_enter     = Shift+Enter (Claude Code: new line without sending)
#   backslash_enter = "\" then Enter (needs allow_enter = yes)
#   enter           = plain Enter (needs allow_enter = yes)
# newline = shift_enter

# Allow the tool to press a plain Enter at all. With "no", it can never send a message.
# allow_enter = no

# Restore your clipboard after a clipboard-paste delivery.
# restore_clipboard = yes

[text]
# What to do with filler sounds (um, uh, erm, hmm):
#   remove | keep | dash (" — ") | ellipsis ("…")
# fillers = remove

# Lowercase a phrase's first word when it continues the previous sentence.
# smart_case = yes

[voice_commands]
# Spoken phrases that produce formatting instead of words.
# Only counted when said with a short pause before and after (like Dragon).
# Say "literal" first to type the words instead, e.g. "literal new line".
# enabled = yes
# pause_required = 250ms
# escape_word = literal

[commands]
# phrase = action.  Actions: text:"...", newline, paragraph, bullet, numbered,
#                            wrap:"*" (toggle on/off pairs), key:Tab, key:Esc, off
# new line          = newline
# new paragraph     = paragraph
# next item         = bullet
# next element      = bullet
# bullet            = bullet
# numbered item     = numbered
# open quote        = text:"\""
# close quote       = text:"\""
# open paren        = text:"("
# close paren       = text:")"
# open bracket      = text:"["
# close bracket     = text:"]"
# italics on        = wrap:"*"
# italics off       = wrap:"*"
# bold on           = wrap:"**"
# bold off          = wrap:"**"
# code on           = wrap:"`"
# code off          = wrap:"`"
# code block        = text:"```"

# [profile polish]
# elevenlabs.language = pl
# text.fillers = ellipsis

[keyterms]
# Words to recognise better (names, jargon). One per line, no quotes.
# Everything below this line is the word list.
# ElevenLabs
# Claude
```
`[keyterms]` is always the **last section**. Every line under it (except `#` comments) is one word or phrase, so you can paste in a list. Generic examples are commented out.

### 3.5 The config classes
- `SettingDef<T>`: name, section, type, default, check, help text.
- `Settings`: a typed object built from the defaults, then the file's sections, then the active profile.
- `ConfigParser`: reads lines, reporting the line number and column on errors. Handles `[section]`, `[profile NAME]`, `key = value`, comments, and list sections (`[commands]`, `[keyterms]`).
- `ConfigWriter`: produces the commented default file from the table of `SettingDef`s.
- `ConfigWatcher`: notices saves, waits a moment, re-parses, and swaps in the new settings in one step. Errors give a balloon and the old settings stay.
- All of this is covered by unit tests: parsing, profile merging, errors, and checking that the written defaults re-parse to the defaults.

---

## 4. Architecture

```
            ┌───────────────┐   key/mouse   ┌──────────────┐
            │  HotkeyHook   │──────────────▶│  Controller  │◀── TrayUi (icon, 3-item menu)
            └───────────────┘               │ state machine│◀── ConfigWatcher (Settings)
                                            └──┬────────┬──┘
                                   start/stop  │        │ text pieces
                          ┌────────────────────▼─┐   ┌──▼────────────────┐
  Mic ──▶ AudioCapture ──▶│ ScribeRealtimeClient │──▶│ TextProcessor     │
  (NAudio, 16k mono)      │ (WebSocket)          │   │ (commands, fillers│
                          └──────────────────────┘   │  spacing, case)   │
                                                     └──┬────────────────┘
                                                     ┌──▼──────────────┐
                                                     │ Delivery        │──▶ Console input (no focus)
                                                     │ (per target)    │──▶ Clipboard paste (needs focus)
                                                     └─────────────────┘
```

- **UI thread:** WinForms message loop, the tray icon, and the low-level hooks. Hooks only post events and return quickly.
- **Audio thread:** NAudio capture, sending 100–250 ms chunks into a buffer.
- **Network task:** async WebSocket send and receive.
- **Delivery:** one ordered queue per target.
- **Controller:** `Idle → Starting → Recording → Finishing → Idle` (+ `Error`). Never two sessions at once.

### Project layout
```
tray-dictate/
  src/TrayDictate/            net9.0-windows WinForms, no forms except the tray
    App/        Program.cs, Controller.cs, SingleInstance.cs
    Config/     SettingDef.cs, Settings.cs, ConfigParser.cs, ConfigWriter.cs, ConfigWatcher.cs
    Ui/         TrayUi.cs, TargetPicker.cs (crosshair overlay), Icons/
    Input/      KeyboardHook.cs, MouseHook.cs, KeyName.cs
    Audio/      AudioCapture.cs, SilenceWatchdog.cs
    Stt/        ScribeRealtimeClient.cs, ScribeMessages.cs
    Text/       TextProcessor.cs, VoiceCommands.cs, Fillers.cs
    Delivery/   ITarget.cs, ConsoleTarget.cs, ClipboardTarget.cs, TargetResolver.cs, WtPaneLocator.cs
    Platform/   Native.cs (Windows API calls), TrayPromotion.cs, Autostart.cs
  tests/TrayDictate.Tests/    xUnit
  spikes/                     Phase 0 experiments, not shipped
  .github/workflows/          build, test, release
  README.md  PLAN.md  LICENSE  .gitignore
```
Dependencies: NAudio for audio. Everything else is built into .NET.

---

## 5. Speech-to-text: ElevenLabs Scribe Realtime

Checked against the API reference on 2026-12-11.

- **Endpoint:** `wss://api.elevenlabs.io/v1/speech-to-text/realtime`, header `xi-api-key`.
- **Connection settings (query string):**
  - `model_id`: from config.
  - `audio_format=pcm_16000`.
  - `language_code`: omitted when `auto`.
  - `commit_strategy=vad`: the server ends a phrase at each pause.
  - `vad_silence_threshold_secs`: from `phrase_pause`.
  - `include_timestamps=true`: per-word timing, for voice commands and fillers.
  - `keyterms=[…]`: the custom word list.
  - `no_verbatim`: `true` only when `fillers = remove`. For `keep`, `dash` and `ellipsis` we need the fillers in the transcript and handle them ourselves.
- **Punctuation:** Scribe infers it from the speech itself. There are no spoken punctuation commands by default; users can add them in `[commands]`.
- **Sending audio:** `input_audio_chunk` messages (`audio_base_64`, `commit:false`, `sample_rate:16000`) every 100–250 ms. The first chunk carries `previous_text`: up to 50 characters of the last text sent to this target.
- **Receiving:** finished phrases with word timings go to the TextProcessor. In-progress text (`partial_transcript`) is shown only in the hover text. Errors (`auth_error`, `quota_exceeded`, `rate_limited`, `session_time_limit_exceeded`, …) put the icon in the error state and show a balloon.
- **Stopping:** an empty chunk with `commit:true`, wait up to 3 s for the last phrase, then close.
- **Limits:** the server closes after 15 s with no messages, which doesn't matter because audio streams the whole time. A maximum session length exists but isn't documented; if a session ends, reconnect without losing the audio in between. The connection is opened per dictation.
- **Pricing:** check the pricing page before the README states any numbers.

---

## 6. Text processing

### 6.1 Voice commands (the Dragon model)
For each finished phrase with word timings:
1. Lowercase and strip punctuation for matching only. Scribe will hear "New line." with a capital and full stop.
2. Find the longest matching `[commands]` phrase.
3. It counts as a command only if there's a gap of at least `pause_required` before it (or it starts the phrase) **and** after it (or it ends the phrase).
4. The `escape_word` directly before it cancels it: the words are typed as spoken.
5. Remove the punctuation Scribe added around the command, e.g. "items, new line." becomes `items` + line break.

Actions: `text:"…"`, `newline`, `paragraph` (two newlines), `bullet` (newline + `- `), `numbered` (newline + `1. `, `2. `…, reset each dictation), `wrap:"x"` (toggle pairs), `key:Tab|Esc|…`, and `off` (disables a default). `key:Enter` is refused unless `allow_enter = yes`.

### 6.2 Fillers
With `fillers ≠ remove`, words matching `um|uh|erm|er|hmm|mm` (Scribe's spelling to be checked in Phase 0) become nothing, ` — ` or `…`. Repeated fillers in a row collapse into one.

### 6.3 Spacing and capitals
- One space between phrases. No space after `( [ "` or before `) ] " . , ? ! :`.
- Capitalise after a line break, list item, or `. ? !`.
- `smart_case`: Scribe capitalises the first word of every phrase. Lowercase it when the phrase continues a sentence. A heuristic, to be tuned in Phase 3.

---

## 7. Targets and delivery

### 7.1 Target types
| Type | Covers | How text gets in | Needs focus? |
|---|---|---|---|
| `ConsoleTarget` | A console session: conhost, or one Windows Terminal pane | Attach to the console and write key events straight into its input | **No** |
| `ClipboardTarget` | Any other window | Save the clipboard, set the text, bring the window forward if needed, press Ctrl+V, restore the clipboard | Yes |

If writing to a console fails, it falls back to the clipboard. If the target is gone, the text goes to the clipboard and a balloon says so.

### 7.2 Choosing a target (draft, being decided)

The text goes to, in order: **the pin**, if one is set and still running; otherwise the config's **`target` rule**; otherwise the **window active when F7 was pressed**.

**Ways to set a pin:**
| # | How | Where | Notes |
|---|---|---|---|
| 1 | **Pin current**: press Ctrl+F7 while in the pane | hotkey + menu | Uses the focused pane, worked out as in §7.3. No crosshair needed |
| 2 | **Pick with mouse…**: crosshair overlay, the window or pane under the cursor is highlighted, click to pin, Esc to cancel | menu | Same pane lookup (§7.3), for a pane that isn't focused |
| 3 | **Pick from list**: menu entries for open terminal sessions, built when the menu opens: `claude — huddle-beacon · WT tab 2 · pane 1 · C:\code\huddle` | menu | Always works. Labels come from the console title, folder and program |
| 4 | **`tray-dictate here`**: run the exe with `here` inside the pane. It tells the running instance "this console" over a local pipe | command line | Exact, no guessing. Can be put in a shell profile or a Claude Code startup command |
| 5 | **Config rule** `target = process:claude & folder:C:\code\huddle` | config | Survives restarts and new sessions. Matched fresh on each F7 |

**Choose target ▸ submenu:**
```
✓ Follow active window          (no pin; config rule applies if set)
  Pin current pane       Ctrl+F7
  Pick with mouse…
  ── Terminal sessions ──
  claude — huddle-beacon · tab 2 · pane 1
  claude — Pingvault · tab 3
  pwsh — C:\Users\Pingwin\code
  ──
  Unpin                  Ctrl+Shift+F7
```

**Pin lifetime:** a pin points at a specific process, so it ends when that process exits. With `remember_pin = yes`, pinning also saves a rule (program + folder) to a separate state file, so the target survives restarts and new Claude sessions in the same folder.

**Feedback when pinning:** the pinned pane's window flashes briefly in the taskbar, and a balloon says "Target: claude — huddle-beacon (tab 2, pane 1)". Nothing is typed into the pane.

### 7.3 Finding the exact Windows Terminal pane (Phase 0)
Each pane is a separate console. Writing to it is simple once we know **a process ID inside that pane**. Mapping "the pane I clicked" to that process:
- **A. Match screen text.** Read the pane's visible text through Windows' accessibility interface (UI Automation), read each candidate console's screen buffer, and pick the match.
- **B. Window ownership + title.** Each pane's console window is owned by the Windows Terminal window, which narrows it to one Terminal window. The pane title from UI Automation, matched against each console's title, picks the pane. Weak when two panes share a title.
- **C. Fallback:** take the window only, or use the most recently active console process in that window.

Candidates: processes attached to a console, grouped by console. Prefer the deepest process (the shell or `claude`).

### 7.4 Writing into a console
- Attach to the console, write Unicode key events (down/up pairs), detach. All console writes share one lock, because attaching affects the whole process.
- **Line breaks:** `shift_enter` by default, an Enter key event with the Shift flag. Phase 0 must confirm Claude Code inside Windows Terminal sees it as Shift+Enter. In PowerShell (PSReadLine), Shift+Enter adds a line without running it. In `cmd`, it would run the line; the README warns about this.
- **Plain Enter** can only be sent when `allow_enter = yes`. This is enforced in one place (the delivery layer), so no other code path can bypass it.

---

## 8. Platform details

- **Hotkeys:** low-level keyboard and mouse hooks. A key counts as pressed only when it wasn't already down (ignores key repeat). The hotkey is swallowed. Hooks are reinstalled after sleep. Admin windows can't be reached by hooks (a Windows limit), which the README documents.
- **Start with Windows:** a per-user `HKCU\…\Run` registry entry, synced from `start_with_windows`.
- **Pinned tray icon:** Windows 11 stores each tray icon's visibility per app under `HKCU\Control Panel\NotifyIconSettings\<id>` (`ExecutablePath`, `IsPromoted`). After the icon first appears, the app finds its own entry and sets `IsPromoted=1` when `pin_tray_icon = yes`. It only touches its own entry. If Explorer ignores the change, the app just logs it.
- **Single instance:** a named mutex. A second launch exits after showing a balloon from the first one.
- **Logs:** `%APPDATA%\TrayDictate\logs\`, rolling over 7 days. No transcript text unless `log_transcripts = yes`.

---

## 9. Errors

| Situation | What happens |
|---|---|
| No API key | F7 opens the config with a balloon pointing at `api_key` |
| Bad key, quota used up, rate limited | Error icon + balloon with the reason. Recording stops |
| Network drop | Buffer audio, reconnect up to 3 times, then stop with an error. Text already sent stays |
| Mic missing or in use | Error icon + balloon listing available microphones |
| Bad config line | Balloon with line number. The last good config stays in use |
| Target gone or console write fails | Clipboard fallback + balloon |

---

## 10. Build and release

- **Build:** `dotnet publish src/TrayDictate -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`.
  - The result is one exe of about 60–70 MB. No .NET install needed and no extra files beside it.
  - Native AOT, which would give a smaller compiled exe, isn't possible with WinForms.
- **CI:** GitHub Actions (`windows-latest`). Build and test on every push to `main`. A `v*` tag publishes the exe to GitHub Releases.
- **Workflow:** push straight to `main`.
- **Licence:** MIT.

## 11. Testing
- **xUnit:** config (parse, profiles, errors, the written defaults re-parse), the TextProcessor (commands, escape word, fillers, spacing and capitals) using recorded Scribe messages as test data, and the `allow_enter` safeguard.
- **Manual checklist (README):** a split pane in Windows Terminal with Claude Code, conhost, the VS Code terminal, a browser text box, hold mode, unplugging the mic, a bad key, losing the network mid-dictation, editing the config while dictating.

---

## 12. Phased plan

Each phase ends with something you can **run and check**, gets pushed to `main`, and is tagged when the "Done when" list passes. Later phases depend on earlier ones, in order. Phase 2 is the first one useful day to day.

### Phase 0: Spikes (prove the risky parts)
**Goal:** find out, before building the app, whether background typing and pane lookup work.
**Deliverables** (in `spikes/`, small console programs, not shipped):
| Spike | Proves | Pass if |
|---|---|---|
| S1 `console-inject` | Attaching to a console and writing key events into it | "hello from tray" appears in Claude Code in a **split** Windows Terminal pane while a browser is in front, with nothing typed into the other pane |
| S2 `shift-enter` | Line break without sending | Claude Code shows a line break and doesn't send. Also checked in pwsh and cmd |
| S3 `pane-locate` | Focused or clicked pane → its process | Finds the right pane with option A (screen text) or B (title) from §7.3, in a tab split into 2+ panes |
| S4 `here-pipe` | Pin from inside the pane | `spike here` in a pane passes its console identity to another process, which can then write to it. Also tried via Claude Code's `!` shell command |
| S5 `scribe-live` | Live transcription | Mic → finished phrases on screen, with word timings and the `keyterms` list. Shows how Scribe spells "um" and "uh" |
| S6 `tray-promote` | Always-visible tray icon | Setting `IsPromoted=1` puts the icon on the taskbar and it stays after Explorer restarts |

**Done when:** `spikes/RESULTS.md` records pass/fail and notes for each spike, and the plan is updated: which pane lookup to use, which ways of pinning stay in v1, and the Shift+Enter verdict.

### Phase 1: Skeleton + config, `v0.1.0`
**Goal:** a tray app that runs and is configured, but doesn't dictate yet.
**Deliverables:**
- `src/TrayDictate` (.NET 9 WinForms) and `tests/TrayDictate.Tests` (xUnit).
- Tray icon (grey) and menu: status lines, Choose target ▸ (greyed out placeholder), Configure…, Help / About, Exit.
- Config system: the settings table, the parser (`[section]`, `[profile NAME]`, `[keyterms]` last), writing the commented defaults, `tray-dictate.conf.defaults`, live reload, errors with line numbers.
- API key from config or env var, checked on save. The no-key balloon opens the config.
- `start_with_windows`, `pin_tray_icon`, single instance, rolling logs.
- CI: build and test on push. The publish script makes the single-file exe.

**Done when:** the published exe runs on a clean user profile, writes the config, and applies edits on save. A bad line shows its line number. A wrong key shows an error. Exit leaves no process behind. Config tests pass, including that the written defaults re-parse to the defaults.

### Phase 2: Dictation MVP, `v0.2.0` (first usable version)
**Goal:** F7 → talk → text appears in the window in front.
**Deliverables:**
- Keyboard and mouse hooks, F7 toggle and hold modes, key swallowing, ignoring key repeat, hooks reinstalled after sleep.
- Audio capture (NAudio, 16 kHz mono), mic choice, silence auto-stop.
- The ElevenLabs Scribe realtime connection (pause-based phrases, word timings, keyterms, language, model), a clean stop, error mapping.
- Basic text joining (spaces between phrases) → **clipboard paste into the window active at start**, with clipboard restore.
- Icon states (grey, red, yellow, "!"). Live in-progress text in the hover text.

**Done when:** dictating 2 minutes into Notepad and into a focused Claude Code pane gives punctuated text phrase by phrase. Hold mode works. Pulling the mic out or using a bad key gives a readable error. Silence auto-stops after `auto_stop_after_silence`.

### Phase 3: Background delivery + targets, `v0.3.0`
**Goal:** text goes into a chosen terminal pane while you work in another window.
**Deliverables:**
- `ConsoleTarget` (direct console writes, one shared lock, Unicode), the `newline` setting, and the `allow_enter` safeguard in one place.
- Pane lookup (the winning option from Phase 0), the target resolver (pin → rule → active window), clipboard fallback.
- The Choose target ▸ submenu: Follow active, Pin current (Ctrl+F7), Pick with mouse…, session list, Unpin. Plus `tray-dictate here`, if S4 passed.
- Config `target` rules (`process:`, `title:`, `folder:`, `&`), `remember_pin` with the state file, pin feedback (flash + balloon), and handling for a target that's gone.

**Done when:** with two Claude Code panes in a split tab, pinning pane 2 and dictating while browsing in Chrome puts all the text in pane 2, nothing in pane 1, and no Enter is ever sent. Each of the pin methods works. Closing the target gives a clipboard fallback + balloon. A `remember_pin` rule survives a restart.

### Phase 4: Text processing, `v0.4.0`
**Goal:** dictated text comes out properly formatted.
**Deliverables:**
- Voice commands with pause detection, the escape word, punctuation cleanup around commands, and all action types (`text`, `newline`, `paragraph`, `bullet`, `numbered`, `wrap`, `key`, `off`).
- Filler handling (`remove`, `keep`, `dash`, `ellipsis`), with fillers kept in the transcript when not removing.
- Spacing rules and `smart_case`.
- Profiles applied at the start of each dictation. Keyterms reloaded mid-session with `update_keyterms`.
- Recorded Scribe sessions saved as test data. Unit tests for each rule.

**Done when:** dictating "shopping list, next item eggs, next item milk, new paragraph, italics on, done, italics off" gives a dash list and `*done*`. "literal new line" types the words. Saying "a new line of products" in one breath stays as words. Each filler mode does what it says. All TextProcessor tests pass.

### Phase 5: Hardening, `v0.5.0`
**Goal:** it survives daily use.
**Deliverables:** reconnect with buffered audio (3 tries), handling the session time limit, picking up config changes mid-dictation, recovery after sleep and resume, retries when the clipboard is locked, a log review (no transcript text by default), and a pass over all the error balloons.
**Done when:** the manual checklist in §11 passes, including losing Wi-Fi mid-dictation, sleep and resume, editing the config while recording, and an 8-hour session without leaking memory or file handles.

### Phase 6: Release, `v1.0.0`
**Goal:** a stranger can download it and get it working.
**Deliverables:** a README (what it is, GIF, download, first run, generated settings reference, the commands table, pinning a target, FAQ covering SmartScreen, admin windows, `cmd` with Shift+Enter, and cost), a CI release workflow (a `v*` tag publishes the exe to GitHub Releases), and an icon set.
**Done when:** a fresh Windows 11 user (or VM) goes from the README to dictating into Claude Code in under 5 minutes.
