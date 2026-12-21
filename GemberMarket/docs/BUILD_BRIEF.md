# GemberMarket Logistics — Build Brief

For Claude Code. Read `CLAUDE.md` first, then this, then `GDD.md` for intent.

> **Status: third draft, 2026-12-15. This is a plan; nothing is built yet.** The designer has answered every first-round question, set the MVP's scope (§12 lists what moved to later phases) and reviewed this brief; `QUESTIONS.md` records the answers and the review. When something new comes up that the GDD and those answers don't decide, pick a reading, mark it **[Qn]** here, add it to `QUESTIONS.md` with the default, and keep it easy to change (behind an interface or a number in `balance.json`).

## 1. Goal

Build the MVP described in GDD "MVP scope and scenarios": a fixed region, 3–6 stores, ambient and chilled goods, vans and one truck type, named drivers, the traffic model, the planning timeline, the live overlay, interventions and the end-of-day review. Windows desktop, Godot 4 with C#.

The MVP's visuals don't need to be final (GDD Visual direction). Planning and watching happen on a flat 2D map; the 3D world covers one neighbourhood, Centrum, where the mood test is built and where the simulation's vans drive in 3D at the end.

The MVP exists to answer the GDD's three questions. Done means:
1. The designer can play every scenario (§7.3) through plan, watch, adjust and review, by mouse, on the flat map, and can follow any van through Centrum in the 3D street view.
2. **Trade-offs are measurable:** strategy bots (§9.4) show that no plan wins on money, service and waste at once, in every scenario.
3. **Every failure is traceable:** every missed slot, empty shelf, short delivery and spoiled batch has a typed cause chain, reachable in at most two clicks from the review (§9.5).
4. **The wear-out question can be asked:** a six-store scenario exists, so the designer can feel whether manual planning starts to wear at around six stores.
5. **The world is worth watching:** the street-block mood test (W3) has passed the designer's review.
6. **Deterministic:** the same seed and the same commands give the same days, headless or rendered, at any game speed.
7. **Data-driven:** a vehicle, product line, store, owner, driver, road, congestion curve, scenario or number can change without a code change.

## 2. Two tracks

The work runs in two tracks that meet at the end. The simulation track proves that planning is fun; the world track proves the world is worth watching.

```
           ┌─ S1 Roads & traffic ─ S2 Day simulation ─ S3 First playable ─ S4 Scenarios & bots ─ S5 Planning UI ─ S6 Adjust & review ─┐
M0 Setup ──┤                                                                                                                          ├─ J1 Centrum in 3D ─ J2 Hand-off
           └─ W1 Look & building kit ─ W2 Hero assets ─ W3 Living street (mood test) ─────────────────────────────────────────────────┘
```

- **Ownership.** Track S owns `src/` and `game/scripts/Planning/`. Track W owns `game/world/`, `game/art/` and `tools/blender/`. The two can run in separate sessions and branches without touching each other's files.
- **The contract** between them is fixed in M0 and lives in Core: the map format (§5.8) and the frame buffer (§5.7). Track W only reads these. Change them only with a note in `PROGRESS.md` saying what changed and why, and update both sides in the same change.
- **Track W never waits for the simulation.** Until J1 it drives its vans and traffic from a `ScriptedFeed` that fills the same frame buffer the simulation will.
- **One map.** The mood-test block is the Centrum neighbourhood of the real region, so J1 can put the simulation's vans on it unchanged. M0 draws that neighbourhood as the first part of `content/maps/region.json`; S1 builds the rest of the region around it without moving it.
- **One session at a time?** Then alternate: M0, S1, W1, S2, W2, S3 (the designer plays it), W3 (the designer reviews the mood test), S4, S5, S6, J1, J2.

## 3. Stack

| | |
|---|---|
| Engine | Godot 4.6.3 stable, .NET build, the version The Curator uses on the designer's PC. Record the exact version in `CLAUDE.md` in M0. Renderer: Forward+ (it has SSAO, soft shadows and depth of field; the Compatibility renderer lacks SSAO). |
| Language | C# throughout. .NET 10, every project `net10.0`. |
| Core | `GemberMarket.Core`: a plain class library with no Godot reference, enforced by project references. It also runs headless for tests, bots, balancing and replays. |
| CLI | `GemberMarket.Cli`: a console app over Core for headless runs, bot reports, route queries and map previews (§8.6). |
| Tests | xUnit via `dotnet test`. No commercially licensed packages (e.g. FluentAssertions 8+). |
| Content | JSON, camelCase, `System.Text.Json`, strict: unknown properties are errors. |
| Hero assets | Blender, run from its command line by scripts in `tools/blender/`. Record the Blender version in `CLAUDE.md` when W2 starts. In the MVP: the e-van, the roll cage and the GemberMarket store front; the rest are CC0 placeholders (§8.4). |
| Fonts | Inter and Space Grotesk (SIL Open Font License), as in the design canvas. Bundle the font files with their licence files. |
| Platform | Windows desktop. Godot 4 had no C# web export as of mid-2026; don't plan on one. |

C# follows the workspace rules in `../instructions.md`: no implicit usings, warnings are errors, suppressions only in `.globalconfig` with a reason, enums have an empty value, no nullable annotations.

## 4. Repository layout

```
GemberMarket/
├─ CLAUDE.md
├─ GemberMarket.sln
├─ Directory.Build.props  .editorconfig  .globalconfig  .gitignore  .gitattributes
├─ docs/
│  ├─ GDD.md               ← snapshot of the designer's Claude Doc; never edited by hand
│  ├─ BUILD_BRIEF.md  QUESTIONS.md
│  ├─ PROGRESS.md          ← milestone log, created in M0
│  └─ reference/           ← the design canvas's street-and-map prototype
├─ src/
│  ├─ GemberMarket.Core/
│  │  ├─ Content/          ← records mirroring the JSON, loader, validation
│  │  ├─ Map/              ← road graph, lots, areas, access rules
│  │  ├─ Traffic/          ← ITrafficModel, CurveTrafficModel, incidents
│  │  ├─ Routing/          ← time-dependent shortest paths, driver road choice
│  │  ├─ Goods/            ← lines, stock, batches, demand, orders, depot, supplier deliveries
│  │  ├─ Money/            ← balance, payments, costs
│  │  ├─ Fleet/            ← vehicles, loading, trips
│  │  ├─ Staff/            ← drivers, driving-time rules, fatigue, trust, radio
│  │  ├─ Stores/           ← stores, owners, goodwill, credibility
│  │  ├─ Causes/           ← cause records and chains
│  │  ├─ Commands/  Events/  Projections/
│  │  ├─ Visual/           ← the frame buffer and ScriptedFeed (the track contract)
│  │  └─ Game/             ← GameSession, clock, PRNG, scenario loading, saves
│  ├─ GemberMarket.Core.Tests/
│  └─ GemberMarket.Cli/
├─ game/                   ← Godot project: project.godot, GemberMarket.Godot.csproj (references Core)
│  ├─ content/             ← JSON content (§7.1)
│  ├─ world/               ← Track W: building kit rules, world builder, decorative traffic, shaders
│  ├─ art/
│  │  ├─ models/           ← .glb built by tools/blender; never edited by hand
│  │  └─ third_party/      ← CC0 placeholders (e.g. Kenney) with their licence files
│  ├─ fonts/
│  ├─ scenes/
│  └─ scripts/             ← C# presentation code only; Planning/ is Track S's UI
├─ tools/
│  ├─ blender/             ← one Python script per hero asset, plus build.sh
│  └─ packaging/
└─ out/                    ← gitignored: screenshots, reports, logs, map previews
```

