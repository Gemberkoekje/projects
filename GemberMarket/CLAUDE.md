# GemberMarket Logistics — notes for Claude Code

A logistics game: you plan deliveries for a growing supermarket chain and run a fleet through believable traffic. Godot 4 and C#. Current goal: the MVP, which tests whether planning is fun.

**Status: planning.** Nothing is built yet. The designer has answered every open question, set the MVP's scope and reviewed the brief (2026-12-15). M0 (setup) is the next step; it replaces the planned commands below with verified ones.

## Read first
1. `docs/BUILD_BRIEF.md`: what to build, the architecture, the rules, the two tracks and the milestones. Start here.
2. `docs/GDD.md`: design intent. It wins on questions of intent; `game/content/balance.json` will win on numbers. It is a snapshot of the designer's Claude Doc (https://claude.ai/artifact/JLCtE3qD99SBQJwekUMzfR), which is the master copy.
3. `docs/QUESTIONS.md`: open design questions and the defaults the brief uses until they're answered.
4. `docs/reference/street-and-map-prototype.dc.html`: the designer's street/map prototype from the design canvas (https://claude.ai/artifact/HU2hdrja97xxPvpvPYFfSx). The visual reference for the camera, the labels, the zoom between street and map, and the colours.

## Commands (planned; verify in M0)
Run from this folder (`GemberMarket/`).

```bash
dotnet build
dotnet test
dotnet run --project src/GemberMarket.Cli -- route --from depot --to centrum --depart 08:00 --driver tom
dotnet run --project src/GemberMarket.Cli -- bots heatwave-week           # writes out/balance-report.md
godot --path game -- --scenario baseline --seed 1
xvfb-run -a -s "-screen 0 1920x1080x24" godot --path game --audio-driver Dummy -- --shots out/shots --seed 1
```

- Godot version: **4.6.3 stable, .NET build**, as in `../the-curator`. .NET SDK **10.0**; every project targets **`net10.0`**.
- C# follows the workspace rules in `../instructions.md` (no implicit usings, warnings are errors, suppressions only in `.globalconfig` with a reason).
- **Cloud sessions** start without .NET, Godot or Blender. `../the-curator/CLAUDE.md` has the install steps for .NET and Godot that worked there.

## Golden rules
1. Rules and state live in `GemberMarket.Core`, which never references Godot. Godot sends commands and renders projections.
2. The macro simulation is the only truth. Cars, cyclists and the van's braking on screen are decoration; the camera never changes an outcome.
3. Every failure (missed slot, empty shelf, short delivery, spoiled batch) carries a typed cause. There is no "unknown".
4. Deterministic: counter-based random numbers from the world seed only; same seed and commands, same days.
5. Numbers live in `balance.json`, text in `content/text/`, never in code. Content you write gets `"placeholder": true`.
6. **No generative AI for art**, ever: buildings are procedural, hero assets come from Blender scripts, CC0 kits only as placeholders.
7. Two tracks (simulation and world) with separate folders; the contract between them (map format, frame buffer) changes only with a note in `docs/PROGRESS.md`.
8. Never stall on a design question: choose the most reasonable reading, record it and your choice in `docs/QUESTIONS.md`, carry on. Don't edit `docs/GDD.md` except to replace it with a fresh snapshot.
9. After any change to what's on screen, run the screenshot mode and look at the images.

## Done means
- `dotnet test` is green: rules, replay, content validation, trade-off guardrails and cause coverage.
- The milestone's acceptance checks (`docs/BUILD_BRIEF.md` §10) pass.
- `docs/PROGRESS.md` says what was built, what differs from the brief and why; open questions are in `docs/QUESTIONS.md`.

## About the designer
Reviews every milestone. Two milestones are gates: the first playable (S3), where their verdict on whether planning by hand is fun decides whether the bots get tuned or the core gets rethought, and the mood test (W3), where the world track goes on only after their verdict on the look. Welcomes challenges to the MVP's scope: when something looks like more than the MVP needs, propose moving it to a later phase in `docs/QUESTIONS.md` instead of building it.
