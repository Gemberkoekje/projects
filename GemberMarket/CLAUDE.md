# GemberMarket Logistics — notes for Claude Code

A logistics game: you plan deliveries for a growing supermarket chain and run a fleet through believable traffic. Godot 4 and C#. Current goal: the MVP, which tests whether planning is fun.

**Status: S1 (roads and traffic), W1 (look and building kit), S2 (the day simulation), W2 (hero assets) and S3 (the first playable) done (2026-12-15); S3.1 (after the designer's first play, 2026-12-21) under way: slice 1 of 5 (the stop list, quiet-time fast-forward) done; the gate's verdict comes after S3.1.** M0 set up the solution, the track contract (map format, frame buffer, scripted feed) and an empty 3D scene. S1 drew the rest of the region around the Centrum old town and built the traffic model, incidents, the radio, time-dependent routing with drivers' knowledge and archetypes, the delay split by cause, and the CLI `route`. W1 builds the Centrum neighbourhood in 3D from the procedural building kit, under a low sun with SSAO and a tilt-shift blur (since W3.4 a tilted plane of focus, `game/world/shaders/tilt_shift.gdshader`). S2 built the day in `GameSession`: the clock and commands, trips, stores and demand, orders, early and extra stock, the depot, money, fatigue and goodwill, causes on every failure, saves and replay, the naive bot and the CLI `run`. W2 added the Blender-scripted e-van, roll cage and modular store front in livery, CC0 placeholders for the other vehicles and the depot, and the Inter and Space Grotesk fonts. S3 is the crude planning view: the flat map, the plan in a side panel, the timeline, the clock and the day report, on Core's `GameSession.ViewPlan()`. S3.1 adds, in five slices: the stop list and quiet time; sales figures to forecast from instead of owners' orders (Q60); the stores while the day runs (live stock, owners' calls); sending goods during the day; Baseline reworked (a week, the Ringweg, tighter slots, thinner stocks, a demand event). R1 put the planned larger region behind the flat map (2026-12-22). W3 (the living street, the mood test) goes in five steps towards a film of a van's tour of the region (Q66); step 1, one filmed delivery in the town, is built (W3.1, 2026-12-22). Next: S3.1's slices 2–5 and W3's steps 2–5, then S4 after the designer's verdict. `docs/PROGRESS.md` says what each milestone built and where it differs from the brief.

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
                                                               # (-Seed <n>, -Scenario <id>, -World, -Film <id>); double-click play.cmd for the same
dotnet build                                                   # Core, tests, CLI and the Godot project (into game/.godot/mono/temp/bin)
dotnet test                                                    # 363 tests at W3.3, about 25 s: 295 of Core and 68 of the street life
dotnet run --project src/GemberMarket.Cli -- map-svg region    # writes out/region.svg; open it in a browser to check the map
dotnet run --project src/GemberMarket.Cli -- map-svg region --area centrum   # out/region-centrum.svg, a close-up of one area
dotnet run --project src/GemberMarket.Cli -- route --from depot --to noordijk --depart 08:08 --driver tom,kevin --accident noordweg-4@08:07
                                                               # drives each driver and prints notes, bulletins, roads and the delay by cause
dotnet run --project src/GemberMarket.Cli -- run baseline --seed 1 --bot naive   # plays every day headless; writes out/run-baseline-1/day-N.md and events.log
python3 tools/maps/region.py                                   # redraws region.json and the centrum-morning feed; don't edit those by hand
python3 tools/maps/places.py                                   # redraws the places on the tour (game/world/maps/: noordijk, outlet, zeeduin, gembermond, hogedijk; give names to redraw only those)
python3 tools/maps/country.py                                  # redraws the country between the places (game/world/maps/, country/ and feeds/: old-river, wood, motorway, bulb-fields, dunes, level-crossing, big-river; give names to redraw only those); run it after region.py, region_plan.py and centrum.py
python3 tools/maps/delivery_feed.py                            # redraws the feeds of single deliveries (centrum-delivery and one per place on the tour); run it after region.py, places.py, sizes.py and a change of deliveries.json
python3 tools/maps/region_plan.py                              # redraws region-plan.json, what is planned round that map; run it after region.py
tools/blender/build.sh                                         # deletes and rebuilds every hero asset (game/art/models/*.glb) with Blender, in about 3 s
                                                               # (BLENDER=/path/to/blender if it isn't on PATH); then reimport with the next line
godot --headless --path game --import                          # once after cloning: creates game/.godot
godot --path game                                              # play: the planning view on Baseline (run dotnet build first; the editor's Play button builds for you)
godot --path game -- --scenario baseline --seed 1              # the planning view on a given scenario and seed
godot --path game -- --world                                   # the 3D world (Track W) instead of the planning view; keys 1-3 change the size, ← and → the view
godot --path game -- --world --size city                       # village, town (the region's Centrum, the default), city, or a place on the tour such as noordijk, as game/world/sizes.json lists them
godot --path game -- --film centrum-delivery                   # a film of a scripted feed, game/world/films/<id>.json; with --shots <dir> three pictures of every take
godot --path game -- --feed centrum-morning                    # any scripted feed, the camera behind its first vehicle
godot --path game --audio-driver Dummy --write-movie <full path>.avi --fixed-fps 60 -- --film centrum-delivery
                                                               # records it at 1920×1080 and quits at the end (2 minutes of film take about 5); then ffmpeg -i x.avi -an -c:v libx264 -crf 20 -pix_fmt yuv420p x.mp4
                                                               # --fixed-fps 2 instead takes 20 s, enough to check every take on a contact sheet
