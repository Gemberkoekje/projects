# Progress

Per milestone: what was built, what differs from `BUILD_BRIEF.md` and why, what's open. Changes to the track contract (map format, frame buffer) are logged here, as `CLAUDE.md` rule 7 asks.

## M0 — Setup (2026-12-15)

### Built
- **Solution** `GemberMarket.sln` with `GemberMarket.Core`, `GemberMarket.Core.Tests`, `GemberMarket.Cli` and the Godot project `game/GemberMarket.Godot.csproj` (Godot .NET 4.6.3, Forward+, references Core). Build settings as in The Curator: warnings are errors, no implicit usings, code style enforced in the build, suppressions only in `.globalconfig` (just CS1591, with its reason).
- **The track contract in Core:**
  - Map format (§5.8): the records in `Content/Map*.cs` and `Content/SegmentAccess.cs`, read strictly by `MapLoader`, checked by `MapValidator`, compiled into `Map/RoadMap` (nodes and segments by index, centre lines in one flat array, `PoseAt` for a point and direction along a segment without allocating).
  - Frame buffer (§5.7): `Visual/FrameBuffer` with `VehicleFrame`, `SegmentFrame`, `VehicleInfo` and `IFrameSource`.
  - `Visual/ScriptedFeed` and its script format, `game/world/feeds/<id>.json` (`Content/Feed*.cs`, `FeedLoader`, `FeedValidator`). The first script, `centrum-morning`, loops every 8 minutes from 07:40: Tom's e-van comes up Parkweg, in through the Oosterpoort and across the Singel, follows the Buitenkade to GemberMarket Centrum, unloads for 4 minutes with its doors open, comes back by Gasthuissteeg and the Singel and leaves through a short queue at the gate; Sanne's van drives up Parkweg.
  - Time of day: `Game/ClockTime` ("HH:mm" or "HH:mm:ss") and `Game/TimeWindow` ("HH:mm-HH:mm", may run past midnight).