`game/GemberMarket.Godot.sln` exists only because Godot's editor build and export look for a solution beside the project, as in The Curator.

## 5. Architecture

### 5.1 Principles
- **Core owns every rule and all state.** Godot renders projections and sends commands. No game rule in a Godot script; no `Godot` namespace in Core.
- **The macro simulation is the only truth** (GDD Traffic model). Everything on screen that moves on its own, cars, cyclists, pedestrians and the van's braking, is decoration driven by the simulation's numbers. The camera never changes an outcome.
- **Commands are validated, then produce events.** `GameSession.Handle(command)` returns events or a rejection with a reason (`ExceedsDrivingTime`, `VehicleTooLargeForStore`, `WrongTemperatureClass`, `DriverDoesntKnowRoad`, …). Godot shows rejections as plain messages beside the thing that was refused, never as errors.
- **Every failure carries a cause** (§5.4). There is no `Unknown` cause.
- **Deterministic.** Same scenario, seed and timestamped commands, same events. No wall-clock time, no `System.Random`, no iteration over unordered collections in rules.

### 5.2 Time and the clock
- Game time is an integer count of game seconds since the scenario's first midnight.
- Core advances only through `Advance(to)`. It processes every due happening in (time, sequence) order and stops early when an auto-pause trigger fires (§6.1), reporting where it stopped.
- Godot turns real time into game time: 1× is 1.5 game minutes per real second (the canvas prototype's pace), then 2× and 4×, plus pause. While the day is quiet (no trip loading, on the road or at a store) the clock fast-forwards at `clock.quietSpeed` to the next trip's loading, an auto-pause or the day's end (S3.1, Q50). All in `balance.json`. The speed is presentation only.
- Vans are scheduled, not stepped. When a van enters a road segment, the simulation fixes its exit time from the traffic model. An incident that starts while it is on the segment re-fixes the remaining part. A van's position between entry and exit is a projection, so frame rate and game speed never change an outcome.
- Demand and sales run in blocks of 15 game minutes, the GDD's time block.

### 5.3 Commands
Plan phase (the clock is stopped at the day's plan time):

| Command | Notes |
|---|---|
| `StartScenario(scenarioId, seed)` | loads content and the scenario, starts day 1's plan phase |
| `CreateTrip(vehicleId, driverId, departAt)` | returns a trip id; a vehicle can run several trips a day |
| `AddStop(tripId, storeId, index)` · `MoveStop` · `RemoveStop` | the player orders the stops; the driver picks the roads (§6.4) |
| `SetLoad(tripId, stopIndex, lineId, cases)` | what is dropped at that stop; checked against depot stock, the store's room, vehicle class and capacity; more than the order is allowed (§6.6) |
| `SetDeparture(tripId, time)` · `AssignDriver(tripId, driverId)` · `DeleteTrip(tripId)` | |
| `RequestRoute(tripId, legIndex, viaSegmentIds)` | a note to the driver before departure; cheaper in trust than a reroute on the road (GDD Staff) |
| `OrderDepotStock(lineId, cases)` | paid on arrival, after the line's lead time (§6.6) |
| `StartDay` | validates the whole plan (driving-time rules, access, capacity, temperature class, electric range); rejected with every reason at once |

Watch and adjust (stamped with the current game time):

| Command | Notes |
|---|---|
| `AskReroute(tripId, viaSegmentIds)` | only roads the driver knows; a veteran may push back (§6.4) |
| `SwapStops(tripId, i, j)` · `SkipStop(tripId, stopIndex)` | |
| `AskLaterSlot(storeId, until, claimForceMajeure)` | judged by the owner (§6.11) |
| `AskCouncilException(storeId, kind)` | the answer arrives later (§6.11) |
| `SendSpareVan(vehicleId, driverId, fromTripId, stopIndexes)` | only with an idle vehicle and driver at the depot |
| `SetAutoPause(eventKinds)` | allowed in any phase |
| `EndDay` | once every trip is back; opens the review |
| `NextDay` | after the review |
| `Debug…` | debug builds only: `DebugSkipTo`, `DebugTriggerIncident`, `DebugSetStock`; logged |

### 5.4 Events and causes
Domain events are appended to the day's log. Minimum set: `ScenarioStarted`, `DayStarted`, `PlanCommitted`, `DepotStockOrdered`, `DepotStockArrived`, `TripLoaded`, `TripDeparted`, `RouteChosen(note)`, `DelayAccrued(tripId, segmentId, seconds, causeId)`, `IncidentStarted`, `IncidentEnded`, `IncidentAnnounced`, `BroadcastAired`, `DriverHeard`, `DriverCalledIn`, `IncidentReported`, `StopArrived`, `Delivered`, `DeliveryRefused`, `SlotMissed`, `ShortDelivered`, `ShelfEmptied`, `ShelfRestocked`, `BatchSpoiled`, `StockThrownOut`, `PaymentReceived`, `PaymentWithheld`, `CostIncurred`, `BreakTaken`, `FatigueChanged`, `TrustChanged`, `GoodwillChanged`, `CredibilityChanged`, `InterventionMade`, `InterventionAnswered`, `CouncilAnswered`, `AutoPauseTriggered`, `StaffCommented`, `TripReturned`, `DayEnded`, `ScenarioEnded`, `DebugCheatUsed`. Add events as needed; never fold several facts into one.

A **cause** is a record: id, kind, foreseeable (yes/no), where (segment, store or vehicle), when, size (seconds, cases) and the causes it came from. Kinds for the MVP: `RushHour`, `TripVariation`, `Accident`, `Roadworks`, `LocalEvent`, `LateDeparture`, `DriverRouteChoice`, `DriverUninformed` (hadn't heard the news yet, §6.4), `DriverBreak`, `DriverFatigue`, `Loading`, `PlayerIntervention`, `NotPlanned`, `DepotStockout`, `SupplierTruckLate`, `BackroomFull`, `NoReceivingStaff`, `OwnerOverOrder`, `OverDelivery`, `EarlyDelivery`, `MadeRoom`, `DemandSpike` (heatwave, holiday, payday, promotion), `ShelfLife`.

Chain example: *empty milk shelf at Centrum from 14:10* ← *delivery arrived 3 min after the slot closed and was refused* ← *18 min of delay on the ring road* ← *rush hour 11 min (foreseeable) + accident 7 min (unforeseeable)*. Without the accident the van would have arrived about 4 minutes inside the slot, so a force majeure claim is accepted (§6.11).

**Splitting a delay by cause.** The factors multiply (§6.3), so the overlap between them belongs to no single one. Each cause gets its added time averaged over every order of the factors (a Shapley split; three or four factors means at most 24 orders per segment, which is cheap). The shares add up to the whole delay and don't depend on which factor is listed first. An accident in the rush hour still gets more minutes than the same accident at 10:00, because removing it really does save more then. A variation below 1 shows as time gained. The review, owner reactions and staff comments read these shares; force majeure uses its own what-if test (§6.11).

### 5.5 Randomness
Counter-based, as the GDD says: every draw is `Hash(worldSeed, stream, a, b, c)`, a SplitMix64-style mix, so the variation for segment X in block T is the same whoever asks and in whatever order. Streams: `TrafficVariation(segment, block)`, `Demand(store, line, block)`, `Incident(day, n)`, `Staff(driver, day, kind)`, `Council(request)`. Because draws are keyed by place and time, not by what the player did, a different plan meets the same traffic and demand: the GDD's "replay the same week to test whether a different plan would have worked". No stateful generator in Core. Rendering uses Godot's own random source; Core never hands its seed to Godot.

### 5.6 Saving and replay
A save holds the format version, scenario id, seed and the timestamped command log, plus presentation settings beside it. Loading re-simulates headless to the saved time (budget in §9.8). The replay test (§9.2) relies on this.

*As built in S2:* `src/GemberMarket.Core/Game/GameSession*.cs` and `Saves/`. Each logged command also records how many happenings had run, so one given at a pause replays at the same point (`PROGRESS.md`, S2).

### 5.7 Projections and the frame buffer
Projections Godot needs: `TimelineView` (lanes per vehicle: loading, trips with typical and worst-case durations, stops with slot windows, breaks, rule warnings), `MapView` (segments with congestion level, stores, depot, the incidents the control room knows of), `VanLabelView(tripId)` (§6.10), `StoreView(storeId)` (stock and forecast per line, paid and unpaid, orders with what's already covered early, the extra-stock cap, backroom, slot, owner), `DriverView(driverId)` (hours, fatigue, trust, archetype, which radio they listen to, known roads), `DepotView` (stock, orders on the way, the supplier truck), `MoneyView` (balance, today's income and costs), `FeedView` (radio bulletins, messages, interventions as they happen), `ReviewView` (failures with cause chains, staff comments, the day's money), `ScenarioSummary`, `DebugView`.

The **frame buffer** is the track contract. On every `Advance`, Core fills preallocated arrays:
- vehicles: id, segment id, fraction along it, lane, motion (`Driving`, `Slowing`, `Queuing`, `Stopped`, `Unloading`), doors open, livery id;
- segments: traffic density 0–1, speed factor, congestion level 0–3 (for map colours).

Godot copies the buffer once per frame. Never one call per object. `ScriptedFeed` fills the same arrays from a short script of moves, for Track W.

*As built in M0:* `src/GemberMarket.Core/Visual/`, with the refinements listed in `PROGRESS.md` (M0).

### 5.8 Map format
`content/maps/<id>.json`, metres, flat ground:
- **nodes:** id, x, y.
- **segments:** id, from, to, road type (`Motorway`, `MainRoad`, `CityStreet`, `OldTown`), lanes per direction, name, centre-line points, optional congestion-curve override, access (max size class, zero-emission only, allowed hours, night-noise rule), bike lane yes/no.
- **areas:** id, kind (`OldTown`, `Suburb`, `Village`, `Park`, `Water`, `BusinessPark`, `Rural`), polygon. Track W fills them by rules.
- **lots:** id, polygon, the segment it faces, kind (`Terrace`, `ShopWithHomes`, `CanalHouse`, `BigBox`, `Office`, `Depot`, `Store`), store id where it is one.
- **sites:** the depot and each store, with the node where vans stop.

*As built in M0:* the records in `src/GemberMarket.Core/Content/Map*.cs`, with the refinements listed in `PROGRESS.md` (M0): one-way segments, bends between the nodes, quiet hours, lots that name their site, and a `Square` area kind. S1 added a per-segment `speedLimit` (`PROGRESS.md`, S1).

### 5.9 Performance rules (GDD Technical notes)
Flat arrays of structs in hot paths, preallocated buffers, no allocations per tick, so the garbage collector never causes a hitch. Bulk data crosses into Godot as one buffer per frame. Rendering many objects uses `MultiMeshInstance3D`, not one node per car or building.

## 6. Rules (MVP)

Numbers named here are defaults in `game/content/balance.json`; code reads them from there.

### 6.1 Day flow
1. **Plan.** The clock stops at the plan time (05:00). The player sees yesterday's review, every store's stock, forecast and orders, depot stock, vehicles, drivers, the weather forecast and announced events (roadworks, market day, promotions). They build trips and press Start.
2. **Watch.** The clock runs. Vans load at the depot, drive, unload and return.
3. **Adjust.** Interventions at any moment (§6.11). Auto-pause stops the clock at the exact game time of a chosen event kind: `IncidentReported` (when the control room learns of an incident, §6.4), `LabelTurnedOrange`, `LabelTurnedRed`, `CouncilRefused`, `DriverSuggestion`. Defaults: red and incidents on.
4. **Review.** When every trip is back and the stores have closed, the day ends and the review opens (§6.12). Stores sell between opening and closing; nothing sells overnight.

### 6.2 Map and access
Each vehicle has a size class (S, M, L) and a power type. A segment's access rules decide which vehicles may enter it and when. A store is reachable by a vehicle when a legal route exists; every store must be reachable by at least one vehicle class in its scenario (validated). The restricted centre is zero-emission, size S only, open for deliveries in its slot hours.

### 6.3 Traffic (curve model)
For a van entering segment *s* at time *t*:
- free-flow time = length ÷ base speed of the road type;
- × rush-hour factor *m(t)* ≥ 1, a piecewise-linear curve per road type, with per-segment overrides (the ring road peaks 07:30–09:00 and 16:30–18:30; city streets are busy all day; motorways are empty at night);
- × incident factors active on *s* at *t* (accident: capacity cut, sudden, unforeseeable; roadworks: announced days ahead, foreseeable; local event: market day or football, foreseeable);
- × trip variation *v*: a right-skewed draw per (segment, 15-minute block) with a spread per road type (small on motorways, large in the old town), always within the pattern.

The planner's **typical** and **worst-case** durations come from the same model: the 50th and 90th percentiles of *v* at the expected entry times, with announced incidents and without unforeseeable ones. The map's congestion colour comes from *m* × incident factors. Weather affects demand only in the MVP. All behind `ITrafficModel`, so the GDD's flow model can replace it after the MVP without the rest of the simulation noticing.

*As built in S1:* `src/GemberMarket.Core/Traffic/`, with the numbers in `roadTypes.json` and `balance.json`; the queue and the delay split per segment as `PROGRESS.md` (S1) describes.

### 6.4 Routing and drivers' road choice
The player orders the stops; the driver picks the roads (GDD Staff).
- Every driver knows the motorway and main roads. Experience adds city streets and back roads; content lists each driver's extra knowledge.
- Route cost = expected time + λ × spread, with λ by archetype: **cautious** high, **daredevil** 0, **rookie** plans on free-flow times (the satnav into rush hour), **veteran** uses the true curves.
- Time-dependent shortest path, using expected entry times on each segment.
- **The radio** (designer's answer to Q4). A news agency broadcasts on fixed times: the **news radio** every 15 minutes (:00, :15, :30, :45) reports accidents and closures that started or ended since its last bulletin; the hourly **traffic advisory** on the hour reports active incidents plus jams (segments above a congestion level) and roadworks. Each driver listens to one: veterans to the news radio, rookies to the music station with only the hourly advisory, others as their content says. An accident at 08:07 reaches a veteran at 08:15 and a rookie at 09:00. Bulletins appear in the feed for the player too ("Radio 08:15: accident on the ring road near the bridge").
- A driver also learns of an incident or a jam when they reach it, by seeing the queue, and radios it in.
- Drivers re-plan at each junction with what they know now: their own estimates plus everything they've heard or seen. A delay a driver could have avoided if they'd heard the news gets the cause `DriverUninformed`, naming the radio they listen to.
- **The control room** (the player) listens to the news radio and hears its own drivers' call-ins, and learns of an incident from whichever comes first (designer's answer, 2026-12-15). From that moment the incident is on the player's map and auto-pause can fire. Live traffic data, which shows incidents the moment they start, is a later contracted service (§12). The key move after a bulletin is to warn the drivers who only hear the hourly advisory before they reach the queue; who you put on the road decides how much warning there is to give.
- Each choice produces a note from a template in content, shown in the planner before departure and on the label during the trip: "Kevin: via the ring road, about 35 min", "Tom: skipping the ring road, there's a jam".
- `RequestRoute` before departure costs a little trust; `AskReroute` on the road costs more, more for veterans and more when it happens often. A veteran whose own estimate beats the player's route by more than a margin pushes back once; asking again overrules them at a higher trust cost.

*As built in S1:* `src/GemberMarket.Core/Routing/` and `Traffic/TrafficRadio.cs`. Open points on unknown roads, when drivers hear the radio, the queue and detours are Q22–Q25.

### 6.5 Goods, stock and demand
- **Lines** (content): for example off-brand cola, crisps and toilet paper (ambient); milk and yoghurt (chilled). Each has a temperature class, cases per roll cage and, for chilled, a shelf life in days. All brands fictional.
- **Store stock** per line, in cases, with shelf plus backroom capacity per temperature class.
- **Demand** per 15-minute block = base × weekday × time-of-day profile × drivers (heatwave sensitivity per line, holiday, payday, promotion) × noise (counter-based draw). Sales = min(demand, stock). Unmet demand is lost sales, recorded with the cause of the empty shelf.
- **Chilled batches** carry an expiry date and sell oldest first. A batch past its date is removed at opening as spoilage, with its cause (which delivery, which order).
- **The forecast** the player sees is expected demand from the known drivers: the weather forecast and announced promotions, without the noise.

### 6.6 Orders, extra stock and the depot
Decided by the designer (Q1, Q2):
- Each owner places an order per line for each delivery day, from their own forecast and target stock, skewed by personality (the over-orderer orders far more). Today's and tomorrow's orders are known at plan time.
- The player decides how each order is delivered: which trip, split into several drops (the city store's tiny backroom), or brought forward.
- **Early** (designer's answer, 2026-12-15): an order may arrive up to a day before its day if the store has room. The store counts it against the next day's order: bring all of tomorrow's toilet paper today and tomorrow's toilet paper order is fulfilled; bring part and only the rest is still due. Like extra stock it is paid as it sells. If early chilled goods expire, the chain takes the loss (cause `EarlyDelivery`). Full trucks thus trade transport savings against spoilage risk in money: the chilled scenario's trade-off.
- **Less than ordered** is a short delivery: it costs goodwill unless its cause is unforeseeable.
- **What counts as what.** For each line, a delivery fills today's order first, then tomorrow's (early), and only what is left over is extra.
- **More than ordered** is allowed only if the store has room for it, on the shelf or in the backroom of the right temperature class, and only up to a cap per line: extra stock of a line may cover at most half a day of that line's forecast (`balance.json`), so toilet paper can't crowd out the cola (designer's answer, 2026-12-15). The store pays for extra goods only once they sell (§6.12). Extra perishables that expire unsold are written off at the chain's cost, and the owner blames you for them (goodwill, cause `OverDelivery`).
- **Ordered goods come first.** When goods for today's order don't fit, the store throws out unpaid stock of the same temperature class to make room: extra stock before early stock, oldest first. Thrown-out stock is never paid, the chain takes the loss, and the owner blames you (goodwill, cause `MadeRoom`, naming the line it made room for: "Threw out 6 cases of toilet paper to make room for the cola."). Paid stock is never thrown out; if ordered goods still don't fit, the rest is refused with the cause `BackroomFull`.
- **One payment rule** covers all three: goods delivered on their order's day are paid on delivery; anything delivered before its day or beyond the order is paid as it sells. Store stock is kept in delivery batches, ambient too, each marked paid or unpaid and sold oldest first; selling an unpaid batch pays for it.
- The depot holds stock per line. `OrderDepotStock` arrives after the line's lead time (ambient 2 days, chilled 1 day) at a fixed purchase price, with no supplier limits (suppliers are out of MVP scope). A depot stockout is a foreseeable cause.
- **Stretch for S2, moved to a later phase (Q41):** the order arrives on a large supplier truck that enters the map from the motorway and drives through the same traffic to the depot, normally overnight. If it is late, the depot's stock is late, with the cause `SupplierTruckLate`.
- Return flows (deposit bottles, empty roll cages) are out of the MVP.

*As built in S2:* `Game/GameSession.Stores.cs`, `Goods/` and `Stores/`, numbers in `balance.json`. The owners' order formula and the day's demand noise are Q36 and Q37; the supplier truck isn't built (Q41).

### 6.7 Vehicles and loading
- Types (content), MVP set: e-van (S, electric, range-limited, zero-emission, quiet), van (M, diesel), chilled van (M, diesel, chilled only), truck (L, diesel, cannot enter the centre). One temperature class per vehicle; multi-temperature trailers come later.
- Capacity in roll cages. Each stop's load is rounded up to whole roll cages per temperature class.
- Loading at the depot takes minutes per roll cage, shown on the timeline. Warehouse staff aren't modelled in the MVP. Unloading at a store takes minutes per roll cage, faster for a driver who knows the store and slower when tired.
- An electric trip longer than the range can't be planned. Charging between trips takes time at the depot.
- Costs: per km by power type, and a day rate per vehicle, idle or not. Lease against buy is out of the MVP: each scenario's fleet is fixed.

### 6.8 Drivers
- A name, an archetype (§6.4), known roads, store familiarity, driving time today, fatigue 0–100, trust 0–100.
- **Driving-time rules** (modelled on EU rules, GDD): at most 9 hours of driving a day, a 45-minute break after 4.5 hours. The planner inserts breaks; a plan that can't fit them is rejected. If delays push a driver past 4.5 hours on the road, they take the break there, with its cause.
- **Fatigue** is a simple meter (GDD MVP list). It rises with starts before 06:00, shifts over 8 hours, consecutive early starts and last-minute changes to their trip, and recovers on days off. Above a threshold the driver unloads more slowly, with the cause `DriverFatigue`. Errors from fatigue (wrong drops, damaged goods) come in a later phase (§12).
- **Trust** drops when the player overrules the driver (more when the driver was right) and rises when a suggestion is accepted and works. Driver suggestions ("Better if I do store Y before store X") are a stretch goal for S6.
- Team leads, planners, vacancies, the career ladder and policies are out of the MVP (designer's answer to Q5).

*As built in S2:* `Game/GameSession.Trips.cs` and `Staff/`. Trust has its meter but nothing moves it until S6's interventions; where breaks are taken is Q39.

### 6.9 Stores and owners
- A store has a location type, delivery slot(s), access rules, backroom capacity per temperature class, receiving staff hours and opening hours.
- An owner has a name, a personality and two meters, goodwill and credibility (0–100). Personalities for the MVP: the complainer, the over-orderer, the shop owner who wants night deliveries, and an easy-going owner.
- Goodwill drops with missed slots (scaled by how late and by personality), empty-shelf hours, short deliveries and spoilage they blame on the chain: extra stock you sent that expired, and also waste they ordered themselves (the over-orderer blames you anyway). It recovers slowly with on-time deliveries. Goodwill decides how readily an owner agrees to a later slot.
- Credibility drops with each force majeure claim, more when the cause was foreseeable and more for each claim in the last 30 days.
- Owners don't leave the chain in the MVP; low goodwill shows as warnings and messages, and it counts in every scenario's goals (§6.12). The night-delivery owner's requests appear as messages only.

### 6.10 The live label
Format from the GDD: *Left 07:52 · travel time 24 min + 9 min delay · arrival 08:25 · slot closes 11:00*.
- **Travel time** is the free-flow time of the remaining route; **delay** is everything above it, rush hour included, with its causes on hover. This follows the canvas prototype, and it is how players learn the patterns.
- The arrival time updates live. Green while the margin to the slot's end is at least 10 minutes, orange below that, red once the arrival is past the slot's end. The jump to red is the natural moment to pause.
- **Scaling:** up to 4 vans, every van has a full label. Beyond that, vans on schedule shrink to dots and only orange and red vans keep a label.

### 6.11 Interventions, force majeure and the council
The GDD's table, made concrete:

| Intervention | Effect | Cost and limit |
|---|---|---|
| Ask the driver to reroute | the driver re-plans via the given roads | trust (§6.4); only known roads; a veteran may push back |
| Swap the order of stops | the trip re-plans | free; can push the problem to another store |
| Skip a stop | the stop's load stays on the van and goes back to the depot | goodwill with that store; it waits for the next delivery |
| Ask the owner for a later slot | the slot end moves if the owner agrees | goodwill, or credibility when claiming force majeure; depends on personality |
| Ask the council for a one-time exception | access outside the rules or the slot, once | the answer comes 20–60 game minutes later and may be no; 2 per week |
| Send a spare van | an idle vehicle and driver take over stops | only if one is idle at the depot; its day rate and the driver's hours |

**Force majeure** is judged on what would have happened. The simulation recomputes the trip's arrival along the route it actually drove, with every unforeseeable incident (accident, sudden closure) removed: one pass over the trip's segments with those factors set to 1. If the van would then have made the slot, the claim is accepted while credibility holds: the first claim in 30 days always, the third gets a raised eyebrow even when it really wasn't the player's fault. If it would have been late anyway, because of rush hour or roadworks announced weeks ago, the claim is rejected with a line that says so ("That road has been closed for a fortnight."). The council uses the same test, and grants an exception only within its limit.

### 6.12 Money and the review
Decided by the designer (Q3): a running balance, with no game over. Each scenario starts with a balance from its content.
- **Income:** stores pay the wholesale price for goods they accept. Ordered goods are paid on delivery. Extra goods are paid when they sell; unsold extra perishables are never paid (§6.6). A delivery refused after a missed slot isn't paid; the goods go back to the depot (chilled ones keep ageing).
- **Costs:** depot stock at the purchase price when it arrives, km driven by power type, driver hours with an overtime premium, vehicle day rates (idle spares included), and a holding cost per case-day of depot stock (the space and money tied up in ambient stock). Spoiled goods are money already spent that never comes back.
- **No** bankruptcy, loans, lease or buy in the MVP (§12).
- The balance is in the HUD; the review shows the day's income and costs line by line.

Each day's review also reports:
- **service:** slots hit and missed, empty-shelf hours per line, lost sales, short deliveries;
- **relationships:** goodwill and credibility per owner, trust and fatigue per driver.

Service failures cost money only through refused or unpaid deliveries; empty shelves mostly cost goodwill. So goodwill counts in every scenario's goals, next to the balance (designer's answer, 2026-12-15). A money penalty per missed slot is held back: add one, per store in content, only if bots or playtests show players ignoring empty shelves.

The review lists every failure. One click opens its cause chain, with the place lit on the map and the trip on the timeline; a second click opens the root cause. Staff comment in their own voice on the day and on the player's interventions, from templates in content: "I was about to radio him when you turned up." Each scenario ends with a summary against its goals: a balance target, a service target and a goodwill target, set in S4 once the bots have run.

*As built in S2:* `Game/GameSession.Days.cs` and `Review/`; `run <scenario>` writes each day's review as Markdown. A review covers its day and the night before it. Credibility, staff comments and the scenario summary come in S6 and S4. Whether a missed slot was foreseeable is approximated until S6 (Q38).

## 7. Content and the MVP region

### 7.1 Files
Under `game/content/`: `balance.json`, `roadTypes.json` (base speeds, curves, spread), `maps/region.json`, `lines.json` (with purchase and wholesale prices), `vehicleTypes.json`, `stores.json`, `owners.json`, `drivers.json` (with the radio each listens to), `scenarios/<id>.json` (stores, fleet, drivers, starting balance, start stock, weather, scripted incidents, promotions, goals, number of days), `text/` (driver notes, radio bulletins, owner lines, staff comments, newspaper headlines). Track W keeps its building kit rules in `game/world/kit/`. Every entry has optional `availableFrom` and `availableUntil` fields (unused in the MVP, validated when present), as the GDD asks. Content written by Claude Code gets `"placeholder": true`.

### 7.2 The region
Start from the design canvas's layout (`docs/reference/`) and widen it:
- **Old town** in the west: canal, narrow streets, shops with homes above; restricted, zero-emission centre with GemberMarket Centrum (slot 07:00–11:00, tiny backroom).
- **Park** in the middle with a pond and a couple of office blocks.
- **Oosterwijk** in the east: brick terraced streets with GemberMarket Oosterwijk on a corner.
- **The ring road** between town and the south, which jams in the rush hours, with main roads crossing it.
- **The south:** a business park with the depot, the mega mall with its car park, big boxes.
- **Outside town:** a motorway and a provincial road to one or two villages with small stores, and an out-of-town big store. This gives the GDD's route-choice trade-off (the motorway is longer but reliable; the shortcut through town is faster on paper but more variable) and up to six store sites. The choice must be balanced, not decoration: from the depot to each village, the town route wins on typical time at some departure times and loses on worst case (tested, §9.4).

The **Centrum neighbourhood** (the canal street with GemberMarket Centrum and the blocks around it) is the mood-test block and the MVP's only 3D area. M0 draws it first; S1 builds the rest of the region around it.

Names beyond the canvas's (Centrum, Oosterwijk, the depot, the mega mall, the ring road, drivers Tom de Vries, Kevin and Sanne) are placeholders.

*As built in S1:* `tools/maps/region.py`; the layout is in `PROGRESS.md` (S1). The route-choice balance above is a test (§9.4) and holds for both villages.

### 7.3 Scenarios
The GDD's six, plus "Six stores", the only one that asks the wear-out question. Each isolates one mechanic and will later double as the tutorial. Goals per scenario: §6.12.

| Scenario | Setup | Tests | Days |
|---|---|---|---|
| Baseline | Two stores (GemberMarket Oosterwijk and Noordijk, Q35), ambient only, one van | The basic loop | 3 |
| The city store | Centrum: slot 07:00–11:00, e-vans only, tiny backroom | Timing, access rules, small frequent deliveries | 3 |
| Heatwave week | Forecast on Monday, drink demand triples from Thursday | Planning ahead on a warning | 7 |
| Chilled goods | Dairy enters the range | Shelf life against full trucks | 5 |
| Marketing strikes | An unplanned buy-one-get-one-free deal starts next Tuesday | Reacting to a demand spike from inside the company | 5 |
| Accident | A seeded accident blocks the main route mid-morning | Interventions and force majeure | 1 |
| Six stores | Six stores, ambient and chilled, the full MVP fleet, an ordinary week | Whether manual planning starts to wear | 5 |

## 8. Presentation

### 8.1 Planning UI (Track S, flat first)
Started crude in S3 (the first playable) and completed in S5, on a flat 2D map drawn from the road graph. The flat map stays the MVP's map; a 3D map view comes in a later phase (§12).
- **Timeline** at the bottom, the main view: one lane per vehicle. Loading blocks, trip bars with the typical duration solid and the worst case as a lighter tail ("usually 35 min, worst case 60"), stops with their store's slot drawn as a band, breaks, and rule warnings inline.
- **Map** above it: congestion-coloured roads, stores, depot, incidents, van dots with labels.
- **Side panel:** a store (stock against forecast per line, orders, backroom and its free room, slot, owner and their goodwill and credibility), a driver (hours, fatigue, trust, archetype, radio, known roads lit on the map) or the depot (stock, orders on the way).
- **Actions:** drag a store onto a lane to add a stop, drag stops to reorder, drag a trip to move its departure, edit loads per stop, pick a driver, hover a leg to see the driver's intended route and note.
- **Watch and adjust:** the balance and the clock, speed controls (pause, 1×, 2×, 4×), the labels (§6.10), an intervention menu on each van, stop and store, the feed (radio bulletins, messages, interventions), auto-pause settings. From J1, a Street button as in the canvas (§8.5).
- **Look:** from the canvas: Inter for text, Space Grotesk for headings and numbers, white cards with soft shadows, GemberMarket green `#1F5C4A` with the orange accent `#E8772E`, status colours green `#2F8A57`, orange `#D9822B`, red `#D0402F`. Text contrast at least 4.5:1, controls at least 44 px.

*As built in S3 (crude):* `game/scripts/Planning/` and `scenes/Planning.tscn`, reading Core's new `GameSession.ViewPlan()` (`Core/Projections/`), texts in `content/text/ui.json`, the clock speeds in `balance.json`. Buttons and drop-downs instead of dragging; no worst-case tails, no store, driver or depot side panels beyond what planning needs, no interventions or auto-pause settings. Status colours as text use darker shades for 4.5:1 (`PROGRESS.md`, S3; Q50–Q55).

### 8.2 The world (Track W)
- **Building kit:** buildings assembled in code from modular parts (gable types, window rows, shop fronts, roof shapes, doors, canal-house necks, terrace bays) by rules per area and lot kind. The art direction sets the parts and rules; code assembles them (GDD Asset pipeline). Bevelled edges in the generated meshes.
- **Streets:** road meshes, pavements, bike lanes, canal walls, bridges and street furniture generated from the map's segments and areas.
- **Life** (in the Centrum neighbourhood): decorative cars with a car-following model and zipper merging, cyclists, pedestrians. Their density comes from the frame buffer's segment densities.
- **Vans and deliveries:** the van brakes, queues and waits as decoration, while its time at the end of each segment stays the simulation's. At a store, the rear doors open and roll cages are wheeled in. A follow camera rides along with one van.

### 8.3 Rendering and look
A low sun with soft shadows, SSAO, a gentle colour grade (the canvas raises saturation and contrast slightly), and a real depth-of-field tilt-shift from `CameraAttributesPractical`, with a custom post-process shader as the fallback if that doesn't read as miniature. The default street camera matches the canvas: pitched about 46°, turned about −20°. The miniature look comes mainly from rendering, not from asset detail (GDD).

### 8.4 Asset pipeline
- **No generative AI** for any image, texture, model or sound (GDD Visual direction). This is a hard rule.
- Hero assets are modelled in code: one Python script each in `tools/blender/`, run with `blender --background --python`, exported as `.glb` into `game/art/models/`. `tools/blender/build.sh` rebuilds them all. The MVP makes the e-van, the roll cage and the GemberMarket store front, all that Centrum needs. The van, chilled van, truck and depot stay CC0 placeholders until a later phase (§12).
- CC0 kits such as Kenney's are allowed as placeholders, with their licence files in `game/art/third_party/`.
- Vans and trucks in bright GemberMarket livery, easy to spot in traffic. All other brands are fictional.

### 8.5 Centrum in 3D (J1)
- The Street button, or a click on a van inside the Centrum neighbourhood, fades from the flat map to the 3D street view, with the follow camera on that van. The Map button, or the van leaving the neighbourhood, fades back.
- The simulation drives everything in the street view: the followed van and every other van in the neighbourhood come from the frame buffer, decorative traffic matches the segments' densities, and delays show as braking and queuing.
- The live label floats above its van in the street view, as in the canvas.
- Planning and the rest of the region stay on the flat map.

A later phase (§12) builds the whole region in 3D and replaces the fade with the canvas's smooth zoom: the camera's pitch flattening to top-down, buildings shrinking to footprints, roads taking congestion colours, labels turning into map cards.

### 8.6 Command-line modes
- Godot: `-- --scenario <id> --seed <n>` (straight into a scenario; built in S3, with Baseline and seed 1 as the defaults), `--shots <dir>` (screenshot sequence; with `--scenario`, the planning view's, built in S3), `--clicktest` (plays scripted clicks; exit 0 when every step works), `--autoplay <bot>` (a bot plays through the UI; exit 0 with no logged errors), `--feed scripted` (Track W: the world with the scripted feed).
- CLI: `run <scenario> --seed <n> --bot <name>` (writes the day reports), `bots <scenario>` (the trade-off report), `route --from <site> --to <site> --depart <hh:mm> --driver <id>` (route, typical and worst-case time, delay by cause), `map-svg <map>` (writes `out/<map>.svg` to check a map by eye).

### 8.7 Menus, settings, saving, export
Title screen, scenario choice, continue, settings (auto-pause defaults, label scaling, volume). Saves in `user://`. Windows export and CI beta builds as The Curator does (`.github/workflows/ci-gembermarket.yml`).

## 9. Verification

### 9.1 Core unit tests
Every rule in §6, edges included: rush-hour curves and per-segment overrides; incident windows; delay split by cause; typical and worst-case estimates; access rules by size class, power and hours; route choice per archetype; radio bulletin times and who hears what when; re-planning after a bulletin or a queue; driving-time rules and break insertion; the fatigue threshold; trust changes; demand drivers; chilled expiry; orders, short deliveries and extra stock against the store's room; payments (ordered goods, extra goods sold, extra perishables expired, refused deliveries) and every cost; depot lead times; every intervention; force majeure by the what-if test (accepted when the van would have made the slot without unforeseeable incidents, rejected otherwise); the delay split (shares add up to the delay and don't depend on factor order); payment of on-time, early and extra deliveries; how a delivery splits into today's order, tomorrow's and extra; the extra-stock cap; throwing out unpaid stock to make room (extra before early, never paid stock); when the control room learns of an incident (bulletin or call-in, whichever comes first); council limits and late answers; label colours.

### 9.2 Determinism and replay
- Play a scenario with a bot, save, reload by re-simulation, and compare the event logs (hash) and every projection.
- Run the same scenario at different `Advance` step sizes (one big step, many small ones): identical logs.
- Random draws give the same values whatever the order they are asked in.
- J1 adds: a run with the 3D world rendering and one headless give the same log hash.

### 9.3 Content validation
Runs on load and as tests: strict JSON, unique ids, file names match ids; references resolve (lines, vehicle types, stores, owners, drivers, segments, nodes, lots, sites, text templates); every curve covers 24 hours; every store site is reachable by a vehicle class in each scenario that uses it; every scenario's fleet can carry each temperature class it needs; segment geometry starts and ends at its nodes; Claude-written content has `"placeholder": true`.

### 9.4 Bots and trade-off guardrails
Bots plan and play through commands only:
- **naive:** one trip per vehicle, stores in list order, leaves at opening, ignores forecasts and traffic, never intervenes;
- **safe:** plans on worst-case durations, uses every vehicle, orders depot stock generously;
- **tight:** plans on typical durations, fills each van to capacity, as few trips and as little stock as possible;
- **clever:** orders stores around the rush hour, acts on warnings and forecasts, sends extra stock only where the forecast says it will sell, and takes the cheapest intervention that turns a red label orange.

Guardrails, as tests (tune `balance.json` until they pass and record the changes in `PROGRESS.md`):
- in every scenario no bot is at least as good as every other on balance, service and waste together;
- tight spends less than safe; safe misses fewer slots and has fewer empty-shelf hours than tight;
- clever beats naive on service in every scenario;
- heatwave: ordering on Monday's warning means fewer empty drink shelves than not ordering (the warning can still be acted on);
- accident: intervening misses fewer slots than not, force majeure is accepted for the accident and rejected for rush hour;
- chilled goods: bringing orders forward saves transport cost and raises spoilage, and neither always wins;
- route choice: from the depot to each village, the town route beats the motorway on typical time at some departure time and loses on worst case, and a cautious and a daredevil driver choose differently there.

`out/balance-report.md` lists each bot's balance, income and costs, service, waste and relationships per scenario.

### 9.5 Cause coverage
In every bot run, every failure event has a cause chain whose roots are typed causes, at most two steps from the failure to a root (the review's two clicks). A failure without a cause fails the test.

### 9.6 Godot smoke tests
`dotnet build`, then each `--autoplay` bot headless; all exit 0. `--clicktest` exits 0.

### 9.7 Screenshot review
After any change to what's on screen, run `--shots` and look at every image: labels legible, nothing overlapping or clipped, timeline readable, the miniature look holding (sun, shadows, tilt-shift), the vans easy to spot, the labels above vans in the street view.

### 9.8 Performance budgets
- Headless: the six-store scenario, five days, simulates in under 2 seconds on CI; `Advance`'s hot paths allocate nothing in steady state: filling the frame buffer, traffic lookups, route queries and demand blocks (checked with `GC.GetAllocatedBytesForCurrentThread` around each). Appending events to the log may allocate; pool events only if profiling shows garbage-collector pauses.
- Rendering: W3 and J1 log frame times over a fixed camera path through the Centrum neighbourhood. Target 60 fps at 1080p on the designer's PC; the designer measures it. Cloud sessions render with a software Vulkan driver, so their numbers only compare runs with each other.

### 9.9 Review passes
After S4, W3, S6 and J1, start a fresh review agent with only the docs and the repository, not your reasoning. Ask for deviations from the GDD and this brief, rule bugs, missing causes, and anything that breaks the art rules. Fix what's clear; put design questions in `QUESTIONS.md`.

## 10. Milestones

Each milestone ends with its acceptance checks passing, `PROGRESS.md` updated and open questions logged.

**M0 — Setup (both tracks).** Solution with Core, Core.Tests, Cli and the Godot project (Godot .NET 4.6.3, referencing Core); `.gitignore`, `.editorconfig`, `.globalconfig`; CI build-and-test workflow; the track contract: map format records and loader, frame buffer, `ScriptedFeed`; the Centrum neighbourhood as the first part of `region.json`. *Accept:* `dotnet build` and `dotnet test` pass; the Godot project opens an empty 3D scene; `CLAUDE.md` holds the verified commands and versions; `map-svg region` draws the neighbourhood.

**Track S**

**S1 — Roads and traffic.** The rest of `region.json` around Centrum (§7.2), road types and curves, `CurveTrafficModel` with incidents and trip variation, typical and worst-case estimates, time-dependent routing with driver knowledge and archetypes, the radio, counter-based random numbers, delay causes. *Accept:* unit tests; `route` shows the ring road at 08:00 slower than at 10:00, with the delay split by cause; a rookie and a veteran pick different routes at 08:00, and after an accident at 08:07 the veteran turns off at 08:15 while the rookie drives on until 09:00 or the queue; `map-svg region` passes a look.

**S2 — Day simulation.** Clock and `Advance`, trips (load, drive, unload, return), stores and demand, chilled batches, orders, extra stock and the depot, money (§6.12), driving-time rules and fatigue, trust, goodwill and credibility, causes on every failure, the event log, saves and replay; the supplier truck if time allows. *Accept:* unit and replay tests pass; `run baseline --bot naive` plays three days headless and writes a day report listing every failure with its cause chain.

**S3 — First playable.** A crude flat view in Godot, just enough to plan Baseline by hand: the map drawn from the road graph, the timeline with a lane per vehicle, stops and loads, departure and driver, Start, speed controls, van dots with their label text, and the day report as plain text with its cause chains. No polish, no interventions, no side panels beyond what planning needs. It is the start of the real planning UI, not a throwaway. *Accept:* the designer plays Baseline's three days by hand. **The designer's verdict is a gate:** if planning by hand isn't fun, rethink the core before S4 tunes seven scenarios.

**S3.1 — After the first play (2026-12-21).** The designer's first play of S3 found an empty wait before the van leaves, a stop list that offers the same store again, no word from the stores while the day runs and no way to act on one, and a Baseline that the default plan wins every day (Q50, Q56–Q59). The same day the designer replaced the owners' orders with sales figures the player forecasts from (Q60). Five slices, one pull request each; the gate's verdict comes after them.
1. *The stop list and quiet time.* The add-stop list offers first the stores on no trip, last those already on this one, and picks the first; while the day is quiet the clock fast-forwards (§5.2). *Accept:* the screenshot mode plans day 2 with two presses of Add stop and no pick; screenshots.
2. *Sales figures instead of orders (Q60).* Owners stop ordering; the player forecasts. Each store shows, per line, its stock, the room left in its backroom per temperature class, yesterday's sales, the last 7 days' average, the same weekday last week, and when a shelf sold out (that day's sales understate demand). Announced modifiers come in words with a rough size ("Market day in Noordijk on Saturday: toilet paper and cola well up"), in a few steps. A stop's button fills its loads with the week's average. The store pays for goods as they sell: unsold stock is the chain's, costs holding each day and takes room, and chilled goods spoil at the chain's cost. The week before day 1 comes from the demand model's own draws. Orders, early and extra stock, short deliveries and the over-orderer go. A mock first. *Accept:* tests for the figures, payment, spoilage and causes; the naive bot fills with the week's average; screenshots.
3. *The stores while the day runs.* Per store, each line's stock ticking down every 15 minutes, what it sold today and when it runs out at the forecast's pace; the owner phones when a line will run out before closing (a new event, an auto-pause by default). A mock first. *Accept:* tests for the call's rule and its cause; screenshots.
4. *Sending goods during the day.* The trip commands in the running phase for trips that haven't started loading, and a command that checks and commits one new trip as `StartDay` does the plan; a store that phoned about a line takes a delivery outside its slots until its receiving hours end. *Accept:* tests for the commands, the rejections, replay and the store's rule; screenshots of a top-up.
5. *Baseline reworked.* A week instead of three days; stores placed so the routes meet the Ringweg's rush hour; tighter slots, thinner store stocks and an announced demand event. Tuned by sweeping hundreds of seeds headless: the naive bot (the default plan) should fail on most of them, and a bot that loads extra and tops up after a call should do clearly better (S4's bot work, brought forward). *Accept:* the sweep's numbers in `PROGRESS.md`; S3's screenshot mode and tests updated.

**S4 — Scenarios and bots.** All seven scenarios as content with their goals, the four bots, guardrails (§9.4), cause coverage (§9.5), the performance budget (§9.8), `out/balance-report.md`. *Accept:* the tests pass, or the report names the scenario where one strategy dominates and the question is logged; review pass 1. The designer gets a measured answer to "does every plan involve a real trade-off?" next to what playing S3 felt like.

**S5 — Planning UI.** S3's view grown into the full planning UI (§8.1): side panels, the balance, the feed, loads per stop, routes and driver notes on hover, rule warnings, the look from the canvas. *Accept:* every scenario can be planned and watched by mouse; `--clicktest` exits 0; screenshots pass §9.7.

**S6 — Adjust and review.** Live label colours and scaling, auto-pause, every intervention with force majeure and the council, the review with cause chains in two clicks, staff comments, scenario summaries; driver suggestions if time allows. *Accept:* every scenario plays end to end in the flat view; every `--autoplay` bot exits 0; screenshots pass; review pass 3.

**Track W**

**W1 — Look and building kit.** Forward+ setup, sun, shadows, SSAO, colour grade, tilt-shift, the street camera; the procedural building kit and street generator on the Centrum neighbourhood; CC0 placeholders where needed. *Accept:* `--shots` of the static neighbourhood from three angles pass §9.7; the designer reviews the look.

**W2 — Hero assets.** Blender scripts for the e-van, the roll cage and the GemberMarket store front, in livery; `build.sh`; CC0 placeholders for the other vehicles and the depot; licences recorded. *Accept:* `build.sh` regenerates every `.glb` from nothing; screenshots of each asset in the neighbourhood.

**W3 — Living street (the mood test).** One street block at target quality: a GemberMarket store and its neighbours, the canal, cars, cyclists and pedestrians, a van arriving through traffic, braking and queuing, doors opening, roll cages wheeled in, the follow camera. Driven by `ScriptedFeed`. *Accept:* a screenshot sequence and a short capture for the designer; frame times logged (§9.8); review pass 2; **the designer's verdict on the look is the gate** for J1's street view and for the later phase's whole-region 3D.

**Join**

**J1 — Centrum in 3D.** The simulation drives the Centrum street view (§8.5): vans from the frame buffer, decorative traffic from segment densities, braking and queuing for delays, deliveries with doors and roll cages, the label above the van, the fade between map and street. *Accept:* in every scenario that serves Centrum, a van can be followed through the neighbourhood; every `--autoplay` bot exits 0; the rendered and headless log hashes match (§9.2); frame times logged (§9.8); review pass 4.

**J2 — Hand-off.** Title and menus, save and continue, settings, Windows export and CI beta releases, the final balance report, `docs/PLAYTEST_NOTES.md` for the designer: how to run it, what to look for (the three MVP questions), known issues, open questions.

## 11. Working agreements
- Never stall on a design question: take the most reasonable reading, record it in `QUESTIONS.md` with what you chose, carry on.
- The GDD is the designer's. Propose changes in `QUESTIONS.md`; don't edit `GDD.md` except to replace it with a fresh snapshot of the Claude Doc.
- Stay inside your track's folders (§2). The track contract changes only with a `PROGRESS.md` note and both sides updated together.
- No generative AI for art, ever (§8.4). Fictional brands only.
- Numbers live in `balance.json`, text in `content/text/`. Neither belongs in code.
- Keep `PROGRESS.md` short: per milestone, what was built, what differs from this brief and why, what's open.

## 12. Later phases

Planned, but not part of the MVP. Some come from the GDD's "out of scope" list, some from the designer's scope review on 2026-12-15.

**Next phase (moved out of the MVP on 2026-12-15)**
- The whole region in 3D, built by the kit's rules, with instancing and level of detail, and the canvas's smooth zoom between street and map; planning on the 3D map view.
- Fatigue errors: wrong drops and damaged goods from a readable fatigue state, never from pure dice.
- Hero assets for the van, chilled van, truck and depot.

**From the GDD, after the MVP**
- Expansion, franchise offers, the board, its targets and the newspaper's role in them.
- Technology as contracted services: live traffic data for the control room (incidents on the map the moment they start), real till sales data, route-planning software.
- Frozen and fresh produce; multi-temperature trailers.
- Distribution centres, regional hubs and super-hubs.
- Suppliers and contracts; return flows.
- Lease against buy, bankruptcy, third-party haulage.
- Team leads, planners, vacancies, the career ladder, probation and policies.
- Night deliveries with quiet certification; weather on the roads.
- The flow traffic model behind `ITrafficModel`; generated maps and themes.

**From the designer, later (2026-12-15)**
- The supplier truck (Q41): depot stock arrives on a truck from the motorway through the same traffic; when it is held up, the depot's stock is late (`SupplierTruckLate`) and the player has less time to get the goods out to the stores.
- A day and night, summer and winter cycle on the 24-hour clock: the sun's height and colour follow the time of day and the season, and the street lanterns light up at dusk (W1 already places lamps along the streets). The MVP keeps one fixed sun (Q33).