python3 tools/maps/sizes.py                                    # redraws the demo's village and city (game/world/maps/); don't edit those by hand
godot --headless --path game --quit-after 5 -- --world         # smoke run of the world: prints the map it loaded through Core and what the world built
# Screenshots need a display. In a cloud session, with the software Vulkan driver:
VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 1920x1080x24" godot --path game --audio-driver Dummy -- --shots out/shots   # writes out/shots/<view>.png for each view of the town (add --size village or city for the others)
VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 1920x1080x24" godot --path game --audio-driver Dummy -- --scenario baseline --seed 1 --shots out/planning-shots
                                                               # the planning view: plays Baseline (day 2 through the panel's buttons, day 3's quiet morning on the real clock)
                                                               # and writes 12 PNGs (about 15 s); on Windows run Godot's _console.exe the same way, without xvfb-run
```

Planned in later milestones (BUILD_BRIEF §8.6): CLI `bots`; Godot `--clicktest`, `--autoplay`.

- Versions: Godot **4.6.3 stable, .NET build** (`v4.6.3.stable.mono.official.7d41c59c4`, the project's `Godot.NET.Sdk/4.6.3`), as in `../the-curator`; keep to the 4.6 API. .NET SDK **10.0** (10.0.405 at M0); every project targets **`net10.0`**. xUnit 2.9.3.
- Blender **4.5.17 LTS** (official Linux x64 build, glTF exporter 4.5.51, Python 3.11), from W2. The scripts in `tools/blender/` keep to Python API that has been stable across Blender 4.x (listed in `gm_blender.py`'s docstring) and drop exporter options a newer Blender doesn't know, so a later 4.x should run them; two runs give byte-identical `.glb` files on 4.5.17. `e-van.glb` and `store-front.glb` were last exported with 5.2 on the designer's PC: the unchanged scripts gave the same nodes, materials and geometry there as on 4.5.17, but not the same bytes. Commit each `.glb` with its `.glb.import` (Godot keeps an imported scene's uid there; there is no `.uid` file for it).
- `GemberMarket.sln` is the solution for building and testing. `game/GemberMarket.Godot.sln` exists only because Godot's editor build and export look for a solution beside the project.
- Godot's C# namespace is `GemberMarket.Presentation` (the assembly is `GemberMarket.Godot`): a namespace ending in `.Godot` would hide Godot's own.
- The planning view reads Core only through `GameSession.ViewPlan()` (`src/GemberMarket.Core/Projections/`), the frame buffer and `DayReport`, and changes it only through commands. Its texts are in `game/content/text/ui.json` (keys in Core's `Text/UiTextKeys.cs`), its clock speeds in `balance.json`.
- `scenes/Main.tscn` only chooses: the planning view (`scenes/Planning.tscn`, Track S, code in `scripts/Planning/`) or the 3D world (`world/World.tscn`, Track W, code in `world/`), from the command line (`scripts/CommandLine.cs`). `--shots` without `--scenario` shoots the world's views.
- Relative output folders given to Godot (`--shots out/shots`) are taken from this folder, not from `game/`.
- C# follows the workspace rules in `../instructions.md` (no implicit usings, warnings are errors, suppressions only in `.globalconfig` with a reason).
- **Cloud sessions** start without .NET or Godot: install them as `../the-curator/CLAUDE.md` says, and check Godot's zip against `GODOT_EDITOR_SHA512` in `../.github/workflows/ci-the-curator.yml`. Xvfb is installed; the software Vulkan driver is `/opt/lavapipe/lvp_icd.json` (or install `mesa-vulkan-drivers`). Blender (apt has only 4.0): download `blender-4.5.17-linux-x64.tar.xz` and `blender-4.5.17.sha256` from `https://download.blender.org/release/Blender4.5/`, check the checksum, extract it to `/opt` and link `/usr/local/bin/blender` to `/opt/blender-4.5.17-linux-x64/blender`.

- **Street life** (cars, cyclists and people in the 3D world) is a library of its own, `src/GemberMarket.StreetLife` (entry point `TownLife.cs`, tests beside it): it may read Core and doesn't know Godot. `game/world/Life/` draws it; `game/world/kit/life.json` says how much moves and how it looks. It is decoration (golden rule 2): nothing in Core reads it.

## Where the track contract lives
- Map format: `src/GemberMarket.Core/Content/Map*.cs` (records), `MapLoader` and `MapValidator`; compiled into `Map/RoadMap`. The map: `game/content/maps/region.json`, drawn by `tools/maps/region.py` (the town comes from its module `centrum.py`, the drawing tools from `draw.py`, which the demo's maps use too), x east and y south in metres; Godot places (x, y) at (x, 0, y).
- The region round that map, only planned and only shown (Q68): `game/content/maps/region-plan.json`, drawn by `tools/maps/region_plan.py`; records `Content/RegionPlanFile.cs` and `Content/Planned*.cs`, heights through `Map/HeightGrid`. The routes, the traffic and the day never read it.
- Frame buffer: `src/GemberMarket.Core/Visual/`. Track W's scripted feeds: `game/world/feeds/<id>.json`, loaded by `FeedLoader`.
- Change either only with a note in `docs/PROGRESS.md` (rule 7).
- Not contract, Track W's own data: the building kit's rules in `game/world/kit/` (buildings per lot kind, streets per road type, the models in `models.json`), the models placed for screenshots in `game/world/placements.json` the screenshot views in `game/world/shots.json`, the films in `game/world/films/`, and what a feed's deliveries need (the model per livery, the way out of the depot's yard, each store's delivery point) in `game/world/deliveries.json`, all read strictly like content. Hero assets: `tools/blender/` → `game/art/models/`; CC0 placeholders in `game/art/third_party/<kit>/` with their licence and `SOURCES.md`; fonts in `game/fonts/`.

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
