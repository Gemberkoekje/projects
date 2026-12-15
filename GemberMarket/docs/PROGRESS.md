# Progress

Per milestone: what was built, what differs from `BUILD_BRIEF.md` and why, what's open. Changes to the track contract (map format, frame buffer) are logged here, as `CLAUDE.md` rule 7 asks.

## M0 — Setup (2026-12-15)

### Built
- **Solution** `GemberMarket.sln` with `GemberMarket.Core`, `GemberMarket.Core.Tests`, `GemberMarket.Cli` and the Godot project `game/GemberMarket.Godot.csproj` (Godot .NET 4.6.3, Forward+, references Core). Build settings as in The Curator: warnings are errors, no implicit usings, code style enforced in the build, suppressions only in `.globalconfig` (just CS1591, with its reason).
- **The track contract in Core:**
  - Map format (§5.8): the records in `Content/Map*.cs` and `Content/SegmentAccess.cs`, read strictly by `MapLoader`, checked by `MapValidator`, compiled into `Map/RoadMap` (nodes and segments by index, centre lines in one flat array, `PoseAt` for a point and direction along a segment without allocating).
  - Frame buffer (§5.7): `Visual/FrameBuffer` with `VehicleFrame`, `SegmentFrame`, `VehicleInfo` and `IFrameSource`.
  - `Visual/ScriptedFeed` and its script format, `game/world/feeds/<id>.json` (`Content/Feed*.cs`, `FeedLoader`, `FeedValidator`). The first script, `centrum-morning`, loops every 8 minutes from 07:40: Tom's e-van comes up Parkweg, along Molenstraat and Brugstraat, follows the Zuidkade to GemberMarket Centrum, unloads for 4 minutes with its doors open and leaves by Parkweg through a short queue; Sanne's van drives up Parkweg.
  - Time of day: `Game/ClockTime` ("HH:mm" or "HH:mm:ss") and `Game/TimeWindow` ("HH:mm-HH:mm", may run past midnight).
- **The Centrum neighbourhood** as the first part of `game/content/maps/region.json` (placeholder), described below.
- **CLI:** `map-svg <map>` writes `out/<map>.svg`: areas, lots, roads by type and width, one-way arrows, restricted streets, bike lanes, sites and street names, with a 100 m scale bar.
- **Godot:** `scenes/Main.tscn` is an empty 3D scene (ground, a low sun, SSAO, the canvas's street-camera angle). On start it loads the region through Core and prints what it found, which proves the Godot project runs Core from `res://`. `-- --shots <dir>` writes `main.png` and quits.
- **CI:** `.github/workflows/ci-gembermarket.yml` restores, builds, tests, draws the map and keeps `region.svg` as an artifact.
- **Tests:** 83, covering the map format's strictness and every validation rule, `RoadMap` geometry, clock times and windows, the scripted feed (positions, directions, joins between moves, traffic windows, looping, no allocation while filling, every validation rule, the real Centrum script) and the architecture rules (Core never references Godot and has no package references, one target framework, every enum has an empty value).

### The Centrum neighbourhood
About 530 × 480 m. One metre is one pixel of the design canvas, whose layout it follows: old town in the west, Parkweg between the old town and the park, the ring road to the south. Coordinates are metres, x east and y south; Godot places a map point at (x, 0, y), so north is −Z.
- The **Gembergracht** runs east–west with a quay on each side. The quays are one-way in opposite directions, as along Dutch canals: **Noordkade** west, **Zuidkade** east. **GemberMarket Centrum** stands on the Zuidkade; vans stop at node `centrum-stop` in front of it.
- **Kerkstraat**, **Molenstraat** and **Zuidwal** run parallel to the canal; **Singel** (along the Singelgracht on the west edge) and **Brugstraat** cross it on bridges. All are old-town streets: e-vans of size S only, 07:00–11:00, the restricted centre of §6.2.
- **Parkweg** is a main road with bike lanes on the east edge, crossing the canal and running south to node `park-ring`, where S1 joins the ring road.
- 30 lots: canal houses on the quays and the Singel, shops with homes on Kerkstraat, Molenstraat and Brugstraat, terraces on Zuidwal, offices on the south end of Parkweg, and the store's lot.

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

### Verified
- `dotnet build` and `dotnet test` (83 passing), also in Release as CI runs them. Two checks were switched off on purpose once to see that their tests fail.
- `godot --headless --path game --import` and a headless run load the region through Core.
- The screenshot run under Xvfb with the software Vulkan driver writes `out/shots/main.png`; looked at.
- `map-svg region` drawn and looked at.

### Open
- **Q20:** at 1×, a van crosses the whole Centrum neighbourhood in under a second of real time, so the street view needs its own pace.
- **Q21:** the neighbourhood is a regular grid with a straight canal; the mood-test block may want a curve.
