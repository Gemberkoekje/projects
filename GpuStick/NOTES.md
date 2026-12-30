# GPU Stick: notes

## A second PC, step 3: tests run there (2026-12-30)

To understand this, start by reading `SecondPcRun` in `GpuStick.Cli/SecondPcRun.cs` (this PC) and `ThereHost` in `GpuStick.Cli/ThereHost.cs` (the
second one), `OtherPc` and `GpuLine.Decide` in `GpuStick.Core/Line`, and "A test on the second PC" in `PLAN.md`.

**Built:** `gpu run --anywhere` may run a test on the second PC. The session sees the output while it runs and gets its exit code. The window shows
the tests there under that PC, with the memory they use, and its switch now counts. `gpu status` mentions the second PC. The installer also builds
the `gpu` for the second PC, in `app\there`, and `gpu run` copies that over when needed.

Installed the same day, and the rule in the global `~/.claude/CLAUDE.md` tells sessions about `--anywhere`.

### Decisions

- The test there runs in a program of its own, that doesn't depend on the connection: `gpu there host`. Its output goes to files.
  `gpu there follow` reads those from where the session was, so a connection that is cut costs nothing.
- `gpu` here tries to connect again for 3 minutes. The test there stops after 4 minutes in which nobody asked for it. It has to be longer, or `gpu`
  could find a test that has just stopped.
- The app keeps counting on a second PC that doesn't answer for 3 minutes too: nothing starts there, but a test that waits for it doesn't ask the
  user anything yet.
- A test that comes back from the second PC gets its old place in line, and doesn't go there again.
- Copies of a project stay there, so the next test only copies what changed. Two tests of one project at the same time each get a copy.
  They go away after 14 days without use, the output after a day.
- A path that the second PC doesn't have is refused right away, also when the test would run here. Otherwise a session only finds out on the day
  that the second PC is on.
- At most 500 MB goes over before a test. More takes minutes over Wi-Fi.

### Gotchas

- The SSH server of Windows puts everything a session starts in a job that ends with the session. A program only stays when it is started with
  `CREATE_BREAKAWAY_FROM_JOB`.
- Git Bash changes `/c` in `cmd /c` to `C:/`, also for `gpu run`. With `--anywhere` that is refused as a path that isn't there; `cmd //c` works.
- Someone who isn't an administrator can't use `Get-CimInstance` over SSH there. `Get-Process` works.
- Publishing `gpu` as one file changes `packages.lock.json`, so the installer gives it a lock file of its own in `obj`.

- A test that takes longer than expected counts as "done any moment now" for the times in the window. The first version also used that to
  decide whether the next one could start there, so that one started next to it without enough memory. `OtherPc.HasRoom` decides that now.

### Checked

296 unit tests. For real, with a test copy of the app and the second PC:

- A full test of 421 parts: all passed in 7:25, in a folder that wasn't there yet, with 5.1 GB of memory.
- 40,000 lines of output and errors mixed: complete and in the right order. Errors apart, output without a line end, an exit code.
- The connection cut twice: nothing missing, nothing twice. Gone for good: after 3 minutes the test was back in line here, and there it stopped by itself.
- The session's command stopped, or killed: nothing stayed behind on either PC.
- The app restarted during a test there. A test in line that waited for room there.
- Copying a project of 2,500 files (20 MB): 14 seconds the first time for the whole command, 3 seconds when nothing changed.
- A folder without git, `--with` and `--env`, a program that isn't there, and options that don't go together.
- A test that took longer than it said: the next one waited for it. A test that was ended there halfway: back in line here within 20 seconds.

Not checked: turning the second PC off during a test, and really running out of memory there.

Files: `GpuStick.Core/Line` (`OtherPc.cs`, `ExpectedJob.cs` new; `GpuLine.cs`, `Messages.cs`, `RunRequest.cs`), `GpuStick.Core/Second` (`Copy.cs`, `PathMap.cs`,
`JavaVersion.cs`, `Wire.cs`, `ThereMessages.cs` new), `GpuStick.Cli` (`SecondPcRun.cs`, `SshLink.cs`, `Luggage.cs`, `Output.cs` for this PC; `ThereCommand.cs`,
`ThereHost.cs`, `ThereJob.cs`, `ThereFolders.cs`, `Detached.cs` for the second one; `RunCommand.cs`), `GpuStick.App` (`Shell/SecondPcControl.cs` new; `Shell/LineControl.cs`,
`Shell/LineServer.cs`, `Shell/WatchControl.cs`, `SecondPcModel.cs`, `MainModel.cs`, `MainWindow.xaml`), and `install.ps1`.