- **The Centrum neighbourhood** as the first part of `game/content/maps/region.json` (placeholder), described below. It and `centrum-morning` are drawn by `tools/maps/centrum.py`; change the script and run it again rather than editing the JSON by hand.
- **CLI:** `map-svg <map>` writes `out/<map>.svg`: areas, lots, roads by type and width, one-way arrows, restricted streets, bike lanes, sites and street names, with a 100 m scale bar.
- **Godot:** `scenes/Main.tscn` is an empty 3D scene (ground, a low sun, SSAO, the canvas's street-camera angle). On start it loads the region through Core and prints what it found, which proves the Godot project runs Core from `res://`. `-- --shots <dir>` writes `main.png` and quits.
- **CI:** `.github/workflows/ci-gembermarket.yml` restores, builds, tests, draws the map and keeps `region.svg` as an artifact.
- **Tests:** 83, covering the map format's strictness and every validation rule, `RoadMap` geometry, clock times and windows, the scripted feed (positions, directions, joins between moves, traffic windows, looping, no allocation while filling, every validation rule, the real Centrum script) and the architecture rules (Core never references Godot and has no package references, one target framework, every enum has an empty value).

### The Centrum neighbourhood
Redrawn the same day after the designer answered Q21 ("European centers are seldom straight, so I expect concentric irregular circles etc."), with Delft and Breda as references. The canvas's prototype is a grid; the map no longer follows it, only its arrangement around the old town (Parkweg to the east, the ring road to the south).

The old town is about 490 × 620 m, longer north–south, inside an irregular moat. Nothing in it is straight: three rings, roughly concentric but each its own shape, and side streets that kink where they cross a ring. Coordinates are metres, x east and y south; Godot places a map point at (x, 0, y), so north is −Z.
- **Grote Markt**, the market square (a `square` area), off the middle to the west, with shops with homes around it.
- The **Gembergracht**, a canal ring 22 m wide, with a quay on each side. The quays are one-way in opposite directions, as along Dutch canals: the **Binnenkade** (inner) anticlockwise, the **Buitenkade** (outer) clockwise. **GemberMarket Centrum** stands on the Buitenkade's outer side, east of the middle; vans stop at node `centrum-stop` in front of it.
- The **Singelgracht**, the old moat (30 m of water), with the **Singel** along its inside. Between the Buitenkade and the Singel the blocks are at least 56 m deep, room for a row of houses on each street and gardens between. In the north-west that block is the **Stadspark** (about 2.2 ha, as Breda's Valkenberg is inside its singels), with no houses on the Singel there.
- Side streets: **Oosterstraat**, **Zuiderstraat**, **Molenstraat** and **Kerkstraat** run from the market across the canal and out through a gate (nodes `<street>-poort`); **Brugstraat** crosses the canal but stops at the Singel; **Gasthuissteeg**, **Lange Steeg** and **Vismarkt** join the Buitenkade to the Singel. Every street inside the moat is an old-town street: e-vans of size S only, 07:00–11:00, the restricted centre of §6.2.
- Outside the moat: **Parkweg**, a main road with bike lanes, 40 m east of the moat, running south to node `park-ring`, where S1 joins the ring road. The other three gates end in short city-street stubs (`zuiderstraat-ring`, `molenstraat-west`, `kerkstraat-noord`) for S1 to join.
- 26 lots: canal houses along both quays, shops with homes around the market, terraces along the Singel, and the store's lot. The grid's offices on Parkweg are gone; W1 can ask for some outside the moat if the building kit needs them.
- `tools/maps/centrum.py` checks the blocks are deep enough before it writes anything; the ring shapes are the constants at its top.

### Differs from the brief, and why
These refine the track contract as the brief sketched it. Both tracks build on them from here.
1. **Centre lines:** a segment's `bends` holds only the points between its two nodes, so its geometry starts and ends at its nodes by construction. §9.3's check for that is replaced by one that no two points of a centre line coincide.
2. **One-way segments:** segments have `oneWay`, which the brief's list lacked; the canal quays need it. On a one-way segment, `lanesPerDirection` counts the lanes in its one direction.
3. **Night-noise rule:** `access.quietHours`, windows in which only quiet-certified vehicles may enter. Empty in M0; night deliveries are a later phase.
4. **Congestion-curve override:** `curve`, the id of a curve in `roadTypes.json`. Not checked until S1 adds that file.
5. **Lots and sites:** a lot names its `site` (a store or the depot) instead of a store id, so the depot's lot works the same way; a store site's id is the store's id in `stores.json` (S2). A lot is a row of buildings along a street that Track W's building kit splits into buildings, not one building, which keeps the region file small.
6. **More validation:** every node can reach every other along the one-way streets, and a site's stop node is an end of the segment its lot faces.
7. **Frame buffer:** the livery sits in the vehicle's `VehicleInfo`, fixed for a scenario, instead of in every frame. Each vehicle frame adds `OnMap` (false while the vehicle isn't on a road) and `Reverse` (which way it faces; the brief's list had no direction). Fractions run from the segment's start node, whichever way the vehicle faces. `Fill` takes fractional game seconds, so the world moves smoothly between whole seconds; the simulation's own clock stays in whole seconds (S2).
8. **`availableFrom` / `availableUntil`:** not on map entries. §7.1 asks for them on every entry, but they belong to catalogue entries (lines, vehicle types, stores, …) and arrive with those files.
9. **Godot namespace:** `GemberMarket.Presentation`, while the assembly stays `GemberMarket.Godot`. A namespace ending in `.Godot` would hide Godot's own namespace inside the scripts; The Curator does the same.
10. **`--shots`** writes a single `main.png` in M0. A relative folder is taken from the `GemberMarket` folder, because Godot runs inside `game/`.
11. **Area kind `square`:** an open, paved square such as the Grote Markt, with no buildings and no traffic across it. Added for the redrawn old town (Q21); the brief's list of area kinds lacked one. Track W paves it; the simulation ignores it.

### Verified
- `dotnet build` and `dotnet test` (83 passing), also in Release as CI runs them. Two checks were switched off on purpose once to see that their tests fail.
- `godot --headless --path game --import` and a headless run load the region through Core.
- The screenshot run under Xvfb with the software Vulkan driver writes `out/shots/main.png`; looked at.
- `map-svg region` drawn and looked at, for the grid and again for the redrawn old town. It now labels each water and park once, inside its largest piece.

### Open
- **Q20:** at 1×, a van crosses the whole Centrum neighbourhood in under a second of real time, so the street view needs its own pace.
