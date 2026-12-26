# GPU Stick: notes

## A long line (2026-12-27)

To understand this, start by reading `MainModel.InLine` in `GpuStick.App/MainModel.cs`, then `Place` in
`GpuStick.App/MainWindow.xaml.cs`. The mock is `design/mock-long-line.html`.

**Built:** one row per session in the line, with "Let all 11 run now" and "Show them", and a window that stays on the
screen. Before, 11 waiting jobs made the window taller than the screen, with the switch above the top of it.

### Decisions

- "Let all run now" is for the jobs in the row at that moment. A job that asks later waits for the user again.
- Jobs the user let run, but that still wait, show when they start. "Yours when ... is done" counts them too.
- Turning the switch on takes back every "Let it run now" of a job that hasn't started: the last thing the user said
  counts. An OK given in the chat (`--user-ok`) stays.
- The time a session needs is worked out from its jobs: one after the other, or side by side when their shares fit.
- The switch and the close button stay in place; the rest scrolls when it doesn't fit. The list has no scroll bar of its own.
- A window the user has dragged moves up when it grows past the bottom of its screen.

### Gotchas

- UI Automation, which tests and screen readers use, can miss a row that hasn't changed while the window does draw it.
  The list of programs has this too. Check with a picture.
- After a restart of the app, waiting jobs the user let run ask again: `gpu` doesn't know about the click.

### Checked

96 unit tests. With the real app and real `gpu` commands: 11 jobs of one session and one of another with the switch off
and on, showing and hiding, letting one run, letting all run, a job that asks later, changing one's mind with the switch,
and the checks of the line from step 2 again. A window limited to a low screen, one placed on a real screen of 768 high,
and one placed low on the main screen. The mouse wheel, with events made by the app itself.
Not checked: dragging the window and scrolling by hand, screens with different scaling.

### Files

- `GpuStick.Core/Line/GpuLine.cs`: `AskAgain`, `Together`, and expected starts in the order jobs really start.
- `GpuStick.App`: `HolderRow.cs` (`WaitingRow` is a session now, `WaitingJob` a job), `MainModel.cs`, `MainWindow.xaml`,
  `MainWindow.xaml.cs`, `Shell/LineControl.cs`.

## Step 3: the rule for sessions (2026-12-26)

To understand this, start by reading the section "Shared GPU" in the global `~/.claude/CLAUDE.md`, then
`RunRequest.Usage` in `GpuStick.Core/Line/RunRequest.cs`: the two must say the same.

**Built:** the rule. No code changed.

### Decisions

- The rule gives the whole command with its full path, for bash and PowerShell, so a session has nothing to look up.
- "Let it finish" is about the switch. If the user says stop in the chat, the session stops its job.
- No hook that forces it. `PLAN.md` keeps that as an option for when the rule isn't enough.

### Gotchas

- A session reads `CLAUDE.md` when it starts. One that was already open may not know the rule.
- `claude -p` isn't logged in on this PC, so fresh sessions can't be started from a script.

### Checked

With the user's installed app. A real session of another project used `gpu run` without any help from here. Two test agents
got an ordinary request that said to follow `CLAUDE.md` but didn't name GPU Stick. Both used `gpu run` in the
background: the render with `--share 30`, as its script said, and the benchmark exclusively. They waited behind
that session, ran one after the other, and its next job waited behind them. So the "two real sessions" were one
real session and two agents. Both agents were started from a session that was open before the rule was added; they found
it by reading the file.
Not checked: a real session that gets exit code 75 and asks the user.

### Files

- `~/.claude/CLAUDE.md` (outside this repository): the section "Shared GPU".
- `.github/workflows/ci-gpustick.yml` builds and tests every pull request that touches this folder; `.github/dependabot.yml` has an entry for this folder.

## Step 2: sessions take turns (2026-12-26)

To understand this, start by reading `GpuStick.Core/Line/GpuLine.cs` (the rules), `GpuStick.App/Shell/LineControl.cs`
(applies them) and `GpuStick.Cli/RunCommand.cs` (what a session runs).

**Built:** `gpu run` and `gpu status`, the line, exclusive use and shares, "Who has it", "Next in line" / "Waiting for
you" with "Let it run now", the blue tray icon, the notification "The GPU is yours", and a log.
**Not built:** the rule that tells sessions to use it; that is step 3.

### Decisions

- A job without `--share` has the GPU to itself. Jobs with a share run side by side up to 95% together. The share is the
  session's own estimate: Windows can't cap a program's GPU use. The user keeps an eye on it in the window.
- Nobody overtakes, not even a small job that would fit. Otherwise a job that needs the whole GPU might never start.
- "The user has the GPU" means: the switch is on, or the app is asking "Did you forget the switch?". So a program with
  "Not me" doesn't hold up sessions.
- One open pipe is one job. When the pipe breaks, the job is out of the line. So nothing has to be given back.
- `gpu` ends its command, with everything that started, when `gpu` is killed or the shell above it ends. When the
  command ends by itself, what it left behind stays: .NET leaves build servers that other sessions may be using.
- After a restart of the app, running jobs report again, and nothing new starts for 6 seconds.
- Exit code 75 means "ask the user". The app not running gives 75 too: better to ask than to guess.
- `log.txt` says who used the GPU, for how long, and on whose word (`--user-ok` or the button).
- `gpu.exe` is not on the PATH; sessions use the full path. `install.cmd` refuses to update while a session uses it.

### Gotchas

- `dotnet test GpuStick.slnx` builds only the test project. Run `dotnet build GpuStick.slnx` before trying the app.
- IDisposableAnalyzers crashes the compiler (stack overflow) on a disposable variable that is replaced inside a loop.
- Don't name own types in `MainWindow.xaml` (`xmlns:app`): WPF then builds a temporary project, which the project file
  analyzers reject.