## A second PC, step 2: the window (2026-12-30)

To understand this, start by reading `SecondPcMonitor` in `GpuStick.App/Shell/SecondPcMonitor.cs`, and "A second PC" in `PLAN.md`.

**Built:** the window says whether the second PC is on, how much of its memory is in use, and has a switch "I'm using the second PC". The
switch is saved, but does nothing yet: tests can't run there before step 3, and the text under it says so. `gpu status` doesn't mention
the second PC yet either.

**To set it up**, put two files in `%USERPROFILE%\.gpustick\second-pc`. Without the first one, the window doesn't mention a second PC.

- `pc.json`: `{ "Address": "name-of-the-pc", "Account": "gpustick", "Key": "C:\\Users\\...\\.ssh\\id_ed25519" }`
- `known_hosts`: `second-pc ssh-ed25519 AAAA...`, the key of that PC. `ssh-keyscan -t ed25519 <address>` gives it; compare it with the one that
  `setup.cmd` showed there.

The app adds `switch.json` to them.

### Decisions

- One lasting connection. This PC asks for the memory every 2 seconds, and the second PC only answers. When the connection is gone, no more
  questions come, and the program there ends. The other way round, a loop there that keeps sending, went on after the connection was cut.
- That works here too: when the app crashes, `ssh` loses its input and ends.
- Every 10 seconds the app looks whether something answers on port 22, and it only starts `ssh` when that is so. Usually the second PC is
  off, and then this costs next to nothing.
- After 10 seconds of silence the connection counts as gone. The app looks again right away, so a short break doesn't show as "isn't on".
- The PC is found by its name, because the router can give it another address. Its key is stored under the fixed name `second-pc`
  (`HostKeyAlias`), so that decides whether it is the right PC.

### Gotchas

- `powershell -Command` reads its input itself. A loop there with `[Console]::In.ReadLine()` gets one line at most, and then waits forever, also
  after the connection is gone. `$input | ForEach-Object { }` gets each line right away and ends with the input.
- With `LogLevel=ERROR`, the `ssh` of Windows says nothing about a refused connection. So the app doesn't set it.
- The window has an owner that isn't visible, because it isn't in the taskbar. So `Process.MainWindowHandle` is 0; UI Automation finds it.
- The second PC lost its network connection for 2 minutes during the tests, while it stayed on. In step 3 a test there has to go on without a
  connection, and `gpu` has to find it again. Its screen is set to go off after an hour, and that was about when it happened, but that isn't proven.

### Checked

218 unit tests. For real, with a test copy of the app and the second PC: on, not answering, a refused key, a PC with another key, a closed
port, no second PC set up, the switch, a connection that froze and came back, and a crash of the app. Nothing stayed behind on either PC. The program
there takes about 70 MB, and too little processor time to measure in 4 seconds. Not checked: really turning the second PC off.

Files: `GpuStick.Core/Second` (new), `AppFolder.cs`, `GpuSwitch.cs`, `Line/Words.cs` in `GpuStick.Core`; `SecondPcModel.cs`,
`Shell/SecondPcMonitor.cs` (new), `App.xaml.cs`, `MainModel.cs`, `MainWindow.xaml` in `GpuStick.App`.

## A second PC, step 1: set it up and measure (2026-12-30)

To understand this, start by reading "A second PC" in `PLAN.md`, and then `second-pc/setup-second-pc.ps1`.

**Built:** `second-pc/setup.cmd`, which the user runs once on the second PC, and `remove.cmd`, which undoes it. Nothing changed in the app or `gpu`.
Put the public key of the main PC next to it as `key.pub`; git ignores that file.

**Measured:** the same test takes 1.5x as long there (5:38 instead of 3:44), and passes. Copying a project of 15 MB (packed) takes 4 seconds over
Wi-Fi, and unpacking it 4 more. The first run took 11:26, because Gradle had to download everything.

### Gotchas

- The key file is in `C:\ProgramData\ssh`, not in the folder of the account: that folder doesn't exist until the first connection, and Windows
  would give the account another folder if the script made it.
- The SSH server ignores a key file with the wrong owner or rights. The script uses the numbers of the Windows groups, because their names
  depend on the language.
- `Get-CimInstance` is refused for this account over SSH. `GlobalMemoryStatusEx` works.
- `cmd` started by a Claude session doesn't look in the current folder for programs: write `.\gradlew.bat`.
- SSH doesn't keep a PC awake. `SetThreadExecutionState` in the program that runs the test does.

