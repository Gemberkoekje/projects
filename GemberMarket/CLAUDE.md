# GemberMarket Logistics — notes for Claude Code

A logistics game: you plan deliveries for a growing supermarket chain and run a fleet through believable traffic. Godot 4 and C#. Current goal: the MVP, which tests whether planning is fun.

**Status: S1 (roads and traffic), W1 (look and building kit), S2 (the day simulation), W2 (hero assets), S3 (the first playable) and W3 (the living street) done (2026-12-15), and W3b (the look pass) done (2026-12-16); S3 and W3 wait for the designer's verdicts, their gates.** M0 set up the solution, the track contract (map format, frame buffer, scripted feed) and an empty 3D scene. S1 drew the rest of the region around the Centrum old town and built the traffic model, incidents, the radio, time-dependent routing with drivers' knowledge and archetypes, the delay split by cause, and the CLI `route`. W1 builds the Centrum neighbourhood in 3D from the procedural building kit, under a low sun with SSAO and a tilt-shift blur. S2 built the day in `GameSession`: the clock and commands, trips, stores and demand, orders, early and extra stock, the depot, money, fatigue and goodwill, causes on every failure, saves and replay, the naive bot and the CLI `run`. W2 added the Blender-scripted e-van, roll cage and modular store front in livery, CC0 placeholders for the other vehicles and the depot, and the Inter and Space Grotesk fonts. S3 is the crude planning view: the flat map, the plan in a side panel, the timeline, the clock and the day report, on Core's `GameSession.ViewPlan()`. W3 is the mood test: one street block around the store on the Buitenkade at target quality, with decorative cars, cyclists and pedestrians, and Tom's van from the scripted feed queuing, pulling over, opening its doors and wheeling roll cages in, under a follow camera, with a capture and frame times. W3b, after the designer's first look at W3, made the street a photograph of a realistic model layout standing outside (Q67): moulded brick, tiles and setts, flock grass, foam trees, resin water, die-cast cars and painted figures, under the real sun and through a macro lens; the designer prefers it in general and judges it in motion on their own PC. Next: S4 after the designer's verdict on S3, and J1 after their verdict on W3. `docs/PROGRESS.md` says what each milestone built and where it differs from the brief.

## Read first
1. `docs/BUILD_BRIEF.md`: what to build, the architecture, the rules, the two tracks and the milestones. Start here.
2. `docs/GDD.md`: design intent. It wins on questions of intent; `game/content/balance.json` will win on numbers. It is a snapshot of the designer's Claude Doc (https://claude.ai/artifact/JLCtE3qD99SBQJwekUMzfR), which is the master copy.
3. `docs/QUESTIONS.md`: open design questions and the defaults the brief uses until they're answered.
4. `docs/PROGRESS.md`: what each milestone built and how it differs from the brief, including every change to the track contract.
5. `docs/reference/street-and-map-prototype.dc.html`: the designer's street/map prototype from the design canvas (https://claude.ai/artifact/HU2hdrja97xxPvpvPYFfSx). The visual reference for the camera, the labels, the zoom between street and map, and the colours.

## Commands (verified in S1, W1, S2, W2 and S3)
Run from this folder (`GemberMarket/`).

```bash
.\play.ps1                                                     # Windows: finds Godot 4.6.3 (.NET), builds, imports and starts the planning view on Baseline
                                                               # (-Seed <n>, -Scenario <id>, -World); double-click play.cmd for the same
dotnet build                                                   # Core, tests, CLI and the Godot project (into game/.godot/mono/temp/bin)
dotnet test                                                    # 263 tests at S3
dotnet run --project src/GemberMarket.Cli -- map-svg region    # writes out/region.svg; open it in a browser to check the map
dotnet run --project src/GemberMarket.Cli -- map-svg region --area centrum   # out/region-centrum.svg, a close-up of one area
dotnet run --project src/GemberMarket.Cli -- route --from depot --to noordijk --depart 08:08 --driver tom,kevin --accident noordweg-4@08:07
                                                               # drives each driver and prints notes, bulletins, roads and the delay by cause
dotnet run --project src/GemberMarket.Cli -- run baseline --seed 1 --bot naive   # plays every day headless; writes out/run-baseline-1/day-N.md and events.log
python3 tools/maps/region.py                                   # redraws region.json and the centrum-morning feed; don't edit those by hand
tools/blender/build.sh                                         # deletes and rebuilds every hero asset (game/art/models/*.glb) with Blender, in about 3 s
                                                               # (BLENDER=/path/to/blender if it isn't on PATH); then reimport with the next line
godot --headless --path game --import                          # once after cloning: creates game/.godot
godot --path game                                              # play: the planning view on Baseline (run dotnet build first; the editor's Play button builds for you)
godot --path game -- --scenario baseline --seed 1              # the planning view on a given scenario and seed
godot --path game -- --world                                   # the 3D Centrum neighbourhood (Track W) instead of the planning view
godot --headless --path game --quit-after 5 -- --world         # smoke run of the world: prints the map it loaded through Core and what the world built
# Screenshots need a display. In a cloud session, with the software Vulkan driver:
VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 1920x1080x24" godot --path game --audio-driver Dummy -- --shots out/shots   # writes out/shots/<view>.png for each view in game/world/shots.json (17 views, about 4.5 minutes)
VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 1920x1080x24" godot --path game --audio-driver Dummy -- --scenario baseline --seed 1 --shots out/planning-shots
                                                               # the planning view: plays Baseline (day 2 through the panel's buttons) and writes 9 PNGs (about 5 s)
# W3, the living street (PROGRESS.md, W3):
godot --path game -- --feed centrum-morning                    # the street plays the scripted feed, the camera follows Tom's van; Space pauses, Tab changes view
VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 1920x1080x24" godot --path game --audio-driver Dummy -- --shots out/shots --only arrival   # only the views whose ids start with "arrival"
mkdir -p out/capture && VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 1920x1080x24" godot --path game --audio-driver Dummy --fixed-fps 30 --write-movie "$PWD/out/capture/frame.png" -- --world --capture
                                                               # 600 frames of the follow camera (about 15 minutes with lavapipe); --capture and --perf need --world
ffmpeg -y -framerate 30 -i out/capture/frame%08d.png -vf scale=1280:720:flags=lanczos -c:v libx264 -pix_fmt yuv420p -crf 18 out/capture.mp4   # the capture as an mp4
godot --path game -- --world --perf out/perf                   # frame times over a fixed camera path at 1080p: out/perf/frames.csv and summary.txt
```

