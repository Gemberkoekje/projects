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
**Redrawn in W1.1 (2026-12-22);** the description below is the map as it was until then.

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

## S1 — Roads and traffic (2026-12-15)

### Built
- **The region** around Centrum, in `game/content/maps/region.json` (placeholder, 88 nodes, 128 segments, 7 sites), drawn by `tools/maps/region.py`, which imports the old town from `tools/maps/centrum.py` (now a module; run `region.py`). Around the moat: Westersingel and Noordsingel on the west and north; Parkweg on the east; the **Ringweg** along the south (2 lanes, 70 km/h, its own `ring-road` curve), with Zuidweg, Leemstraat, Kleiweg and Oostsingel crossing it. **Noordwijk** (north, Noordweg and Vogelweg), **Westwijk** (west), **Julianapark** with its pond and two office lots, **Oosterwijk** (east, GemberMarket Oosterwijk on Oosterweg). In the south **Gemberhaven**, the business park with the depot on Havenweg and the Industrieweg back road to the Westersingel, and the **Megamall** with its big boxes. East, **Weidepark** with GemberMarket XL off Oostweg. The **Rijksweg** motorway runs from the west edge round the south and east to the north edge, with junctions for Westerbroek (Broekweg, Hoevenweg), the town (Zuidweg, Oostweg) and Noordijk (Oosterdijk); its ends are where S2's supplier truck can come in. Two villages, **Noordijk** (north, by the 60 km/h polder road Noordweg, or round by the polder roads Molenweg, Polderweg and Dijkweg) and **Westerbroek** (west, by Westweg), each with a small store. The river **Gember** crosses the north.
- **Content** (all placeholder): `roadTypes.json` (base speeds 100/50/30/20 km/h; curves `motorway`, `main-road`, `ring-road`, `city-street`, `old-town`; spreads 0.08/0.25/0.3/0.4; the variation's quantile shape), `balance.json` (block length, congestion levels, incident factors, spillback, percentiles, the unknown-road penalty, λ and rush-hour knowledge per archetype, radio intervals), `drivers.json` (Tom de Vries veteran/news, Kevin Bakker rookie/music, Sanne Jansen cautious/news, Dewi Pranoto daredevil/music, each with known roads), `vehicleTypes.json` (e-van S electric, van M, chilled van M, truck L), `text/driverNotes.json` and `text/radio.json`. `TrafficContentLoader` reads them strictly and `TrafficContentValidator` checks them, against the map too: every road type and archetype has one entry, curves cover 00:00–24:00 with factors ≥ 1 and end where they start, the variation keeps every trip above 0.2 × typical, curve overrides and known roads exist on the map, templates use only their own tokens.
- **Counter-based random numbers** (`Game/CounterRandom`): a SplitMix64-style hash of (world seed, stream, up to three counters), no state. Pinned by a test, so seeds give the same days in later versions.
- **`CurveTrafficModel`** behind `ITrafficModel`: free flow (the segment's `speedLimit` or its road type's speed) × the rush-hour curve (the segment's or its road type's) × active incidents × the trip variation v = 1 + spread × shape(u), u a counter-based draw per (segment, 15-minute block). Congestion level 0–3 from the curve times incidents. **Incidents** (`Traffic/Incident`): accidents, with their queue spilling back along the same road both ways (whole segments within 800 m, a smaller factor), and announced roadworks or local events. **The delay split** (`DelaySplit`, a value type with room for 12 shares): per segment, the Shapley split of free flow × (product of factors − 1) over rush hour, each incident and the variation, so shares add up to the delay and don't depend on order.
- **Estimates and knowledge** (`TrafficKnowledge`): typical and worst case are the variation's 50th and 90th percentiles (`balance.json`) at the expected entry time, with what the planner or driver knows: the rush-hour curves (not rookies), jams they've heard of or driven into (rookies), foreseeable incidents from their announcement, and accidents from when they hear of them or see them until they hear they've cleared.
- **Routing** (`Routing/RoadGraph`, `Router`, `RoutePlan`, `DriverProfile`): time-dependent Dijkstra over arcs, each costing typical + λ × (worst − typical), × 1.5 on roads the driver doesn't know (everyone knows motorways and main roads). Access by size, zero emission, delivery hours and quiet hours, checked at the expected entry time. No allocation once built (tested).
- **The radio** (`TrafficRadio`): the news every 15 minutes reports incidents that started or ended since the last bulletin; the advisory every hour, on both stations, reports every incident going on and the roads with jams (level 3) that no incident explains. Bulletins are text from `text/radio.json`.
- **Driving** (`DriveSimulator`): the driver plans, drives segment by segment, hears their station while driving and re-plans at the next junction whenever they've learned something. Driving onto a queue they didn't know of, they see it, learn the incident and radio it in (`SawQueue`). Delay from an incident that had been on the radio before they reached it, but that they hadn't heard, gets `DriverUninformed`. Notes come from `text/driverNotes.json`: "Kevin: via Ringweg, about 5 min", "Tom: skipping Noordweg, there's an accident", "Kevin: queue on Noordweg, there's an accident".
- **CLI:** `route --from <site> --to <site> --depart <hh:mm>[,…] --driver <id>[,…] [--vehicle <type>] [--accident <segment>@<hh:mm>[-<hh:mm>]] [--seed <n>]` drives each driver at each time and prints the notes, bulletins, roads with their congestion level, and the delay by cause. `map-svg <map> --area <id>` draws a close-up of one area; the whole-map drawing scales its roads, labels and scale bar to the region.
- **Tests:** 177 (94 new): content strictness and every new validation rule, random numbers, the model (curves, overrides, variation per block and its skew, incidents and their queues, congestion levels, the delay split adding up and not depending on order, no allocation), routing (archetypes, unknown roads, the worst case, every access rule, one-way streets, known and announced incidents, jams, no allocation), the radio, driving on a synthetic fork, and the acceptance checks below on the real region.

### Acceptance
- `route --from depot --to xl --depart 08:00,10:00 --driver kevin`: the Ringweg takes 4.6 min at 08:00 (level 3) and 2.5 min at 10:00; the trip's delay is rush hour 4.2 min and trip variation 1.0 min at 08:00, against 1.3 and 0.6 min at 10:00.
- `route --from depot --to noordijk --depart 08:00 --driver kevin,tom`: Kevin (rookie) takes Zuidweg and the Ringweg into its jam; Tom (veteran) takes the Industrieweg, Westersingel and Noordsingel round it.
- `route --from depot --to noordijk --depart 08:08 --driver tom,kevin --accident noordweg-4@08:07`: Tom hears the 08:15 news on Noordweg and turns off at 08:15:09 onto Vogelweg and Molenweg, with no delay from the accident. Kevin hears nothing (the advisory is at 09:00), drives into the queue at 08:17:56, radios it in and turns off at the end of the queue; 5.3 min of his delay is `DriverUninformed`. Unit tests check the same on the real region and on a synthetic fork.
- `map-svg region` drawn and looked at.

### Differs from the brief, and why
1. **Track contract:** segments have `speedLimit` (km/h, 0 for the road type's speed), so a provincial road can be a main road at 80 or 60 and the ring road a main road at 70 without a new road type. Validated 5–130. Curve ids are kebab-case like every id (`ring-road`).
2. **Route choice guardrail tested now** (§9.4: from the depot to each village, the town route beats the motorway on typical time at some hour and loses on worst case, and a cautious and a daredevil driver choose differently). It depends only on roads and curves, so it belongs to S1. Making it pass took wider spreads (main roads 0.25, city streets 0.3, old town 0.4; motorway 0.08), Noordweg north of the town at 60 km/h instead of 80, a gentler motorway rush hour (1.3 and 1.4 against 2.4 on the ring road), and Sanne knowing Dorpsstraat. It now holds for Noordijk around both rush hours and for Westerbroek most of the day; at Westerbroek's morning peak even the daredevil takes the motorway.
3. **Molenweg**, a polder road from Vogelweg to Polderweg, so a driver who hears of an accident on Noordweg in time has a way round it before the queue; without it the accident acceptance check couldn't show the difference.
4. **When drivers hear the radio:** only while driving. Someone who leaves after a bulletin missed it, and the control room's warning (S3) is what reaches them. The advisory airs on both stations; a news listener hears the news and the advisory at the hour. An advisory that leaves out an incident the listener knew of means it has cleared, which is how music listeners learn it (Q23).
5. **Unknown roads** cost 1.5 × in route choice, but drivers can still take them, as a satnav would (Q22).
6. **The queue** is whole segments of the accident's road within 800 m either way, at 3× against 6× on the accident's segment. A driver sees it on driving onto it, not from the junction before, so an uninformed driver always loses some time to it (Q24).
7. **Delay causes per segment** use the factors at the moment the van enters it; the variation's share can be negative (a quicker than typical trip). `DriverUninformed` applies when the incident was on any station before the driver reached it. Time lost on a detour (the extra free-flow time of the new route) isn't put down to the incident yet: S2 judges lateness against the plan with the what-if test (Q25).
8. **A rookie** plans on free-flow times but learns jams from the advisory and from driving into them, and assumes them until the next advisory (an hour). Drivers who know the rush hours get nothing new from a jam report.
9. **`DriveSimulator` drives a whole trip at once.** S2's day simulation needs it step by step inside `Advance`; the rules stay, the loop moves.
10. **Ids in causes:** a delay share names its incident by id; the radio station of an uninformed driver comes from the driver, not the share.

### Verified
- `dotnet build` with no warnings, `dotnet test` (177 passing). The route-choice test was seen to fail with the old main-road spread.
- The acceptance commands above, run and read.
- `godot --headless --path game --quit-after 5` loads the new region through Core.
- `map-svg region` drawn and looked at.

### Open
- **Q22–Q25** (new, in `QUESTIONS.md`): unknown roads, when drivers hear the radio, the queue, and detours.
- Q20 is still open.

## W1 — Look and building kit (2026-12-15)

### Built
- **The neighbourhood in 3D** (`game/world/`): `Centrum.tscn`, instanced by `scenes/Main.tscn`, builds what lies inside the area `centrum` plus 120 m (`MapSelection`, chosen by geometry, so the map can grow round it), from the map loaded through Core. Everything is procedural: no CC0 or other assets. Variation comes from a stable hash of lot and segment ids, so the town is the same on every run.
- **Look:** Forward+, a low warm sun with soft PSSM shadows, sky ambient light, SSAO, SSR on the water, filmic tone mapping and a gentle grade (saturation 1.12, contrast 1.06). The tilt-shift is real depth of field from `CameraAttributesPractical`: `StreetCamera` sets a sharp band round the point it looks at, scaled with distance, so it reads as a model from street to overview. The post-process fallback wasn't needed.
- **Street camera:** pitched 46° and 32° field of view like the canvas; framed per view from `game/world/shots.json` (a site, an area or a point along a segment, plus turn, pitch and distance).
- **Building kit** (`Buildings/`, rules in `kit/buildings.json`): each lot's front is found from its faced segment and split into buildings of Dutch widths, in groups that share a style. Parts: step, neck, bell, spout, cornice and straight gables; front-gabled, side-gabled and flat roofs; window rows with frames and sills; doors with fanlights, stoops, shop fronts with striped awnings, bay windows, shutters, dormers, hoist beams, windows in exposed end walls. Rules for `canalHouse`, `shopWithHomes`, `terrace` and `store`, with flat-roofed fallbacks for `office`, `bigBox` and `depot`. Edges are bevelled. One mesh per lot row (walls and glass surfaces).
- **The store** (`kind: store`): a placeholder GemberMarket front in livery green and orange with a canopy and the name in a `Label3D`; the quay in front of it is kept clear of trees as its delivery bay. W2 replaces it.
- **Street generator** (`Streets/`, rules in `kit/streets.json`): carriageways as wide as their lanes, bike lanes, markings, kerbs and pavements; junctions; water with brick quay walls and stone copings; bridges with brick arches wherever a street crosses water; a town gate (towers, spires, gatehouse) wherever a street crosses the moat; the paved Grote Markt; grass with a gentle colour drift; trees on quays, moat banks, the square, in gardens, the park and the meadows; lamps; bollards on quays and round the square. Repeated props are MultiMeshes.
- **Screenshot mode:** `-- --shots <dir>` writes one 1920×1080 PNG per view in `shots.json`: `quay-store`, `market-square`, `moat-gate` and `overview`.

### Differs from the brief, and why
1. **No contract changes.** Bridges and gates come from geometry, as the brief asked; building heights come from the kit. A street's half-width to the building line (`halfWidth` per road type) is kit data, matching `tools/maps/centrum.py`.
2. **`--shots` writes one image per view** (`<id>.png`) instead of M0's `main.png`, and sets the window to 1920×1080 so shots match the target resolution.
3. **Render quality is set at runtime** by `Neighbourhood` (MSAA 4×, soft-shadow and depth-of-field quality, round bokeh, shadow atlas size), because `project.godot` belongs to the whole game. J2's settings can move them there.
4. **The sun is an afternoon sun** from the west-south-west, so the store's front, which faces west-north-west, is lit (Q33).
5. **A gate at every moat crossing**, four in all (Q31). Bridges are level with the street (Q32).

### Verified
- `dotnet build` with no warnings; `dotnet test`: 83 passing.
- The headless smoke run builds the world in about 1.5 s: 53 segments, 26 lots as 433 buildings, 9 bridges, 4 gates, about 850 trees, 180 lamps, 1200 bollards.
- The screenshot run under Xvfb with the software Vulkan driver writes the four views in about a minute. Every image was looked at, over many rounds, against §9.7. Fixed along the way: lots curved round the market built backwards; gaps in pavements at bends; junction discs spilling into the next street; ground pieces that wouldn't triangulate. Two runs write byte-identical images.
- **Merged with S1** (W1 was built on M0's map): `dotnet build` with no warnings, `dotnet test` 177 passing. On S1's map the world builds 58 segments (S1's roads leaving the gates fall inside the margin), 26 lots as 433 buildings, 9 bridges, 4 gates, 885 trees, 238 lamps and 1218 bollards, in about 1.4 s. `quay-store` and `market-square` are byte-identical to W1's; `moat-gate` differs only by noise; `overview` now shows S1's roads out of the gates. Seen in `overview`: a sliver of S1's Julianapark, east of Parkweg, falls inside the 120 m margin and is drawn as a narrow pale wedge with trees, cut at the selection's edge like the road stubs. Left as it is; when the view grows beyond the old town (later phase), areas outside it should be drawn whole or not at all.

### Open
- Weak spots in the look, for the designer's review: the blocks between the canal and the Singel are mostly empty gardens, because the map has lots only on the quays, the market and the Singel (Q30); bridges are flat; the terraces on the Singel read as long rows from the overview; the Grote Markt has no landmark (Q34); the store sign uses Godot's default font until Inter and Space Grotesk are bundled; the water doesn't move.
- **Q30–Q34.**

## S2 — Day simulation (2026-12-15)

### Built
- **Content** (all placeholder): `lines.json` (cola, crisps and toilet paper ambient; milk and yoghurt chilled; wholesale price 1.4 × purchase), `owners.json` (six owners over the four personalities), `stores.json` (six stores, each with slots, receiving and opening hours, room per temperature class and base demand per line), `scenarios/baseline.json` (three days from Monday, GemberMarket Oosterwijk and Noordijk since Q35, one van, Tom, € 10,000). `balance.json` gains `demand`, `orders`, `operations`, `staff` (driving-time rules, wages, fatigue), `money` and `goodwill`; texts in `text/causes.json`, `text/events.json` and `text/rejections.json`. Read strictly and validated like the traffic content.
- **`GameSession`** (`Game/GameSession*.cs`): the clock with `Advance(to)`, a queue of happenings in (time, sequence) order, auto-pause, the phases Plan → Running → Review → Ended; the commands `CreateTrip`, `AddStop`, `MoveStop`, `RemoveStop`, `SetLoad`, `SetDeparture`, `AssignDriver`, `DeleteTrip`, `OrderDepotStock`, `StartDay`, `SetAutoPause`, `EndDay` and `NextDay`, each refused with every reason at once and logging nothing when refused; the event log and the causes; `Save`, `Load` and `LogHash`.
- **Trips:** loading per roll cage; departure, with `LateDeparture` when the van was still busy; driving segment by segment through `DriveSimulator`'s new `Begin`/`Step`; the radio aired by the session (news every 15 minutes, advisory on the hour) and drivers' call-ins, from which the control room learns of incidents (`IncidentReported`); a break at the first junction after 4.5 hours of driving; at a store, waiting for the slot, or refused after its last slot (the goods go back); receiving hours; unloading per roll cage, faster at a store the driver knows and slower when tired (`DriverFatigue`); delay causes per leg from S1's split, one per kind and incident, at least 30 s; the trip home with its distance cost; the e-van's range and charging at the depot.
- **Stores:** demand per 15-minute block = base × weekday × the block's share of the day's profile × announced demand events × the day's noise (±30 %), rounded stochastically. Every draw is keyed by store, line and time, so any plan meets the same customers (tested). Sales oldest stock first; empty shelves and lost sales with their cause; at closing, short deliveries. Owners order for tomorrow at plan time: 1.5 days of their forecast less the stock they expect to hold, × personality, scaled down to the room unless they are the over-orderer. A delivery fills today's order, then tomorrow's (early), then extra up to half a day's forecast; ordered goods make room by throwing out unpaid stock (extra before early, oldest first); what still doesn't fit goes back as `BackroomFull`. Ordered goods are paid on delivery, the rest as it sells. Spoilage at opening (`OwnerOverOrder`, `EarlyDelivery`, `OverDelivery`) and at the depot (`ShelfLife`). Depot orders arrive at 04:00 after their lead time and are paid then.
- **The day's end:** wages (8 hours guaranteed, overtime × 1.5, only for drivers who worked), a day rate for every vehicle, holding on depot stock; fatigue (early start +15, a second early start in a row +10 more, 8 per hour over 8 hours, a normal day −10, a day off −35); goodwill per owner throughout (missed slots by lateness, empty-shelf hours, short deliveries with a foreseeable cause, spoilage the owner blames on the chain, stock thrown out; +0.5 for each on-time delivery), × the personality's factor.
- **The review** (`Review/DayReview`, `DayReport.ToMarkdown`): money line by line, slots, shelves, every failure with its cause chain in two steps, owners' and drivers' meters.
- **Frames:** the session is an `IFrameSource`; a van is drawn on its segment between the entry and exit times, with its doors open while unloading. `Fill` allocates nothing (tested).
- **`NaiveBot`** (`Bots/NaiveBot.cs`): splits the stores among the vehicles, loads each store's order for today, leaves at its first store's slot opening, and orders back at the depot what it shipped.
- **CLI:** `run <scenario> [--seed <n>] [--bot naive]` writes `out/run-<scenario>-<seed>/day-N.md` and `events.log`, and prints a line per day and the log hash.
- **Tests:** 256 (79 new): every command and rejection, trips, stores, money, replay and determinism, cause coverage, frames and the new content rules.

### Acceptance
- `run baseline --bot naive` plays three days headless in about 1.5 s and writes a day report per day; seeds 1–8 all run. Seed 2, day 2 lists *GemberMarket Noordijk: empty Bruisco cola shelf from 17:00* ← *GemberMarket Noordijk sold more Bruisco cola than forecast (DemandVariation, unforeseeable)*. Seed 1 ends at € 10,490.38 (with Noordijk, after Q35).
- The cause-coverage test runs the naive bot on eight seeds and five made-up days (a slot missed, an accident, a backroom too small with and without unpaid stock to throw out, milk that keeps one day, an empty depot): every failure has a cause, every cause has its text, and every chain is at most two steps.
- A save loads to the same event log, also one made at a pause; a day gives the same log in one `Advance` or in steps of 60 or 7 seconds.

### Differs from the brief, and why
1. **Cause kinds added:** `SlotMissed`, `LateArrival` and `ShortDelivered` are steps between a failure and its roots (their parents are the roots, so every chain is two clicks); `DemandVariation` is an empty shelf with no event behind it. Events added where a fact needed its own: `OrderPlaced`, `TripCreated`, `TripChanged`, `TripDeleted`, `AutoPauseSet`, `DemandEventAnnounced`, `StoreOpened`, `StoreClosed`, `Rerouted`, `DriverStuck`, `WaitedForSlot`, `LostSales`, `DaySales`. Not yet: `PaymentWithheld` (unpaid stock simply stays unpaid), `TrustChanged`, `CredibilityChanged`, the intervention and council events, `StaffCommented` and `DebugCheatUsed`, which come with S6 and the debug build.
2. **Trust and credibility** are on the drivers and owners with their starting values, but nothing moves them yet: every rule that does is an intervention or a force majeure claim (S6). Fatigue from last-minute changes waits for S6 too. `RequestRoute` and the watch-and-adjust commands other than `SetAutoPause`, `EndDay` and `NextDay` are S6's.
3. **A segment's exit time is fixed when the van enters it.** An incident that starts while the van is on it counts from the next segment, where the brief (§5.2) re-fixes the rest of the segment. Most segments take under a minute, so the difference is small.
4. **Whether a missed slot was foreseeable** is approximated: unforeseeable when the unforeseeable shares of the trip's delay are at least the lateness. The what-if re-drive of §6.11 comes with force majeure in S6 (Q38).
5. **Breaks** are taken at the first junction after 4.5 hours of driving, so a break can come one segment late (Q39). **Drivers hear the radio** on the road, waiting for a slot and on a break, not while loading or unloading (Q40).
6. **The supplier truck** (the stretch goal) isn't built: depot stock arrives at 04:00 (Q41). Chilled stock at the depot spoils at the start of each plan phase.
7. **Added:** the rejections `TripHasNoStops` and `ReturnsAfterDayEnd`, and `operations.minDelayCauseSeconds` (30 s): smaller delay shares are left out of the causes so a review isn't cluttered with four-second rush hours.
8. **A save logs, with each command, how many happenings had run** (`step`), so a command given at a pause is replayed between the same two happenings of that second.
9. **Each day's review covers the night before it**, so the depot's 04:00 deliveries and their cost are in the next morning's review.
10. **`EndDay` is refused while any of today's trips isn't back**, including one still waiting to load.
11. **`DriveSimulator`** is now `Begin` and `Step` over a `DriveProgress`; `Drive` wraps them, so S1's routes and tests are unchanged. The session airs the radio itself and tells the driver what they hear.

### Verified
- `dotnet build` with no warnings; `dotnet test`: 256 passing.
- `run baseline --bot naive` for seeds 1–8; the day reports read.
- Writing the tests found two bugs, both fixed: cases a store refused were refused again by each later pass of the delivery (counted three times), and trips still waiting to load counted as back, so the day could be ended before they had left.

### After the designer's review
- **Q35 decided:** Baseline swaps the Megamall for Noordijk, 13–17 minutes out by the Noordweg, and its depot stock shrinks to three days of the two stores' demand (cola 90, crisps 54, toilet paper 30). The tests of the store rules that need Gerrit's over-ordering, the Megamall's big backroom or its early slot use a test scenario with the Megamall (`TestGame.Megamall`). 256 tests pass.

- **Q41 decided:** the supplier truck moves to a later phase (BUILD_BRIEF §12).

### Open
- **Q36–Q40** (new, in `QUESTIONS.md`).

## W2 — Hero assets (2026-12-15)

### Built
- **Blender 4.5.17 LTS** (the official Linux build, checked against its published SHA-256), driven from the command line. `tools/blender/gm_blender.py` holds the shared helpers: closed solids (chamfered boxes, cylinders, prisms, lofts, mitred strokes), flat lettering from a bundled font, the GemberMarket mark from the design canvas's SVG, flat-colour Principled materials converted from the brand's sRGB hex to linear, and one fixed set of glTF export options. No textures, no UV maps, nothing generated by AI. The brand colours are read from `game/world/kit/buildings.json`, so the assets and the store sign can't drift apart.
- **`tools/blender/build.sh`** deletes `game/art/models/*.glb` and runs one script per asset, `blender --background --factory-startup --python <script> -- --out <file>`, in about 3 s.
- **The e-van** (`e_van.py`, 4290 triangles): a short-wheelbase high-roof panel van, 4.96 × 2.02 × 2.45 m (2.30 m wide over the mirrors). Orange with the green band low on the sides as in the design canvas, the name in Space Grotesk Bold on both sides, the mark on the cab doors, the nose and the roof, so it stands out from the street camera. Electric: a closed grille and no exhaust. An open cargo hold with lining, floor and wheel housings, which takes five roll cages standing (Q45). Nodes for W3: `Body`, its children `DoorRearLeft` and `DoorRearRight` with origins on their hinges (0–260°), and four wheels with origins at their centres (radius 0.34 m).
- **The roll cage** (`roll_cage.py`): a Dutch roll container, 0.72 × 0.81 × 1.70 m, galvanised, wire mesh on three sides, four castors, an orange GemberMarket tag; 588 triangles empty. Two loads as child nodes, `LoadAmbient` (cartons and trays) and `LoadChilled` (crates of milk and yoghurt); the game shows one or neither.
- **The store front** (`store_front.py`, 1960 triangles for all modules): a kit that fits any lot width (Q46), 4.6 m high like the store rule's ground floor. `Pilaster` (0.5 m), display bays `Bay` and `BayB` (2.6 m, lit shelves of goods behind window film with the livery stripe), `DoorBay` (3.4 m, sliding glass doors under a green canopy with an orange edge, a doormat), `Logo` and `BladeSign` (a double-sided hanging sign). Every module carries its piece of the green fascia and the orange stripe, so the band runs unbroken. `Buildings/StoreFrontBuilder.cs` lines them up on the store's ground floor (pilasters at the ends, bays stretched to fill, the door bay in the middle), merges them into one mesh per store with a surface per material, and adds the mark and the name over the door: a `Label3D` in Space Grotesk Bold. It replaces W1's placeholder (`Openings.StoreFront` and `StoreSign` are gone; `BuildingKit` now only plans a store's ground floor).
- **CC0 placeholders** in `game/art/third_party/<kit>/`, each with the kit's own `License.txt` and a `SOURCES.md` (source, file checksum, date, what was taken): Kenney's Car Kit 3.1 (`van.glb` for the van, `delivery.glb`, a box van, for the chilled van and the truck at two sizes) and City Kit (Industrial) 2.0 (`building-s.glb`, a warehouse with four loading doors, for the depot). Only the models used and their shared palette texture were taken. Their scales to real metres, and a turn for the warehouse, which faces backwards, are in `kit/models.json`.
- **Fonts** in `game/fonts/`: Inter 4.1 (variable) and Space Grotesk 2.0.0 (Bold and variable), both SIL OFL 1.1, from the projects' GitHub releases, with their licence files and a `SOURCES.md`. The licences were read: bundling with a game is allowed, the fonts may not be sold on their own, and the licence must travel with them.
- **Models in the world**, Track W's own data, read strictly like the rest of the kit: `kit/models.json` lists the scenes the world may place (`Props/ModelLibrary`); `world/placements.json` puts models on a segment (along and beside its centre line) or on a lot (from its middle), opens the e-van's doors, loads the roll cages and can pave a lot as a yard (`Props/PropPlacer`). `Props/VanRig` and `Props/RollCageRig` name the moving parts for W3. A shot can now look at a placement.
- **Four new views** in `shots.json`: `e-van-delivery` (the e-van at the Centrum store's quay, doors open, roll cages ambient, chilled and empty on their way in), `store-front` (a close-up), `ringweg-placeholders` (the van, chilled van and truck on the Ringweg) and `depot` (the depot with the fleet at its loading doors).

### Differs from the brief, and why
1. **The e-van has a high roof** (2.45 m) at the brief's length, so 1.70 m roll containers stand inside (Q45).
2. **The store front is a kit of modules,** not one model, because store lots come in every width (`store` lots are 18–40 m). The modules stand in front of the building's wall, not in a recess. **The name is a `Label3D`,** not a mesh, so it stays sharp at every distance and follows `brand.name`; `brand.font` is new in `buildings.json`. The e-van's lettering is a mesh made in Blender from the same font.
3. **The Kenney kits came from OpenGameArt,** where Kenney uploads them under CC0, because kenney.nl refused the download from the cloud session (HTTP 403). The chilled van and the truck share one model at two sizes, and the placeholders keep the kit's colours (Q47).
4. **Placed statically for the shots** from W2's own `placements.json`, not from the frame buffer or the scripted feed, which are untouched. The diesel placeholders stand on the Ringweg, outside the old town, because Centrum's streets are closed to them in the morning (size S and zero-emission only).
5. **The depot stands on its real lot,** 1.2 km outside the built area, with a paved yard on open meadow (Q48).
6. **No contract changes.**

### Verified
- `dotnet build` with no warnings; `dotnet test`: 177 passing.
- `build.sh` regenerates every `.glb` from nothing, also from a fresh copy of `tools/blender/`, the kit's `buildings.json` and the fonts at another path. **Two builds give byte-identical files** (SHA-256 the same for all three).
- The headless smoke run logs no errors or warnings and builds 58 segments, 26 lots as 433 buildings, 9 bridges, 4 gates and 12 placed models in about 1.8 s.
- The screenshot run writes the eight views in about 75 s and exits 0; two runs write byte-identical images. Every image was looked at, over several rounds. Fixed along the way: the warehouse faced away from its yard (its doors are at its back in the kit; `models.json` now has a turn), the entrance glass read as a dark hole (lightened), two roll cages hid each other, and the depot view was blurred by the depth of field (now aimed at the fleet). W1's views: `market-square` and `moat-gate` are pixel-identical to W1's; `quay-store` differs only at the store, which now shows the new front, the e-van and the cages; `overview` only where the orange e-van now stands at the store.
- **Art size:** 2.1 MB in all: the three models 431 KB, the CC0 kits 530 KB, the fonts 1.15 MB (Inter's variable font is 880 KB of it; Track S will use it).

### Open
- Weak spots in the look, for the designer's review: the placeholders have toy proportions (big wheels) and the kit's colours; the depot is a stretched small warehouse on a large plain yard with nothing built around it; the store's display windows have no glass, so they read as open lit shelves; the hanging sign is small and shows only from an angle; the sign's lettering is unshaded, like a lit sign; the e-van's roof mark is turned to read from the side of the road.
- For W3: the e-van body has 12 materials (about 30 draw calls a van with doors and wheels) and the roll cage 5 to 8; merge materials if frame times need it. Only the Centrum store has been seen with the store-front kit; other widths and mirrored buildings follow the same code but haven't been looked at, as no other store is in the built area.
- **Q45–Q49.**

## S3 — First playable (2026-12-15)

### Built
- **Entry point split** (before S3 and W3 started, so the tracks don't share a file): `scenes/Main.tscn` only chooses the planning view (`scenes/Planning.tscn`, `scripts/Planning/`) or the 3D world (`world/World.tscn`, `world/WorldRoot.cs`) from the command line. `--world`, `--feed <id>`, or `--shots` without `--scenario` open the world; the world's eight screenshots are byte-identical to W2's.
- **Core's view of the day** (`Projections/`, `Game/GameSession.Views.cs`): `ViewPlan()` gives today's trips with their stops, loads, cages and times, the stores' orders and stock per line, the fleet, the drivers and the depot. In the plan phase each trip is timed by the same estimate `StartDay` commits, and `Problems` lists everything `StartDay` would refuse; after it, the committed plan and the actual times as the day runs. Taking a view changes nothing (tested by the log hash). `TripStatus` and `StopState` are public now; `GameSession.Weekday` is new.
- **The planning view** (`scripts/Planning/`): a top bar with the day, clock, balance, pause, 1×, 2× and 4×, and the phase's action (Start the day, End the day once every trip is back, Next day). The **map** draws the road graph flat with the depot and the scenario's stores; the selected trip's stops are numbered and joined in order; while the day runs the roads take the frame buffer's congestion colours and the vans are dots labelled "Van 1 · Tom de Vries · driving". Wheel zooms, drag pans. The **side panel**, while planning: what stops the day from starting, the trips (make one for a vehicle and driver, select one), the selected trip's driver, departure (typed, or ±5 and ±15 minutes), its stops (add, move up and down, remove) and per stop a load per line with the store's order due today, tomorrow and its stock, a "Load today's order" button, and the depot (stock, planned, order more). While the day runs and in review: where each trip and stop stands, the depot, and the day's log (radio, call-ins, arrivals, deliveries, refusals, empty shelves). The **timeline** has a lane per vehicle with each trip's loading, driving, waiting and unloading as planned, the actual times under them, a lane per store with its slots and the plan's arrivals, and the clock as a line; click a trip to select it. In **review** the day report (`DayReport.ToMarkdown`, shown as rich text) takes the map's place, cause chains included; at the end, with the final balance.
- **Texts** in `content/text/ui.json` (keys in Core's `Text/UiTextKeys`, checked by content validation); the clock's speeds in `balance.json` (`clock.gameSecondsPerRealSecond` 90, `clock.speeds` [1, 2, 4]).
- **Screenshot mode:** `godot --path game -- --scenario baseline --seed 1 --shots out/planning-shots` plans day 1 with the naive bot and shoots the empty plan, the plan, the day running (loading, then at the first stop), the review; plans day 2 by pressing the panel's own buttons (New trip, Add stop, Load today's order, the store drop-down, Start the day, End the day) and shoots it and its review; plays day 3 and shoots the end, and the report scrolled to its failures. It fails if the hand-made plan isn't one trip to both stores that can run. It ends at € 10,490.38, as `run baseline --bot naive` does.
- **Tests:** 263 (7 new): the view of a fresh day, the estimate equals what `StartDay` commits, problems equal `StartDay`'s refusals, a trip without stops, the view while the day runs, taking views changes no log, every UI text key is in the content.

### Acceptance
- Baseline plays three days in the view: by the naive bot's commands, and on day 2 through the panel's buttons, which gives the same day as the bot (€ 10,325.47 after day 2). **The gate is the designer playing Baseline's three days by hand**, and their verdict on whether planning is fun.

### Differs from the brief, and why
1. **Buttons and drop-downs, not dragging** (§8.1's actions): the crude view adds stops from a drop-down, moves them with ↑ and ↓, and sets the departure by typing or ±5/±15 minutes. Drag and drop is S5's.
2. **No worst-case tails** on the timeline: the planner's estimate is the typical time; the tail needs a worst-case estimate from Core (S5).
3. **No traffic on the map while planning** (Q52), and no auto-pause settings (Q54).
4. **Status colours as text** use darker shades (`#24704A`, `#B23426`): the brief's `#2F8A57` is 4.1:1 on the panels, under the 4.5:1 it asks for. Bars and markers keep the brief's colours.
5. **The vehicle of a trip can't be changed** (no command for it): delete and make another (Q51).
6. **"Load today's order"** fills a stop's loads with the store's open order (Q53).

### Verified
- `dotnet build` with no warnings; `dotnet test`: 263 passing; `run baseline --bot naive` unchanged (log hash `974a2e564606e0ac`).
- The planning screenshots, looked at: the plan, running with congestion colours and the van's label, the review with the report, the plan made through the panel, the end with the report's failure and its cause.
- The plain run (`godot --headless --path game --quit-after 30`) and the world's smoke run print no errors.
- Not tested by a person yet: the mouse (zoom, pan, clicking the timeline), typing into the number fields, and the real-time clock at each speed. The screenshot mode presses the panel's buttons but moves the clock with `Advance`.

### Open
- **Q50–Q55** (new, in `QUESTIONS.md`). The designer's verdict on S3 is the gate for S4.

## S3.1 — After the first play (2026-12-21)

The designer's first play of S3, in short:
- Waiting from 05:00 until the van starts at 07:20 isn't interesting.
- A store already added as a stop stays first in the stop list; it should drop down so the next click adds the next store.
- The stores give no feedback while the day runs, not even a counter of their goods selling. Once the van is back there is no reason to watch, and a store reporting a shortage can't be sent more until the next day.
- Baseline is too easy: the default plan works on all three days, despite the toilet paper selling out. It needs more days; the van never used the Ringweg, so traffic never mattered; the stores' locations may need another look.

Their decisions are Q50 and Q56–Q58, and Q59 is new. The same day they replaced the owners' orders with sales figures the player forecasts from (Q60). The plan is five slices, one pull request each (BUILD_BRIEF §10, S3.1). The gate's verdict comes after them.

### Slice 1: the stop list and quiet time
Built:
- **The stop list** offers first the stores on no trip today, then those on another trip, last those already on this one, and picks the first, so pressing Add stop twice plans both of Baseline's stores (`PlanPanel.StoresForNewStop`).
- **Quiet time:** while the day runs and every trip is planned or back, the clock runs at `clock.quietSpeed` (new in `balance.json`: 12×, 18 game minutes a real second, or the player's speed if that is faster) and lands exactly on the next trip's loading; with every trip back it runs on to the day's end. Auto-pauses still stop it. The top bar says "Running · quiet until 07:24, fast-forward" (`phase.quiet`, `phase.quietFast`). The speed stays presentation only (§5.2).
- **Screenshot mode:** a new `running-quiet` shot just after the day starts. Day 2's hand plan presses Add stop twice instead of picking the second store. Day 3's quiet morning runs on the real clock at 1× and has to stop at the trip's loading within 30 s.
- **Fixed in passing:** `FeedValidator` wrote a number in the computer's own format ("0,5" on a Dutch Windows), which failed `ScriptedFeedTests` there; it now writes invariant numbers.
- **Fixed in passing:** `ScriptedFeedTests.FillingDoesNotAllocate` failed once on CI (2,080 bytes) where the same commit passed in a second run: the runtime itself now and then allocates on the test thread during a measured loop. The five "does not allocate" tests now go through `Allocations.AssertNone`, which warms the body up and passes if one of three measured runs allocates nothing. An allocation planted in a test's loop still fails it (32,000 bytes).

Verified:
- `dotnet build` with no warnings; `dotnet test`: 264 passing (one new: `quietSpeed` must be 1 or more).
- The planning screenshot mode writes its 10 PNGs, exits 0 and ends at € 10,490.38 as before; `running-quiet` and `plan-by-hand` looked at. Baseline's quiet morning, 135 game minutes, took 7.4 s at 1× on the real clock (about 90 s before) and stopped at 07:24 with the trip loading.
- The plain headless run prints no errors.
- Not yet by a person: playing it with the mouse.

### Open
- Slices 2–5; Q58's stores; Q59.

## W1.1 — The look, second pass (2026-12-22)

The designer asked for a better-looking world, then set the direction (Q61: an outdoor model-train village) and asked for three sizes to compare. To understand this, start by reading `game/world/sizes.json`, `game/world/Neighbourhood.cs` and `game/world/Buildings/BuildingBuilder.cs`; for the maps, `tools/maps/city.py`.

### Built
- **Three sizes from one kit**, `game/world/sizes.json`: a village, the town (the region's own Centrum) and a city. Buttons in the demo and the keys 1 to 3 switch between them, ← and → step through the views; `--size` and `play.ps1 -Size` open one directly. Only the demo loads the village and city maps (Q62).
- **The city**, `tools/maps/city.py`: a drawn skeleton (river, three canals, a bastioned moat, a dock, the main roads) and generated infill: crooked blocks in the old town, a street grid at its own angle in every district, suburbs, office blocks, parks, villages and ribbon houses, with a ragged edge (Q63). 433 nodes, 661 segments, 1,140 lots.
- **Buildings:** gables, dormers, chimneys, cornices, shop fronts with awnings, ivy, solar panels, lit windows; courtyards, back gardens, sheds and forecourts behind and beside them; churches and town halls.
- **Streets and land:** brick, slab and asphalt surfaces, quays and grassy banks, gardens, parks with ponds, a polder of fields with ditches, farms and cows; moored boats, houseboats and tour boats, market stalls, café tables, bicycles, benches and people standing about. Nothing moves but water and leaves; living traffic is W3's.
- **Shaders** for surfaces, glass, water and leaves (`game/world/shaders/`), a low sun and colours toned like a model's.
- **The town, redrawn** (Q67), `tools/maps/centrum.py`: a small, low old town on both banks of a stream; the Singelgracht, a canal with straight edges, on its west side, with quays and one gate, the Molenpoort; eight neighbourhoods of houses with gardens and a small office park; fields right up to the canal in the south-west. The region now has 230 nodes, 354 segments and 616 lots.
- **The planning view** draws the streets inside a neighbourhood as thin as they really are until you zoom in. At a fixed width, the redrawn town was one white patch.
- **Q30 and Q34 answered:** houses along the side streets, a church and a town hall on the Grote Markt.

### What moved in the Centrum
For when the balance is set; no store, depot or road outside the town has moved.
- `centrum-stop` from (434, 441) to (380, 429), still on the Buitenkade, which is one-way south. The scripted e-van comes in from Parkweg along the Oosterstraat and leaves by the Walstraat.
- The nodes `<street>-poort`, `molenstraat-west`, `kerkstraat-noord` and `parkweg-noord` are gone. `westersingel-molenstraat`, `noordsingel-kerkstraat` and `zuiderstraat-ring` have moved; the other nodes that join the town to the region are where they were.
- The neighbourhoods' streets are 30 km/h, so route choice doesn't use them as shortcuts.
- Planned times between the other sites changed by 0.1 minute at most. To and from the Centrum, by e-van, they changed by 0.6 minutes at most: slower in from the east (Oosterwijk and the XL), faster out to Noordijk.
- The trip variation is drawn per road segment, so a single day's drive can differ by 2 minutes or so from the same drive on the old map.
- Baseline (seed 1, naive bot) ends day 3 on €10,490.35; it was €10,490.38. No slot is hit or missed that wasn't before.

### Decisions
- The map format and the frame buffer are unchanged. What the demo adds (sizes, landmarks, floors per size) is in the world's own files.
- **What is drawn when** (`Streets/Scatter.cs`, `MeshBuilder.InSquares`): everything scattered over the map, the ground and the streets are cut into squares of 160 to 200 m, so squares out of the picture cost nothing. Trees and bushes have three versions, for near, middle and far, and cast the shadow of the next simpler one.
- **Built side by side, added in order:** lots, courts and fields are planned on several threads, but their results are taken in map order, so the picture doesn't depend on which finishes first. Godot objects are made on the main thread only.

### Gotchas
- `Geometry2D.TriangulatePolygon` can return too few triangles for an outline that touches itself, without an error. `MeshBuilder.Flat` checks that they add up to the polygon's area; `StreetBuilder.Fill` halves a polygon that fails.
- Making an `ArrayMesh` on a worker thread worked and then crashed Godot on exit, in a finalizer.
- Layers a few millimetres apart flicker from 2 km up: the fields lie 6 cm above their ditches.
- One MultiMesh for all trees is never culled and is drawn again for each of the four shadow cascades: 66 million triangles a frame in the town, and 7 million once it was cut into squares.
- Time frames only while nothing else uses the graphics card. With its memory full, the same scene took 60 ms instead of 6.
- What is drawn at a fixed width on a flat map has to be looked at again when the map gets more streets.

### Verified
- `dotnet test`: 264 passing. `dotnet build` without warnings.
- The views of all three sizes (26 pictures) were each looked at, and two runs gave identical files. Every pair of sites was driven at three departure times on the old map and the new one.
- Frame rates at 1080p without vsync, RTX 3070: village 205, town 178, city about 160 frames a second. Before the scattered things were cut into squares the town ran at 65 and the city at 25.

### Open
- Building the world takes 2 s for the village, 5 s for the town and 13 s for the city, and the screen stands still meanwhile. Only the demo builds the city.
- `centrum-stop` and the routes to it haven't been balanced on the new map.
- Q62, Q64, Q65 and Q66 wait for the designer.

## R1 — The larger region, on the planning view (2026-12-22)

The designer asked for a map that shows where the game can grow (Q68), saw a drawing of it, asked for facts about its roads (Q69) and distribution centres (Q70), and then said "Build it". To understand this, start by reading `tools/maps/region_plan.py`, `src/GemberMarket.Core/Content/RegionPlanFile.cs` and `game/scripts/Planning/RegionBackdrop.cs`.

### Built
- **The region**, `game/content/maps/region-plan.json` (placeholder), 48 × 32 km round today's map: 24 places, 7 sites, 6 plots for distribution centres, 68 road pieces between 45 new nodes, a railway, a ferry, water, and heights on a grid of 250 m. Drawn by `tools/maps/region_plan.py`; don't edit it by hand.
- **Core** loads it strictly with the rest of the content (`RegionPlanLoader`, `RegionPlanValidator`, `GameContent.RegionPlan`) and checks that its ids don't clash with the map's, that every place can be reached from the map, and that nothing is planned on top of the map in play. `HeightGrid` gives the height at any point and the height lines.
- **The planning view** opens on today's map as before, now called "Your area". Zooming out or the button "Whole region" shows the rest, faded and hatched, each name with "planned town", "planned city" and so on. A small map in the corner shows where you are; click or drag on it to go somewhere. The whole-region view has a short legend.
- **Colours:** the towns and business parks on today's map have the colours of the approved drawing.

### Track contract
`region-plan.json` is a new file beside the map, with its own records. The map format, `region.json` and the frame buffer are unchanged. The plan's nodes and roads use the map's own words (`roadType`, `lanesPerDirection`, `speedLimit`, `bends`), so that a road can move to the map when its part of the region opens; it needs `narrow` turned into lanes or a speed then.

### Decisions
- **A file apart, not a bigger `region.json`:** the routes, the traffic, the bot and the saves see exactly the map they saw before.
- **The region is drawn once per move**, by a control behind the map, because the map itself is drawn every frame while the day runs.
- **The plots follow the measurements** (Q70) and replace the distribution centres of the first drawing, whose places cost 17 to 27% more than the best ones.
- Left out for now: the woods and the wind farm of the first drawing.

### Gotchas
- The names' places depend on the zoom only, so that they don't jump while the map is dragged.
- The ground and the sea are two pictures from one grid. Each is made as if the other weren't there; otherwise the coast gets a dark rim.
- The check of areas against roads found a provincial road straight through a mall in the approved drawing. The mall now stands beside it, and the railway bends round plot A.

### Verified
- `dotnet test`: 279 passing, 15 of them new. `dotnet build` without warnings. Two runs of `region_plan.py` gave the same file; `region.json` is unchanged.
- All 12 pictures of the planning view were made, and those of the region compared with the approved drawing. Clicks, drags and the wheel on the map, the small map and the buttons were tried in the running game.
- Drawing the region takes about 7 ms, only when the view moves; working it out at the start takes 0.4 s (debug build).

### Open
- Drawing today's roads takes about 20 ms a frame in the debug build, also while nothing on them changes.
- Q68 (the town's name, the order in which places open), Q69 (traffic per direction, from where people live and work) and Q70 (choosing a plot, and the rents) wait for the designer.

## W3.1 — One delivery, on film (2026-12-22)

The first of five steps towards a film of a van's tour of the region (Q66): the e-van drives from the depot into the town, brakes, parks and is unloaded, with cameras following it. The other traffic comes in step 2, so W3 and its gate stay open. To understand this, start by reading `game/world/Traffic/VehicleDrive.cs`, `game/world/Traffic/Unloading.cs` and `game/world/films/centrum-delivery.json`.

### Built
- **The feed**, `game/world/feeds/centrum-delivery.json`, drawn by `tools/maps/delivery_feed.py`: 2.7 km from the depot to the Centrum by the quickest way, 125 s at the store, and back. The van keeps to the maximum speeds, also those the road types give in `roadTypes.json` (Q73), slows down for bends and corners, and takes the left lane before it turns left.
- **The drive** (`Traffic/VehicleDrive.cs`): from the frame buffer's "this far along that segment" to a van in the right-hand lane with rounded corners, a rear axle that follows the front one, a smooth speed and a wide swing before a sharp right turn. The body dives and leans, the wheels roll and steer, the brake lights light up. It leaves from its dock, through the yard.
- **The unloading** (`Traffic/Unloading.cs`): the driver walks round the van, opens the doors, lets the tail lift out and wheels the roll cages one at a time over the kerb and through the store's sliding doors. As many go in as fit in the feed's time: two here; the other three stay in the hold.
- **Models:** the e-van has a tail lift; the store front has sliding doors with an entrance hall behind them, in every store of all three sizes.
- **Films** (`Filming/FilmPlayer.cs`, `game/world/films/`): a list of takes, each with a moment to start at and a camera that moves along, follows behind, stands still or looks at a place. `--film <id>` plays one, Godot's `--write-movie` records it, and the town's demo has a button for it. `--feed <id>` plays any feed with the camera behind its first vehicle.
- **Kerbs** run on past a stop. They had a gap at every node, also where nothing joins the road.

### Where things are
- `game/world/Traffic/`: `FeedPlayer` (all vehicles of a feed), `VehicleActor` (one on screen), `VehicleDrive` and `DrivePath`, `Unloading`, `DeliveryPoint`, `RoadHeight` (street, kerb and pavement).
- `game/world/Filming/FilmPlayer.cs`; its rules `Rules/FilmRule`, `TakeRule`, `CameraLook`.
- `game/world/deliveries.json` (`Rules/DeliveryRules`): the model per livery, the way out of a depot's yard, each store's delivery point. Only `frontDoor` is built; the loader refuses the other kinds (Q71).
- `BuiltWorld.cs` is what a built neighbourhood hands to the traffic. Placed models marked `standIn` in `placements.json` (the parked e-van and its cages) are out of sight while a feed plays.

### Track contract
Unchanged: the map format, the frame buffer and the feed format are as they were.

### Decisions
- **Everything is a function of the time.** The drive and the unloading are worked out beforehand, so any moment can be shown in any order. That makes cuts, single pictures and recordings at any frame rate possible.
- **The picture stays close to the feed:** the speed is averaged over a second, so at a node the van is less than a second off. How many cages go in is decoration, until the simulation says so.
- **One vehicle per street.** Nothing looks out for other vehicles yet; that is step 2.

### Gotchas
- A feed's move has one steady speed. Braking needs a move for every second or two, and a change of lane needs a move that starts where the change does.
- A line in the middle of the lane cuts the kerb with the rear wheels in every sharp right turn of the old town. A check of the four wheels against the road's edges showed 1.1 m at first; now it is 0.13 m at most, on two corners of the quay.
- Godot records at the window size in `project.godot`, whatever `--resolution` says; hence the settings with `.movie` there.
- Rendering at double size and scaling down (`scaling_3d/scale`) halves the depth-of-field blur, and with it the model-village look. The grain in soft shadows on the moving van goes with Godot's finest shadow filter instead, which is on only while recording.
- An open van door hides the driver from any camera that looks from the side. Looking along the pavement from behind the van shows the whole way in.
- `Films` can't be a code folder beside the data folder `films`: Windows takes them for the same one.

### Verified
- `dotnet test`: 283 passing, 4 of them new (both of the world's feeds fit the region's map and keep to its maximum speeds). `dotnet build` without warnings.
- Every take was looked at in pictures a second or less apart, and the recording was checked for jumps between its pictures: only the cuts.
- The views of the village, the town and the city with the new store doors; `--feed centrum-morning` from start to end in three pictures; in the demo, starting the film, leaving it for a view and changing the size while it plays.

### Open
- Nothing else moves yet: other cars, cyclists and people are step 2. The people in the street are still statues.
- Round the depot there is only grass, so its take is short.
- Q71: whether back doors and loading areas should matter in the game, or only in the picture.
- Q72 (which streets are one-way) and Q73 (the maximum speeds, and whether the rules should treat them as one) wait for the designer.

## W3.2 — Other cars, cyclists and people (2026-12-22)

The second of the five steps towards the tour film (Q66): the streets of all three sizes are alive, in the demo and in the film. Cars follow each other, give way and brake for the van; cyclists ride and are overtaken; people walk the pavements and cross the road. To understand this, start by reading `src/GemberMarket.StreetLife/TownLife.cs`, `src/GemberMarket.StreetLife/NetworkBuilder.cs` and `game/world/Life/StreetLifeView.cs`.

### Built
- **The ways** (`StreetNetwork`, `NetworkBuilder`, `FootwayBuilder`), worked out from the map: a line for every lane, bicycle lane, turn, pavement, corner and crossing; which turns cross each other and who goes first; where to wait. One-way streets, lane counts and maximum speeds come from the map. Pavements lead round trees, lamps, stalls and parked bicycles.
- **The life** (`TownLife`), in steps of 0.1 s: cars keep their distance, slow down for bends, signal, and never drive faster than the maximum (Q73). At a junction a main road goes before a side street, and otherwise traffic from the right goes first. Cyclists use the bicycle lane where there is one, and the right-hand edge of the road where there isn't; cars overtake them when the other lane is free. People keep right on the pavement, some in pairs, and look before they cross.
- **The simulation's vans have the right of way** (`ScriptedMover`). The feed's vehicles and whoever unloads them move exactly as the feed says; everybody else brakes, waits or walks round them.
- **On screen** (`game/world/Life/`): four car models (`tools/blender/cars.py`: city car, hatchback, estate, delivery van) in several colours, with wheels that roll and steer, brake lights and signals; walkers whose feet stay where they are put; cyclists who pedal, lean, hold out an arm before a turn and put a foot down when they stop.
- **How much moves and how it looks** is in `game/world/kit/life.json` (placeholder). Where a feed gives a road's density, that decides the number of cars.
- **The views** `crossroads` in the town and `ring-road` in the town and the city show the traffic from close by.
- **Q72 and Q73** record the designer's remarks about one-way streets and maximum speeds. The film's van drove up to 47 km/h in streets that have no speed of their own in the map and where the road type's maximum is 30; it keeps to every maximum now, and a test checks both feeds.

### Differs from the brief, and why
- **A project more than §4 lists**, `src/GemberMarket.StreetLife`, with its tests. The street life isn't simulation, so it isn't in Core; in the Godot project it couldn't be tested without Godot.
- **Both the Godot project and the street life are built with optimisation in Debug too**, because Godot runs the Debug build. The town builds in 4 s instead of 8. To step through the code in a debugger, set `Optimize` to false in the `.csproj` for the time being.

### Removed
- The stand-in vehicles on the ring roads of the town (3) and the city (2), and the people who stood in the street like statues. Those at the market stalls and on the benches are still there. The view `ringweg-placeholders` is now `ring-road`.

### Track contract
Unchanged: the map format, the frame buffer and the feed format are as they were.

### Decisions
- **A film's traffic is worked out before it starts**, with a separate life for each stretch the film shows. Whoever would still be in the way of a feed's vehicle is left out, and the stretch is worked out again; the log says how many are left (0 for this film). The demo says "Working out the traffic…" meanwhile, about 5 s.
- **The same seed gives the same life**, so a recording can be repeated. What has been worked out can be shown in any order.
- **No cyclists on a road without a bicycle lane where cars may drive over 50 km/h.** Cars got stuck behind them.
- **No more cars come in than there were at the start.** Otherwise the town slowly fills up.

### Gotchas
- Two rules that are each right can lock a junction for good: everybody gives way to somebody who gives way in turn. Whoever has waited clearly longer goes first now, and nobody stops on a stretch of road shorter than 16 m between two junctions. It only showed after five to ten minutes, so `TrafficStillFlowsAfterTenMinutes` watches for that long.
- Roads that meet at a sharp angle: a turn between two of them can pass right where a third one waits. That road's stop line is moved back.
- Someone on foot who turns within one step looks like a spinning top. They look 0.7 m back and ahead now.
- A MultiMesh whose buffer changes every frame needs its own `CustomAabb`; otherwise Godot works the bounds out again each time.

### Verified
- `dotnet test`: 326 passing, 43 of them new: nobody drives faster than the maximum, through somebody else or with a jump; traffic brakes and turns gently and still flows after ten minutes, in the village, the town and the city; people keep off the road; the same seed gives the same life. `dotnet build` without warnings.
- The views of all three sizes and three pictures of every take of the film were looked at.
- Frame rates at 1080p without vsync, RTX 3070: village about 190, town about 125, city about 90 frames a second. Drawing the street life takes 1, 5.5 and 8 ms of a frame.
- The town comes to life in 2 s and the city in 5 s, after the 4 and 15 s it takes to build them.

### Open
- At the busiest junctions of the city a car can wait for more than a minute. There are no traffic lights.
- Cars don't park, and nobody goes into a house or a shop. Everybody comes from the edge of the map or is there from the start.
- Q72 (which streets are one-way) and the rules' side of Q73 (whether the maximum is a maximum in the simulation too, and what the player sees of it) wait for the designer.
- W3's gate, the designer's verdict on the look, stays open.

## W3.3 — The places on the tour, with back doors and loading bays (2026-12-22)

The third of the five steps towards the tour film (Q66): five places that were only marked on the region plan have a map and stand in 3D, and their stores take their goods in at the back (Q71). Lindervoort, the sixth place, is the demo's city, now under its own name. To understand this, start by reading `tools/maps/places.py`, `game/world/deliveries.json`, `game/world/Buildings/StoreBackPlan.cs` and `game/world/Traffic/Backing.cs`.

### Built
- **Five maps**, drawn by `tools/maps/places.py`: Noordijk (a village round a green), the outlet centre (a mall with big car parks beside the motorway), Zeeduin (a seaside town: square, boulevard, beach, dunes), Gembermond (a harbour city) and Hoge Dijk (a village along a dike). They are sizes of the demo like the village and the city (`sizes.json`), each with its own views and film.
- **Back doors and docks.** What `deliveries.json` says about a store decides what its back looks like: a front door only, a roller door with a canopy, or a loading area with docks and trailers. Behind the roller door is a room in which the roll cages stay in sight. Waste containers, pallets, crates and empty cages stand along the wall.
- **A small loading bay and a car park beside it.** The designer on the first layout: "I suggest making it a parking lot with a smaller loading bay area". `CarParkBuilder` tries how the rows of bays fit best, leaves room to drive in front of each, and plants islands in the big ones; parked cars are the project's own models. At the outlet centre the docks and the van's door take half of the space behind the store, and the staff park on the other half.
- **Driveways** where a loading bay or a car park meets its street: the kerb is cut there and no lamp, tree or bicycle stands in the way.
- **The van reverses in.** The feed has it standing in the street just past the driveway; meanwhile the world shows it backing round the corner to the door, being unloaded, and driving out again the same way (`Backing`). The line is that of the rear axle.
- **One delivery per place**, `game/world/feeds/<place>-delivery.json`, drawn by `tools/maps/delivery_feed.py`, which works out from the store's own lot where the van has to stop; and a short film of each.
- **Sea, beach and dunes** in Zeeduin (`ShoreBuilder`, `DuneBuilder`, `BeachDressing`): hills that are level where a road or a house is near, marram grass and thorn bushes, beach huts, parasols and pavilions.
- **Kerbs that meet at the corner**, however sharp it is. They stopped at one distance from the junction, so at a sharp corner one ran on over the other road. This changes every map.
- **One-way streets** in the new cities and in Lindervoort, by the rule in Q72: many narrow streets, neighbours in opposite directions, as long as every corner can still be reached and left.

### Track contract
- **The map format has four more kinds of area**: `beach`, `dunes`, `yard` and `carPark` (Core's `AreaKind`). The planning map and `map-svg` draw them in colours of their own. The region's map uses none of them.
- The frame buffer and the feed format are as they were. The feed doesn't know about reversing: to the simulation the van stands in the street all that time.
- Not contract, but changed: every store and dock in `deliveries.json` names its map, and a store has a kind, the place of its door and of the van, and its docks.

### Decisions
- **Gembermond, Zeeduin, Noordijk and Hoge Dijk have a back door, the outlet centre a loading area, and Lindervoort a front door**, because its store stands in a row in the old town.
- **Stores can be up to 96 m wide**, so that each is one building that fills its lot.
- **The ground floor of a store has no windows at the back**: the stockrooms are there.

### Gotchas
- **Narrow streets that meet at a sharp angle.** The street life only looked at the two edges of a road to see whether it was clear of the next one. A narrow one-way street can lie between those edges, so cars stopped too close to the corner and drove through people and each other. The middle of the road counts too now.
- **One lucky run isn't proof.** The city's test looks at three minutes of one life. Eight lives of the city as it was after W3.2 had 34 waits of more than a minute, and 13 times two of them came too close; with the one-way streets and these fixes it is 8 and 2. Five other rules that sounded right were tried the same way and helped nothing or made it worse, so they aren't in. The test allows two in a thousand drivers to wait that long now.
- **A route that comes back past the same short street** put a cyclist 83 m further on for one step (`Traveller.IndexOf`).
- **A road that loops back to where it started** lost the first part of its pavement, so people walked straight over the bend.
- **A camera inside a house.** Nearly half of the first shots were blocked by a roof, or taken from inside a building. The spots are now worked out on paper first, with every lot as a solid block as high as its highest roof, before the game is started to look.
- **What is drawn on a wall gets the wall's pattern.** The staff doors had bricks on them until `StoreBackBuilder` said that its parts are plain.
- **The dunes' tiles** stuck out past the edge of their area as steps of five metres. The hills now start one tile inside it, and the area's edge lies under the middle of the road.
- **Shadows that stop at a straight line near the camera.** Godot presses everything that stands more than `directional_shadow_pancake_size` (20 m) towards the sun from a shadow zone onto one plane, and a soft shadow from that plane smears out to almost nothing. With the camera low between tall houses the street in front was therefore sunny. It is 120 m now (`Centrum.tscn`).

### Verified
- `dotnet test`: 363 passing. The street life's rules are now tested on all eight maps, and every delivery feed on its own map: it fits, and it keeps to the maximum speeds. `dotnet build` without warnings, in Debug and in Release.
- Redrawing all maps and feeds with the scripts gives the files that are stored.
- The views of all eight sizes were looked at, and three pictures of every take of the six new films. The demo's buttons were looked at with all eight places.
- On paper, each van that backs in stays at least 3.4 m away from the houses' lots and doesn't touch the parked cars. At the outlet centre 6% of its outline passes over the verge.
- Frame rates at 1080p without vsync, RTX 3070: village 200, Noordijk 180, Hoge Dijk 150, outlet centre 145, town 135, Zeeduin 130, Gembermond and Lindervoort 105. None of the older maps is slower than before. They were measured before the shadow distance went from 20 to 120 m.

### Open
- The places stand on maps of their own. The country between them, and the roads that join them, are step 4 of the tour (Q66); Lindervoort's roads out of town have to be lined up with the region plan then.
- Hoge Dijk's dike is as flat as the rest of the country.
- At the busiest junctions of the cities a driver can still wait for more than a minute.
- Whether the three kinds of delivery point differ in the rules (Q71) waits for the designer.
- W3's gate, the designer's verdict on the look, stays open.

## W3.4 — The country between the places, and a tilted lens (2026-12-22)

The fourth of the five steps towards the tour film (Q66): seven stretches of road, one between every two stops, each two by two kilometres. To understand this, start by reading `tools/maps/country.py`, `game/world/Countryside/CountryBuilder.cs`, `game/world/Countryside/Landscape.cs` and `game/world/shaders/tilt_shift.gdshader`.

### Built
- **Seven stretches**, drawn by `tools/maps/country.py`: `old-river` (Centrum to Noordijk, a brick bridge over the small Gember), `wood` (to the outlet centre: trees up to the road, a heath with a pool), `motorway` (to Lindervoort: two lanes each way, under the railway, over the Linder), `bulb-fields` (to Zeeduin: flowers and a windmill), `dunes` (to Gembermond: dunes with a lighthouse, and a polder), `level-crossing` (to Hoge Dijk: the van waits for a train) and `big-river` (to the depot: a dike, and a steel arch bridge over the wide Gember). They are sizes of the demo, on a second row of buttons.
- **Three files each**: `maps/<id>.json` in the game's own map format, `country/<id>.json` for what that format has no words for (woods, railways, dikes, basins, farms, mills, ships), and `feeds/<id>-drive.json`, the van that drives there. `films/<id>-drive.json` has the takes. They are generated: change the script and run it again.
- **Heights.** Roads stay level, and the land lies lower where there is a dike, a river or a polder. `Landscape` works out the height of every spot, `EarthWorks` builds the banks and the bridge heads.
- **What moves by itself** (`MovingScenery`): trains, ships, the sails of mills, wind turbines and the barriers of the level crossing. Each is a function of the time, so a picture of any moment is right.
- **Planting** (`CountryPlanter`): woods of several kinds, rows of one kind of tree, orchards, heather, ferns, marram, rough verges and flower beds. `Scatter` divides what is planted into squares, each with coarser versions for further away.
- **A lens like that of a tilt-shift photograph.** The designer: "Are we using a true tilt shift effect, or are we just sort of pretending? I feel like the effect isn't quite coming through just yet." It was pretending: a thing blurred by its distance, and the van itself often lay just outside the sharp part. Now the plane that is sharp leans towards the camera, as it does behind a tilted lens. It cuts the ground in a narrow strip, and what stands above or below that strip in the picture blurs, however far away it is. A film focuses on its vehicle. It works everywhere: in every place, view and film.

### Differs from the brief, and why
- §8.3 names `CameraAttributesPractical` for the blur, "with a custom post-process shader as the fallback if that doesn't read as miniature". It didn't, so the shader is in: a square before the camera (`Lens` in `Centrum.tscn`) that gathers colours on a spiral round every pixel. The settings are in `materials/tilt_shift.tres`: `lean`, `sharp`, `ramp` and `widest`.

### Track contract
- Nothing changed. No scenario uses these maps, and they need no new kinds of area.

### Decisions
- **From the region plan:** where the main roads, rivers, railways and the airport lie. **Added:** fields, woods, farms, mills and lanes.
- **The heath and its pool lie beside the road**, not deeper in the wood as on the approved drawing: from the road nobody saw them.
- **No pink or red crops** outside the bulb fields, so that those stand out.
- **Traffic drives on a road that joins nothing** when it is long. `TownLife` left such pieces empty, because in a town they are scraps.

### Gotchas
- **`Country/` and `country/` are one folder on Windows.** The code is in `Countryside/`.
- **The lens and see-through materials.** The lens reads the finished picture and its depth, and is drawn last (`render_priority` 127). Something see-through leaves no depth, so it would blur as if it were what is behind it. There is nothing see-through in the world now.
- **A dark line along the right edge of the picture.** The ambient shade (SSAO) is too dark in the outermost three pixels. It was always there, and the lens smeared it out to ten. The lens now looks no further than four pixels from the edge.
- **The crossing's barriers opened into the ground** until the designer saw it: a positive turn about X points an arm that lies along +Z down. The pictures of the film showed the barriers closed or too small to see it.
- **A long wait looks like a film that has stopped.** The van stood at the crossing for 23 s and set off just before the film ended. The train now comes 4.5 s after the van stops, the van leaves 1 s after the barriers are up (13.6 s in all), and the last take follows it over the tracks.
- **Rough grass grew on the car park in the wood**: the verges' plants knew about roads, tracks and water, not about paved areas and driveways.
- **Heather and fine trees cost most.** The wood went from 30 to 61 frames per second when the heather got simple bushes without shadows and trees more than 24 m from the road the coarser crowns. Coarser crowns closer to the camera (90 and 260 m instead of 150 and 330) showed as blocks, and smaller squares made it slower.
- **Ditches are a choice.** Both sides of every road got one, also in the wood; a stretch says how wide they are, and 0 is none.
- **Kinks of a hair's breadth** in the outline of a field gave slivers that couldn't be filled; pieces under 0.3 m² are left out.

### Verified
- `dotnet test`: 384 passing. The seven drives fit their maps and keep to the maximum speeds, and every stretch has moving traffic; that test fails on four of the seven with the old rule.
- `dotnet build` without warnings, in Debug and in Release.
- Three pictures of every take of the seven films, the views of all seven stretches, and the town and its delivery with the new lens. In no film is anybody in the van's way.
- Frame rates at 1080p without vsync, RTX 3070, before the new lens: old-river 260, motorway 268, bulb-fields 157, dunes 289, level-crossing 254, big-river 256, wood 61. The lens costs 1.7 ms a frame; with it the town runs at 112, Lindervoort at 75, level-crossing at 169 and the wood at 54.

### Open
- The tour itself, step 5 (Q66).
- **The edge between the roadside grass and the forest floor is a hard straight line.** The designer, on the clip: "No need to fix it now, but I do not like the stark change between 'roadside grass' and 'forest floor'." The two should blend into each other, for instance with a ragged edge, a strip of mixed colour and undergrowth over the line.
- The dunes' railway lies 480 m from the road, where the region plan has it, so its train is only a yellow line near the horizon.
- W3's gate, the designer's verdict on the look, stays open.