### Checked

The script with stand-ins for everything that changes Windows, in 18 situations: running it again, removing it, SSH already in use, no key,
no Java, and failures halfway, after which nobody can connect. Then for real, once, on the second PC. Not checked for real: `remove.cmd`.

## No memory kept free for the user (2026-12-30)

To understand this, start by reading `PcMemory.ForJobs` in `GpuStick.Core/Line/PcMemory.cs`.

**Built:** a job starts when what it asks for fits in the free memory. Before, 2 GB had to stay free for the user on top of that. The
user had it removed, because it held up tests that would have fitted.

- In the log, 468 of 683 jobs (69%) took at most what they asked for, but 97 took over 1 GB more. The 2 GB absorbed that. Now
  Windows has to use its page file when such a job runs while the memory is full, and the PC gets slow.
- What a running job asked for but hasn't taken yet still counts, and "Let it run now" is still there for a job that doesn't fit.
- The texts round the free memory down (`Words.Room`). Otherwise a job of 7 GB could read that 7 GB is free, and still not start.
- In the tests 2 GB less is free than before, so that each still tests the same.

Files: `PcMemory.cs`, `GpuLine.cs`, `Words.cs` in `GpuStick.Core/Line`; `MainModel.cs` and `Shell/LineControl.cs` in `GpuStick.App`.

## Short jobs first (2026-12-28)

To understand this, start by reading `GpuLine.Next` in `GpuStick.Core/Line/GpuLine.cs` (who may start) and
`GpuStick.Core/Line/Passes.cs` (how the time is counted). `PLAN.md` has the rules.

**Built:** a short job goes ahead of longer ones in line, for at most 5 minutes per job that waits. The window and `gpu status` show
the order in which jobs will start. The log now says when a job joins the line, and how long it waited when it starts.
Installed the same day. The rule in the global `~/.claude/CLAUDE.md` says it too, so that sessions give an honest estimate.

### Decisions

- A fixed limit, not a part of the job's own time: that is easier to explain, and it did better in a simulation with the job
  lengths of the log. With 10 minutes short jobs gained a bit more, and long ones lost more.
- "Shortest first" without a limit is out: with enough short jobs, a long one never starts.
- Not in it: sessions that take turns. This rule does little when one session puts in a series of jobs that are about as short as
  those of the others. In a real line of 21 jobs of 2 to 5 minutes, a new test of 1 minute would wait 1 minute instead of 59, but the
  second session still waits 29 minutes for its first job. With turns that would be 3, and the session with the series would be done
  after 59 minutes instead of 29. On average, turns made no difference in the simulation.
- A short job that can't start yet doesn't go ahead: it would hold the others up without that being counted.
- A short job counts for the jobs it goes ahead of, also when it runs next to another job and may not delay them at all.

### Gotchas

- The 5 minutes are exact when jobs want the whole GPU and keep to their estimate. Side by side, another order also changes which
  jobs fit together: some start much later and about as many much earlier. In 1,500 random days with shares and memory it was about
  a minute on average, and up to 81 minutes for one job. In the worst cases, jobs that had asked earlier got their turn first.
- A memory test still passes a job that waits for the GPU, whatever its length, and that isn't counted. That rule is from step 5.
- After a restart of the app the count starts at 0 again: `gpu` registers its job again, without it.
- `ExpectedStarts` tries out what will happen on a copy of the count. On the real one, every look at the window would add to it.

### Checked

184 unit tests; 17 rules broken on purpose were all noticed, two of them only after adding a test. The old and the new line played the same
random days: jobs that are equally long start at exactly the same moment, and with only jobs for the whole GPU nobody starts more than 5.00
minutes later. With the real app and `gpu`: the example of the user, with the order in the window, the status and the log, and the
eight earlier scenarios for memory, exclusive jobs and the switch. The example worked with the installed app too, and a job of 6 minutes, just
over the limit, kept its place there.
Not checked: whether waits really get shorter in daily use. The log can tell that from now on.

### Files

- `GpuStick.Core/Line`: `GpuLine.cs`, `Passes.cs`, `RunRequest.cs` (the help). Tests: `GpuLine_short_jobs_specs.cs`.
- `GpuStick.App`: `Shell/LineControl.cs` (status, log), `MainModel.cs` (order in the window).

## Tests that need memory (2026-12-28)