Planned in later milestones (BUILD_BRIEF §8.6): CLI `bots`; Godot `--clicktest` and `--autoplay`.

- Versions: Godot **4.6.3 stable, .NET build** (`v4.6.3.stable.mono.official.7d41c59c4`, the project's `Godot.NET.Sdk/4.6.3`), as in `../the-curator`; keep to the 4.6 API. .NET SDK **10.0** (10.0.405 at M0); every project targets **`net10.0`**. xUnit 2.9.3.
- Blender **4.5.17 LTS** (official Linux x64 build, glTF exporter 4.5.51, Python 3.11), from W2. The scripts in `tools/blender/` keep to Python API that has been stable across Blender 4.x (listed in `gm_blender.py`'s docstring) and drop exporter options a newer Blender doesn't know, so a later 4.x should run them; two runs give byte-identical `.glb` files on 4.5.17. Commit each `.glb` with its `.glb.import` (Godot keeps an imported scene's uid there; there is no `.uid` file for it).
- `GemberMarket.sln` is the solution for building and testing. `game/GemberMarket.Godot.sln` exists only because Godot's editor build and export look for a solution beside the project.
- Godot's C# namespace is `GemberMarket.Presentation` (the assembly is `GemberMarket.Godot`): a namespace ending in `.Godot` would hide Godot's own.
- The planning view reads Core only through `GameSession.ViewPlan()` (`src/GemberMarket.Core/Projections/`), the frame buffer and `DayReport`, and changes it only through commands. Its texts are in `game/content/text/ui.json` (keys in Core's `Text/UiTextKeys.cs`), its clock speeds in `balance.json`.
- `scenes/Main.tscn` only chooses: the planning view (`scenes/Planning.tscn`, Track S, code in `scripts/Planning/`) or the 3D world (`world/World.tscn`, Track W, code in `world/`), from the command line (`scripts/CommandLine.cs`). `--shots` without `--scenario` shoots the world's views.
- Relative output folders given to Godot (`--shots out/shots`) are taken from this folder, not from `game/`.
- C# follows the workspace rules in `../instructions.md` (no implicit usings, warnings are errors, suppressions only in `.globalconfig` with a reason).
- **Cloud sessions** start without .NET or Godot: install them as `../the-curator/CLAUDE.md` says, and check Godot's zip against `GODOT_EDITOR_SHA512` in `../.github/workflows/ci-the-curator.yml`. Xvfb is installed; the software Vulkan driver is `/opt/lavapipe/lvp_icd.json` (or install `mesa-vulkan-drivers`). Blender (apt has only 4.0): download `blender-4.5.17-linux-x64.tar.xz` and `blender-4.5.17.sha256` from `https://download.blender.org/release/Blender4.5/`, check the checksum, extract it to `/opt` and link `/usr/local/bin/blender` to `/opt/blender-4.5.17-linux-x64/blender`.

## Where the track contract lives
- Map format: `src/GemberMarket.Core/Content/Map*.cs` (records), `MapLoader` and `MapValidator`; compiled into `Map/RoadMap`. The map: `game/content/maps/region.json`, drawn by `tools/maps/region.py` (the old town comes from its module `centrum.py`), x east and y south in metres; Godot places (x, y) at (x, 0, y).
- Frame buffer: `src/GemberMarket.Core/Visual/`. Track W's scripted feeds: `game/world/feeds/<id>.json`, loaded by `FeedLoader`.
- Change either only with a note in `docs/PROGRESS.md` (rule 7).
- Not contract, Track W's own data: the building kit's rules in `game/world/kit/` (buildings per lot kind, streets per road type, the models in `models.json`), the models placed for screenshots in `game/world/placements.json` and the screenshot views in `game/world/shots.json`, read strictly like content. Hero assets: `tools/blender/` → `game/art/models/`; CC0 placeholders in `game/art/third_party/<kit>/` with their licence and `SOURCES.md`; fonts in `game/fonts/`.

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
