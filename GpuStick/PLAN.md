# GPU Stick: design

A small Windows tray app that says who has the GPU: you, one or more AI sessions, or nobody.
Sessions talk to it through one command, `gpu`.

Status (2026-12-26): all three steps are done.
To understand this, start with `design/mock.html`, then this file; `NOTES.md` says what is built and how.

## What a session does

It puts `gpu run` in front of the GPU command, with a name, a reason and a rough time:

```
gpu run --who Vista --why "Reference render" --for 40m -- dotnet Vista.App.dll ...
```

| Situation | What `gpu run` does |
|---|---|
| Switch off, nobody has the GPU | Registers the job, starts it, and frees the GPU when it ends |
| Other sessions have it, and there is no room | Registers in line with its time, waits, then starts by itself |
| Switch on, or a program of the user keeps the GPU busy | Does not start. Returns exit code 75: "ask the user when to proceed" |
| Switch turned on while it waited in line | The same, when its turn comes |
| `--share 40`, and the others leave room | Starts next to them |
| The app is not running | Does not start. Returns 75, so the session asks |

Other commands: `gpu status` (who has it, who waits, usage and memory) and
`gpu run --wait` (stay in line until the user lets it run).

## When the switch is on

The session asks in chat and keeps `gpu run --wait` in line in the background. Any of these answers it:

- the user says so in chat (the session then runs `gpu run --user-ok`, which the log records)
- the user clicks **Let it run now**
- the user turns the switch off, and the line starts moving

## Rules

- A job has the GPU to itself, unless it says how much it needs (`--share 40`). Jobs with a share run side by side up to
  95% together. The user asked for this on 2026-12-26; the share is the session's own estimate, and nothing enforces it.
- The line is first come, first served. Nobody overtakes, so a job that needs the whole GPU gets its turn.
- Turning the switch on never stops a running job. It only stops new ones from starting.
- A job of several steps uses one `gpu run` per step, so the switch takes effect between steps.
- The GPU is held only while the command runs. There is no separate claim and release, so a session
  cannot forget to give it back.
- If the session or its shell dies, `gpu` stops the job (all its child processes too) and frees the GPU.
- A job past its estimate keeps the GPU. The window shows how far over it is.

## The forgotten switch

The user asked for this on 2026-12-26. Mock: picture 5 in `design/mock.html`.

- When the switch is off and one program has used the GPU heavily for 2 minutes, the app asks "Did you forget the
  switch?", in the window, or as a notification while the window is closed. **Turn it on** turns the switch on;
  **Not me** is remembered for good, and can be undone in the tray menu.
- A session's job never counts as a forgotten switch, and neither does the Windows desktop itself.
- `gpu run` looks at the same thing: while the app asks about a program, no new job starts and sessions ask first.
  A program with "Not me" doesn't count, so jobs do run next to it.
- Windows may hold back notifications during a full-screen game. The check in `gpu run` still works then.

## Getting sessions to use it

The section "Shared GPU" in the global `~/.claude/CLAUDE.md` (added on 2026-12-26 with the user's OK): every GPU job goes
through `gpu run`, in the background; on exit code 75, ask the user and wait. A rule is not a lock: a session that
ignores it still shows up in the window's program list.

A hook that refuses known GPU commands without `gpu run` is possible later, if the rule turns out not to be enough.

## Build

- C#, .NET 10. Three projects: `GpuStick.Core` (line and switch rules, no Windows code, tested),
  `GpuStick.App` (WPF, tray icon), `GpuStick.Cli` (`gpu.exe`). No database, web server or Docker:
  the usual four layers would be too much here.
- `gpu.exe` is next to the app: `%USERPROFILE%\.gpustick\app\gpu.exe`. Sessions use that full path. It is not on the PATH:
  that would only work in sessions started later, and changes a Windows setting for nothing.
- The app owns the state. `gpu` reaches it over a named pipe and never reads its files.
- Switch position and log go in `%USERPROFILE%\.gpustick\`, not in AppData: the Claude desktop app gives
  its sessions a private copy of AppData.
- If the app restarts during a job, the running `gpu` commands register again.
- Starts when the user signs in to Windows, unless they turn that off in the tray menu. The user installs it
  (`install.cmd`), because registry changes made with a Claude session's own tools stay private to Claude too.

## Measured on this PC (2026-12-26)

- `nvidia-smi` gives usage, memory, temperature, power and fan. The app reads the same values from NVML.
- `nvidia-smi` shows N/A for memory per program. The Windows counters do report it, but they added up to
  over 10 GB on an 8 GB card, so the window calls it rough.
- Reading those counters took over 9 seconds from PowerShell for two reads. The app reads them every
  second while the window is open, and every 10 seconds while it is closed and the switch is off.
- Usage was 26% in one reading with no GPU job running, so usage alone can't tell whether the GPU is free.

## Slices

1. Tray app with the switch, usage, memory and program list, started with Windows, and the forgotten-switch reminder. Built.
2. `gpu run`, `gpu status`, the line with shares, the "who has it" and "waiting" cards, and the check for other heavy programs. Built.
3. The rule in the global `CLAUDE.md`. Added; `NOTES.md` says how it was tried.