To understand this, start by reading `GpuLine.Turns` in `GpuStick.Core/Line/GpuLine.cs` (who may start),
`GpuStick.Core/Line/PcMemory.cs` (what counts as free) and `GpuStick.Cli/Strays.cs` (programs of a job that Windows doesn't count with it).
The mock is `design/mock-memory.html`; `PLAN.md` has the rules.

**Built:** `--memory`, `--share 0` and `--exclusive gpu | memory | both` for `gpu run`, the card "PC memory", and the most memory a
job used, in its output and in the log.
The rule in the global `~/.claude/CLAUDE.md`, now "Shared GPU and memory", has it too. It and `RunRequest.Usage` must say the same. On
another PC, install first and change the rule after that: an older `gpu` refuses the new options.

### Decisions

- Leaving out `--share` still means the GPU to itself, so what sessions already use keeps working.
- "Free" is what Windows can give right away (`ullAvailPhys`), not what it has promised to programs: that was 60 to 70 GB on this PC of
  32 GB, with a page file that Windows makes larger itself.
- What a running job has taken is what its processes have in memory. The most it used is what they asked Windows for, which can
  be more: Java asks for memory it doesn't use yet.
- A job that waits for the GPU keeps only the GPU for itself. One that has its turn on the GPU but waits for memory keeps both.
  Otherwise others could keep passing it.
- A job that only the user can make room for holds nobody up. "Let it run now" puts it first; it then only waits for jobs that
  need memory and already run.
- "The GPU is yours", the tray icon and "Yours when ... is done" look only at jobs that use the GPU.

### Gotchas

- Windows runs apps from the Microsoft Store outside the job object, and refuses to add them. `python` is often one of those: the
  launcher of the Store comes first on the PATH here. So its memory wasn't counted, and it went on when its session was
  stopped, already since step 2. `Strays` finds such programs by who started whom, counts them, and ends them with the job.
  If only `gpu.exe` itself is killed, such as in Task Manager, they still go on.
- `QueryInformationJobObject` without a job answers about the job you are in yourself: that of the session.
- Gradle starts tests from a daemon that often already ran, and that isn't a child of the job. The first version missed it, and
  told a session "It used at most 0.2 GB" for tests that took about 3.7 GB. `GradleDaemons` finds the daemon by its connection with
  the command, and counts it with everything it has started. It is never ended: when the command is gone, Gradle stops the
  tests itself, within a second, and the daemon goes on.
- Only for Gradle. A job can also have a connection with a database, a browser or the Claude app, which aren't part of it. The memory
  of another build server that already ran still counts as the user's.
- The daemon's own memory counts too, though it was already taken when the job started. So `gpu` says what a run needs when no daemon
  runs yet, and a job may wait for a bit more than it needs.
- Only connections over IPv4, which is what Gradle uses here.
- `Strays` looks every 2 seconds, so it can miss the last peak of a Store program or of tests that Gradle runs.
- The free memory in a row of the window only follows larger changes. A new row every second would swallow a click.
- With little free memory, results of tests on this PC vary. Use small amounts, or far too large ones.

### Checked

161 unit tests; nine rules broken on purpose were all noticed. With the real app and real `gpu` commands: a test next to a render
that has the GPU to itself, all three kinds of exclusive, a test that waits for another one's memory, one that needs more than there
is (the text, others passing it, `--user-ok`, 75 after 10 minutes, the button), what a job uses and its most, the
Store's Python counted and ended with its shell, the switch, a restart of the app during a job, wrong options. Jobs coming and going
with random options: nothing exclusive ever had a rival next to it. The window in each state of the mock. Installing,
a refused update during a job, and an update.
The rule, with the installed app: two test agents got an ordinary request that said to follow `CLAUDE.md` but didn't name GPU Stick.
The one with a test of 2.5 GB asked for 3 GB without the GPU; the one with a benchmark used `--exclusive both` and waited for that test.
Gradle 9.9.3, with a daemon that ran before the job: `gpu` gives the memory of the daemon and its test server, compared with what
Windows says about those processes; a small run after a large one doesn't get the number of the large one; a killed shell ends the
server and not the daemon; a daemon that one job started and another uses counts once; a local server that isn't Gradle's doesn't
count.
Not checked: the real tests of a session after the change for Gradle, and two large tests that really fill the memory.

### Files

- `GpuStick.Core/Line`: `PcMemory.cs`, `GpuLine.cs`, `Job.cs`, `RunRequest.cs`, `Messages.cs`, `Words.cs`.
  Tests: `GpuLine_memory_specs.cs` and the existing ones.
- `GpuStick.Cli`: `Strays.cs`, `GradleDaemons.cs`, `JobObject.cs`, `RunCommand.cs`.
- `GpuStick.App`: `Shell/MemoryMeter.cs`, `Shell/LineControl.cs`, `MainModel.cs`, `MainWindow.xaml`, `HolderRow.cs`; words in
  `WatchControl.cs` and `TrayIcon.cs`.

## A job that takes much too long (2026-12-28)

To understand this, start by reading `GpuStick.Core/Line/LateWarnings.cs` (when to warn), `GpuStick.App/Shell/WatchControl.cs`
(whom to warn) and `GpuStick.Cli/WatchCommand.cs` (what the hook runs).

**Built:** `gpu watch`. A session that has started a GPU job in the background ends its turn, and only wakes up when the job
ends. So a job that hangs keeps the GPU until somebody notices. `gpu watch` waits next to it, and wakes the session.

It needs this hook in `~/.claude/settings.json`, added on 2026-12-28 with the user's OK. On another PC, add it after
installing: an older `gpu` doesn't know `watch`.

```json
"Stop": [
  { "hooks": [ { "type": "command", "command": "\"$HOME/.gpustick/app/gpu.exe\" watch", "asyncRewake": true, "timeout": 86400 } ] }
]
```

### Decisions

- A job is late at half as long again as its estimate, and at least 10 minutes over: 13 minutes for one of 3, an hour for
  one of 40. In the log of the first two days, 129 of 1,576 jobs ran past their estimate and 6 were late by this rule. Two of
  those ran for 49 and 95 minutes with an estimate of 3 and 4.
- It warns and stops nothing: only the session can tell a hang from slow work. If the job goes on, the session hears it
  again when the job has run twice as long as at the last warning.
- The hook runs at the end of every turn (`Stop`), not after commands that contain `gpu`: six of the eight jobs looked at
  were started by scripts the sessions wrote, where a hook can't see it. It also starts a new watch after each warning.
- The session is recognised by `CLAUDE_CODE_SESSION_ID`, which Claude Code sets for commands and for hooks. `--who` won't do:
  several sessions use the same name.
- There is one watch per session; a new one replaces the old one. Without a job for an hour it ends, without waking the
  session. A watch takes about 8 MB of memory of its own.
- `install.ps1` doesn't wait for watches, only for jobs. They end when the app closes.

### Gotchas

- Only exit code 2 wakes a session, and Claude Code shows it what `gpu` wrote to the error output.
- The default time limit of a hook is 10 minutes, and it does count for `asyncRewake`. Hence the `timeout`, in seconds.
- `Stop` doesn't run when the user interrupts a turn. The watch of the turn before may still be there; otherwise the session
  isn't warned until it has ended another turn.
- After a restart of the app a session can hear a warning again: the app keeps them in memory only.
- The time the PC sleeps counts as time the job has run.

### Checked

106 unit tests. With the real app and the real `gpu`: jobs with a start in the past (late, not late yet, of another session,
of no session, two at once), no second warning right away, a second watch, the switch on with a job in line, through bash,
and what ends a watch: its shell stopping, the app closing, no app. A real job of 1 minute that hangs, started by a script.
Updating with only a watch running, and the refusal while a job runs.
The hook, in a session of the desktop app that was already open when the setting was added: it had ended its turn, a pretend
job that was late was reported to the installed app, and the warning woke it.
Not checked: a warning in the middle of a turn, and what a session does about a job that really hangs.

### Files

- `GpuStick.Core/Line`: `LateWarnings.cs`, `SessionId.cs`, `Job.Session`, `ClientMessageKind.Watch`.
- `GpuStick.App/Shell`: `WatchControl.cs`, `LineServer.cs`. `GpuStick.Cli`: `WatchCommand.cs`. `install.ps1`.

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
- Nobody overtakes, not even a small job that would fit. Otherwise a job that needs the whole GPU might never start. (Since
  2026-12-28 a short job may, for a limited time.)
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
- GPU memory per program is the Windows counter `Local Usage`. Until 2026-12-28 it was `Dedicated Usage`, the number Task Manager
  shows, and that can be far too high: 6.1 GB for the Desktop Window Manager that had 0.4, and 17 GB for all programs together on a
  card of 8 with 4.2 in use. `Local Usage` adds up to a bit less than the card has in use.
  Checked with a program that took and freed known amounts: both counters followed it, so what makes `Dedicated Usage` go wrong isn't
  known. On a nearly full card 64 MB of 512 didn't show, probably because Windows had moved it to normal memory. With room on the card
  every step was exact.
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