- `StreamWriter` wants a connected pipe as soon as `AutoFlush` is set, and can throw when disposed after a lost
  connection. Both sides write bytes to the pipe themselves.
- Rows in the window are only replaced when something changed. New ones every second would swallow a click.
- An app started from a Claude background task ends with that task. For tests, start it from the Terminal panel.
- The pipe is for the same user at the same level: a session run as administrator can't reach the app and gets 75.

### Checked

92 unit tests. With the real app and real `gpu` commands: the order of the line, two shares side by side, an exclusive
job that waits and then runs alone, exit codes, output and input, arguments with quotes, `npm.cmd`, an unknown
program, the switch turned on during a job, 75 with the switch on, `--wait`, "Let it run now", `--user-ok` replacing
the one that waits, the switch off again, `gpu` killed, the shell above it killed, a restart of the app with one job
running and one waiting, and the app not running. A real Claude background task that was stopped, with the app started
outside Claude: its program ended and the GPU came free. A real GPU program (WebGL in Edge) shows under the session's
name and all its processes end with the job. In a copy with lower limits: a busy program holds up new jobs, and "Not me"
lets the waiting one start. Windows showed the notification (in a copy that logs that). Install, a refused update
during a job, and an update after it. All checks of step 1 again.
Not checked: Ctrl+C in a terminal, a click on a notification, a busy
program at the real limits, `gpu` run as administrator.

### Files

- `GpuStick.Core/Line`: the line, jobs, arguments of `gpu run`, messages, words. `AppFolder` moved from the app to Core.
- `GpuStick.App/Shell`: `LineControl`, `LineServer`, `JobLog`; `TrayIcon` has a third icon and the new notification.
- `GpuStick.App/HolderRow.cs`, `MainModel.cs`, `MainWindow.xaml`: the two new cards.
- `GpuStick.App/Gpu`: programs of a session go by its name and don't count for the reminder.
- `GpuStick.Cli`: `gpu.exe`: `RunCommand`, `Connection`, `Launcher`, `JobObject`, `ParentWatch`.
- `install.ps1`: also installs `gpu.exe`.

## Step 1: the tray app (2026-12-26)

To understand this, start by reading `GpuStick.App/App.xaml.cs` (puts everything together),
`GpuStick.App/Gpu/GpuMonitor.cs` (reads the GPU) and `GpuStick.Core/ProgramRanking.cs`.

**Built:** the switch, usage with a 5-minute graph, memory, temperature, power, fan, the three busiest programs,
the tray icon with its menu, starting with Windows, and the forgotten-switch reminder.
**Not built:** everything about sessions; that is step 2.

### Install

Double-click `install.cmd`. Again to update. To remove it: turn off "Start with Windows" in the tray menu, choose
Exit, and delete `%USERPROFILE%\.gpustick`.

### Decisions

- The switch is `%USERPROFILE%\.gpustick\switch.json`. A damaged file counts as on: asking once too often is better
  than taking the GPU.
- Only the installed app registers itself to start with Windows, never a build in `bin\`. Turning it off leaves a file
  `no-autostart`, so an update doesn't turn it back on.
- The window stays on top until it is closed (asked by the user). Only a game in exclusive full screen can cover it.
- While the window is closed, NVML is read once a second for the graph. The programs are read every 10 seconds, and
  only while the switch is off, for the reminder.
- Reminder: a program that averages 50% or more over 2 minutes. It goes away below 25%, so a program around 50% doesn't
  ask again and again. The rules are in `Reminder.cs` and `HeavyUse.cs`.
- "Not me" is `not-me.json`, by program name, for good. "No reminder for" in the tray menu takes it back.
- One app per folder. `GPUSTICK_HOME` points it at another folder, so a test never touches the real one.
- `Result` for reading the GPU and saving the switch: both can fail in normal use. No logging yet; a crash lands in the
  Windows event log.

### Gotchas

- NVML's first memory call counts the driver's reserve as used. `nvmlDeviceGetMemoryInfo_v2` matches `nvidia-smi`.
- Program usage is an average since the measurement before, so the first one after opening the window is skipped.
  The rows show "–" for a second.
- Usage per program is that of its busiest engine, as in Task Manager. It is measured at another moment than the total,
  so the two differ a little.
- A program run by `dotnet` or `java` shows its window title, or just "dotnet" when it has no window. Step 2 knows the
  name of a session's job and can do better. "Not me" for such a program counts for
  everything that shows under that same name.
- Registry changes made with a Claude session's own tools stay private to the Claude app. The Terminal panel is fine.
- A heredoc-fed `python -` hung in this environment. Don't use it.

### Checked

40 unit tests. On the real app: figures against `nvidia-smi`, switch saved and back after a restart, closing hides,
a second start opens the window, `--tray` and `--exit`, install and update, autostart on and off (the user's own
install is registered with Windows), the window on top. The reminder ran in a copy with lower limits (20 seconds, 3%):
shown in the window, notification shown by Windows, "Turn it on", "Not me" and undoing it.
CPU: about 6% of one core with the window open, under 1% closed.
Not checked: the reminder at its real limits with a real game, a click on the notification, a real sign-in to Windows,
clicking the tray icon and its menu by hand, a second screen, a driver update
while it runs.

### Files

- `GpuStick.Core`: switch, "Not me" list, their files, usage history, program ranking, heavy use, the reminder. `GpuStick.Core.Test`: their tests.
- `GpuStick.App/Gpu`: NVML, Windows counters, program names, program meter, the monitor.
- `GpuStick.App/Shell`: tray icon, reminder, autostart, single instance, folders.
- `GpuStick.App/MainWindow.xaml`, `MainModel.cs`: the window and what it shows.
- `install.cmd`, `install.ps1`: build, install, update.
