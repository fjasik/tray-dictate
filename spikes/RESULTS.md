# Phase 0: spike results

Run on 2026-12-11. Windows 11 Pro 26300, Windows Terminal, Claude Code 2.1.x, Windows PowerShell 5.1.
Tool: `spikes/Spikes` (`Spikes.exe list | inject | newline | raw | read | locate | tray | scribe`).
Test setup: a separate Windows Terminal window with a split tab, Claude Code on the left and PowerShell on the right, while a different window was in front.

| Spike | Result | Notes |
|---|---|---|
| S1 background typing | **PASS** | Attaching to the console and writing key events put text into the right pane only, with no focus needed. Polish characters (`zażółć`) confirmed visually |
| S2 line break | **PASS, with a change** | Claude Code treats Shift+Enter written this way as **plain Enter and sends the message**: the Shift flag doesn't survive Claude Code's input handling. **Ctrl+J** gives a line break without sending (confirmed visually). PowerShell handles Shift+Enter correctly (continuation line, nothing runs) |
| S3 finding the pane | **PASS (option A)** | Read the focused pane through UI Automation, then matched its visible text against each console's screen buffer: correct pane 100% vs 0%, and 60% vs 0%. Option B (titles) **fails**, because the tab title (`SpikeClaude`) differs from the console title Claude Code sets |
| S4 live transcription | **PENDING** | Code ready (`Spikes.exe scribe 60 Huddle Pingwin`). Reads the key from `ELEVENLABS_API_KEY` or the `TrayDictate/ElevenLabs` Credential Manager entry. Waiting for an account |
| S5 always-visible tray icon | **PASS** (confirmed visually: shown on the taskbar, not in the overflow) | The `NotifyIconSettings` entry for the exe appeared within a few seconds of showing the icon. `IsPromoted=1` was set |

## Findings that change the plan
- **Line break style depends on the program.** Default `newline = auto`: Ctrl+J for Claude Code, Shift+Enter for PowerShell. Overridable per program in config.
- **Shift+Enter is not safe in Claude Code.** It sends the message. Never use it there.
- **Pane lookup = option A** (match screen text). Option B is dropped. Pick the best score; the lookup fails if the best is under ~30%.
- **Claude Code's process name isn't always `claude.exe`.** While it updates itself it runs as `claude.exe.old.<n>`. Match process names by prefix.
- **Listing consoles is cheap:** attaching to each process found all sessions in about 1 s. Console titles are Claude Code's session titles, which make good labels for the list.
