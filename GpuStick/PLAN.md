# GPU Stick: design

A small Windows tray app that says who has the GPU: you, one or more AI sessions, or nobody.
Sessions talk to it through one command, `gpu`.

Status (2026-12-30): all steps are done and installed.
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
- The line is first come, first served, except that a short job may go ahead of longer ones for a limited time (see "Short jobs
  first"). So a job that needs the whole GPU gets its turn.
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

The section "Shared GPU and memory" in the global `~/.claude/CLAUDE.md` (added on 2026-12-26, extended on 2026-12-28 and 2026-12-30, each time with
the user's OK): every GPU job and every test that needs 2 GB of memory or more goes through `gpu run`, in the background; on exit
code 75, ask the user and wait. A rule is not a lock: a session that ignores it still shows up in the window's program list.

A hook that refuses known GPU commands without `gpu run` is possible later, if the rule turns out not to be enough.

## Tests that need memory

The user asked for this on 2026-12-28. Mock: `design/mock-memory.html`.

**Why.** Sessions used the stick for this in a makeshift way: tests labelled "(memory, no GPU)" that claimed 45% of the GPU, so
that two ran at a time. Two of them ran while the GPU was at 0%, with two more in line and 10 GB of memory free. GPU jobs waited
for them too. The PC has 32 GB; one such test took up to 4 GB, over 10 to 13 processes.

**What a session does.** `--memory` says how much it needs, in GB. `--share 0` means no GPU:

```
gpu run --who AdventureEngine --why "All tests" --for 3m --share 0 --memory 5 -- ./gradlew test
gpu run --who Vista --why "Reference render" --for 40m --share 40 --memory 6 -- dotnet Vista.App.dll ...
```

**Exclusive** is one of three, as the user asked on 2026-12-28:

| Option | Who may run next to it |
|---|---|
| `--exclusive gpu`, or no `--share` | Tests that need only memory |
| `--exclusive memory`, with `--share` | Jobs that use the GPU and don't ask for memory |
| `--exclusive both` | Nobody |

**Rules**

- A job starts when the memory that is free now, minus what running jobs asked for but haven't taken yet, covers what it
  needs. It looks at the real free memory, because the user's own programs take most of it. Until 2026-12-30 it also had to leave
  2 GB for the user. They had that removed: most tests take less than they ask for, and it held up tests that would have fitted.
- A job waits only for what it needs. The order of the line counts among jobs that want the same thing: a memory
  test doesn't wait for a render, and a render doesn't wait for a memory test.
- While the switch is on, memory tests ask first too: the user wants the PC, and a game needs memory as well.
- If the running jobs can't free enough, the user's own programs have the memory. The window then shows what the job needs with
  "Let it run now", and the session asks in the chat after 10 minutes (exit code 75). A short peak passes by itself.
  Meanwhile other jobs pass it.
- When a job ends, `gpu` says the most memory it used, so the session can ask for the right amount next time. Nothing
  enforces the number, as with the share.

## Short jobs first

The user asked for this on 2026-12-28, and chose the limit of 5 minutes.

**Why.** With four tests of 15 minutes in line, a test of 1 minute waited an hour for its turn.

**Rules**

- A waiting job may go ahead of jobs that say they take at least twice as long.
- Each waiting job counts how much time others got by going ahead of it: 5 minutes in total, and then nobody passes it any more.
  A short job counts for what it said, for more while it runs over, and for what it really took once it is done.
- Only a job that can start right away goes ahead, the shortest one first. A running job is never stopped.
- Nobody goes ahead of a job that the user agreed to.
- The window and `gpu status` show the line in the order in which jobs will start.

In the example, the test of 1 minute waits 14 minutes instead of 59, and the last long one 46 instead of 45. A new test of 1 minute
every minute, all day, makes each long one start 5 minutes later.

**Estimates now matter.** The 5 minutes hold if a job that goes ahead takes as long as it said. In the log of this PC (1,823 jobs), 1
to 3% took more than twice as long.

## A second PC

The user asked for this on 2026-12-30: they have a second PC that is usually off, and slower. All steps below are built.

**Why.** Tests that need memory but no GPU mostly wait for each other. A replay of 552 of them from the log of this PC, first come first
served, with a second PC that takes a test only if it would be done sooner there and that needs 30 seconds extra for each:

| Memory for tests there | 1.5x as slow | 2x as slow | 3x as slow |
|---|---|---|---|
| 12 GB | 6 h | 15 h | 28 h |
| 8 GB | 13 h | 21 h | 29 h |
| 5 GB | 31 h | 32 h | 32 h |

With one PC, those tests wait 32 hours in total.

**Measured** on 2026-12-30 with a real test of 415 parts, alone on each PC: 3:44 here and 5:38 there, so 1.5x as long. It took 4.4 GB of memory
there, and 8 to 9 GB was free with a browser open. The replay with these numbers gives 7.6 hours of waiting instead of 32.

**Steps**

1. Set up the second PC with `second-pc/setup.cmd`, and time the same test on both PCs. Done.
2. The window with both PCs, and the switch for the second one, as in `design/mock-second-pc.html`. Built.
3. `gpu run --anywhere` copies the project folder there, runs the test and passes its output on. See "A test on the second PC". Built.

**Decided**

- The GPU Stick on the main PC keeps the line for both PCs, and its window gets the switch for the second one. A program that is started
  through SSH can't show a window there, and this way everything can be installed and updated from the main PC.
- One line for both PCs. A test goes where it will be done first, and the line says so when that is the second PC.
- Each switch counts for its own PC. While "I'm using my GPU" is on, tests that may run on the second PC go on there.
- With its switch on, a test that runs there may finish, and no new one starts there.
- GPU Stick finds out by itself whether the second PC is on. While it isn't, tests run here. A test that ran there when it went off
  starts again here, and the window says so.
- The second PC is on Wi-Fi, and few Wi-Fi adapters can wake a PC. So the user turns it on, and it helps while it is on.
- SSH, with a key, instead of a network connection of our own: whoever can start a test there can run anything there.
- The tests there run in an account without administrator rights, that only gets in with the key of the main PC and from the same network.
- Speed measurements stay on the main PC. So do jobs for the GPU, for now.

### A test on the second PC

```
gpu run --anywhere --who Skylark --why "All tests" --for 4m --share 0 --memory 7 -- ./gradlew test
```

**What a session says**

| Option | Meaning |
|---|---|
| `--anywhere` | The test may run on the second PC. Only for a test without GPU work that says how much memory it needs, and not with `--exclusive` |
| `--with <file or folder>` | It also needs this. Can be repeated. For what is outside the current folder, or what git ignores. Where the command or a variable names this path, it gets the path on the second PC |
| `--env <name>` | It also needs this variable of the session. Can be repeated |

- The session sees the output while the test runs, and gets its exit code, as if it ran here. Files that the test writes stay there, so a test whose
  files the session needs doesn't use `--anywhere`.
- The current folder is copied without what git ignores, so also without secrets in an `.env`. Only what changed since the last time goes over.
- `JAVA_HOME` becomes the Java there with the same main version. `JAVA_TOOL_OPTIONS`, `JAVA_OPTS` and `GRADLE_OPTS` go along by themselves. Other
  variables only with `--env`: a Claude session has some with secrets in them.

**Where it runs**

- Here, when it is its turn here. Otherwise on the second PC, when there is room and it would be done sooner there than after waiting here. A test
  counts for 1.5x its estimate there (`TimesAsLong` in `pc.json`), plus 30 seconds for the copying.
- While the user has the main PC, such a test doesn't ask them anything as long as the second PC can take it.

**When something goes wrong**

- The test there doesn't depend on the connection. Its output goes to a file, and `gpu` reads on where it was when the connection is back.
- After 3 minutes without a connection, `gpu` gives up on the second PC, and the test starts again here, at its old place in line. The test there stops
  by itself after 4 minutes in which nobody asked for its output.
- When it can't start there, because there is no such program or no such Java, it runs here too.
- When the session stops the test, it also stops there.

**How**

- The program on the second PC is `gpu` itself, as one file that needs no .NET there. `gpu run` copies it over when that PC doesn't have this version yet.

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
- `nvidia-smi` shows N/A for memory per program. The Windows counters do report it. The first
  one tried added up to over 10 GB on an 8 GB card; the app now uses another one (see `NOTES.md`, step 1).
- Reading those counters took over 9 seconds from PowerShell for two reads. The app reads them every
  second while the window is open, and every 10 seconds while it is closed and the switch is off.
- Usage was 26% in one reading with no GPU job running, so usage alone can't tell whether the GPU is free.

## Slices

1. Tray app with the switch, usage, memory and program list, started with Windows, and the forgotten-switch reminder. Built.
2. `gpu run`, `gpu status`, the line with shares, the "who has it" and "waiting" cards, and the check for other heavy programs. Built.
3. The rule in the global `CLAUDE.md`. Added; `NOTES.md` says how it was tried.
4. A warning to the session when its job takes much longer than expected. Built, with a hook in the user's Claude settings; `NOTES.md` has it.
5. Tests that need memory, and exclusive use of the GPU, the memory or both. Built, and in the rule in `CLAUDE.md`.
6. Short jobs first. Done, also in the rule in `CLAUDE.md`.
7. A second PC, in the three steps of its own chapter. Built, and in the rule in `CLAUDE.md`.
