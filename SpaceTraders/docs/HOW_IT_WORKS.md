# How SpaceTraders works today

> Written from the code on 2026-10-01, not from the plans. Nothing was run, so this describes
> what the code says it does. Where the code contradicts its own intent, this document points to
> the known issue in `../PLAN.md` (B-numbers) instead of repeating it. Every PR that changes
> behaviour updates this file.

## The short version

One process, `SpaceTraders.API`, hosts everything.

- It serves an internal HTTP API under `/spacetraders/api`.
- Once its startup chain has finished, two loops run side by side on the leader instance, each
  5 seconds after its last round (slice 6.62, D147). The plan loop's round, the "tick", bootstraps
  the *plans* that are switched on. The step loop's round steps every ship's *goal* and drives
  contract work, so ships keep flying and trading while a plan works.
- Ships act through in-process Wolverine commands and events, which call the SpaceTraders API
  through a rate-limited client.
- State lives in PostgreSQL.
- The React WebUI reads the internal API.

```text
startup chain ─┬─► tick 5 s after the last (leader only)
               │    └─ bootstrap the plans that are on: Scout, Explore, Roles, Contract, ProbeDeployment, Survey, Mining, Siphon, Construction, Trading, SpareTime
               └─► step round 5 s after the last, beside the ticks (leader only)
                    ├─ one goal step per ship ─► executor ─► commands ─► SpaceTraders API
                    ├─ contract assignments: deliver, or mine
                    ├─ refresh one market where a ship is, once due (the market watch)
                    ├─ one goal step per gatherer
                    └─ publish API availability changes
arrival timer ─► ShipArrivedEvent ─► dock + refresh market ─► ShipNavigationCompletedEvent ─► goal step
health monitor every minute ─► health rules ─► anomalies (metric + journal)
```

---

## 1. Process and startup

### Hosting (`SpaceTraders.API/Program.cs`)

- **Path base:** `/spacetraders/api`. Paths without the prefix also route.
- **Serilog:** writes to the console only. Production uses compact JSON with the rendered message
  (CLEF: `@t`, `@m`, `@i`, and `@l` for levels above Information); other environments use plain
  text. Levels come from the `Serilog` section of `appsettings*.json`: Information by default,
  Warning for ASP.NET Core, EF Core, Wolverine, JasperFx and `System.Net.Http`, Error for the health checks (whose
  Degraded startup probe logged a warning every 10 seconds of every start, B93). A line whose exception came from
  the server's reset is left out (`ServerResetLogFilter`, B93). Every line carries
  `Application=SpaceTraders.API`, and, once agent bootstrap has picked the agent, `ResetDate` (slice
  2.13, see [Logging and metrics](#11-logging-and-metrics)); a line about a ship also carries its `ShipName` (slice 2.14). The host logs through its own logger and leaves Serilog's static
  `Log.Logger` alone, so test hosts running side by side don't share one (B41).
- **Wolverine** (6.x) discovers handlers in the Application assembly and keeps messages in memory:
  nothing goes to Postgres. It compiles a handler's code at runtime (`WolverineFx.RuntimeCompilation`)
  when the handler's first message comes, not at startup.
  Its generated code resolves the DbContext from the scope (`AlwaysUseServiceLocationFor`), because
  EF Core registers the DbContext's options through a factory. Anything else registered through a
  lambda (an interface resolving its concrete type, a typed HttpClient) is resolved from the scope
  too, without a warning (`ServiceLocationPolicy.AlwaysAllowed`): 5.x's warning, one per handler and
  dependency on each handler's first message, raised a `RepeatingError` anomaly on every start (B42). A crash loses the messages still in flight; after the restart,
  startup sync and startup recovery pick the ships up again, and pending arrivals wait in
  `scheduled_ship_events`. Any handler exception is retried after 250 ms, 500 ms and 1 s, then
  the message is discarded.
- **Health checks:**
  - `/health/live` runs no checks.
  - `/health/ready` checks the database.
  - `/health/startup` is Healthy when the startup chain completed, Unhealthy if it failed, and
    Degraded before or while it runs. Only Healthy answers 200; Degraded and Unhealthy answer 503,
    so Kubernetes' startup probe holds the pod back until the chain has completed (B39).
- **CORS** (`Dashboard` policy): GET only. With `WebUI:Origin` set, only that origin is allowed;
  otherwise any origin is.
- **Middleware order:**
  1. path base
  2. CORS
  3. Swagger (Development only)
  4. API key
  5. HTTP metrics
  6. health endpoints
  7. endpoint groups
  8. SignalR hub `/hubs/dashboard`
- **Metrics:** `/metrics` has a port of its own, `Metrics:Port` (9090; 0 means no metrics
  server), served by a second, minimal Kestrel server (prometheus-net's `AddMetricServer`). It
  needs no API key: the Service and the ingress don't route that port, so only something that can
  reach the pod, such as Prometheus, can scrape it (B11, fixed). `Metrics:Hostname` is `+` (all
  interfaces) unless set; Development sets `localhost`. The main port serves no `/metrics`.
- **Hosted services:** the app registers `DeferredStartupHostedService` and the metrics server.
  Every other service is a singleton that the deferred startup starts.

### The startup chain (`DeferredStartupHostedService`)

The chain starts after the HTTP server is up (`ApplicationStarted`) and awaits each step in turn:

| # | Step | Runs | Notes |
|---|---|---|---|
| 1 | Database initialisation | once | Skipped in `Testing`; see [Data](#6-data) |
| 2 | `DataRetentionService` | at start, then daily | Prunes every table by its policy; see [Retention](#retention) |
| 3 | `AgentBootstrapService` | once | Waits for the server, picks or registers the agent, deletes other agents' rows |
| 4 | `ShipEventScheduler` | keeps running | Arrival timers, once the agent is known (B93). Skipped in `Testing` |
| 5 | `DatabaseSizeGuardService` | at start, then every 5 min | See [Database size guard](#database-size-guard) |
| 6 | `RunLifecycleService` | every 60 s | Opens or resumes a run |
| 7 | `LeaderElectionService` | every 10 s | Lease `game-loop`, 30 s |
| 8 | `StartupSyncService` | once | Agent, ships, systems, markets, contracts |
| 9 | `StartupSnapshotService` | once | One JSON snapshot row, from the cache |
| 10 | `DiscoverySnapshotService` | every minute | Another snapshot when the cache lists a ship type or good no snapshot of the run held (slice 2.15) |
| 11 | `StartupRecoveryService` | once | Resumes ships; releases the contract's ships (D26) |
| 12 | `SettingsStartupLoggingService` | once | Logs every setting |
| 13 | `GameLoopService` | two loops, each every 5 s | The tick (the plans) and the step round (the ships), side by side |
| 14 | `PrometheusMetricsService` | every 10 s | Exports the cached state: credits, ships, contracts |
| 15 | `PrometheusMarketMetricsService` | every minute | Exports the cached markets and shipyards, and once the game's production chains (`GET market/supply-chain`, through `SupplyChainCache`, which the trading plan shares: one call per start, retried hourly after a failure) |
| 16 | `HealthMonitorService` | at start, then every minute | Evaluates the health rules; see [Health rules](#12-health-rules) |

One try/catch wraps the chain. Steps 5, 9, 10, 12 and 16 catch their own errors. A throw in steps 1, 3, 6,
8 or 11 ends the chain: startup is marked failed (`/health/startup` turns Unhealthy) and the host
stops; a throw the server's reset caused logs a warning, and the next start waits for the server (B93). The process exits with code 1, so Kubernetes restarts it with back-off. Pruning starts
before any of those, so a pod that keeps failing during startup still prunes at every start.

**Agent bootstrap** (`AgentBootstrapService`):
- First it reads the server's reset date (`GET /`). While that fails with a 5xx (503 while the server resets, 502
  from its DDoS protection), the pause after a 502, no connection or a timeout, it asks again every 30 seconds, with
  one warning for the wait (B93); Kubernetes' startup probe gives a start ten minutes.
- Candidate tokens, in order:
  1. the active stored token;
  2. the configured `SpaceTraders:AgentToken`;
  3. the latest stored token;
  4. failing all of those, it registers a new agent.
- Each candidate is checked with `GET my/agent`. It is skipped if its agent symbol differs from
  `SpaceTraders:AgentName`.
- A 401 whose message contains "reset_date does not match" sets the token-mismatch flags,
  publishes `TokenResetMismatchDetectedEvent` and tries the next candidate. Any other API error
  throws.
- Registration needs `SpaceTraders:AccountToken` and `AgentName`; the faction defaults to
  `COSMIC`. It refuses (and so stops the host) when an agent with the new agent's id is stored
  already: the server must have reset after its reset date was read, and the new agent would
  share the old one's rows. The next start reads the date again.
- On success it:
  - sets the agent data scope to the agent's id, which every later database query filters on
    (see [Agent scoping](#agent-scoping));
  - seeds the settings (D69): a setting the agent doesn't have yet starts with the value chosen for
    the next runs, else with its default; a setting that still follows its default gets the default
    as the running version has it (a `SettingChanged` journal line each); see
    [How settings work](#how-settings-work);
  - records the active token.
- Then it deletes the rows of every other agent, table by table, except their `runs`. A table
  that fails is logged and left for the next start.
- This only happens at startup. A reset during a run is noticed by the API client (see
  [Outbound API client](#8-outbound-api-client-spacetradersinfrastructurespacetradersapi)): the
  host stops, and after the restart this registers the new agent and deletes the old one's rows.
  Settings are stored per agent, so the new agent's settings are seeded afresh: with the values
  chosen for the next runs (`next_run_settings`, which belongs to no agent and outlives the old
  one), else with the defaults (D69). The old values also survive in the settings snapshot of the
  old agent's runs.

**Run lifecycle** (`RunLifecycleService`):
- Opens a run, or resumes the open one, with a name, a strategy label, a settings snapshot and
  starting credits. Starting credits come from `cached_agents`, which is still empty on a fresh
  database, because sync runs later.
- Changing a setting with a strategy prefix through `PUT /settings/{key}` closes the run and opens
  a new one.
- Scheduled runs are never created.

**Leader election:** lease `game-loop` in `leader_leases`, 30 s, renewed every 10 s. Only the tick
checks it. The lease is not released on shutdown.

**Startup sync** (`StartupSyncService`):
- **Fetches:** the agent, all ships, and for each system that has a ship, the system and its
  waypoints, with their traits and modifiers, when none are cached or any cached one lacks its
  traits (B34, fixed: until then no trait was ever stored, so nothing knew what an asteroid yields).
  Waypoints cached already keep when they were last observed, which scouting reads. It also fetches the market and the shipyard at waypoints where
  a ship is not in transit, when the cache has no prices or listings of them (B84, fixed: until then it
  fetched them all, which at 771 ships took 7.5 minutes and made 778 markets fresh at once, so the role
  board's first pass took 19 minutes), and the first page of contracts (20). It stores them the way the
  other paths do: shipyards with their prices, so a purchase can read them (B28, fixed), and
  contracts with their terms, so a restart doesn't blank the deliverables the contract plan works
  from (B31, fixed).
- **Updates** the game state of existing ship rows (nav, fuel, cargo, mounts and so on). It
  leaves their goal columns alone, so ships keep their goals across a restart. The ship event
  scheduler starts first in the chain, so an arrival due during the restart is handled while the
  ships' pages are fetched: a ship whose row was written after its page was asked for (`LastSyncedAt`)
  keeps where it is, its cooldown, fuel and cargo, which are newer than the page (B77).
- It has no error handling.

**Snapshots** (`GameStateSnapshots`, slice 2.15): a `startup_snapshots` row holds the game state as
the bot has cached it, as one JSON document: why it was taken (`Reason`), for a discovery what was new
and where (`Discoveries`), the agent, the ships with their goals, the contracts, and every system the
bot has a ship, market or shipyard in (the ships' systems first), with the system's cached waypoints
and every market and shipyard cached there, as last seen, each with when (`LastObservedAt`). A
shipyard lists its ship types, and the ships for sale (price, supply, frame, reactor, engine, modules,
mounts, crew) once one of our ships has been there; a market its imports, exports and exchange, and
its prices once a ship has been there. Until slice 2.15 a snapshot held only the market and shipyard
where a ship was, so the others were missing even though the cache had them. It calls no API (B35,
fixed). The cache holds less than the API returns for our own ships: no crew or mount details.
- **At startup** (`StartupSnapshotService`): one, `Reason` `Startup`, right after startup sync.
- **On a discovery** (`DiscoverySnapshotService`, every minute; asked on 2026-10-04, D73): when the
  cached shipyards list a ship type, or the cached markets a good (in their imports, exports, exchange
  or prices), that no snapshot of the run held yet, it takes one, `Reason` `Discovery`, which lists each
  new ship type and good with the shipyards or markets that list it, also in the row's `Discovered`
  column (`Ship types: SHIP_LIGHT_HAULER (X1-FJ91-A2). Goods: FAB_MATS (X1-FJ91-H59).`) and in a
  `Discovered` journal line. A type is new to the run, not to a place: a second shipyard selling a known
  type discovers nothing. It reads the cache rather than following its writers, so whatever stores a
  shipyard or market counts, and what was stored within the same minute shares one snapshot. One
  process serves one agent, so what the snapshots held is kept in memory, from the startup snapshot on;
  when that failed, from what the cache lists at the first look.
- Retention is unchanged: the agent's first snapshot and the 10 newest, whatever the reason (D73).

**Startup recovery** (`StartupRecoveryService`): skipped when `Automation.Enabled` is false. With
the contract plan on, it first releases every ship on the contract that isn't in flight, so the
first tick reconsiders it (D26, see
[Contract](#contract-contractplanservice-plus-step-2-of-the-step-round)). Then, for each cached ship:

| Ship state | Recovery action |
|---|---|
| Arrival time passed, still marked in transit | Publish `ShipInTransitEvent`, then run one goal step. The arrival dead-reckoning that `GetAllAsync` applies puts such a ship in orbit at its destination, so in practice it takes the last row |
| Still in transit | Publish `ShipInTransitEvent` only |
| Docked or in orbit | Run one goal step. The ship keeps the arrival time of its last route, which startup sync stores, but it isn't in transit, so it gets no `ShipInTransitEvent` (B38, fixed: until then every ship that had ever flown, and a new agent's ships, got one on every start, which wrote an "in transit" activity row) |

It doesn't reschedule arrivals. Pending arrivals survive a restart only through
`scheduled_ship_events`. Before the ships' steps it tells the name book the fleet (slice 2.14), so their
lines carry the ships' names from the start.

---

## 2. The tick and the step round (`GameLoopService`)

- Two loops side by side, on the leader only (slice 6.62, D147, asked on 2026-11-11: "can we maybe make it asynchronous?").
  Each starts its next round 5 s after its last one ends. Before 6.62 one loop ran the plans, then the ships' steps, so
  while the route work took minutes (B88) a ship stepped once in 10 to 30 minutes and `ShipStuck` fired for ships that
  were only waiting.
- Each tick, the plan loop's round: `EnsureBootstrappedAsync` for each plan that is switched on, in this order: Scout,
  Explore, Roles (the role board), Contract, ProbeDeployment, Survey, Mining, Siphon, Construction, Trading and SpareTime.
  Every tick, a paused one too, is recorded in `GameTicks` (B79); a step round is no tick.
- Each step round, the step loop's:
  1. One goal step for every cached ship (`ShipGoalExecutorService.ExecuteAsync`) but the gatherers: a ship whose goal is
     the mining, siphon or survey plan's steps in step 4 (slice 6.41, D125).
  2. If the contract plan is switched on, for every active `Contract` assignment:
     `FulfillContractDeliveryCommand` once the ship holds a whole trip (what the contract still
     needs, at most a full hold; with nothing left to deliver, that command fulfils the contract),
     otherwise `MineResourceVolumeCommand` (B8, fixed), with the best survey for the contract's ore
     when there is one (slice 6.4). Every miner on the contract has such an assignment (D23).
  3. Refresh one market where a ship is, when one is due (the market watch, below): after the
     other ships, because a refresh is a read, which can go later without loss, while moves and
     trades can't (D19).
  4. One goal step for each gatherer (D125): mining "only gives a tiny amount of the total profits", so the rest of the round
     doesn't wait for it. A gatherer's step, here or after an arrival, is held back while fewer than half the burst of the
     rate limit is left (`GatheringHold`, read from `RequestBudget` through `IRequestPressure`); the next round tries again.
     `ShipStuck` starts a held ship's clock no earlier than its last hold.
  5. Publish `ApiUnavailableEvent` or `ApiAvailableEvent` when availability changed, and log
     it (`ApiUnavailable`, `ApiAvailable`). Nothing handles the events.

  With `Automation.Enabled` off, or while API calls are paused after a 502, the tick bootstraps no plan and the step round
  skips steps 1 to 4. Lines logged during a tick carry its number (`Tick`); during a step round, the round's (`Round`).
- **A plan and a ship's step never write the ship's goal at once** (D147). Every write of a ship's goal
  (`StepGuardedShipGoalRepository`, around the stored `ShipGoalRepository`) waits until no step of the ship runs, and the
  ship's step skips a round while the write holds the ship (`IShipGoalStepGuard`, B46, which kept the tick's step and an
  arrival's apart before). A step writes its own ship's goal without waiting for itself: who holds a ship is kept per call
  chain. A write that waits more than 2 minutes is made anyway and logged as a Warning: that step is stuck. The explore
  plan's orbit and scan act on a ship themselves, so they too wait for a pass in which no step of the ship runs. A plan
  still decides on what it read at the start of its pass: a ship may have moved on meanwhile, as an arrival's step always
  could.
- Each plan bootstrap, each ship's goal step, each contract assignment and the market watch runs
  in its own DI scope and try/catch. A failure is logged at Error with the plan or the ship, and the rest of the
  tick or round carries on. Its own scope means a step can't leave a broken DbContext to the steps after
  it.
- A failure outside those steps (reading the switches, listing the ships or assignments) ends
  the tick or round; the next one starts 5 s later.

### Market watch (`MarketWatchService`)

Asked for in slice 6.5: any market that has one of our ships at its waypoint refreshes once every
`Market.RefreshMinutes` (5; 0 switches it off).

- The API shows a market's prices only while a ship of ours is there, so the watch fetches only those
  markets: each waypoint with a market where a ship is docked or in orbit, once however many ships
  are there.
- A market is due once that many minutes have passed since its prices were last seen, by the watch,
  by an arrival or after a trade there (D25), so a ship that has just arrived or traded adds no call.
- Each refresh goes through `MarketRefresher`, which the trade and mining executors use too: after
  each purchase and sale they fetch the market again while the ship is still docked there (D25).
- One market a step round, the one that has waited longest (D19): at twelve rounds a minute, 25 markets in about two
  minutes, and the watch never holds the next round up with a run of reads. A market the
  watch asked for waits an interval even when the answer failed or had no prices, so it can't stay
  the most overdue (`MarketWatchAttempts`, in memory).
- Each refresh stores the market and publishes `MarketDataRefreshedEvent`, as an arrival does, so the
  price history records it. An answer without prices (no ship there after all) is not stored: it
  would wipe the cached prices. The arrival and startup sync keep to that too (B62).
- A market cached without prices counts as never seen (B62): `GetLastObservedAtAsync` answers none for
  it, so the watch fetches it as soon as one of our ships is there, and the probe plan sends a probe
  there first.
- An arrival and the watch can fetch one market at the same moment: the watch counts a ship as there
  once its arrival time has passed, while the arrival may still be fetching, and a market never
  fetched is due at once. Both store their answer in the market's one row, and the later one wins
  (B61).
- A market that fails is logged at Warning and tried again an interval later. Otherwise the watch
  logs at Debug.
- A probe parked at a market keeps it current. The probe plan (slice 6.3) parks one at every market
  once there are enough; until then its probes roam, and with the plan off only the starting probe
  and wherever the other ships are keep markets current.

---

## 3. Plans

All plan state is JSON in `plan_states`, one row per plan type.

Each plan has a switch, `Automation.Plan.{Plan}.Enabled` (`AutomationSwitches`). Per D9 only
Scout and Contract are on by default; the survey plan (slice 6.4), the siphon plan (slice 6.7), the
spare-time plan (slice 6.8), the role board (slice 6.9), the explore plan (slice 6.11) and the construction plan
(slice 6.6) are off too until switched on. A plan that is switched off:
- isn't bootstrapped, so it doesn't buy anything;
- doesn't move its ships: `ShipGoalExecutorService` skips the goals it gives (scout, jump and explore-system, probe,
  survey and the survey ship's move, D54, mine-and-sell, siphon-and-sell, construction, trade, gather-and-sell). They
  resume when it is switched back on; the explore plan's command ship keeps its explore assignment meanwhile, so no other
  plan takes it (switched off away from home, it stays where it is);
- for the contract plan: the step round's contract work (step 2) is skipped too;
- for the role board, which gives no goals: the plans give work by the fixed rules below, whatever roles its
  state still holds.

The plans are bootstrapped in the order of the table, so a plan higher up claims the ships it wants
first. Ships are bought in an order of their own, whichever plan buys them (slice 6.10b, D43): see
[The order ships are bought in](#the-order-ships-are-bought-in-purchaseorder-slice-610b). Which plan a ship works for follows from what it can do (`FleetRoles`, slice 6.4): with the
survey plan on, a ship that can survey surveys, and only that (D20), unless the spare-time plan is on
too: then the command ship, with nothing to survey, trades (D34), and with no trade either mines or
siphons in its spare time (slice 6.8); a ship that can mine mines (the contract first, D23, then the
mining plan's trips); a ship that can siphon, and can neither mine nor survey, siphons (slice 6.7);
trading takes what the others leave free, and the spare-time plan what trading leaves. With the construction
plan on (slice 6.6), every ship that can build builds the home system's jump gate while it needs materials (D93),
and trades when it has no load it may buy. With the role
board on (slice 6.9), which plan a ship works for follows from the role the board gives it instead, by what
it and the other ships can do and what each role would earn: see
[Role board](#role-board-roleplanservice-slice-69).

| Plan | Purpose | Ships it uses | Statuses | Buys |
|---|---|---|---|---|
| Scout | Visit every marketplace in the starting system once | The one ship with fuel | Active → Completed | Nothing |
| Explore | Jump through active gates to every system not explored yet, scout each one's markets and shipyards once, and come home (slice 6.11, D59–D63) | The command ship, once its trip ends | What it knows of each system and gate; the command ship Waiting, Exploring, Returning or Done | `SHIP_EXPLORER` (slice 6.30, D98, D102), which the command ship fetches unless a probe of ours answers the purchase's call (slice 6.32, D108); each jump buys one ANTIMATTER |
| Roles | Give every ship the role that earns the fleet most per hour: surveys first, the contract next, a drone per scarce mineral and area, the rest by an assignment (slice 6.9, D38–D42, D48, D53) | Every ship but the probes; it gives no goals: the plans below read the roles | Each ship's role, why, and what each role it could take would earn it | Nothing; the drones the mining and siphon plans buy beyond one per scarce mineral and area must be worth their role |
| Contract | Fulfil one mineral contract | Every free miner (D23) | PendingBudget, Active, DeferredUnsupported, Completed | One `SHIP_ORE_HOUND` where a shipyard at home sells one, else a `SHIP_MINING_DRONE` (slice 6.39, D120), never at SCARCE (D121), first in the order (D43) |
| ProbeDeployment | A probe at every market of the HQ system; until then the probes roam between markets, a market never seen first, then the one that promises most, its predicted prices' best route times the doubt (slice 6.47, D134) plus `Prediction.ProbeFlowSharePercent` of what other agents trade there an hour (slice 6.48, D135), then the stalest nearby (slice 6.3, D29); a purchase where none of our ships is fetches a probe (D30); a probe parks at each shipyard first, those that sell explorers first of all (slice 6.32, D109, D110) | Probes, and the interceptors bought in their place (slice 6.38, D119) | Markets with their probe, the next probe's ship, price and shipyard, open calls | `SHIP_INTERCEPTOR` wherever a shipyard it buys from sells one, else `SHIP_PROBE` (D119), never at SCARCE (D121), while there are fewer probes than markets, after the cargo ships of the list (D43) and the cargo ship on the clock (D116) |
| Survey | Survey the contract's ore, else ores the markets buy (slice 6.4) | Ships that can survey (D20), but the ore hounds, which survey only for their own trips (D120) | Targets, best first | A `SHIP_SURVEYOR` for each system with mining drones that need surveys (no ore hound with a surveyor), with the role board on (D47); then one more for each further area with such drones, after the drones per scarce mineral (D55) |
| Mining | Mine surveyed ores, else ores in low supply, and sell them (slice 6.4), never for a market that has the ore ABUNDANT; a drone shares a pair rather than trade, until every ore is ABUNDANT (D77); a drone bought for the jump gate's smelters mines only its ore for them while the gate needs a material made from it (D92) | Free miners | Low-supply openings (Pending/Assigned), the gate's miners | `SHIP_ORE_HOUND` where a shipyard of the system sells one, else `SHIP_MINING_DRONE` (slice 6.39, D120), never at SCARCE (D121): one per scarce ore and area (D48, D53); while the gate needs materials, one per ore its smelters have below HIGH every `Mining.GateMinerIntervalMinutes` (D92); then in turn with the cargo ships (D43); up to `Mining.MaxDrones` at home; abroad, last of all, one per ore a system's fresh markets are short of, with no cap (slice 6.40, D122) |
| Siphon | Siphon gases in low supply at gas giants, keep every gas, and sell them (slice 6.7), never for a market that has the gas ABUNDANT; a drone shares a pair rather than trade, until every gas is ABUNDANT (D77) | Free siphoners: a gas siphon, a hold and a tank, nothing to mine or survey with | Low-supply openings (Pending/Assigned) | `SHIP_SIPHON_DRONE`: one per scarce gas and area (D48, D53), then in turn with the cargo ships (D43); up to `Siphon.MaxDrones` (D32) |
| Construction | Build the home system's jump gate: buy its materials a full hold at a time and supply them (slice 6.6, D64–D68) | The ships with the construction role: every ship that isn't a drone or the surveyor, or the largest holds up to `Construction.Ships` (D65, D93); any free ship that holds what the gate needs | The gate's materials (required, fulfilled, on their way), the builders, why no load was bought | No ship: the gate's next load of materials, after the cargo ships in the order (D64), above the credit reserve |
| Trading | Carry goods between markets for the most an hour after fuel and antimatter (D95), across the systems within the trade reach (slice 6.29, D96) | Ships with a cargo hold and a fuel tank that the plans above leave free | Held and open routes (Assigned/Pending) | Cargo ships, `Trade.ShipPurchases` (D21), then the largest hold a shipyard within the trade reach lists, not SCARCE there, in turn with the drones (D43, slice 6.33, D112), and before the probes once `Trade.ShipPurchaseIntervalMinutes` have passed since the last (slice 6.34, D116) |
| SpareTime | Keep the command ship busy when it has nothing to survey or trade: mine or siphon whatever sells at the nearest place it can, and sell it (slice 6.8, D34–D37) | Surveyors with a mining laser or a gas siphon, a hold and a tank (the command ship), while the survey plan is on | Each such ship and what it does (Gathering, Selling, Busy, Waiting) | Nothing |

### Scout (`ScoutAllMarketplacesPlanService`)

1. **Picks** the single ship with fuel capacity and fuel above zero. It throws if there are zero
   or several, which stops the tick (B14).
2. **Targets** the cached waypoints with a market in that ship's system.
3. **Routes** by nearest neighbour, starting at the ship's waypoint if it is a market, otherwise
   at the alphabetically first market.
4. **For each stop** it writes a `Scout` assignment and a `ScoutWaypointGoal`. The plan advances
   when the ship is docked at the stop, once: the tick and an arrival can both run the ship's goal
   step as it docks, and only a visit of the plan's current stop moves the plan on (B45, fixed).
   Advancing writes the plan before the assignment.
5. **On every tick** while the plan is active, it re-creates the current stop's assignment and goal
   if the ship has no open assignment for it, as after a restart. It reads the assignment before
   the plan, so an advance under way never looks like a missing assignment (B45).
6. **After the last stop** the plan is Completed and the ship's goal is cleared, so the ship is
   free for other work (B10, fixed). A scout goal that outlived its plan (a database from before
   the fix) is cleared on its next step.

Markets are not scouted again. Other systems are the explore plan's (below).

### Explore (`ExplorePlanService`, slices 6.11, 6.30, 6.31 and 6.32)

Asked on 2026-10-04: "if an active jump gate goes to a system that isn't explored yet, the COMMAND ship should go through
that jump gate. If there are markets or shipyard there, the COMMAND ship should scout them, as it initially does for the
home system, recursively." On by default (`Automation.Plan.Explore.Enabled`, D69); your decisions are D59–D63, for the
explorers and charting (slice 6.30) D98, D99, D102 and D103, for warping (slice 6.31) D100, D101 and D104–D107, for
who fetches an explorer (slice 6.32) D108, and for every explorer before the probes and the rings it explores in (slice
6.33) D113 and D114.

- **What it knows** (`ExplorePlanState`, `plan_states` row `Explore`): every system it has seen, with its gate's waypoint,
  whether the gate is built (`Active`), still `UnderConstruction`, `None` or `Unknown`, the gates it connects to (asked
  for each explored system, `GET …/jump-gate`), when the API last refused a jump there, and when it was explored. Home
  counts as explored (the scout plan's). It learns one thing a pass (D19): home's gate (fresh from the API: the cache
  keeps what startup sync saw when the agent started), then each explored system's connections, then each connected
  gate (`GET …/waypoints/{gate}`); a gate under construction, or a jump the API refused, is looked at again hourly, a look
  that failed after 5 minutes. A system an exploring ship has just jumped into has its system and all its waypoints
  fetched at once (`cached_systems`, `cached_waypoints`), as startup sync stores them. The state also lists each explorer
  with what the plan does with it, the systems left to explore, the explorers wanted, and where the next one's purchase
  stands (`Purchase`). With an explorer that has a warp drive (slice 6.31), it fetches the same way the system and waypoints
  of one system a pass that only a warp reaches (`ExploreAtlas.WarpLooks`: behind a gate under construction, or found by a
  scan), the nearest to the explored systems and the explorers first: one never asked for after the gates and connections
  never looked at, but before the looks due again (B78: the explorers wait for it, and with two dozen gates under
  construction the hourly looks never ran out); one whose fetch failed after those. The systems a scan found within its
  warps join its systems, and it records the systems scanned from (`ScannedAt`).
- **Who explores:** the explorers (`SHIP_EXPLORER`, cached as `EXPLORER` after startup sync; `FleetRoles.IsExplorer`), or
  the command ship (cached type `COMMAND`) while there is none. The plan takes a ship when it is free (its trip has ended,
  D61: no goal, no assignment, not in transit) and a system is left for it, with an `Explore` assignment, so no other plan
  takes it. It bootstraps before the role board and every plan after it. While the scout plan or the contract has the
  command ship, it waits. Once there is an explorer, the command ship finishes its step, jumps home and is released there
  (D60, D98), unless it fetches the next explorer (below).
- **How many explorers** (D102): one for every `Explore.SystemsPerExplorer` (10) systems left, or part of that, at most
  `Explore.MaxExplorers` (5; 0 for no cap); `Explore.SystemsPerExplorer` 0 buys none. The systems left are those it
  knows, hasn't explored and reaches from home through built gates (`ExploreAtlas.SystemsLeft`): one behind a gate under
  construction counts once the gate is built. They are bought at the cheapest shipyard the gates reach that sells one
  (X1-GT9-AE7B in the reset of 2026-10-04) and doesn't have it SCARCE (slice 6.37, D121; with every one SCARCE, none is
  needed: `ShipyardsScarce`), each at `PurchaseTier.Explorer`, before the probes beyond home: the first since slice
  6.30 (D98), the rest since slice 6.33 (D113: "I'd like Explorers (order 10) to go in front of probes (order 8)"; until
  then they stood after the drones and cargo ships that take turns, see [the order ships are bought
  in](#the-order-ships-are-bought-in-purchaseorder-slice-610b)). The API sells a ship only where one of ours is (D30). A
  probe of ours in the shipyard's system, or on its way there (as the probe plan counts it, `ProbePlanner.Whereabouts`:
  one that only passes through counts for where it goes), answers the purchase's call while the probe plan is on
  (`WaitingForAShipThere`); with none, the command ship fetches the explorer, the first and every further one (slice
  6.32, D108; `CommandShipFetchesIt`, then `FetchingExplorer`: a `MoveToWaypointGoal` to the shipyard, through the
  gates). It is sent once nothing comes before the explorer in the order and the credits allow it, and taken once its
  trip ends (D61); once on its way it stays with the purchase, waiting at the shipyard while the credits are saved up or
  the order holds the explorer back; once it is bought, it comes home and is released (D60). The probes park at the
  shipyards that sell explorers first (see the probe plan), but since every explorer comes before the probes (D113), a
  further one can be due before such a shipyard has its probe: then the command ship fetches it. A further explorer
  counts in the order even while none of our ships is in the shipyard's system: the command ship can meet it.
- **Where it goes** (`ExploreAtlas`): a system not explored yet that no other exploring ship has taken, in rings around
  home `Explore.RingWidth` jumps wide (5; `ExploreAtlas.Ring`): 1 to 5 jumps from home first, then 6 to 10, then 11 to
  15, and so on (slice 6.33, D114: "I'd like exploring done in concentric circles based on trade distance"; D103 put the
  first ring first and took the rest as one). The rings were as wide as the trade reach (`Trade.MaxHaulDistance`) until
  slice 6.35 (D117: "Make a separate ring width setting defaulting to 5"), when a reach of 9999 had made one ring of every
  system. Within a ring the nearest by jumps through built gates (a jump needs the gates at both ends built), then by
  symbol; no limit (D59). The jumps are those the systems dashboard shows (`ExploreAtlas.JumpsFromHome`). While a look
  that could change the choice is still to come, it waits a pass; a free explorer, such as one just bought or back from a
  trade, is taken meanwhile (journal `PlanStarted`, "waits in …"), so the trading plan doesn't send it off while systems
  are left (B76).
  With nothing left the command ship jumps home (D60), and at home its assignment ends: the other plans give it work
  again; away with no built way home, it waits (`no_way_home`, journaled once, Warning). An explorer with nothing left
  is released where it is and trades from there (D102): trading is its only role (`FleetRoles.PotentialRoles`), never a
  siphon drone's or a builder's, though it carries a gas siphon. The plan takes it back once its trip ends and a system
  turns up.
- **An explorer with a warp drive** (slice 6.31, `ExploreAtlas.NextByWays`; its cached modules list one,
  `Warps.HasDrive`) goes the fastest way, through the gates or by warps (`SystemWays`, D101), and so also to the systems
  the gates don't reach. It takes the rings in turn as above (D103, D114), and within a ring the nearest by the seconds
  its way takes, by jumps or warps (D106). A system only a warp reaches lies in the ring of its gate (D114, "Ring of
  their gate": behind a gate under construction it counts one jump more than the system whose gate leads there); one
  found by a scan, with no gate known, after every ring. It waits a pass while the waypoints of a system only a warp
  reaches, within a warp of an explored system, are still to fetch: until then nobody knows where it could refuel there.
  With nothing left within its ways it scans first (below); then, in a system the gates don't reach from home, it goes
  back to the nearest one they do (`Rejoin`, status `Returning`), and is released there. Systems only a warp reaches
  don't count among the systems left (D107).
- **The ways** (`SystemWays` on a `WayChart`: the gates, `cached_systems`' positions and the cached waypoints): Dijkstra over
  the systems, and where the ship is in each, by the seconds as the API reckons them. A jump takes no time, after a flight to
  the gate and the cooldown of the jump before it (17 seconds plus 0.311 a unit of the systems' distance). A warp
  (`Warps`, the research note of 2026-10-06) goes from anywhere in the system, within the drive's range (2,000 for Warp
  Drive I), and burns a flight's fuel on the systems' distance: the distance in CRUISE, twice it in BURN; it takes
  round(round(distance) × 50 / speed + 15) seconds in CRUISE, 25 instead of 50 in BURN. BURN where the fuel pays for it,
  CRUISE otherwise, never a drift (D104). Fuel-safe (D100): a warp lands at a market (every market seen sells FUEL) or a
  fuel station, the one nearest the system's gate, or, into a system with nowhere to refuel, keeps the fuel to warp back
  and goes no further. The tank fills where the ship leaves a market; short of fuel elsewhere, it flies to its system's
  nearest market first. A system the API refused a warp into gets none for an hour (`WarpRefusals`).
- **A jump** (`JumpGoal`): fly to the system's gate, fill the tank when docked at a gate that sells fuel, orbit, and jump
  (`POST my/ships/{ship}/jump` with the destination gate's `waypointSymbol`), once the cooldown is over. Each jump buys one
  ANTIMATTER at the gate's market, booked as `AntimatterPurchase`. The plan gives a jump only while the credits after the
  antimatter (its last price at that gate) stay at or above `FleetExpansion.MinCreditReserve` (60,000, D63); until then it
  holds the jump (`waiting_for_credits`, journaled once): a free ship keeps its other work, an exploring one waits where it
  is. A jump the API refuses (a client error, `JumpRefusedException`) blocks the goal with `jump_refused`; the plan then
  leaves that gate alone for an hour and chooses again. The jump itself is every flight's between systems (`GoalJumps`,
  slice 6.28): the probes jump the same way, and a refused jump is recorded for every way (`JumpRefusals`), so no ship is
  sent through that gate for the hour either.
- **A warp** (`WarpGoal`, slice 6.31; `GoalWarps`, which every flight between systems of a ship with a warp drive shares):
  docked at a market it refuels and orbits, in orbit at one it docks first where a full tank would warp where this one
  can't, or in BURN; short of fuel elsewhere it flies to its system's nearest market. Then it sets the flight mode, warps
  (`IWarpSubCommand`: `POST my/ships/{ship}/warp` with the destination's `waypointSymbol`), caches the nav and the fuel, and
  schedules the arrival for the goal, which ends in the destination's system. It is journalled (`Warped`) with the fuel and
  the seconds it took against those `Warps` reckons, and a warning when they differ (D100, "then measure"). A BURN warp the
  API refuses for its fuel goes in CRUISE; any other refusal (`WarpRefusedException`) blocks the goal with `warp_refused`,
  the plan chooses again, and no warp goes to that system for an hour.
- **Scanning** (slice 6.31, D105: "Scan when none left"): with nothing left within its ways, an explorer with a warp drive
  and a sensor array scans from where it is (`POST my/ships/{ship}/scan/systems`), once a system, after its cooldown, and
  the plan keeps it meanwhile. The API scans only from orbit: a docked explorer, as a trade leaves it (D102), goes into orbit
  first (`IOrbitSubCommand`, B75). Every system found is cached with its position (`cached_systems`); those within its warps
  (the tank or the drive's range, the less) join the plan's systems (journal `SystemsScanned`). A scan that fails is tried
  again after 5 minutes.
- **Scouting a system** (`ExploreSystemGoal`): its markets and shipyards with nothing cached yet, and its uncharted
  waypoints of a type that can hold a market or shipyard, every type but ASTEROID and GAS_GIANT (`Charting`, D99); an
  uncharted gate first, then the nearest from where the ship is, each visited once, "as it initially does for the home
  system". At an uncharted stop the ship charts it first (`POST my/ships/{ship}/chart`): the chart shows its traits, which
  the cache keeps, and pays a one-off reward by their rarity, which the API gives only as the credits after it; the reward
  booked is those less the credits cached before (`WaypointChartedEvent`, ledger `ChartReward`, journal `Charted`). A chart
  that fails (another agent charted it meanwhile) fetches the waypoint instead. Then the arrival stores the market and the
  shipyard, and a stop it didn't store (the gate it jumped to, a market a chart showed) is fetched there. A system with
  none of those is explored as soon as the ship is there. When the goal ends the system is explored (`SystemExplored`),
  whatever a fetch that failed missed, so the ship doesn't go back for it.
- **Business stays home** (D60, `BusinessSystems`): the plans do business in the headquarters' system alone (slice 6.28;
  it used to be every system where a ship that doesn't explore is, which a probe abroad would have made a place to buy
  drones in). The mining, siphon and trading plans buy ships only there, the contract plan looks for its drone's shipyard
  only there, and the mining, siphon and survey plans plan no work in a system because an exploring ship is in it. Only
  the trading plan's traders cross systems (slice 6.29, D96), an explorer between explorations among them: see
  [Trading](#trading-tradingautomationservice-slice-65). Since slice 6.40 (D122) the mining plan also buys miners abroad,
  last in the order, and a mining drone abroad mines in its system: see [Mining](#mining-miningautomationservice-slice-64).
- **What it costs:** API reads while it learns (one a pass, a few at each new system: about 85 waypoints are five pages),
  a chart at each stop that needs one, the jumps' antimatter, a warp's fuel, a scan a system, the explorers (about 700,000
  each), and the exploring ships' time. The cache grows by a system's waypoints, markets and shipyards for each system explored; an agent reset clears it.
- **Metrics:** `spacetraders_explore_systems_left` and `spacetraders_explore_explorers_wanted`, as the last pass counted
  them; a chart's reward counts in `spacetraders_credits_earned_total{source="ChartReward"}`.

### Role board (`RolePlanService`, slice 6.9)

Asked for on 2026-10-02: "Each ship should have a set of potential roles. … A ship should occasionally
consider whether it's role is still the best thing it can do. This is not only based on it's own potential
roles but also of other ships." Off by default (`Automation.Plan.Roles.Enabled`); your decisions are
D38–D42. Bootstrapped after the scout plan and before the plans whose ships it gives roles, it gives no
goals: it decides which plan each ship works for, and the plans read that (`FleetRoleBoard`).

- **Potential roles** (`FleetRoles.PotentialRoles`), by what a ship carries: survey with a surveyor mount
  (or a bought `SHIP_SURVEYOR`), unless it is an ore hound, which surveys only for its own trips (slice 6.39, D120);
  mine with a mining laser, a hold and a tank; siphon with a gas siphon, a hold and a tank; trade with a hold and a tank; construct (build the jump
  gate, slice 6.6) with a hold and a tank, unless it is a drone (`FleetRoles.CanConstruct`). A probe has none:
  the probe plan flies it. A role counts only while its plan is on; mining also while the contract wants ore,
  and constructing only in a system whose jump gate needs materials, as the construction cache has it: the
  home system (D68). A ship outside the systems the plans do business in, or on a trade trip that sells there, can only
  trade (slice 6.29, D96, `RoleSettings.Available`): the other plans work at home, and a new role takes effect where the
  trip ends. A mining drone or an ore hound abroad can also mine, while the mining plan is on (slice 6.40, D122: mining
  abroad "should never be in the way of trading", so no ship that could trade instead is given it). A ship's trade estimates are the routes the trading plan would give it as a trader, across the systems within
  the trade reach; a drone's, in its own system, as it trades only there.
- **Who takes which role** (`RolePlanner`, no I/O), in order:
  1. a ship with one role takes it (`only_role`): a hauler trades, a survey ship surveys;
  2. surveys come first (D38): in a system with a ship that can only survey, that ship surveys and no
     other does. Otherwise, while another ship there can mine that needs surveys (surveys are for miners; an ore hound
     surveys for itself, D120), the ship that can survey with the least to lose surveys (`survey_first`): the one whose best other trip earns least per
     hour. The ship that surveys now keeps it unless another would lose less by more than the head start.
     In X1-DC53 that is the command ship, the only ship that can survey, once a drone can mine;
  3. while the contract plan is on and its contract still wants ore (D40, D23 kept), every other ship that
     can mine mines for it (`contract`);
  4. one drone per SCARCE or LIMITED mineral and area keeps gathering it (`coverage`, slice 6.10b, D48, D53): for
     every ore a mining drone, and every gas a siphon drone, could serve a market short of
     (`MiningPlanner.ScarceOres`, `SiphonPlanner.ScarceGases`), in each area, the markets short of it that the
     drones fly between in CRUISE (`MiningPlanner.Areas`, with the smallest tank among the drones of the kind;
     in X1-DC53 the middle and B7), the drone whose trip covers it, else one that has the role, else the one
     whose best trip in another role earns least; the minerals the fewest drones could serve first. A ship
     that can survey is no drone, but an ore hound (D120). Without that, a drone that earns more trading would leave its mineral,
     and the plan would buy the next, as one drone per scarce mineral and area is bought whatever trading
     pays;
  5. every other drone gathers too (`gathers_first`, D58): "Mining drones should be mining drones first, and
     traders second, and they should not leave gaps when trading in a way that results in endless drones being
     bought." A drone (it can mine or siphon, and trade, and nothing else: no surveyor, but the ore hound's, which surveys
     only for its own trips, D120) takes its gathering role
     whatever trading would pay, and trades only when its plan has no trip for it: since D77, once nothing it can
     gather is below ABUNDANT, as it shares a pair before that (see [Mining](#mining-miningautomationservice-slice-64)).
     Moved to trading for profit, drones left the ores they had mined short, and the plans bought drones for them (on
     2026-10-03 the board moved SPECTER-3 between mining and trading three times in 30 minutes);
  6. while the home system's jump gate needs materials, every ship left there that can construct builds it
     (`construction`, slice 6.6, D65, D93), or the largest holds, as many as `Construction.Ships` when that is
     above 0 (the default, 0, sets no limit): supplying pays nothing, so no estimate could choose it, and finishing
     the gate comes first. Drones and the ship that surveys are decided by then. With a limit, a light hauler (80)
     builds before a light shuttle (40); of two equal holds the one that builds now keeps it, else the one that can
     do least else (the shuttle before the command ship). The construction plan gives the builders work (see
     [Construction](#construction-constructionplanservice-slice-66)), and the trading plan when that has nothing
     it may buy. A ship whose one role is constructing and isn't chosen gets `None`;
  7. the rest share the work for the most credits per hour across the fleet (`most_profitable`): each ship
     takes one trip or none, no two the same good bought at the same market (D18, D80, B67) or the same mining or
     siphon opening, by the
     assignment that earns most in total (the Hungarian method, `Assignment`). A ship's current role counts
     `Roles.HeadStartPercent` (20) more (D41), so close calls don't flip back and forth. A ship left
     without a trip keeps its role (`no_work`), or takes its first role but surveying and constructing.

  A ship with no role whose plan is on gets `None` (`no_role`), and no plan gives it work.
- **What a role earns** (`RoleEstimator`): the trips its plan would offer the ship, the best 20 per role (one per job,
  its best), each valued per hour:
  - trade: every lucrative route from where the ship is, or is going, that the trading plan could give it, its profit
    after fuel, as the trading plan reckons it (D14): none another ship's trip holds, nor of a good another trip is on
    its way to buy at that market (D80), and the routes of one good from one market are one job (B67: on 2026-10-05 the
    board credited SPECTER-1 and SPECTER-2B each with MEDICINE bought at D48 while SPECTER-2A took it). No trade trip
    counts for more an hour than the trade trips that ended in the last two hours made per hour of their time
    (`TradeEarnings`, D87, asked on 2026-10-05, "Cap at realized", when the board put SPECTER-1's trading at 0.14 to
    1.77 million an hour, one trip's profit over its flights, while its trades made about 83,000): such a trip says
    "at most what trading earned lately (D87)". In memory: after a start nothing caps it until a trade trip ends;
  - mine: every mining target (D28's; none for a market that has the ore ABUNDANT, D77), a full hold of the
    target ore, filled at the ship's rate times the ore's share of the extractions (its survey's deposits, or one
    of the asteroid's ores without one), less the fuel there and on to the market;
  - siphon: every siphon target (none for a market that has the gas ABUNDANT, D77), a full hold of the gases a
    market buys (a trip keeps them all, D33): the trip's own gas at the market it sells it to, each other gas where
    it counts most among the markets the ship can carry it to from the gas giant, less the fuel;
  - each with the production chains' share (D39, `ChainValues`): a good sold to a market that makes a
    pricier good from it (it imports the good and exports something made from it, by the game's production
    chains, as D15 reads them) counts `Roles.ChainValueSharePercent` (50) of the price difference, and that
    share again of the next step, at the market in the system that makes the most of the pricier good in
    turn (iron ore → iron → machinery). A step counts fully while its market is SCARCE of the input, three
    quarters at LIMITED, half at MODERATE, a quarter at HIGH, and not at all at ABUNDANT. A market that only
    exchanges the good adds nothing. The share counts at most what the trip earns on a unit (D49,
    `ChainValues.PerUnitAtMost`): a mined or siphoned unit's price at its market, a traded unit's margin; so
    feeding a factory at most doubles a trip. Each step's price difference counts for every unit of input,
    while nobody knows how many units of input make one of output, or how fast: uncapped, the second step
    (PLASTICS → EQUIPMENT, ~3,200) valued a siphon drone at ~274,000 credits an hour that earned 7–10k. Only
    the comparison of roles reads it: within a role the plans still choose by D15 and D28;
  - a trip's time is its flights in CRUISE as the API reckons them (15 seconds plus the distance times 25
    over the engine's speed, 9 for an engine not cached yet), 10 seconds a landing, and for mining and
    siphoning the cooldowns to fill the hold, with half a tick after each. A mining or siphon trip to a market
    out of the ship's CRUISE reach (slice 6.10c, D45) adds its drift there, ten times as long (the distance
    times 250 over the speed), and the unit of fuel bought back where it lands: about 2.5 hours from the middle
    of X1-DC53 to B7 for a drone, so such a trip rarely wins on its own per hour; the drone kept for a far
    scarce mineral (`coverage`, above, one per area) takes it whatever it earns. The flight itself takes the
    fastest way (slice 6.19, D84), which often cruises part of it, so the estimate errs long.

  Surveying and constructing have no estimate: they come first.
- **Rates** (`GatheringRates`, in memory): each extraction (for the contract, the mining plan or in spare
  time) and each siphon records its yield and cooldown. A ship's rate is the average of its last 10, else
  of the other ships' of the kind, else 3 units every 70 seconds. The state keeps each ship's rate, which
  the first evaluation after a restart takes back.
- **When** it weighs the roles again (`RoleBoardMemory`, in memory): at the first pass after a start; every
  `Roles.ReconsiderMinutes` (10, D41); at once when a ship joins the fleet, a plan is switched on or off, the
  contract starts or stops wanting ore, or the home gate starts or stops needing materials (slice 6.6, so a
  complete gate frees its builder at once); and at once, at most once a minute, when a ship with a choice of
  roles has had no work for a minute, but for a ship that surveys, which waits for surveys by design.
  Otherwise a pass reads the ships and their goals, and stops.
- **A new role takes effect when the ship's trip ends:** the plans give work only to free ships. A ship
  bought since the last evaluation has no role yet: the next pass, a tick later, gives it one.
- **With the board on, the plans give work by role** (see
  [Which ships a plan considers free](#which-ships-a-plan-considers-free)):
  - the survey plan to the ships with the survey role; with the spare-time plan on too, such a ship trades
    or gathers when it has nothing to survey (D34);
  - the contract plan to every ship that can mine but those that survey, whatever its role, so the contract
    never waits for the next evaluation (D40);
  - the mining plan to the ships with the mining role, the siphon plan to those with the siphon role; each
    trades when its plan has no trip for it, as before;
  - the construction plan to the ships with the construction role (slice 6.6);
  - the mining plan's collecting rounds to the ships with the collecting role (slice 6.18, D83): a shuttle the mining
    plan designated for a collection point has that role (reason `collection`) once one of the point's drones is parked
    at the asteroid, whatever else it could do, and does nothing else; until then it is a cargo ship like any other, and
    trades (D86). Like a surveyor, a collector without work waits by design: it doesn't make the board weigh the roles
    again, and a change in the collecting shuttles does;
  - the trading plan to the ships with the trade role, and those with the mining, siphon or construction role
    that their plan left free;
  - the mining and siphon plans buy a drone beyond one per scarce mineral and area only when the board would give it
    their role (`RoleAdvisor`): a drone that would earn more trading would trade, and the plan would buy the
    next for the same opening. Since D58 a drone always gathers first, so the board always would.
- **Off** (the default), the fixed rules hold, as before slice 6.9 (D20, D34).
- **The state** (`plan_states`, `Roles`), written at each evaluation: when it ran, the plans that were on and
  whether the contract wanted ore, and per ship its role, why, since when, the trip that decided it and what
  that earns per hour, what each role it could take would earn it (its best trip), and the rates it used.
  Probes are left out.
- **Visibility:** each change is a `RoleChanged` journal line. The metrics `spacetraders_ship_role_info` and
  `spacetraders_ship_role_credits_per_hour`, exported while the board is on, feed the SpaceTraders
  dashboard's **Roles** table (gembernodes).

### Contract (`ContractPlanService`, plus step 2 of the step round)

- **While the plan is Active,** bootstrap advances it from the cached contract, which every delivery
  updates: it records the units delivered and keeps the remaining units of every ship's contract
  assignment current. Then every free miner joins (D23, slice 6.4), the plan's first ship among
  them: it gets a `Contract` assignment for one round trip (D26) and logs `MiningStarted` (reason
  `contract`). A free miner has no goal (or a finished or blocked one), no assignment, isn't in
  transit and, with the survey plan on, can't survey (D20), unless it is an ore hound, which surveys only for its own
  trips (D120); with the role board on, it can mine and doesn't have the survey role, whatever its role (D40). It is at
  home: a drone abroad mines there for the mining plan (slice 6.40, D122). Several ships may bring more than the
  contract still needs; the mining plan sells what is left over. It writes only what changed. A plan
  in any other status except PendingBudget makes bootstrap return immediately: one contract per
  reset (D1).
- **Before that, the source:** a plan whose source no ship can mine at (an asteroid base, B97) or whose deposits don't
  yield the plan's good (B100) moves to the asteroid step 7 below picks from there, and its ships' assignments with it;
  with none, the plan is deferred and its ships are released. A source whose deposits aren't known is kept.
- **Otherwise it:**
  1. refreshes contracts from the API, ignoring errors, but only while there is no plan yet;
  2. negotiates a contract if none is open, using the first ship that has a waypoint;
  3. takes the unfulfilled contract with the earliest deadline;
  4. accepts it, records the acceptance payment in the cached credits (B33, fixed) and publishes
     `ContractAcceptedEvent` with it, for the ledger (B7, fixed);
  5. parks a non-mineral deliverable as DeferredUnsupported (D2);
  6. picks an idle miner at home (no goal, no assignment, not a surveyor while the survey plan is on; with the
     role board on, not a ship with the survey role), or buys one: an ore hound where a shipyard at home sells one,
     else a mining drone (slice 6.39, D120), neither where the shipyard has it SCARCE (D121). If neither works, the plan becomes
     PendingBudget and is retried every tick. A retry works from the cached contract and only
     tries the ship again: it calls the API only to buy, and stores nothing while the plan keeps
     waiting (B27, fixed);
  7. picks the nearest asteroid a mining laser works at whose deposits yield the good (`AsteroidDeposits.CanYield`),
     or, with none, the nearest whose deposits aren't known; with neither the plan is deferred (`no_asteroid`, B100);
  8. saves an Active plan and a `Contract` assignment.
- **The work itself is step 2 of the step round:**
  - **Mining:** `MineResourceVolumeCommand` travels to the asteroid as a goal's flight does (`CommandFlight`, D84: in
    BURN where that strands nothing, otherwise CRUISE), through refuelling stops when it is beyond one tank (B47,
    under Commands below), extracts once per cooldown,
    with the best survey there for the contract's ore when there is one (slice 6.4); an ore hound surveys first while
    none there lists the ore (slice 6.39, D120), and
    jettisons other goods: unlike a mining plan's trip (D71), it keeps none, so its hold fills with
    the contract's ore only.
  - **Delivery:** `FulfillContractDeliveryCommand` travels to the destination the same way, docks, delivers
    what it holds but at most what the contract still needs (B30, fixed), and calls fulfil once
    nothing is pending and the cached contract isn't fulfilled yet (another ship may have done it,
    D23), recording the payment in the cached credits and publishing `ContractFulfilledEvent` with
    it.
  - **The trip ends there** (D26): the delivery closes the ship's assignment, and on the next tick
    the plans assign the ship again, in their order, so work that matters more comes first: a miner
    rejoins the contract, while the command ship surveys once the survey plan is on. A ship whose
    fulfil call failed keeps its assignment and makes the call again. A ship keeps its cargo when it
    is released.
  - **At a restart** (`StartupRecoveryService`, with automation and the contract plan on), every
    ship on the contract that isn't in flight is released at once (D26). A ship in flight keeps its
    assignment until its delivery: without one, nothing would record its arrival.
- **Completion:** once the contract is fulfilled, bootstrap completes the plan and closes every
  contract assignment, which releases the ships (B9, fixed). A ship that still holds the ore sells
  it through the mining plan. Every unit delivered isn't enough: until the fulfil call has gone out,
  the assignment stays open with 0 units left, so the ship goes back to make it.

### Probe deployment (`ProbeDeploymentPlanService`, slices 6.3, 6.28 and 6.32)

The goal is a probe at every market, where the market watch keeps the prices fresh (D29): the HQ system's first, then
those of each explored system the built gates reach, the nearest first (slice 6.28, D97: "Trade reach as a priority, all
explored markets when money allows"). Since slice 6.32 the shipyards come first (D109–D111, asked on 2026-10-06: "have
probes deployed to shipyards with priority, with shipyards with explorer ships being even higher priority than that"): a
probe parked at a shipyard lets a purchase there happen at once (D30). A shipyard is a market whose waypoint has the
SHIPYARD trait (every shipyard cached so far is one); one that sells `SHIP_EXPLORER`, as cached, comes before the others.
Each pass:
- **Probes** are the ships with a probe frame, or cached as `SHIP_PROBE` (bought) or `SATELLITE`
  (startup sync stores a ship's *registration role* as its type), so the starting probe is one (B25); and since slice 6.38
  (D119, asked on 2026-10-09: "When available, I'd like INTERCEPTORS to be used instead of PROBES") the interceptors, which
  the plan buys in a probe's place: an interceptor's frame, or cached as `SHIP_INTERCEPTOR` or `INTERCEPTOR`
  (`FleetRoles.IsInterceptor`). No other plan uses them, whatever they carry. A probe counts for the system it is in, or, with a flight to make, for the system it flies to,
  where it holds its market (B15). A flight whose jump or warp the API refused (its `DeployProbe` goal blocked with
  `jump_refused` or `warp_refused`) is over: the plan clears that goal and chooses again from where the probe is, so a probe
  left there to watch a market no longer shows as blocked (B98, slice 6.82); one the circuit breaker blocked (`runaway`)
  keeps its goal for someone to look at.
- **The systems it serves**, in order: home; each system the explore plan has explored that the built gates reach from
  home (`ExploreAtlas.Reachable`, through `IGateNetwork`: the explore plan's gates, with the jumps refused lately), the
  nearest first by jumps; then any other system a probe of ours is in, where it keeps working but none is bought. Home and
  the systems within `Trade.MaxHaulDistance` jumps of it (5, the trade reach, D96) are in the trade reach.
- **Which system is next** (`Wants`, slice 6.32, D109: "Across systems"): each system short of a probe, there or on its
  way, once, in this order: home, before every other system, at the home-probe tier, before the jump gate's loads (slice
  6.44, D127: "all home probes should come before building the gates"); fewer probes than shipyards that sell
  `SHIP_EXPLORER`, wherever the gates reach it, at the probe tier (D111); within the trade reach, at the probe tier, fewer
  probes than shipyards, then fewer than markets; beyond it, at the far-probe tier, the same. Each step goes by the nearest
  first. A probe bought for home's sake that flies abroad first, to a shipyard that sells home's next one for least (B72),
  stands at the home-probe tier too. A system's probes park at its shipyards
  before they roam (below), so the counts say which still lack one.
- **Spares** (B69, slice 6.28): a system with more probes than markets lends the free ones it would settle at no market of
  its own (`ProbePlanner.Surplus`) to the first system short of one that they can get to, before a probe is bought for it.
- **Buying** (D29, D97): for the first system short of one, a `SHIP_PROBE` at the shipyard where it
  costs least with the antimatter of the jumps from there counted, at most one a pass; a `SHIP_INTERCEPTOR` instead wherever
  a shipyard it could come from sells one, the cheapest such the same way, whatever a probe costs (slice 6.38, D119), so a
  probe is bought only where no interceptor is (one SCARCE everywhere counts as none, D121), through `ShipPurchaseService`: the
  purchase must leave the credit reserve (D51), and needs one of our ships at the shipyard (D30), so a shipyard sells at
  home, and abroad once a probe of ours is in its system. Going by the cheapest, the antimatter counted (B72): one that
  can sell now sells; one in a system a probe of ours is on its way to waits for it (`WaitingForAProbeToArrive`), and the
  probes are bought there once it is; one in a system with no probe there or coming waits for that system's first probe,
  bought now at the cheapest shipyard that can sell it. A system's own shipyard counts for it once a probe is there or on
  its way. No probe or interceptor is bought where it is SCARCE (D97, D121): the plan leaves a shipyard whose cached supply
  is SCARCE alone, and the purchase refuses one the shipyard, fetched again just before, lists at SCARCE (`Scarce`). A probe bought
  for another system flies there at once. The contract's drone, a surveyor, a drone per scarce mineral and area, a
  surveyor per area, the cargo ships of `Trade.ShipPurchases`, the gate's loads and every explorer the explore plan wants
  (D98, D113) come first (D43): a probe for the trade
  reach, or for a shipyard that sells explorers anywhere (D111), is a `Probes` need; one for a system beyond it a
  `FarProbes` need, after the drones and cargo ships that take turns too (D97). While one of them waits, the probe waits
  (`Purchase` `WaitingForAnotherPurchase`), and the probes fly on.
- **Flights abroad**: a probe sent to another system flies to the market there it should see first (`ProbePlanner.Entry`):
  a shipyard without a probe, one that sells `SHIP_EXPLORER` before the others, the nearest the system's gate (D109); else
  the market a roaming probe would choose from the gate. The plan sends none where no way through built gates is
  known, or where the jumps' antimatter, as last seen at each gate, would leave less than the credit floor (D63).
- **Flights in a system** (`ProbePlanner`, no I/O), for the free probes of each system:
  1. a shipyard where a purchase waits for one of our ships (`ShipyardCalls`, D30) gets the nearest
     free probe (`ProbeCalled`), which stays there while the call is open;
  2. a probe parks at each shipyard (slice 6.32, D110: "Stays parked"), those that sell `SHIP_EXPLORER` first, the nearest
     pair of free probe and shipyard first; a probe at a shipyard, the first there by symbol, stays, and one parked at a
     shipyard that sells no explorer gives way to one that does;
  3. while there are fewer probes than markets, every other free probe gets a market that is due, its
     prices older than `Market.RefreshMinutes` (5), with no probe at it or on its way. Each pair of free
     probe and due market is scored by the market's age minus twice the flight there in CRUISE (15 s
     plus the distance times 25 over the engine's speed, 9 for a probe), and the best pair goes first.
     A market never seen is the oldest, and so is a market the cache holds without prices (B62);
  4. once there is a probe for every market (B69), each market keeps one probe and only the spares
     fly: every free probe at a waypoint that is no market, and at a market every one but the first by
     symbol (all of them while another probe flies there). They go to the markets with no probe at
     them or on their way, due or not, the shipyards first as in step 2, then scored the same way. A market our other ships
     keep fresh is never due, so step 3 would leave it without a probe, and a probe next door would leave its own
     market for a due one.
  With a probe at every market, the probes stay where they are.
- **The flight** is a `DeployProbeGoal`: one per flight, ended at the arrival, which fetches the
  market and shipyard there. The plan then chooses again. A flight to another system jumps through the gates on the way
  (`GoalJumps`, D101; see the executor). A probe flies in CRUISE, which costs it nothing, as it has no tank; an interceptor
  has one, and flies as every ship with a tank does, the fastest way through refuelling stops (`GoalFlight`, D84). A parked
  interceptor, like a parked probe, has no goal: `ShipStuck` watches only ships with work, and `ShipLeftIdle` leaves one
  parked at a shipyard alone (B74; asked on 2026-10-09: "Do not forget that stationary interceptors are intended and not
  cause of a 'stalled ship' warning").
- **State** (`plan_states`, written only when it changes): per system (`Systems`), its jumps from home, whether it is in
  the trade reach, its probes, and every market with whether it is a shipyard (`Shipyard`: `None`, `Shipyard`, `Explorer`),
  the probe at it or on its way, whether another ship of ours is at it, and for a market nobody watches when it is due; the
  next probe's system, what it is for (`NextProbeFor`), its ship (`NextProbeShipType`: `SHIP_INTERCEPTOR` or `SHIP_PROBE`,
  D119), shipyard, price and antimatter, and why it isn't bought
  (`Purchase`, `ShipyardsScarce` and `WaitingForAProbeToArrive` among the reasons); the open calls.
- **Journal:** `PlanStarted` once, `PlanBlocked` (`waiting_for_credits`) when it starts waiting for
  credits, `ProbeCalled`; the purchase logs `ShipPurchased`, a probe sent to another system an Information line, and each
  jump `Jumped`.

### Survey (`SurveyPlanService`, slice 6.4)

- **A surveyor** is any ship with a surveyor mount but an ore hound, which surveys only for its own trips (slice
  6.39, D120); with this plan on it surveys, and nothing else
  (D20): the command ship's mining laser stays unused, unless the spare-time plan is on (slice 6.8):
  then, with nothing to survey, the command ship trades, or mines and siphons (D34). With the role board
  on (slice 6.9), only the ships with the survey role survey: every ship that can only survey, else one per
  system, the one with the least to lose, while another ship there can mine that needs surveys (D38, D120).
- **Each tick** it first ends the surveys that expired (`SurveyKeeper`: removed from `cached_surveys`,
  `SurveyEnded` journaled with how often each was used, `spacetraders_surveys_ended_total`). Then
  each free surveyor gets one survey to take (`SurveyWaypointGoal`), the best target it can reach that
  no other surveyor works on (or the best one when all are taken), from `MiningPlanner.SurveyTargets`. It
  reaches a target when it gets there in CRUISE and, with the fuel left, on to a market that sells fuel
  (`MiningPlanner.CanSurveyAt`, B58), as a mining trip must get on to its market; a ship that can only survey also
  reaches a collection point's asteroid it gets to (slice 6.18, D83), as it stays parked there, as the drones do. Drones
  parked at a collection point count in the areas by their point's market, so the area gets a survey ship of its own
  (D55), which moves to that market (D54) and on to the asteroid; each collection point's ores at its asteroid are targets
  for its market. A survey ship at a collection point's asteroid isn't moved again (B68): from there, as far as its fuel
  cruises, its own area may hold none of the point's drones, which count by the market.
  The targets are:
  1. the contract's ore at the contract's asteroid, while the contract plan mines it;
  2. each ore a market in the system buys, at the asteroid nearest each market that buys it (D27,
     refined: surveys close to wherever the ore is sold), among those whose traits yield the ore
     (`AsteroidDeposits`) and where one of the miners could mine it for that market: a trip in CRUISE
     from where the miner is, to the asteroid and on to the market with the fuel left, as the mining plan
     reckons it (any asteroid while there are no miners). A drone still drifting to a far market (slice
     6.10c) counts once it is there (B54). One target per ore and asteroid, for the market that pays most
     of those it is nearest; each keeps its own stock.

  A target needs a survey while it has fewer usable surveys holding its ore than
  `Survey.StockPerOre` (2, D27). Among those, the contract's ore comes first, then the ore with the
  fewest usable surveys, then the best paid. With the stock for every ore, the surveyor waits until
  a survey expires or is used up, or, with the spare-time plan on, mines or siphons in the meantime
  (slice 6.8). A ship that can only survey (`FleetRoles.CanOnlySurvey`: a bought `SHIP_SURVEYOR`) surveys on
  instead (D52): of the targets it reaches, the one with the fewest usable surveys, then the contract's, then
  the best paid.
- **A ship that can only survey works where most drones mine** (D54, `MiningPlanner.TryFindBusierArea`):
  before it gets a survey, the plan counts the mining drones by where they work (the market their trip sells
  at, a drone still drifting there included; between trips, where they are). Its own area is what it reaches
  in CRUISE; the drones beyond that group into areas as it would fly between them. When an area has more drones
  than its own (a tie keeps it where it is), it gets a `MoveToWaypointGoal` with `Drifting` instead of a survey, unless it
  is at a collection point's asteroid, where it stays parked (B68):
  to the market of that area where the most drones work, among those that sell fuel, and logs "moves to …
  (D54)". It goes there the fastest way (D45, D84: it cruises as far as it can and drifts the rest, 1 fuel whatever
  the distance; drifting all the way took about 2.5 hours from the middle of X1-DC53 to B7), and surveys from
  there. A survey lasts 10 to 55 minutes, so one survey ship serves one area at a time; the command ship, which
  can do more, never moves for this. Each area with drones gets a survey ship of its own (D55): an area where
  another ship that can only survey works, or is moving to, is taken; of two in one area, the one free first
  moves to the busiest area with drones that has none, whatever its own area has.
- **A spare-time trip that fills its hold** counts as free: a survey that needs taking takes the ship off it
  at once, with its hold aboard (D37), when that is safe (`SpareTimeInterruption`, see
  [Spare time](#spare-time-sparetimeplanservice-slice-68)), and logs `GatheringInterrupted` (`Reason`
  `survey`). A survey isn't ore-specific: the API surveys the whole asteroid and
  returns random deposits, so "for" an ore is the plan's label, and one survey often counts for
  several ores. Within the drones' reach every target is XB5C.
- **A designated surveyor** (slice 6.10b, D47): with the role board on, the plan buys a `SHIP_SURVEYOR`
  (33,905 at H52 on 2026-10-03) for each system at home with a mining drone that needs surveys (not an ore hound with a
  surveyor, D120; abroad the drones mine without the survey ships, D122) and no ship that can only survey, at
  the system's shipyard that sells it for the least, second in the order ships are bought in (D43). The
  board gives it the survey role, as a ship that can only survey (D38), which frees the command ship for
  what pays it most. A bought surveyor counts by its type until startup sync records its mount. With the
  board off the command ship surveys (D20) and no surveyor is bought. **One per area** (D55, asked on
  2026-10-03: "extra surveyor drones are bought to try and cover all areas with surveys"): while a system has
  fewer ships that can only survey than areas with such mining drones (`MiningPlanner.CountAreas`, the drones
  where they work, grouped as the survey ships fly), it buys one more, `SurveyorPerArea` in the order, after
  the drones per scarce mineral and before the cargo ships. In X1-DC53 that is one for the middle and one for
  B7; the new one, bought at H52, drifts to B7 when the first is in the middle.
- **The state** (`plan_states`, `Survey`) lists the targets, best first, with how many usable surveys
  each has, whether it needs one, the surveyors on each, and the surveyors that can reach each in CRUISE
  and fly on from it to fuel (`CandidateShipSymbols`, B58); it is written only when it changes. The `ShipLeftIdle` rule reads it: only
  targets that need a survey are work waiting, and only for the surveyors that can reach them (B55). A
  designated surveyor's 80-unit tank keeps it in the middle of X1-DC53, while a miner's targets can be far
  out: the command ship's, when it mines, or a drone's at a market it drifted to.

**What an asteroid yields** (`AsteroidDeposits`): the game doesn't publish it, so this is the table
community bots use, from the trait descriptions and what extractions have shown: common metal
deposits yield aluminum, copper and iron ore, ice water, quartz sand and silicon crystals (as XB5C did
on 2026-10-02); mineral deposits silicon, quartz, ammonia ice, ice water, iron ore and precious stones;
precious metal deposits platinum, gold and silver ore and five common ores; rare metal deposits
uranite and meritium ore; frozen and ice crystals ice water and ammonia ice. Only ASTEROID,
ASTEROID_FIELD and ENGINEERED_ASTEROID waypoints can be mined. A survey shows what is really there.

### Mining (`MiningAutomationService`, slice 6.4)

- **A miner** is a ship with a mining laser, a hold and a tank that doesn't survey (D20); with the role
  board on (slice 6.9), a ship with the mining role. The contract plan, bootstrapped earlier, has taken the
  free miners it wants (D23).
- **Each tick** every free miner gets one trip (`MineAndSellGoal`); the trip ends when it is sold,
  and the plan chooses the next one:
  1. a miner that holds ore a market buys sells it first, one good a trip, at a market that makes something from it where
     such a sale pays (slice 6.24, D91, `supplyFirst`), else where it fetches most after fuel (reason `held_cargo`,
     `TradeRoutePlanner.TryFindBestCargoSale`): ore left over from the contract, and the other
     ores a trip keeps (D71, below). A full hold only sells, even where the sale doesn't pay for its fuel: a mining trip
     would turn to selling at once and end without its ore aboard, on every tick. A full hold no market it can reach
     buys gets no trip, so the trading plan jettisons it (D42);
  2. otherwise the best of `MiningPlanner.MiningTargets`: every market that buys an ore (imported or
     exchanged), mined at an asteroid with a usable survey holding the ore, or else at the asteroid
     nearest the market whose traits yield it, and sold there; only trips the miner can make in CRUISE,
     through refuelling stops: to the asteroid, and on to the market with the fuel it has left there (a
     full tank where the asteroid sells fuel, as XB5C does; slice 6.10c). A SCARCE or LIMITED ore no
     miner's trip covers comes first, the nearest asteroid first (slice 6.10b, D48, "near before far"). A
     trip covers its ore at the markets its ship reaches in CRUISE from the market it sells at, through
     refuelling stops, leaving with a full tank (D53, `CoveringTrip`): a drone mining for B7 doesn't cover
     the middle, nor one in the middle B7, while the command ship's 400-unit tank reaches both. Then the
     market shortest of its ore (D28): SCARCE, then LIMITED (low supply, D22), and once
     no market is short, the lowest supply there is, even when it pays less. A market that has the ore ABUNDANT
     has all it wants, and is no target (D77, `MiningPlanner.IsAbundant`); HIGH still is. Within a supply level, a
     surveyed ore first, then the most a single extraction is expected to fetch: the ore's share of the
     survey's deposits (without a survey, one of the asteroid's ores) times its price. One miner per
     sell market and ore. A market that makes something from its ore comes before every other (slice 6.24, D91,
     `TradeMarketMap.MakesSomethingFrom`: it imports the ore and exports a good made from it; without the production
     chains, any import counts). A market that exchanges the ore, or imports it without making anything from it, only
     pays for it: a wealth target, after every other, never uncovered (D48), never a scarce ore and no opening. Asked on
     2026-10-05: "EXCHANGE nodes should be lowest priority and only considered as wealth trades, never as supply
     trades." In X1-FJ91 D52 imported IRON_ORE and made nothing from it, and B7 and H62 exchanged ores. It logs
     `MiningStarted`, reason `uncovered` (D48 chose it over D28's first), `surveyed`, `low_supply`, `lowest_supply` or
     `wealth`;
  3. **far targets** (slice 6.10c, D45): a market out of the miner's CRUISE reach that sells fuel counts
     too, mined at the asteroid nearest it within a CRUISE round trip of it (out with a full tank, back
     with what is left): the trip (`Drifting`) gets to the market first, the fastest way (D84: it cruises as far
     as it can and drifts the rest, 1 fuel whatever the distance and about ten times slower), and mines from
     there. A far target ranks after every reachable one of
     its supply level, and among D48's uncovered ores after those in reach. In X1-DC53 on 2026-10-03 that was
     B7, SCARCE or LIMITED in five ores that B14, 25 from it, yields; from the middle a drone drifted there in
     about 2.5 hours, before slice 6.19 let it cruise the first part. Once it is there, B7's ores are in reach, and the middle is the drift away;
  4. **sharing** (slice 6.14, D77, asked on 2026-10-05: "I'd like the miners to only mine, even if there is more profit in
     trading. They can mine until every mineral is ABUNDANT."): a mining drone (`FleetRoles.IsMiningDrone`) whose every
     pair below ABUNDANT, in reach or a drift away, already has a miner shares one (`MiningPlanner.SharedTargets`): the
     lowest supply first, a pair in CRUISE reach before one a drift away (D45), then the pair with the fewest ships on it
     (the trips under way, and those given out earlier in the same pass), then step 2's order. A pair whose market makes
     something from its ore is shared before a drone mines for a wealth target (D91): those come last of all. It logs
     `MiningStarted`, reason `shared`. A drone is passed over to the trading plan (B63) only when nothing below ABUNDANT is left that it
     can reach and sell, or with a full hold nobody it can reach buys (step 1). The command ship shares nothing: it takes
     what pays it most (D38), and is passed over when every pair has a miner.
- **Every drone parked** (slice 6.53, D142, asked on 2026-11-08: "Can we set up that miners and siphoners don't move at all
  anymore, and they move stuff to some kind of hauler which does the actual selling?"; `Drones.Parked`, true): the far
  asteroids below for every source. A collection point is any asteroid (and, in the siphon plan, any gas giant) that is the
  nearest source of a good a market buys below ABUNDANT, where a drone gets from the market nearest it that sells fuel, the
  point's market, and a light shuttle flies there and back (`MiningPlanner.ParkedPoints`, `SiphonPlanner.ParkedPoints`);
  while the jump gate needs materials, only those whose sources yield a good of its chain, those goods first, their scarce
  ones wanting a drone each (`MiningAutomationService.GateSitesOnly`). A free mining or siphon drone parks
  (`MineForShuttleGoal`, a siphon drone's with `Siphon`): where it is when that is a point, a gate miner or siphoner at a
  point that yields its good, another at the nearest point that wants a drone, else where the fewest are; it never sells,
  whatever it holds. A drone whose point is gone parks elsewhere on the next pass. Shuttles are bought and collect as
  below, at the gate's place in the order while the gate needs materials; the gate's miners and siphoners are bought for a
  good a point yields, the shuttle carrying it to the smelter. Every collecting shuttle sells each good where the gate's
  chain needs it, the nearest step first, else where it fetches most, market by market (`CollectOreGoalExecutor`). The
  command ship keeps its trips; abroad there are no points. With the setting false, the rest of this section as before.
- **Far asteroids with a shuttle** (slice 6.18, D83, asked on 2026-10-05: "We park a light shuttle ... at the asteroid, and
  have the drones drop their ore into the light shuttle. When the light shuttle is full, it sells the ore at the market,
  then comes back."): a collection point (`MiningPlanner.CollectionPoints`) is, for a market that sells fuel and buys an
  ore below ABUNDANT that no drone mines on a CRUISE round trip of it (D45), the asteroid nearest it that yields the ore,
  when a drone gets there from the market on a full tank (a mining drone's of the fleet, else the listing of the drone the
  plan buys, an ore hound where one is sold, D120) and a light shuttle (its tank from the cheapest shipyard's
  listing) flies there and back; one point per asteroid and market, with every such ore. In X1-FJ91 on 2026-10-05: B44,
  53 from B7, whose GOLD_ORE, SILVER_ORE and PLATINUM_ORE were SCARCE (a drone's 80-unit tank doesn't fly the 106 there
  and back; B7 buys all eight of B44's ores, the rest as exchange goods). A point wants a drone per SCARCE or LIMITED ore
  (D48):
  - a mining drone at a point's asteroid stays there (`MineForShuttleGoal`), before anything else in the steps above;
  - a free mining drone whose best target isn't an ore no miner covers (step 2's D48) takes a place at a point that
    wants more drones, before the other targets and sharing: it flies to the asteroid the fastest way (D84: out of its
    CRUISE reach it cruises as far as it can and drifts the rest, rather than by the point's market as D45's trips go),
    for the scarce ore no drone there mines for yet. It logs
    `MiningStarted`, reason `collection`. The command ship takes none (D38);
  - a shuttle designated for the point trades like any cargo ship until a drone is parked at the asteroid (D86, asked on
    2026-10-05: "Trade until parked"; a drone's way there takes hours). Then, with the role board on, its role is
    `Collect`, and once its trip ends it gets a round (`CollectOreGoal`, journaled `CollectionStarted`);
  - purchases, with the drones for scarce minerals (`PurchaseTier.Coverage`, as chosen on 2026-10-05): first a light
    shuttle for a point where a drone has a place and no shuttle is designated yet, then the drones (each point's
    scarce ores count a drone each in the coverage count, below), and a second shuttle, at most, for a point where a
    drone parked at the asteroid waits with its hold full while the first is away selling ("A second shuttle is bought
    when drones wait for one"). A shuttle bought for a point is designated for it in the plan's state, which the role
    board reads. A point that is gone (every ore ABUNDANT) releases its shuttles to the other roles.
- **The jump gate's miners** (slice 6.25, D92, asked on 2026-10-05: "as part of the jump gate build phase, extra miners to
  be bought for the ores that supply the build gate materials once every half hour (and those miners being dedicated to
  those ores) until each of the smelters have at least HIGH saturation"; D91's phase 2). While the construction plan is
  on and the home gate needs materials (`TradeMarketMap.ConstructionMaterials`):
  - **a smelter** (`MiningPlanner.GateSmelters`) is a market that imports an ore and exports a metal, a good the
    production chains make from ores alone, that goes into a material the gate still needs, directly or further down
    the chains (`TradeMarketMap.GoesIntoConstruction`): IRON_ORE into IRON for FAB_MATS, COPPER_ORE into COPPER for
    ADVANCED_CIRCUITRY through ELECTRONICS and MICROPROCESSORS. In X1-FJ91, H60 smelts IRON. A factory that takes a
    mineral directly, as FAB_MATS takes QUARTZ_SAND, is none ("Smelters only"); nor is any market without the chains;
  - **a drone per ore** (`MiningPlanner.GateOresShort`): for each ore with a smelter that has it below HIGH (SCARCE,
    LIMITED or MODERATE; an unknown supply counts as enough) and that a drone from the shipyard can serve, in CRUISE
    reach or a drift away (D45), one mining drone every `Mining.GateMinerIntervalMinutes` (30) since the last one bought
    for that ore ("One per ore"), the ore whose smelter has the lowest supply first. It is bought after the drones for
    scarce minerals and before D28's, at the gate's place in the order ships are bought in (`PurchaseTier.Construction`),
    after a load of the gate that can be bought now ([the order](#the-order-ships-are-bought-in-purchaseorder-slice-610b)),
    within `Mining.MaxDrones` and the credit reserve, and not
    while the contract mines (D23). The plan's state notes it with its ore and when it was bought (`GateMiners`), and the
    log says so;
  - **dedicated** ("Until the gate is done"): a free gate miner first sells what it holds (step 1), then mines its ore for
    the smelter of it with the lowest supply that it can reach (`MiningPlanner.GateTargets`), sharing the pair with any
    other miner there, whatever else is short; `MiningStarted`, reason `gate`. It never takes or keeps a place at a
    collection point. While every smelter of its ore has it ABUNDANT (D77), or none is in its reach, it follows the steps
    above; once the gate needs nothing made from its ore (FAB_MATS done, for IRON_ORE), or the construction plan is off,
    it is an ordinary drone;
  - in the count of drones for scarce minerals (below), a gate miner, and the areas of its ore, are left out: it covers
    its own ore only.
- **What a trip keeps** (D71, asked on 2026-10-04: "only throw out minerals that they cannot sell within a single tank
  of fuel, instead of everything they're not specifically mining for"): each extraction keeps the trip's ore, and every
  other ore a market buys within one tank of the asteroid: a full tank's CRUISE flight there without a refuelling stop
  (`MiningPlanner.IsSellableWithinOneTank`; for a drone's 80-unit tank, the markets within about 80). The rest goes
  overboard. The trip still extracts with the survey best for its own ore, and turns to selling when the hold is full,
  of whatever ores; it sells its own ore at its market, and the plan sells the others on the trips after it (step 1
  above). The contract's round trips keep only the contract's ore, so their holds fill with it alone. Siphon
  trips keep more: every gas a market they can carry it to buys, refuelling stops included (D33).
- **Drones,** one a tick, so the next tick counts the new drone; up to `Mining.MaxDrones` (default 20) at home, the
  drones abroad left out (slice 6.40, D122), within the credit reserve and when the order ships are bought in lets it
  (D43). Not while the contract plan mines: the contract would take the drone, and the contract plan buys at most one
  (D23). The drone it buys is an ore hound where a shipyard of the system sells one, else a mining drone (slice 6.39,
  D120, asked on 2026-10-09: "When available, use ORE HOUNDS instead of MINING DRONES"), the cheapest of the kind, never
  one the shipyard has SCARCE (D121); every rule below counts an ore hound as a mining drone. The plan says what it would
  buy on every pass, whether it may buy it or not:
  1. a drone for a scarce ore (D48), while the system has fewer mining drones (ships that can mine and
     can't survey, and the ore hounds) than SCARCE or LIMITED ores a drone from the shipyard could serve, each counted once per
     area (`MiningPlanner.ScarceOres`, D53): "at least 1 drone per mineral that is scarce or limited", and
     "the coverage tier may buy a drone per scarce mineral per area (more drones)". An area is the markets
     short of the ore that such a drone flies between in CRUISE (`MiningPlanner.Areas`): in X1-DC53, the
     middle and B7. It doesn't ask the role board, which keeps one drone mining per scarce ore and area.
     Since slice 6.10c an ore a drift away counts (D45: "new and free drones"), so each ore a far market is
     short of adds a drone (on 2026-10-03, B7's five); since slice 6.18 so does each scarce ore of a collection point
     (D83), after the shuttle the point needs (above);
  2. then, while the jump gate needs materials, a drone for an ore its smelters are short of (slice 6.25, D92, the
     jump gate's miners above), one per ore every `Mining.GateMinerIntervalMinutes`, at the gate's place in the order;
  3. otherwise, when no miner at home was free, a drone whose first trip by the same ranking (its tank from the
     shipyard's listing, the trips under way held) would serve a market short of its ore (SCARCE or
     LIMITED, D28), in turn with the cargo ships. With the role board on, only when the board would give
     the drone the mining role (`RoleAdvisor`), which, since a drone gathers first (D58), it does;
  4. with nothing to buy at home, and whether the contract mines or not, a miner abroad (below).

  While the home jump gate needs materials, only step 2 buys (slice 6.45, D130, asked on 2026-11-08: "Mining and siphoning
  drones should only be bought in order to keep the market healthy", and of the options "Gate chain only, until done"): no
  drone for a scarce ore, none in turn with the cargo ships, none abroad, and no siphon drone, until the gate is done. The
  contract's drone (D23) and the shuttles of the collection points (D83) are as before. Since slice 6.52 (D141, "Like the
  gate's miners") the siphon plan buys a drone for a gas of the gate's chain the same way: see the siphon plan.

  A pair a drone would only share buys no drone (D77): the first trip is judged with the pairs under way held, as
  before.
- **Abroad** (slice 6.40, D122, asked on 2026-10-09: "I'd like mining to be done wherever there's low ore supply, not just in
  the home area. However, outside of the home area, mining is low priority, and should never be in the way of trading,
  which is generally more lucrative", then "One per short ore, no cap"):
  - the systems abroad are those outside the systems the plans do business in with a market whose prices are at most
    `Trade.MaxPriceAgeMinutes` old (`IMiningContextReader.SystemsAbroadAsync`, D96): the probes keep them fresh. There a
    market whose prices are older is stale (`TradeMarketMap.StaleMarkets`): no miner mines for it, and it is no opening;
  - the purchase, last in the order ships are bought in (`PurchaseTier.MiningAbroad`, after the far probes), one a pass:
    for the first such system, by symbol, with fewer mining drones in it than ores a miner bought there could serve a
    market short of (`MiningPlanner.ScarceOres`, each ore once: SCARCE or LIMITED at a market that makes something from
    it, D22, D91), an ore hound where a shipyard there sells one, else a mining drone (D120), never one the shipyard has
    SCARCE (D121). A system without such a shipyard gets none. No cap: `Mining.MaxDrones` counts home's. It logs
    "was bought to mine in ..., abroad";
  - the trips: a miner abroad mines in its system by the rules above (D28, D45, D48, D77, D91), with no collection points
    (D83), survey ships (D47, D55), gate miners (D92) or contract (D23); an ore hound surveys for itself (D120). A pair whose
    market a trade trip (`TradeBetweenMarketsGoal`) is on its way to sell the ore at is left to the trade
    (`MiningContext.LeftToTrade`): no miner takes it or shares it, it counts as no short ore, and it is no opening. Home's
    miners stay home: a trip is always in the miner's own system;
  - the role board gives a mining drone or an ore hound abroad the mining role, as it gathers first (D58); no other ship
    abroad mines.
- **The state** (`plan_states`, `MiningAutomation`) lists the low-supply openings: Assigned while a
  miner's trip sells there, Pending otherwise, with the free miners that could take it (they reach its
  asteroid, or would drift to its market, D45), for the `ShipLeftIdle` rule. An opening several drones share names one
  of them (D77); a parked drone holds its ore's opening at its point's market. Since slice 6.18 it lists the collection
  points too, each with its ores, its scarce ores, the shuttles designated for it and the drones with a place there, and
  since slice 6.25 the jump gate's miners, each with its ore and when it was bought (D92). Since slice 6.40 the openings
  of a system abroad with miners in it are listed too, but for the stale markets and the pairs left to the trade (D122).
  It is written only when it changes.

### Siphon (`SiphonAutomationService`, slice 6.7)

The mining plan for gases, by the same rules, without surveys: the API's siphon call takes none
(`POST my/ships/{ship}/siphon` has no body, and a surveyor's deposits are ores only).

- **The jump gate's gases** (slice 6.52, D141, asked on 2026-11-08: "Like the gate's miners"): while the home gate needs
  materials, the only siphon drone bought is one for a gas that a market making a good of the gate's chain from it has
  below HIGH (`SiphonPlanner.GateGasesShort`; in X1-VP96, F45 makes the EXPLOSIVES the asteroid base's ores are made from,
  out of LIQUID_HYDROGEN and LIQUID_NITROGEN), one per gas every `Mining.GateMinerIntervalMinutes`, at the gate's place in
  the order (`PurchaseTier.Construction`), after a load the markets sell now; the state keeps those drones (`GateMiners`).
  Once the gate can be built (D136), such a market comes first for every siphoner (`SiphonTarget.FeedsGate`), before the
  orders below.
- **A siphoner** is a ship with a gas siphon, a hold and a tank, and nothing to mine or survey with
  (`FleetRoles.IsSiphoner`), whichever plans are on: a siphon drone. The command ship has a siphon too,
  but it mines, or surveys (D20). With the role board on (slice 6.9), a siphoner is a ship with the siphon
  role, which the command ship can have too.
- **Each tick** every free siphoner gets one trip (`SiphonAndSellGoal`); the trip ends when its gas is
  sold, and the plan chooses the next one:
  1. a siphoner that holds goods a market buys sells them first, one good a trip, at a market that makes something from
     it where such a sale pays (D91), else where each fetches most after fuel (reason `held_cargo`): a trip keeps every gas
     it siphons (D33), and sells only its
     own. A full hold only sells, even where the sale doesn't pay for its fuel: a siphon trip would turn
     to selling at once and end without its gas aboard, on every tick;
  2. otherwise the best of `SiphonPlanner.SiphonTargets`: every market that buys a gas (imported or
     exchanged), siphoned at the gas giant nearest the market from which the siphoner can make the trip
     in CRUISE (there, and on to the market with the fuel left, slice 6.10c), and sold there. A SCARCE or
     LIMITED gas no siphoner's trip covers (D53, as for the miners) comes first, the nearest gas giant first
     (D48); then the
     market shortest of its gas (D28): SCARCE, then LIMITED (low supply, D22), and once no market is
     short, the lowest supply there is; a market that has the gas ABUNDANT is no target (D77). Within a supply level,
     the most a single siphon is expected to fetch (one of the gas giant's three gases times the price), then the
     nearest gas giant. One siphoner per sell market and gas. A market that makes something from its gas comes first, as
     for the miners (D91): one that exchanges it, or imports it without making anything from it, is a wealth target, last
     (C46 exchanged the three gases in X1-FJ91, which G59, F57 and D51 import). It logs `SiphonStarted`, reason
     `uncovered`, `low_supply`, `lowest_supply` or `wealth`;
  3. **far targets** (slice 6.10c, D45), as for the miners: a market out of the siphoner's CRUISE reach that
     sells fuel, with a gas giant within a CRUISE round trip of it; the trip drifts there first. X1-DC53 has
     none: its one gas giant, C38, has every buyer in reach of a siphon drone;
  4. **sharing** (slice 6.14, D77, siphon drones as the mining drones): a siphon drone (`FleetRoles.IsSiphoner`) whose
     every pair below ABUNDANT already has a siphoner shares one (`SiphonPlanner.SharedTargets`), by the miners' order:
     a pair whose market makes something from its gas first (D91), the lowest supply, in CRUISE reach before a drift away,
     then the fewest ships on it. It logs `SiphonStarted`, reason `shared`, and is passed over to the trading plan only when nothing below ABUNDANT is left that it can reach and
     sell. The command ship, in the siphon role, shares nothing (D38).
- **Drones** (D32, the miners' rule): one a tick, at the shipyard that sells `SHIP_SIPHON_DRONE` for the
  least in a system where our ships are, up to `Siphon.MaxDrones` (default 10), within the credit reserve
  and when the order ships are bought in lets it (D43): first one per SCARCE or LIMITED gas and area a drone
  from the shipyard could serve (D48, D53, `SiphonPlanner.ScarceGases`; X1-DC53's gas markets are one area, all
  in reach from C38), without asking the role board; then, when no
  siphoner was free, a drone whose first trip by the same ranking (its tank and hold from the shipyard's
  listing, the trips under way held) would serve a market short of its gas, in turn with the cargo ships,
  and with the role board on only when the board would give it the siphon role (`RoleAdvisor`, which it does since
  D58: a drone gathers first). In X1-DC53
  the shipyard is C39, the station at the gas giant C38, where none of our ships stays: the purchase calls
  for a probe (D30), which only the probe plan answers, so with the probe plan off no siphon drone is bought
  until one of our ships happens to be at C39.
- **Gas contracts** stay unsupported (D2, D31): no contract takes the siphoners.
- **The state** (`plan_states`, `SiphonAutomation`, as the mining plan's) lists the low-supply openings
  of every system where our ships are, before the first drone too: Assigned while a siphoner's trip
  sells there, Pending otherwise, with the free siphoners that could take it (they reach the gas giant, or
  would drift to the market, D45), for the `ShipLeftIdle` rule. An opening several drones share names one of them, and a
  pair a drone would only share buys no drone (D77). It is written only when it changes.

**What a gas giant yields** (`GasGiants`): the game doesn't publish it, and a gas giant's traits name no
gas (X1-DC53's C38 has only STRONG_MAGNETOSPHERE), so every gas giant counts as yielding the game's
three gases, HYDROCARBON, LIQUID_HYDROGEN and LIQUID_NITROGEN, about equally: the gases C39 exchanges.
The `Siphoned` journal lines show what the siphons really yield. Only GAS_GIANT waypoints can be
siphoned.

### Construction (`ConstructionPlanService`, slice 6.6)

Asked for on 2026-10-04: "Spacetraders has unfinished buildings at waypoints, specifically an unbuilt jump node.
Finishing this jump node should be top priority, as it opens up the rest of the game. Can you implement a special
role that works on this jump gate?" Off by default (`Automation.Plan.Construction.Enabled`); your decisions are
D64–D68. Bootstrapped after the siphon plan and before trading, which takes its builder when it has nothing it may
buy.

- **Which site** (`ConstructionSites`, D68: "Only the home base jump gate construction should be high priority, any
  other jump gate construction should be low priority or maybe not even considered at all"): the jump gate of the
  home system, where the headquarters are, while it needs materials and one of our ships, a probe aside, is in that
  system. A gate elsewhere is never fetched, built or given a role.
  - The site (`GET systems/{system}/waypoints/{waypoint}/construction`) is fetched when the waypoint cache lists the
    gate as under construction and it isn't cached yet, and again every 10 minutes while it needs materials
    (`ConstructionSiteWatch`, in memory), as other agents supply it too. A gate the waypoint cache lists as built, or
    a site cached as complete, costs no call; a fetch that fails is logged at Warning and waits its 10 minutes.
    Every supply's answer is stored as well (`cached_construction_sites`).
  - The first time a site is seen needing materials the plan journals `PlanStarted` (`Plan` `Construction`, and the
    `Materials`, such as `FAB_MATS 120/1600, ADVANCED_CIRCUITRY 0/400, QUANTUM_STABILIZERS 1/1`); when a site seen
    under construction is complete, `PlanCompleted`.
  - Supplying pays nothing: the API's supply call (`POST systems/{system}/waypoints/{waypoint}/construction/supply`)
    answers with the site and the ship's cargo, without credits.
- **Who builds** (D65, D93): the ships with the construction role: every ship that isn't a drone, a probe or the
  surveyor (`FleetRoles.CanConstruct`), or the largest holds, as many as `Construction.Ships` when that is above 0
  (the default, 0, sets no limit). The role board gives the role (reason `construction`, see
  [Role board](#role-board-roleplanservice-slice-69)); with the board off the plan picks the builders by the same rule,
  among the ships that don't survey (`ConstructionPlanner.PickBuilders`). However many build, a load takes only what no
  other trip carries or goes to buy (`MaterialNeed.OnTheWay`, the trips this pass starts included), and only one trip
  buys a material at a market at a time (D80): of three builders and the last 40 FAB_MATS, one takes the 40 and the
  others trade.
- **Each tick:**
  1. a free ship in the home system that holds a material the gate still needs supplies it first, whatever its role
     (`ConstructionStarted`, reason `held_cargo`), as much as the gate still needs: the trading plan would sell it, or
     jettison it where no market buys it. While the plan is on, the trading plan jettisons no such cargo;
  2. the plan tells the order ships are bought in what construction would buy next (`PurchaseTier.Construction`,
     D64): the first builder's next load, as if its hold were empty where it is going, worth its cost with fuel. A
     builder on its way lands with the fuel its flight leaves it and docks, so where fuel is sold it leaves with a full
     tank (B65: judged without, a builder flying a load to the far-out gate had no market in reach, and the order heard
     of no load until it landed). With no load it may buy now, it tells the one it would buy once the supply allows it,
     and that it waits for its markets (`PurchaseNeed.WaitsForMarkets`: every market that would sell it has it SCARCE or
     LIMITED, D66, or another trip on its way to buy it there, D80); the gate's miners may be bought meanwhile (slice
     6.25, D92, see [Mining](#mining-miningautomationservice-slice-64));
  3. when the order lets construction buy, each free builder with an empty hold takes the first load the credits pay
     for (`ConstructionStarted`, reason `purchase`), leaving the credit reserve;
  4. a builder that takes no load stays free, and the trading plan gives it a trade. The state says why
     (`Waiting`): `purchase_order`, `waiting_for_credits`, `low_supply` (D66), `market_busy` (another trip, a trade or
     construction trip, is on its way to buy the material at every market that would sell a load: one buyer at a time,
     D80) or `no_market`. It does so only when the
     builder is free with an empty hold; while it trades, `ReadyShipSymbols` says whether a load waits for it.
- **A load** (`ConstructionPlanner.Loads`, no I/O) is one material: the builder's free hold, or what the gate still
  needs when that is less, less what our construction trips carry or go to buy, bought at one market in batches of its
  trade volume (D81, asked on 2026-10-05: "Full hold in batches"). A market's trade volume is the most one purchase
  takes, not its stock; D67 had the builder wait for a trade volume of its whole hold, which no market in X1-FJ91 had
  (FAB_MATS and ADVANCED_CIRCUITRY 20 at a time), so the gate got no load for 13 hours. Each purchase raises the price,
  so what a load costs is estimated batch by batch (`PriceSteps.CostInBatches`: each batch 2%, 4% or 6% dearer than the
  one before, for a good traded up to 6, up to 20 or more at a time; measured on 2026-10-05 as medians of 1.8%, 3.6%
  and 5.7%). Only at a market whose supply of it isn't SCARCE or LIMITED (D66); a market short of it gets time to
  recover. Of the materials, the one with the smallest share supplied or on its way
  comes first, then by name; of the markets, the one where the load costs least with its fuel, to the market and on
  to the gate, in CRUISE through refuelling stops (`TradeRoutePlanner.TryPlanFlight`). In X1-DC53, F49 exports
  FAB_MATS and D42 ADVANCED_CIRCUITRY.
- **Money** (D64; since slice 6.50, D137: "Before savings and new trips", a load leaves only the floor, the fuel reserve and
  what trips on their way to buy hold back, `IBudgetPolicy.EvaluateConstructionAsync`; a new trade trip leaves only the fuel
  reserve and the trips' holds, D24, since slice 6.54, B85; what follows is the reserve ship purchases keep):
  supplying pays nothing, so a load is judged like a ship purchase. It leaves the credit reserve
  (`BudgetPolicy`: the floor and the trading holds, D51; the dearest full hold a trader saves up for, D56; and what the
  trips on their way to buy hold back, D57), and waits for every purchase before it in the order ships are bought in:
  the contract's drone, the surveyors, a drone per scarce mineral and area, the cargo ships of `Trade.ShipPurchases`, and
  every home probe (slice 6.44, D127). While the plan has a load to buy, the other probes and the further drones and cargo
  ships wait. The
  mining plan's drones for the gate's smelters stand at the same place (D92: "If the gate can be built, it should be
  built, otherwise extra miners can be built."): they wait while a load can be bought now, the credits aside, and are
  bought while it waits for its markets. So does a cargo ship beyond `Trade.ShipPurchases` (slice 6.45, D129, asked on
  2026-11-08: "Explorers and probes are worthless without the gate. Any extra cargo ships should only be bought if it serves
  the goal of getting the gate done within 24 hours of a reset."): while the gate needs materials, the trading plan buys one
  only for a route down the gate's chain (D128) that has waited `Trade.ShipPurchaseWaitMinutes` with every trader busy (D88),
  whatever it earns (D90). The explorers and the other probes still wait for the gate. Since slice 6.52 (D140, asked on
  2026-11-08: "Allow another light hauler to be bought if there is a haul in the gate chain that is waiting") that ship is a
  light hauler where one is sold, at most one every `Trade.ShipPurchaseIntervalMinutes`; the gate's own load that waits only
  for a free ship (`PurchaseNeed.WaitsForShip`: its markets sell it, the credits pay for it, no builder is free and empty)
  counts as a route that waits, and lets the hauler go first in the order as long as the credits after it still pay for the
  load and the reserve (`PurchaseOrder.GateLoadWaitsForAShip`, as D118).
  A construction trip holds back what its cargo costs from the moment it starts until it buys
  (`SupplyConstructionGoal.ReservedCredits`, as D57): the traders, the other trips and ship purchases leave it. As for
  a ship purchase, nothing holds the traders back while the credits for a load build up.
- **The trip** (`SupplyConstructionGoal`): the builder flies to the market, buys the load, flies to the gate and
  supplies it; see `SupplyConstruction` under [Executors](#executors). A ship whose supply the site refused isn't
  offered that material again for 10 minutes (`ConstructionRetries`, in memory).
- **The state** (`plan_states`, `Construction`): the sites with each material's required, fulfilled and on-the-way
  units, the builders, the builders a load waits for (`ReadyShipSymbols`, for the `ShipLeftIdle` rule) and
  `Waiting`; since slice 6.51 (D139) also `Blocker`, what stops the gate this pass (`ConstructionBlockers`, the first that
  holds: done, no market, low supply or market busy, purchase order, credits, ships, building), and each site's `Chain`,
  every good of its production chain down to the ores with the best supply where it is sold and where the next step is made
  from it (`ConstructionChain`). It is written only when it changes.
- **Visibility:** the journal says `ConstructionStarted`, `CargoBought`, `ConstructionSupplied` and
  `ConstructionDropped`, and each trip ends with `TripEnded` (`Activity` `construction`, always a loss). The ledger
  books the purchases as `ConstructionBuy`. The fleet view says `buying FAB_MATS at X1-DC53-F49 for X1-DC53-I55` or
  `supplying FAB_MATS to X1-DC53-I55`. `spacetraders_construction_units_required` and `_fulfilled` feed the
  dashboard's jump gate panels (gembernodes), and since slice 6.51 `spacetraders_construction_blocker` (the state's
  `Blocker` as a code, 8 while the plan or the automation is off) and `spacetraders_construction_chain_supply` (its `Chain`)
  the panels under them: what stops the gate over time, the share of the time each reason held, and the chain's supply.
- **In X1-DC53** (2026-10-04) the home gate, X1-DC53-I55, was complete before our ships came (FAB_MATS 1600/1600,
  ADVANCED_CIRCUITRY 400/400, QUANTUM_STABILIZERS 1/1), so the plan finds nothing to build there. Its neighbours
  X1-HZ59-I59 and X1-BG54-I54 were under construction, needing the same.
- **And exploring** (slice 6.11): a jump needs the gates at both ends built, so the explore plan can't take the command
  ship away while the home gate needs materials, and the two take turns: the command ship may build first, as every
  ship that can does (D93), and explore after. A ship on an explore assignment isn't free, so it gets no load. The explore plan
  looks at a gate under construction again hourly (`ExploreAtlas.RecheckAfter`), so it may set off up to an hour after
  this plan has seen the gate complete.
- **Off** (the default): nothing is fetched or bought, no ship gets the construction role, and a trip under way
  waits where it is, as every plan's goals do.

### Trading (`TradingAutomationService`, slice 6.5)

- **A trader** is any ship with a cargo hold and a fuel tank that has no goal (or a blocked one), no
  open assignment, and isn't in transit, and that the survey, mining and siphon plans, which go first,
  left free. With the survey plan on, a ship that can survey never trades (D20), unless the spare-time
  plan is on (below); a miner trades only when neither the contract nor the mining plan has work for
  it, and a siphoner only when the siphon plan has none: for a drone, since D77, once nothing it can gather is below
  ABUNDANT, as it shares a pair before that. With the role board on (slice 6.9), a trader is a
  ship with the trade role, or with the mining or siphon role when that plan had no trip for it.
  "Had no trip for it" is what that plan recorded at its pass in the same tick (`PassedOverShips`, B63): the
  mining, siphon and construction plans each note the ships they work with and the free ones they gave no
  work. Goal steps run beside the plans (slice 6.62), so a trip can end after its plan's pass and before
  the trading plan's; that ship wasn't passed over and waits for its own plan's next pass, a tick later,
  instead of trading. A plan that is switched off has no say. A trip can also end during a pass: the
  arrival empties the hold first and ends the goal after, so the mining, siphon and construction plans
  read every ship's goal first and the ships after (`FleetGoals`, B71). A goal read as ended then comes
  with the ship as its trip left it, and one read as running keeps its ship busy for that pass. Read the
  other way round, a builder whose supply landed between the two reads looked free with the load it had
  just supplied and was passed over to trading, and a drone was sent to sell what it had just sold.
- **A ship that gathers in its spare time** (the command ship, with the survey and spare-time plans on,
  slice 6.8) trades when it has nothing to survey (D34), but only for a route that waits for it once
  its hold is sold, and after the other traders have chosen. The route is judged from where selling its
  hold leaves it (`GatherPlanner.AfterSellingHold`), so it is still there once the hold is sold. Then
  the ship sells its hold first, one good a trip, by the rule every trader sells held cargo by, and
  takes the route after; a spare-time trip that fills its hold is interrupted for that
  (`GatheringInterrupted`, `Reason` `trade`), when it is safe. Without such a route the plan leaves the
  ship, and its hold, to the spare-time plan (D37).
- **A trip** (`TradeRoutePlanner`) is one good, bought at one market and sold at another:
  - its profit is what the sell market pays minus what the buy market charges, times the units,
    minus the fuel for the whole trip: from where the ship is to the buy market, then on to the sell
    market;
  - the units are as many as each earn `Trade.MinProfitPerUnit` (D79, asked on 2026-10-05: "A ship should buy as
    much as is profitable per trip, and sell as much as is profitable per trip"), up to the ship's free hold and what
    the credits no other trip holds back (D57) pay for (cargo may use the credit reserve, D17; the trip's fuel and
    `Trade.FuelReserveCredits`, 5,000, are kept back, D24: below them only fuel is bought). A market's trade volume is the
    most one purchase or sale takes, not its stock (the API's own definition), and the API gives no stock at all, only
    supply and activity levels; more goes in batches, each at the price quoted then. Each purchase raises the next quote
    and each sale lowers it, so a unit's price is estimated by its batch (`PriceSteps`): each batch bought 2%, 4% or 6%
    dearer than the one before, for a good traded up to 6, up to 20 or more at a time, and each sold 2% cheaper (measured
    on 2026-10-05 from the bot's 222 purchases since the reset: medians of 1.8%, 3.6% and 5.7% a full batch bought, 1.8%
    and 2.1% sold; a raised price was back within 1% after a median of 56 minutes). As each further unit earns less, the
    units stop at the first that wouldn't earn the minimum (`TradeRoutePlanner.TryEvaluate`). The trip holds back what
    they are expected to cost (`TradeRoute.CargoCost`). In X1-FJ91 every trade volume was 6, 18, 20, 60 or 180, by kind
    of good, and none moved in the run's first 18 hours; in X1-DC53, a week into its reset, 20 of 150 moved over two days,
    in steps of about 10%, up to three times where they started. D79 replaced D56's full hold in one purchase and one sale
    and D74's exception for ABUNDANT sellers;
  - the fuel is CRUISE, the distance rounded, at least 1 per flight, paid in whole FUEL units of 100
    at the market each flight ends at, at that market's price (where it sells none, the system's
    average). A flight longer than the tank holds refuels at markets that sell fuel on the way, the
    fewest stops first, then the cheapest fuel, each hop within a full tank. Never DRIFT (B47). The flights
    burn where the fuel allows it (slice 6.19, D84), which costs up to twice the fuel counted here, an extra
    cost accepted on 2026-10-05 ("I accept the extra fuel costs this brings");
  - it is lucrative when it earns at least `Trade.MinProfitPerUnit` per unit after fuel (D14); a trip that feeds the jump
    gate's material is worth taking while its goods sell for at least what they cost (D90, below).
- **Feeding the jump gate first** (slice 6.22, D89, asked on 2026-10-05: "Please make sure the trade routes prioritize
  the feeding to the portal construction materials"; since slice 6.49, D136, only once the gate can be built: the order ships
  are bought in has reached its loads, `TradeMarketMap.ConstructionFirst`, before which such a route ranks and pays as any
  other): while the system's jump gate needs materials and the construction plan is on, a lucrative trip that delivers a good to a market making one of those materials from it (the market exports
  the material, imports the good below ABUNDANT, and the production chains make the material from the good;
  `TradeMarketMap.ConstructionFeedOf`) comes before every other, whatever it earns. Since slice 6.45 (D128, asked on
  2026-11-08: "any trade should be for the gate or it's prereqs first. Any complete prereqs (e.g. fab mats that are done)
  should be removed from that list", chosen "Whole prereq chain") so does one further down the chain: to a market that
  makes, from the good, something a material still needed is made from, directly or through further goods
  (`TradeRoute.ConstructionStep`: 1 for the material, 2 for what goes into it, and so on), the nearest step first. A
  finished material's chain feeds nothing. Its `TradeStarted` says "which makes … from it, … steps from the jump gate
  (D128)".
  - **The gate's own materials** (slice 6.45, D128, "Traders leave gate goods"): no trip buys a material the gate still needs
    in the gate's system (`TradeMarketMap.IsConstructionMaterialAt`, `TradeRouteCheck.GateMaterial`). In the run of
    2026-11-01 the gate waited four days for its last 60 ADVANCED_CIRCUITRY while our traders bought 520 at its only seller,
    X1-UK3-D45, for about 700 a trip at A4, which makes QUANTUM_DRIVES from it; each purchase knocked D45 back to SCARCE,
    so the gate's loads (D66) never bought. The trade context reads the
  materials still needed from the construction cache (`TradeContextReader`). On 2026-10-05 the FAB_MATS markets D52 and
  F58 made 1 to 4 units a tick while their IRON was SCARCE: IRON for them now goes first. Such a trip's `TradeStarted` says
  "which makes the jump gate's … from it (D89)".
  - **At cost** (slice 6.23, D90, chosen on 2026-10-05: "Up to its fuel (Recommended)"): such a trip doesn't have to earn
    `Trade.MinProfitPerUnit`. It is worth taking while its goods sell for at least what they cost, only its fuel lost
    (`TradeRoute.IsWorthIt`), a sale at the price paid included; it buys while a unit's expected sale fetches what the unit
    costs, and at its sell market sells unless that would fetch less than the cargo cost and another market pays more. H60
    sold IRON for 105 to 157 within an hour on 2026-10-05, while D52 paid 151 to 155 and F58 150. "Goods not traded" shows
    such a route as "feeds the jump gate's …, … units for … after fuel (D89, D90)".
- **Ranking** (D15, D82, D85, D95): among the lucrative trips (after those that feed the jump gate, D89, D128, then those on
  one on a market's predicted prices at half its rate, D131, and before those to a
  market that exchanges the good, which come last and never count as feeding production, D91, `TradeRoute.ToExchange`),
  the one that earns most an hour first, an end product's rate counted at half (`TradeRoutePlanner.RankingRate`): one goes
  first only when it earns more than twice as much an hour.
  - **Per hour** (slice 6.27, D95, asked on 2026-10-06: "I want a "profit per time unit" so the system can choose between a
    short route that pays less or a long route that pays more"; chosen: "Whole trip, keep order. This should work in
    addition to Gate feeding first, Exchanges last and Products at half, not in spite of it."): a trip's rate is its
    profit after fuel over the whole trip from where the ship is (`TradeRoute.Seconds`, `TradeRoute.CreditsPerHour`): the
    flight to the buy market and the haul, each in CRUISE through its refuelling stops as the API reckons it (15 seconds
    plus the distance times 25 over the engine's speed, 9 for an engine not cached), and 10 seconds at each landing, a ship
    already at the buy market stopping there too (`TripTime`). The role board times its trade estimates the same way (D38),
    so a role's rate and a route's rank agree. A burnt leg (D84) is faster than counted. Of two traders the nearer one gets
    a route both could fly: the plan hands out the routes trader by trader, the best rate first. The goal keeps the trip's
    time (`TradeBetweenMarketsGoal.ExpectedSeconds`), `TradeStarted` gives the rate and the minutes ("… an hour over about
    … minutes"), and so do the "Goods not traded" reasons and `/status/trading-routes` (`expectedMinutes`, `creditsPerHour`).
    D14's minimum a unit, which sizes a trip (D79), stays as it was.
  - **End products** (D82, D85): an end product is a good nothing is made from by the game's production chains
    (`TradeMarketMap.IsEndProduct`; ships count as made from SHIP_PARTS and SHIP_PLATING), wherever it is sold. Asked on
    2026-10-05: "Why is iron prioritized over ship parts, although the profit would be a lot higher?" D15 had put a trip
    first only when its sell market makes a pricier good from the cargo, by its exports, so SHIP_PARTS, which sell only at
    shipyards' markets, never came first. D82 then put every end product after every other trip, until no trader took
    FOOD at about 75,000 a load while trips of 302 to 3,864 went first; D85, "Half weight", replaced that. The end
    products traded in X1-FJ91 are ANTIMATTER, ASSAULT_RIFLES, CLOTHING, DRUGS, FAB_MATS, FIREARMS, FOOD, FUEL, ICE_WATER,
    JEWELRY, MEDICINE, RELIC_TECH and SUPERGRAINS. Without the production chains every good is one, and the trips go by
    their rate alone. A trip's `FeedsTradeSymbol` still names the pricier good its sell market makes from the cargo, if
    any, for the journal and the routes view.
- **Across systems** (slice 6.29, D96, asked on 2026-10-06: "I'd like to expand the trade system so other systems actually
  get considered and used"; chosen: "Trade.MaxHaulDistance jumps (Recommended)"): the plan reads the systems the built gates
  reach within twice `Trade.MaxHaulDistance` (5) jumps of each free trader's system (`TradeContextReader.ReadReachAsync`), one
  map with their waypoints and markets (`TradeMarketMap`; distances are measured within a system only), and the ways
  between them (`TradeGates`): the explore plan's gates, with the jumps refused lately (`IGateNetwork`), the fewest jumps
  first (`ExploreAtlas.TryFindJumps`, D101). Each map keeps one search from each system its ways start from
  (`ExploreAtlas.JumpFinder`, slice 6.68, B92), not one a way.
  - **Reach**, read as: a route buys within `Trade.MaxHaulDistance` jumps of the ship's system and sells within that many of
    the buy market's. A flight to another system (`TradeRoutePlanner.TryPlanFlight`) flies to its system's gate as any
    flight does, jumps (no fuel; a ship jumps from orbit, so it fills no tank at the gate it leaves) and flies on from the
    last gate, whose market's fuel fills the tank where it sells any.
  - **Costs:** each jump buys one ANTIMATTER at the market of the gate it leaves (about 5,000 on 2026-10-06; where a gate's
    price was never seen, the average of those that were), a cost like the fuel: a route's profit is after both
    (`TradeRoute.AntimatterCost`). A trip that jumps keeps the credit floor every jump leaves (D63,
    `FleetExpansion.MinCreditReserve`) besides its antimatter, so it buys fewer units where the credits are short, and a
    ship with its cargo aboard can always jump on.
  - **Time:** a jump takes no time of its own, but starts a cooldown, and only the next jump waits for it: a flight doesn't.
    So a trip's time counts a cooldown only where it holds the ship, at a gate between two jumps, or when the haul's jump
    comes before the approach's cooldown is over (`TripTime`, also the ship's own cooldown left). A cooldown is estimated from
    the two systems' distance (`cached_systems`): 17 seconds plus 0.311 a unit, fitted to SPECTER-1's twelve jumps of
    2026-10-06, 400 to 2,221 apart, each next flight within six seconds of it (`TradeGates.CooldownSeconds`). Each `Jumped`
    line gives the real cooldown (`CooldownSeconds`) to hold it against.
  - **The rate chooses** (D95): a route abroad goes first only when it earns more an hour after its antimatter. In the
    tests, a market one jump away paying 6,000 for EQUIPMENT against A1's 3,499 earns about 860,000 an hour against
    107,000; at 3,700 it still earns more a trip, but less an hour, and goes after A1.
  - **Fresh prices only** (D96, `Trade.MaxPriceAgeMinutes`, 30): a market whose prices are older, or that was never seen with
    prices, buys or sells on no route, at home too (`TradeMarketMap.StaleMarkets`). Its fuel still counts for the flights.
    The market watch keeps the markets where our ships are fresh, abroad too, where the probes sit (slice 6.28). Only a ship
    at a market refreshes it, so a market no ship passes stays dark: no route, so no ship. Home's probes come before the jump
    gate's loads for that reason (slice 6.44, D127).
  - **No trip across the reset** (slice 6.72, D152, asked on 2026-11-15: "We know exactly how long each trade needs, so
    don't pick a trade that runs beyond the reset time."): a route whose estimated time (`TradeRoute.Seconds`: the flight to
    the buy market, the haul and a stop at each landing) would end later than `Trade.ResetSlackMinutes` (5) before the
    server's next reset (`ServerReset`, D150) isn't one of a ship's routes. `TradeContextReader` sets the time left on the map
    (`TradeMarketMap.TripSecondsLeft`), and `TradeRoutePlanner` checks it last, once a route is found lucrative
    (`TradeRouteCheck.EndsAfterReset`). It holds for the trading plan and the role board's trading estimates alike, so in the
    last hours a trader's estimate falls with the trips that still fit. A trip already on its way isn't judged again; with
    no reset known, every trip may start.
  - **Predicted prices** (slice 6.46, D131, asked on 2026-11-08: "Can we make a dead reckoning prediction rule for any
    markets without active ships or probes so that our command ship goes there to trade eventually? ... But only do this for
    the home system."; chosen "Any trader, fresh first", then: "a predicted 1000 profit should rank lower than a certain 1000
    profit. A predicted 1000000 profit should rank higher than a certain 1000 profit."; since slice 6.47, D132, every system's:
    "I'd like to expand the prediction logic to all systems"): a market older than `Trade.MaxPriceAgeMinutes` that was seen
    with prices isn't stale: its goods are predicted for now (`MarketDeadReckoning`, `TradeMarketMap.PredictedMarkets`),
    each price drifted back towards the good's resting price at the market on a log scale, e^(−t/τ) of the gap left after the
    time t since the look. Fitted on the runs of 2026-10-11 to 2026-11-01 (gaps where we didn't trade the good): an export's
    resting price is the lowest it showed this run, τ 16 hours; an import's the highest of the 24 hours up to the look, τ 4
    hours; with fewer than 5 looks the supply at the look bounds it (`ExportLadder`, `ImportLadder`). The sell price moves with
    the purchase price; after 4 hours the supply follows the predicted distance from rest, an export's only growing, an
    import's only shrinking; the trade volume, and a good the market exchanges, stay as seen. On real gaps of 16 to 32 hours
    the purchase price was off by a mean 11.8% for exports (21.9% as last seen) and 2.5% for imports (7.6%); the export rule
    errs on the cheap side when someone else buys meanwhile.
    A route on a predicted market ranks at that market's weight of its rate an hour (`TradeRoute.PredictionWeight`, both
    markets' weights multiplied when both are predicted), the gate's chain first all the same; the trading plan logs "goes on
    predicted prices" for it. A trip reads its system the same way (`ITradeContextReader.ReadTradeAsync`), so it is judged at
    its buy market as it was chosen, and the market it gets to is fresh then. A market never seen with prices stays stale.
  - **How far predictions are trusted** (slice 6.47, D133, asked on 2026-11-08: "The more other players are trading there,
    the lower the prediction accuracy should be. This should count for the entire system, not just the market itself. In fact,
    I'd like it to ripple out."; chosen "Market transaction lists" and "1 : ½ : ¼"): every market read lists the market's
    recent transactions (`MarketDataModel.Transactions`), and the other agents' (a ship whose symbol isn't ours and a dash) are
    stored once each (`MarketTradeHandler`, `market_trades`, kept 7 days). A predicted market's weight
    (`PredictionConfidence`) counts those of the last day: the market's own fully, the rest of its system's at
    `Prediction.SystemSharePercent` (50), those of the systems one jump away through built gates at
    `Prediction.NeighbourSharePercent` (25); with none it is `Prediction.MaxWeightPercent` (90), every
    `Prediction.HalvingTrades` (10) of them halve it, and it never falls below `Prediction.MinWeightPercent` (10). The counts
    are read at most once a minute. `spacetraders_market_other_agent_trades{system,waypoint}` shows them.
  - **Who crosses systems**, read from D96 with D58, D65, D83 and D86: a ship whose role is trading (the trade role on the
    board; with the board off, a cargo ship), not a shuttle kept for a collection point. A drone, a builder and the survey
    ship in its spare time trade in their own system between their trips, as their own work is there; so does a shuttle
    kept for a collection point, which collects at home once a drone is parked there. The plan hands each trader routes
    from its own map: the systems in reach, or its own system (`TradeMarketMap.WithoutJumps`).
  - **Where a trader stays** (D96): where its last sale leaves it, and its next route is ranked from there, across the
    systems within the reach of that one. Cargo it holds is sold, or jettisoned (D42), in the system it is in. Cargo ships
    are bought at home, and a route abroad counts as one that waits for a new one (D88).
- **Saving up for a trip** (D56, `FullHoldSavings`): "Full hold or nothing, when this occurs the credit
  floor should be temporarily expanded so any ship purchases wait for the full hold to be bought before new ships
  are bought." When a free trader's best route, credits aside, carries more units than the credits for cargo pay for
  (with the trip's fuel), the plan notes it ("saves up for … (D56)"), and the trader takes the best trip it can pay for
  meanwhile: fewer units (D79), or another route. The credit reserve every ship purchase keeps grows by the dearest such
  hold (`BudgetPolicy`), so ships are bought after it. The saving ends when the trader sets off for that hold (what
  the trip holds back takes its place, D57, so ships still wait until it is bought), when the trader's best route is
  another it can pay for, or when the ship no longer trades. In memory: a restart forgets it, and the plan notes it
  again at its first pass. Setting off with fewer units on the route it saved up for ends the saving too.
- **Credits held back for a trip** (D57, `TripReservations`): "Let's have these credits reserved as soon as a ship
  starts towards it, so that this cannot happen (waste of time and fuel)." A trip holds back what its cargo was expected
  to cost when it was chosen, batch by batch (`TradeBetweenMarketsGoal.ReservedCredits`, D79), from the moment it starts
  towards the buy market until the cargo is aboard, less what each batch bought so far cost; a trip that is blocked or
  done holds back nothing. The plan gives the other
  traders only the credits no trip holds back, a trip at its buy market spends its own and those no other trip holds
  back, and every ship purchase leaves them (`BudgetPolicy`). Kept with the trip's goal, so a restart keeps it. A
  price that rose since the trip was chosen is paid from the credits no trip holds back. Seen on 2026-10-03 at 19:29Z:
  SPECTER-8 set off to buy 15 EQUIPMENT (49,485) at K85, another trader spent about 121,000 before it got there, and
  the trip was dropped with nothing bought. A construction trip on its way to buy holds back its cargo the same way
  (slice 6.6, D64), and the traders leave it too.
- **The trade list** (slice 6.63, D148, asked on 2026-11-13: "As soon as the gate is built, we'll soon have 1000s of markets
  to trade with. Then quantity over quality starts to become more important"). Until the home system's jump gate is built
  (`HomeGate`: its construction site complete, or, with none cached, the gate not under construction), every route is
  worked out, with each market's fuel price. Once it is built, a background worker on the leader (`TradeListService`, beside
  the plan and step loops) builds a list of high-value trades every `Trade.ListRebuildSeconds` (60):
  - it reads the markets within the trading plan's reach of home, as a reach map, and estimates every trade with a price
    gap for no ship in particular (`TradeListBuilder`). The units are a hold of the fleet's largest, as far as each earns the
    minimum at the batch prices (D79). The haul goes straight from the buy market to the sell market through the fewest
    gates. Its fuel is the map's average fuel price per unit of distance (fuel is 0.9% of a margin across systems), its
    antimatter is each gate's price (49%), and its time is at the default engine speed;
  - it keeps the best `Trade.ListPerSystem` (25) bought in each system, so a ship anywhere finds a close one, and the best
    `Trade.ListSize` (2,000) of all. "Best" is what the haul earns an hour, halved for an end product or an exchange sale,
    times the markets' prediction weight (D131–D133), as a ship's routes are ranked. It keeps them as it works the
    trades out, not every trade first (slice 6.67: 2.3 million on 2026-11-14);
  - the reader hands the latest list to every reach map while it is at most `Trade.ListMaxAgeMinutes` (30) old and was
    built from the ship's system (`TradeList.Covers`; a system the gates don't join to home keeps every route). On such a
    map `Rank` and `Judge` look only at the list's trades, each worked out exactly for the ship as before: its flight to
    the buy market, its hold, its credits, the price steps, the rules below. So a trader takes a close high-value trade,
    and every rule that chooses among routes still holds. The trading plan, the role board and the cargo-ship checks
    read routes this way; the probe plan's `BestRateThrough` works on one system and doesn't use the list;
  - after a reset the new agent's gate isn't built, and the worker drops the old agent's list;
  - after a restart the list is built again, about 90 s at 3,100 markets. Until the worker's first round the role board
    and the trading plan wait (`TradeListStore.IsReady`, slice 6.66, B91): without a list they would work out every
    route, which ran the pod out of memory. The other plans run, and the ships keep stepping.
- **Each tick** every free trader gets a trip, from the cached prices:
  - one that holds cargo first sells it where it fetches the most after fuel, one good a trip, when that
    earns anything. Once no good aboard pays for its sale, the goods go overboard before the trader takes a
    route (D42, `HeldCargo`): they would only take room from it. The contract's ore on a ship that mines for
    the contract stays aboard while the contract wants it, and so do the materials the home gate still needs while
    the construction plan is on (slice 6.6), which that plan, bootstrapped first, has the ship supply;
  - otherwise the best route goes first, to the trader it is best for, and a route one trader holds
    is not offered to another (D18). Nor is a good at a market where another trip is on its way to buy it, a trade or a
    construction trip, those given out earlier in the same pass included: one buyer at a time (D80, `HeldBuys`, asked on
    2026-10-05). Every purchase raises the price, so a second trip would find the market the first left behind: on
    2026-10-05 SPECTER-D and SPECTER-E were both sent for EQUIPMENT at K94, D bought first and E dropped its trip on
    arrival, seven times since the reset. A trip holds the good from when it starts until its cargo is aboard. It logs
    `TradeStarted`.
- **A surveyor with cargo** that the survey plan left free (nothing to survey), and that doesn't gather in
  its spare time, sells its hold the same way, one good a trip, and jettisons what doesn't pay (D42): it
  would otherwise carry it for good. A ship that gathers in its spare time keeps its hold for its next trip
  (D37).
- **A jettison** (`CargoJettison`, D42) throws all of one good overboard, stores the hold the API answers
  with, counts the units in `spacetraders_jettisoned_units_total` and journals `CargoJettisoned` (`Reason`
  `no_buyer`, or `not_worth_the_fuel`). A ship in flight keeps its cargo. A jettison the API refuses is
  logged at Warning and the cargo stays aboard; the same good of the same ship isn't tried again for 10
  minutes (`JettisonRetries`, in memory), as the plan asks on every tick.
- **Cargo ships** (D21, which replaced D16): when every trader has a trip, the plan buys the next
  ship in `Trade.ShipPurchases` (`SHIP_LIGHT_SHUTTLE,SHIP_LIGHT_HAULER,SHIP_LIGHT_HAULER`): the Nth
  while the fleet has fewer than N cargo ships (a hold and a tank, nothing to mine, siphon or survey
  with), at the shipyard at home that sells it for the least and doesn't have it SCARCE (D121), and only when the new ship
  would have a lucrative route from the shipyard with the credits left after the purchase. Once the list is bought, one at a time,
  in turn with the drones (D43), the ship with the largest hold (slice 6.33, D112, asked on 2026-10-07: "it should pick
  whatever the known ship with the highest cargo capacity is, as long as it is not scarce", with "Within the trade reach"
  and "Next largest"): of the ships that the shipyards within `Trade.MaxHaulDistance` jumps of home list with their hold
  (a shipyard lists that only while a ship of ours is there), those that would be cargo ships and that the shipyard
  doesn't have SCARCE, as cached, the largest hold, of equal holds the cheapest, then the nearest to home
  (`LargestHoldAsync`). A shipyard abroad counts only where a probe of ours is or is on its way (`ProbePlanner.Whereabouts`)
  while the probe plan is on, to answer the purchase's call (D30); the new ship trades from there (D96). The purchase
  refuses it where the shipyard, fetched again just before, lists it SCARCE (`Scarce`, as every purchase since D121),
  and the next pass takes the next largest. Beyond the list, too, only when the traders can't keep up
  (D88, asked on 2026-10-05: "can you add a limitation on buying more trade ships unless a trade ship actually adds
  value?"): a route worth `Trade.ShipPurchaseMinRouteProfit` (10,000) that the new ship would have from the shipyard,
  and no trader holds, has waited `Trade.ShipPurchaseWaitMinutes` (30) for a ship with every trader busy
  (`TradeShipDemand`, in memory: a start waits anew). A stable market never gets there. `ShipPurchaseService` keeps
  the credit reserve. One purchase a pass, when the order ships are bought in lets it: a ship of the list is
  saved up for, whatever the routes; a ship beyond it needs nothing until a route has waited so, so the drones' turn
  comes. Once a route has waited, a ship beyond the list goes before the probes when `Trade.ShipPurchaseIntervalMinutes`
  (30) have passed since the plan last bought a cargo ship, of the list or beyond it, or none is on record
  (`PurchaseTier.TimedCargoShip`, slice 6.34, D116, asked on 2026-10-07: "So once every half hour, money permitting, a
  trade ship is bought, independent on whether probes still need to be bought", with "Keep D88's check", "Save up, probes
  wait" and "Keep the turns too"): the credits are saved up for it, and the probes wait. Till then it takes its turn with
  the drones after the probes, as before (`BeyondTheListTierAsync`).
- **The state** (`plan_states`, `TradingAutomation`) lists the held routes (Assigned) and up to 20
  lucrative routes no trader holds (Pending), each with the free traders that could have taken it,
  for the `ShipLeftIdle` rule, and when the plan last bought a cargo ship (`LastShipBoughtAt`, slice 6.34, D116), so a
  restart doesn't start the half hour again. It is written only when it changes. `GET /status/trading-routes` serves it
  (slice 2.17, D75): the held routes, then the others numbered in the order the plan gives them out, for the markets
  dashboard.
- **Why a good isn't traded** (slice 2.18, D76): where the plan lists a free trader's lucrative routes, it puts every
  route with a price gap (a market in the system sells the good for less than another pays for it) through the same
  checks `Rank` runs, in their order (`TradeRoutePlanner.Judge`): the buy market in reach, the sell market in reach from
  it, room in the hold and a price and trade volume at both markets, a unit the credits for cargo pay for after the
  trip's fuel, and the first unit and the trip after fuel earning the minimum (D14, D79). A good another trip is on its
  way to buy at that market (D80) is left out, as a held route is. The state's `NotTraded` keeps, for each such good that no
  trader's route carries, the check its route failed for the free trader that got furthest with it (then the largest price
  gap), in a sentence with the figures (`TradeRouteJudgement.Why`): `buy_market_out_of_reach`, `sell_market_out_of_reach`,
  `no_room`, `too_few_credits`, `not_lucrative`, `ends_after_the_reset` (D152),
  `waiting` for a lucrative one among the 20 waiting routes kept ("It waits
  for a free trader"), or `below_the_listed_routes` for a lucrative one beyond them. Routes reach across systems (slice
  6.29): a market whose prices are too old is judged on no route, and a good counts as traded, or waiting, wherever its route
  buys it. B66: a good whose route waited had no
  row, being listed, and once no trader was free the waiting routes went and the good was in neither list (asked on
  2026-10-05: "Assault Rifles should make a tidy profit at 2191, yet it doesn't even show up in the Goods not traded and why
  tab"). A system without a free trader at a pass, every trader there on a trip, keeps what was found there before, with
  its time, less the goods a trader's route now carries. Ships that gather in their spare time aren't judged.
  `/status/trading-routes` serves it as `notTraded`.
- **After each purchase and sale** the trip fetches the market again while the ship is still docked
  there (D25, `MarketRefresher`), so the next decisions see what the trade did to the prices. A
  failed fetch is logged at Warning and leaves the trade as it is.
- **Prices change** while a trip is under way. A ship can't change course in flight, so the trip
  reconsiders where it lands, with the prices its arrival has just fetched: see
  `TradeBetweenMarkets` under [Executors](#executors).

### Spare time (`SpareTimePlanService`, slice 6.8)

Asked for on 2026-10-02: "I'd like my command ship not to be idle." With the survey plan on, the
command ship surveys (D20), and with every ore stocked (D27) it waited. The spare-time plan, bootstrapped
last, gives it something to do then; your decisions are D34–D37.

- **Who:** a surveyor (with the survey plan on) that also has a mining laser or a gas siphon, a hold and a
  tank (`FleetRoles.GathersInSpareTime`): the command ship. With the survey plan off it is a miner, and the
  mining plan gives it work. With the role board on (slice 6.9), a ship with the survey role that has a mining
  laser or a gas siphon, a hold and a tank.
- **The order (D34):** survey first, then trade, then mine or siphon. The survey plan goes first, the
  trading plan takes the ship for a route that waits for it (see [Trading](#trading-tradingautomationservice-slice-65)),
  and this plan gets it only when neither did.
- **The trip** (`GatherAndSellGoal`, one per goal; `GatheringStarted`, `Method` `mines` or `siphons`):
  1. at the nearest asteroid (with its mining laser) or gas giant (with its gas siphon) that it can reach
     through refuelling stops and that yields a good a market it can carry it to buys (D35,
     `GatherPlanner.TryFindSource`): in X1-DC53 usually XB5C, where it surveys. No survey guides it: the
     surveys stay for the drones;
  2. it mines (`ExtractResourcesCommand`) or siphons (`SiphonResourcesCommand`) once per cooldown, keeping
     every good a market it can carry it to buys, whatever it is, and jettisoning the rest (D33's rule),
     until its hold is full. A source that no longer yields anything a market buys ends the trip;
  3. full, it sells the hold one good at a time, each where it fetches most after the fuel to get there
     (D36, `TradeRoutePlanner.TryFindBestCargoSale`, the rule every trader sells held cargo by): it records
     the sale in the goal, flies there, docks, sells in batches of the trade volume and fetches the market
     again (D25). A full hold sells even where the sale doesn't pay for its fuel, or the next trip would have
     no room; after that, what doesn't pay for its fuel stays aboard for the next trip;
  4. the goal ends, and the plans choose again: a survey, a trade or the next trip.
- **Interrupted** while the trip still fills its hold (a trip that sells is nearly done):
  - a survey that needs taking takes the ship at once, with its hold aboard (D37): surveying needs no room,
    and the next trip fills the hold on;
  - a route that waits for it takes it, its hold sold first (D34): see Trading;
  - only when replacing the trip's goal is safe (`SpareTimeInterruption`): no goal step of the ship runs
    (B46), and the ship as stored isn't in flight, so its arrival still matches the goal that flew it (B17).
    Otherwise a later tick tries again. The journal says `GatheringInterrupted` (`Reason` `survey` or
    `trade`, with the `Units` aboard).
- **Its state** (`plan_states`, `SpareTime`) lists each such ship, what it does (`Gathering`, `Selling`,
  `Busy` with another plan's work, or `Waiting` with nowhere to gather and sell) and its trip's source, for
  the `ShipLeftIdle` rule; it is written only when it changes. A ship with a full hold that no market it can
  reach buys jettisons it (D42), and gets its trip on the next pass: a trip would end at once, on every tick.
- **Visibility:** each extraction logs `Extracted` and each siphon `Siphoned`, with `Target` `whatever sells`.
  The yield counts in `spacetraders_extracted_units_total`, so the dashboard's mined panels show it, but a
  spare-time extraction isn't counted in `spacetraders_extractions_total`: the survey statistics would read an
  extraction without a survey, which it is by design, as a sign of too few surveys. The fleet view says
  `mining in its spare time`, `siphoning in its spare time` or `selling …`.
- **Off** (the default), the command ship surveys and waits as before, and doesn't trade (D20); a trip under
  way waits where it is, as every plan's goals do, and a survey still takes the ship off a trip that fills
  its hold.

### Purchasing

- **`ShipPurchaseService`:**
  1. It needs the ship type's price cached for that shipyard. Early in a reset, no ship has
     visited a shipyard yet, so purchases fail with "price unknown".
  2. It refuses a ship that wouldn't earn its price back before the server resets (`WontPayBack`, slice 6.70, D150,
     below), and asks `BudgetPolicy`.
  3. It refuses a ship the shipyard's cached listing has SCARCE (`Scarce`, D121, below), and calls for no ship there.
  4. It needs one of our ships at the shipyard, not in flight: the API sells a ship only there (D30).
     Without one it makes no API call; it records a call at the shipyard (`ShipyardCalls`, in memory,
     open until the plan's next pass, a tick later, or 2 minutes after the last attempt if that is later, B79), which the probe plan answers with its nearest free
     probe, and the plan's next attempt buys. A purchase closes the call.
  5. With a ship there, it fetches the shipyard again and judges the payback and asks `BudgetPolicy` again with the price
     the shipyard asks now (a cached price can be hours old, and every purchase moves it); when the
     fetch fails it uses the cached price. It refuses a ship the shipyard, fetched again, lists at SCARCE (`Scarce`).
  6. It buys the ship and saves the new credits and the ship, with its mounts, modules, frame and engine as the
     purchase returns them (slice 6.31). Mining capability also follows from the ship type, so a purchased
     `SHIP_MINING_DRONE` or `SHIP_ORE_HOUND` counts as a miner whatever is recorded. With the role board on, the new
     ship waits a tick for its role (slice 6.9).
  7. It publishes `NewShipPurchasedEvent` (for the ledger) and `AgentCreditsChangedEvent`, and records the
     purchase for the order ships are bought in at once (`PurchaseNeeds.Bought`): the ledger's row comes a
     moment later.
  8. It tells the name book the fleet, the new ship in it, and its `ShipPurchased` line says the name the
     bot gives the ship: "the bot calls it PICKAXE-3" (slice 2.14, see [Names](#names-shipnames-slice-214)).
  - A purchase that doesn't happen says why (`ShipPurchaseFailure`): `PriceUnknown`, `OverBudget`,
    `NoShipAtShipyard`, `Scarce` or `WontPayBack`.
- **Only a ship that pays back before the reset** (`ShipPayback`, slice 6.70, D150, asked on 2026-11-15: "Does a ship
  earn it's own price back before the end of the week?"): a reset ends the run with its ships and credits, so a ship is
  bought only if what its type earns an hour, from `Purchase.PaybackLeadHours` (1) after the purchase until the reset,
  covers its price. The reset is the one startup read from the server's status (`Runtime.Reset.Next`, `ServerReset`);
  with none, or one that has passed, nothing is judged. A type's earnings are its record: what its ships
  (`ShipNames.TypeOf`) earned in the last 24 hours, net of cargo, fuel, antimatter and repairs, over the hours they were
  owned in it, once those come to 24 ship-hours (worked out at most every 5 minutes). The drones, whose ore the shuttle
  sells, and a type with a shorter record take the role board's estimate for their role (mining, siphoning, else
  trading): the average of its estimates of the ships of the type, else of every ship. Probes, interceptors and
  surveyors earn nothing themselves: their plans judge them by what they serve (slice 6.71, D151,
  `ShipPayback.JudgeWorthAsync`). One more probe in a system is worth the best promise of its markets no probe is at or
  on its way to (`ProbeWorth`, D134, D135); a market never seen counts as the system's best seen market, else the average
  of the markets elsewhere that promise anything; with nothing known, the probe only has to reach its work before the
  reset. The probe plan judges at most 3 systems a pass, in its order, and needs no probe that won't pay back
  (`WontPayBack`). A surveyor counts as one drone of its system by the role board's mining estimate. Nor is a type
  nothing is known of judged. The
  order ships are bought in treats a need that won't pay back as no need (below), and the purchase judges again with the
  price the shipyard asks.
- **No ship at SCARCE** (slice 6.37, D121, asked on 2026-10-09: "As with the other ships, do not buy INTERCEPTORS if the
  supply is SCARCE", then "Every purchase"): no plan buys a ship where the shipyard has it SCARCE (`ScarceShips`). Each plan
  leaves a shipyard whose cached listing says SCARCE alone when it chooses where to buy (the contract's drone, the survey
  ships, the mining and siphon drones, the collection points' shuttles, the cargo ships of the list and beyond it, the
  explorers, the probes), takes another shipyard that sells the ship if there is one, and otherwise needs nothing, so
  nothing after it in the order waits for a purchase that can't be made. Until then only the probes (D97) and the largest
  hold (D112) kept to it.
- **`BudgetPolicy`:** spendable credits are the cached credits minus the credit reserve (slice 6.10b,
  D51, `CreditReserve`): `FleetExpansion.MinCreditReserve` (60,000) and
  `FleetExpansion.ReservePerTradingCargoUnit` (1,000) for every unit the ships that trade can carry, so
  the traders can still buy their loads after a purchase. The ships that trade are the cargo ships, the
  command ship (cached as `COMMAND`; it trades whenever it isn't surveying, D34, D38) and any other ship
  the role board has in the trade role. Drones that gather, probes and surveyors buy no cargo: with every
  hold counted, the 205 units of 2026-10-03 would have asked 265,000, above what the credits peaked at.
  With the command ship alone the reserve is 100,000; a light shuttle (40) makes it 140,000, a light hauler
  (80) 220,000, a second 300,000. While a trader saves up for a trip the credits don't pay for yet
  (D56, see [Trading](#trading-tradingautomationservice-slice-65)), the reserve grows by the dearest such hold, and
  by what the trade and construction trips on their way to buy hold back for their cargo (D57, D64). It is judged from
  the cached fleet, the role board and the trips' goals at every evaluation, and exported as
  `spacetraders_credit_reserve`. A load of the jump gate's materials, which pays nothing back, is judged like a ship
  purchase (slice 6.6, D64): see [Construction](#construction-constructionplanservice-slice-66).

### The order ships are bought in (`PurchaseOrder`, slice 6.10b)

Asked on 2026-10-03: "I feel there are too many siphoning drones and not enough other ship types." Each
plan bought on its own, and a drone (~50k) was affordable long before a light shuttle (114k) or a probe
(77k): five siphon drones and two mining drones were bought overnight, and no probe or cargo ship. Your
decisions are D43, D47 and D48: "I'd like at least 1 drone per mineral that is scarce or limited, then
save up for cargo ships, then a mix based on if the minerals aren't going above LIMITED", the mix being
"Alternate drones and cargo ships, but probes first".

- **The order** (`PurchaseTier`), first first:
  1. `Contract`: the contract's drone, while no miner is free for the contract (D23, D40);
  2. `Surveyor`: a designated surveyor for each system with mining drones (D47);
  3. `Coverage`: a drone for each SCARCE or LIMITED mineral, ore or gas, until there is one drone per
     such mineral and area (D48, D53);
  4. `SurveyorPerArea`: one more surveyor for each area with mining drones that has none (D55: "The second
     surveyor is lower priority than the first on the buy order");
  5. `CargoShips`: the cargo ships of `Trade.ShipPurchases` (D21), saved up for;
  6. `HomeProbes`: a probe for every market of the headquarters' system (D29), the shipyards first, those that sell
     `SHIP_EXPLORER` first of all (D109), an interceptor wherever a shipyard sells one (D119), before the gate (slice 6.44,
     D127: "all home probes should come before building the gates"). With every shipyard that sells them SCARCE it says it
     needs nothing, so the gate goes on (D97, D121); while it waits for one of our ships at its shipyard, the loads go on and
     leave its price (D118). Until 6.44 the home probes stood with the others, behind the gate: in the run of 2026-10-25 the
     first came at hour 69.6;
  7. `Construction`: no ship, but the home gate's next load of materials (slice 6.6, D64: "after the cargo ships"),
     spent for good, so it keeps the credit reserve as a purchase does; reported with the material as the ship
     type and its market as the shipyard, worth the load with its fuel. The mining plan's drones for the gate's
     smelters stand here too (slice 6.25, D92: "Same tier as gate loads, capped. If the gate can be built, it should be
     built, otherwise extra miners can be built."): the load comes before them unless it waits for its markets
     (`PurchaseNeed.WaitsForMarkets`: SCARCE or LIMITED, D66, or another buyer there, D80), whatever the credits; they
     never hold the load back;
  8. `Explorer`: every explorer the explore plan wants (slice 6.30, D98: "Start with one before probes"; D102), the further
     ones too since slice 6.33 (D113: "I'd like Explorers (order 10) to go in front of probes (order 8)"); the command ship
     fetches one unless a probe of ours answers the purchase's call (slice 6.32, D108);
  9. `TimedCargoShip`: one more cargo ship, the largest hold (D112), once a route has waited for it (D88) and
     `Trade.ShipPurchaseIntervalMinutes` (30) have passed since the trading plan last bought a cargo ship, or none is on
     record (slice 6.34, D116: "I would like to switch priorities between new trade ships and probes. So once every half
     hour, money permitting, a trade ship is bought, independent on whether probes still need to be bought."); till then
     its next cargo ship takes its turn at 11;
  10. `Probes`: a probe for every market (D29) of the explored systems within the trade reach (slice 6.28, D97), the
      shipyards first, those that sell `SHIP_EXPLORER` first of all, wherever the gates reach them (slice 6.32, D109, D111); 8
      until slice 6.34, 9 until slice 6.44;
  11. `Alternating`: drones by the miners' rule (D28, D32) and one more cargo ship, the largest hold a shipyard within
      the trade reach lists, not SCARCE there (slice 6.33, D112), in turn: the kind not bought last, so after the list's
      last cargo ship a drone, then a cargo ship, and so on (the ledger's `ShipPurchase` rows, which carry the type, and
      this process's purchases, which the ledger gets a moment later). Any drone counts, the contract's and a scarce
      mineral's too; a cargo ship is any other ship but a probe, an interceptor (D119), a surveyor or an explorer, whichever type the trading plan
      bought for its hold (`SHIP_BULK_FREIGHTER`, which the domain's `ShipType` now lists, included). A turn passes when the
      other kind has nothing to buy: no drone's first trip would serve a market short of its mineral, or a miner is free;
      no new cargo ship would have a lucrative route, or a trader has no trip. A turn that passed isn't made up later;
  12. `FarProbes`: a probe for every market of the other explored systems (slice 6.28, D97: "all explored markets when
      money allows", "After drones/cargo"), the shipyards first (slice 6.32, D109). It was 11 until slice 6.33 moved the
      further explorers, 10 (`MoreExplorers`), to 7 (D113), 11 again since slice 6.34 put `TimedCargoShip` at 8, and 12
      since slice 6.44;
  13. `MiningAbroad`: a miner for a system abroad, one per ore its fresh markets are short of (slice 6.40, D122: "outside
      of the home area, mining is low priority, and should never be in the way of trading"), last of all. It takes no turn
      with the cargo ships: a drone's turn passes while only it waits.
- **Needs** (`PurchaseNeed`, `PurchaseNeeds`, a singleton in memory): every plan that buys says on each
  pass what it would buy now, or nothing, and asks before it buys (`IPurchaseOrder.ReportAsync`). A plan
  may buy when no other plan that is on has a need that comes first, or between drones and cargo ships,
  the turn. A need counts while its plan is on, and only while it can be met: its plan's cap not reached, a
  known shipyard selling the ship. Until each plan that is on, and could need something earlier, has said
  what it needs in this tick or the one before, or within the last 2 minutes (`PurchaseNeeds.Counts`, `GameTicks`,
  B79), nothing after it is bought. A tick that runs the plans takes minutes, so the probe plan goes by what the survey,
  mining, siphon, construction and trading plans, which run after it, said in the tick before. After a start, or a pause
  in which no plan ran (a 502 pauses them for 3 minutes, while the ticks go on every 5 seconds), the probe plan waits a
  tick; a plan that fails before it says holds the purchases after it. The
  construction plan, which runs after the mining plan, holds back the gate's miners until it has said what it needs
  (D92): its load could be one it may buy now. A need for a ship that wouldn't earn its price back before the server
  resets is no need (slice 6.70, D150, `ShipPayback`, see [Purchasing](#purchasing)): it holds back nothing after it, and
  logs "Ship purchase: the Trading plan's SHIP_BULK_FREIGHTER for ... wouldn't earn its price back before the reset" at
  Information once an hour for each plan and type.
  Once the home jump gate is built (`HomeGate`), a need of a plan that buys mining equipment (`PurchaseOrder.MiningPlans`:
  the contract, survey, mining and siphon plans, with their drones, ore hounds, surveyors and collection points' shuttles)
  is no need either (slice 6.74, D153, asked on 2026-11-18: "I'd like to stop buying any mining equipment as soon as the
  gate is finished."); before that nothing changes. It is checked before the payback, holds back nothing after it, and
  logs "Ship purchase: the Mining plan's SHIP_MINING_DRONE isn't bought: the home jump gate is built, and no mining
  equipment is bought after it (D153)." at Information the first time for each plan since the start. The trading plan's
  light shuttles are cargo ships and stay; the miners already bought keep working.
- **What it means:** the credits pile up for the purchase first in the order, while everything after it
  waits: the probes fly on, the drones and traders work, only their purchases wait. The order says who
  may buy; the credit reserve stays the purchase's own check (`BudgetPolicy`). The tick still runs the
  plans in their order (explore, contract, probe, survey, mining, siphon, construction, trading), so after a purchase the
  next one in line may come in the same tick.
- **A purchase that waits for a ship** (slice 6.36, D118: "Yes please, as long as the total doesn't dip below the total
  needed for the freighter."): a need whose purchase waits for one of our ships to reach its shipyard (the call its
  purchase made is open, D30: a probe on its way, or the command ship fetching an explorer, D108) lets the needs after it
  go first, each as long as the credits after it leave the waiting needs' prices and the credit reserve, its "credits
  needed" on the dashboard (`PurchaseOrder.WaitingForAShip`). The purchase keeps them too, with the shipyard's price as it
  asks it then (`PurchaseNeeds.HeldFor`, `ShipPurchaseService`). With several waiting, a purchase behind them keeps all
  their prices; a need that waits for credits, or anything else before it, still holds it back.
- **Visibility:** `spacetraders_purchase_need_credits{plan,tier,position,ship_type,shipyard}`, one series
  per plan that needs something, worth the ship's price: the lowest `position` is what the credits are
  saved up for. A purchase is journaled as before (`ShipPurchased`); a purchase held back by the order logs
  only at Debug.

### Which ships a plan considers free

| Plan | Claims a ship with | Treats a ship as free when |
|---|---|---|
| Scout | an assignment and a goal | — (picks one ship, once) |
| Explore | an `Explore` assignment, and a `JumpGoal` or `ExploreSystemGoal` | it is the command ship (cached type `COMMAND`), not in transit, and has no assignment and no goal (or a finished or blocked one) |
| Contract | an assignment only | it is a miner (not a surveyor while the survey plan is on), not in transit, and has no assignment and no goal (or a finished or blocked one) |
| ProbeDeployment | a `DeployProbeGoal` | it is a probe (`FleetRoles.IsProbe`: a probe frame, or cached as `SHIP_PROBE` or `SATELLITE`; or an interceptor, slice 6.38, D119), not in transit, and has no goal (or a finished or blocked one) |
| Survey | a `SurveyWaypointGoal` | it has a surveyor mount, is not in transit, and has no assignment and no goal (or a finished or blocked one), or is on a spare-time trip that fills its hold (D37) |
| Mining | a `MineAndSellGoal` | it is a miner, not in transit, and has no assignment and no goal (or a finished or blocked one) |
| Siphon | a `SiphonAndSellGoal` | it is a siphoner (`FleetRoles.IsSiphoner`: a gas siphon, a hold and a tank, nothing to mine or survey with), not in transit, and has no assignment and no goal (or a finished or blocked one) |
| Construction | a `SupplyConstructionGoal` | it is in the home system and not a probe, not in transit, and has no assignment and no goal (or a finished or blocked one); a load goes only to a builder with an empty hold (the construction role, or with the role board off a ship that can build and doesn't survey, the largest holds up to `Construction.Ships` when that is above 0), a delivery of held materials to any such ship |
| Trading | a `TradeBetweenMarketsGoal` | it has a cargo hold and a fuel tank, isn't a surveyor while the survey plan is on, is not in transit, and has no assignment and no goal (or a finished or blocked one). With the spare-time plan on, a ship that gathers in its spare time too, free or on a spare-time trip that fills its hold, but only for a route that waits for it (D34) |
| SpareTime | a `GatherAndSellGoal` | it gathers in its spare time (`FleetRoles.GathersInSpareTime`: a surveyor, with the survey plan on, with a mining laser or a gas siphon, a hold and a tank), is not in transit, and has no assignment and no goal (or a finished or blocked one) |

**With the role board on** (slice 6.9), the roles replace the fixed rules in the table: the contract
takes a ship that can mine and doesn't have the survey role, whatever its role (D40); the survey plan a ship
with the survey role; the mining plan one with the mining role, the siphon plan one with the siphon role;
the construction plan one with the construction role for a load (slice 6.6); the trading plan one with the trade
role, or the mining, siphon or construction role; the spare-time plan a ship with the survey role and a mining laser
or a gas siphon, a hold and a tank. Each still needs to be out of transit,
with no assignment and no goal (or a finished or blocked one), as in the table. A ship with no role (`None`:
just bought, or none of its roles' plans is on) gets work only from the contract plan, when it can mine. The
scout and probe plans don't read the roles.

**Consequences:**
- After scouting, the command ship has no goal and no assignment. With the survey plan on it
  surveys (D20), and with the spare-time plan on too it trades or gathers when it has nothing to
  survey (D34); with the survey plan off it is a miner, so the contract or the mining plan takes it,
  and trading only when neither has work for it.
- A drone that finishes a trip is free for a moment: the contract plan, bootstrapped first, takes it
  while the contract needs units (D23), and the mining plan otherwise.
- With the role board on, the command ship surveys while it is the only ship that can survey and a drone
  can mine (D38); every drone mines for the contract while the contract wants ore (D40), and otherwise
  gathers whatever trading would pay (D58): it shares a pair once every pair below ABUNDANT has a drone, and trades
  only once nothing it can gather is below ABUNDANT (D77).

---

## 4. Ships: goals, executors and commands

### Goals

- **Storage:** each ship has at most one active goal, stored in `cached_ships` (`GoalId`,
  `GoalKind`, `GoalPayloadJson`, `GoalStatus`).
- **Kinds:** 20 kinds are defined, but only fourteen are ever created: `ScoutWaypoint`,
  `DeployProbe`, `MineAndSell`, `SiphonAndSell`, `GatherAndSell`, `TradeBetweenMarkets`,
  `SurveyWaypoint`, `MoveToWaypoint` (the survey ship's move, D54), the explore plan's `Jump`, `ExploreSystem`
  (slice 6.11) and `Warp` (an explorer's warp, slice 6.31), `SupplyConstruction` (a construction trip, slice 6.6), and the mining plan's `MineForShuttle` (a drone
  parked at a far asteroid) and `CollectOre` (a shuttle's round of collecting there; slice 6.18, D83). The older
  `SiphonResource`, like `MineResource`, is never created.
- **Status:** `Assigned`, or `Blocked` once the circuit breaker stops the goal (see below).
  Nothing else changes it (B16). A blocked goal also records why, in `StatusReason`
  (`runaway`).
- **Set by:**
  - the scout, explore, probe, survey (a survey, or a move to where most drones mine, D54), mining, siphon,
    construction, trading and spare-time plans; the survey and trading plans
    also replace a spare-time trip that fills its hold (`SpareTimeInterruption`, slice 6.8);
  - `MineAndSellGoalExecutor` and `SiphonAndSellGoalExecutor`, which record that their trip's drift has
    ended (slice 6.10c) and that it turns to selling, `GatherAndSellGoalExecutor`, which records that its
    trip turns to selling and each sale it chooses, and
    `TradeBetweenMarketsGoalExecutor`, which records its purchase, and a sale it moves, and
    `SupplyConstructionGoalExecutor`, which records its purchase, in their own goal (the goal id stays, so the
    arrival still matches), and `ExploreSystemGoalExecutor`, which records each stop visited.
- **Cleared by:**
  - `DeployProbeGoalExecutor` when it finishes, `TradeBetweenMarketsGoalExecutor` when the trip is
    sold or dropped, `MineAndSellGoalExecutor`, `SiphonAndSellGoalExecutor` and
    `GatherAndSellGoalExecutor` when the trip is sold or can't go on, and
    `SurveyWaypointGoalExecutor` after each survey (slice 6.4; B16's survey part, fixed: survey goals
    were never cleared), `MoveToWaypointGoalExecutor` at the move's target (D54; a target in another system is reached through the gates, slice 6.30), `JumpGoalExecutor` after the jump (or
    when the credits no longer pay for it), `ExploreSystemGoalExecutor` after the last stop, and
    `SupplyConstructionGoalExecutor` when the trip has supplied its site or is dropped (slice 6.6);
  - the scout plan, when its last stop is done.
- **A trip books what it made** (D46, slice 6.10a): the six trip goals (`TradeBetweenMarkets`, `MineAndSell`,
  `SiphonAndSell`, `GatherAndSell`, since slice 6.6 `SupplyConstruction`, which earns nothing, and since slice 6.18
  `CollectOre`, activity `collecting`, which sells what parked drones mined; the parked drone's `MineForShuttle` is no
  trip) derive from `TripGoal`, which keeps `Earned` (sales) and `Spent` (cargo bought)
  as the executor records them (a goal stored before has both at 0). Every end of a trip clears the goal and then books
  it (`TripBook`): fuel is the ship's `FuelPurchase` ledger rows since the goal's `StartedAt`, profit is earned − spent −
  fuel, logged as a `TripEnded` line and counted by activity. Sales and purchases come from the goal because a sale's
  ledger row is written after the goal has ended; fuel, bought at departures minutes earlier, is in the ledger by then.
  The ends: sold, and every way a trip stops early (`rejected`, `nothing_aboard`, `not_bought_here`, `no_buyer`, and a
  trade's `not_lucrative`, `not_possible` and `not_bought_here`), `interrupted` when the survey or trading plan takes a spare-time trip
  over, and `runaway` when the circuit breaker blocks a trip; a construction trip's `supplied`, or why it was dropped
  (`not_needed`, `not_sold_here`, `low_supply`, `over_budget`, `wrong_location`). Not booked: a contract round trip closed without a
  delivery (released at a restart, or when the contract is fulfilled), goals an agent reset wipes, and the earlier
  batches of a sale that fails partway; a trade bought before slice 6.10a's deploy books its whole sale once.

### `ShipGoalExecutorService`

- **Loads** the ship with `FindAsync`. That skips the arrival dead-reckoning that `GetAllAsync`
  applies (B17).
- **Runs** one step of the executor for the active goal. Only the eleven kinds above are
  dispatched (the move since B56), so `IdleGoalExecutor` is unreachable.
- **Skips** every goal step while `Automation.Enabled` is off, whatever triggered it, and the
  goals of a plan that is switched off.
- **One step at a time per ship** (B46): a step that finds another step of the same ship running is
  skipped (`ShipGoalStepGuard`, in memory), and the next tick takes the ship's next step. The tick and
  an arrival could both step a ship as it docks, and a trade step would have bought twice.
- **Skips** a goal that is `Blocked`. It stays blocked until a plan replaces it; mining, siphon,
  trading and spare time treat its ship as free, but the scout plan never replaces its goal. The explore and probe plans
  clear a goal blocked by a refused jump or warp and choose again (B98).
- **Circuit breaker:** before each step it counts the ship's goal steps over the last minute
  (`GoalStepCircuitBreaker`, in memory). The tick alone takes 12. Above
  `Automation.CircuitBreaker.MaxGoalStepsPerMinute` (default 60) it doesn't run the step: it
  blocks the goal with reason `runaway`, logs `ShipBlocked` at Warning and counts
  `spacetraders_goal_breaker_trips_total{ship}`. A loop like B1 is stopped after 60 steps. It
  remembers each ship's last trip (`LastTrips`, in memory) for the `CircuitBreakerTripped` rule,
  because mining, siphon and trading replace a blocked goal at once.
- **Counts** every step it runs in `spacetraders_goal_steps_total{kind}`.
- **A sale refused for cargo the ship doesn't hold** (B95): the API adapter raises `CargoRefusedException` when the API
  refuses a sale because the ship's cargo "does not contain" the units, which is what a sale the API carried out but whose
  answer was lost leaves behind (on 2026-11-21 Wolverine's 60-second limit cancelled one in flight). Whichever goal sold,
  the step reads the ship's cargo from the API ([API] `GET my/ships/{ship}/cargo`), stores it, logs a warning and ends as
  Progressing; the next step sells what the ship holds. Before, the same sale was sent again on every step.
- **On Completed,** only a scout goal triggers anything: advancing the scout plan. No status,
  event or history row is written for any outcome.
- **Called by:**
  - the tick (every ship);
  - `ShipNavigationCompletedHandler`;
  - `StartupRecoveryService`.

### Executors

In this table, *[cmd]* means an inline command (`InvokeAsync`) and *[API]* a direct call to the
game API. Every executor first returns "waiting for arrival" while the ship is in transit.

No executor navigates to the waypoint it is already at. At its target, an executor that needs the
ship docked docks it, and one that needs it in orbit orbits it; that is the whole step, and the next
step does the work.

**How they fly** (`GoalFlight`, slice 6.19, D84, asked on 2026-10-05: "I'd like a ship to burn if they can reach the
destination with double fuel consumption, but cruise if they cannot", and "can we optimize the routing for a location
where a combination of cruising and drifting is faster than just drifting?"): one leg a step, as
`TradeRoutePlanner.TryPlanNextLeg` plans it:

- within reach of a chain of markets that sell fuel, the next stop of that flight, the fewest stops first (B47);
- out of that reach, the first leg of the fastest way (`TryPlanMixedFlight`): CRUISE legs on the fuel aboard, the tank
  filled at each market that sells fuel, and DRIFT legs (1 fuel whatever the distance, ten times slower) where nothing
  faster gets on, by the API's flight times (A* over the waypoints and the fuel aboard; about a millisecond in X1-FJ91's
  94 waypoints). From H60 to B44, a drone cruises to F57 by way of A1 and drifts the 244 from there: 2.0 hours, against
  2.9 drifting to B7 first;
- a leg burns (twice as fast, on twice the fuel) when the tank holds twice its CRUISE fuel and burning strands nothing:
  into a market that sells fuel, where the tank fills; elsewhere only when what is left still takes the ship on as
  cruising would (to the trip's market with no more refuelling stops, or, without one, to a market that sells fuel, in
  CRUISE, B58); in a way out of reach, only a cruise leg into a market that sells fuel. Otherwise it cruises;
- no leg lands the ship with an empty tank where no fuel is sold (asked on 2026-10-05: "A ship can technically land
  anywhere with 1 fuel and then drift to a fuel station"): with 1 left it can always drift on to fuel.

In orbit at a market that sells fuel, short of a full tank, a ship docks first when a full tank would fly the leg
differently (further, or in BURN): only a docked ship fills its tank. Without a way known (a ship without fuel), it
flies straight there in CRUISE and the navigation does what it can. The contract's commands fly the same way
(`CommandFlight`). The planners still count CRUISE for reach, time and fuel; a burnt leg costs up to twice the fuel
they count.

| Executor | Behaviour |
|---|---|
| `ScoutWaypoint` | Docked at the target: mark it visited and complete. In orbit at the target: dock. Elsewhere: [cmd] navigate towards it (`GoalFlight`: through refuelling stops when it is beyond one tank, B47, in BURN where that strands nothing, D84). |
| `DeployProbe` | One flight of a probe (slice 6.3). At the target (the arrival fetched its market and shipyard, and docked): clear the goal and complete; the probe plan chooses again. Elsewhere: in DRIFT, [cmd] switch to CRUISE first (a probe has no tank, so no flight costs it fuel); then [cmd] navigate. An interceptor (slice 6.38, D119), which has a tank, [cmd] navigates in its system as every ship with one does (`GoalFlight`: through refuelling stops, in BURN where that strands nothing), with no switch first. To a market of another system (slice 6.28, D101), the jumps on the way (`GoalJumps`): the fewest through built gates (`ExploreAtlas.TryFindJumps`), [cmd] navigate to its system's gate (`GoalFlight`), and there the jump, as the `Jump` row's; after a jump the next step goes on from the next gate, and in the market's system it navigates there. No way known any more, or a jump that would leave less than the credit floor: clear the goal, and the plan chooses again; a refused jump blocks the goal with `jump_refused`, which the probe plan's next pass clears before it chooses again (B98). |
| `MineAndSell` | One trip (slice 6.4). **Drifting** (slice 6.10c, D45), first, for a trip to a market out of the ship's CRUISE reach: [cmd] navigate towards that market the fastest way (`GoalFlight`, D84: cruising as far as it can and drifting the rest, 1 fuel whatever the distance and about ten times slower), logging `DriftStarted` on the leg that drifts; at the market (the arrival docked it), record that the drift has ended; the trip's next flight refuels there. **Mining:** [cmd] navigate towards the asteroid (`GoalFlight`: in the leg's mode, which switches a ship left in DRIFT out of it; in BURN when what is left still takes the ore to the market as cruising would, D84; refuelling stops when it is beyond one tank; in orbit at a fuel market where a full tank would fly the leg differently, dock first so the navigation refuels); there, wait for the cooldown, then [cmd] `MineResourceVolumeCommand` once per step, which extracts with the best survey for the ore and keeps the other ores a market buys within one tank (`KeepOtherOres`, D71). A full hold, of any ores, turns the trip to selling. **Selling:** with none of the trip's ore aboard, clear the goal and complete (the plan sells the other ores); else navigate towards the sell market, dock, [API] sell the trip's ore in batches of the market's trade volume, publishing `ShipCargoSoldEvent` for each, fetch the market again (D25), clear the goal and complete. A market that no longer buys the ore, or an extraction the command rejects, clears the goal; the plan chooses again. |
| `SiphonAndSell` | One trip (slice 6.7), as `MineAndSell`, the way to a far market first included (slice 6.10c, D84). **Siphoning:** [cmd] navigate towards the gas giant (`GoalFlight`); there, wait for the cooldown, then [cmd] `SiphonResourcesCommand` once per step, which keeps every gas a market it can reach buys (D33). A full hold, of any gases, turns the trip to selling. **Selling:** with none of the trip's gas aboard, clear the goal and complete (the plan sells the other gases); else navigate towards the sell market, dock, [API] sell the trip's gas in batches of the market's trade volume, publishing `ShipCargoSoldEvent` for each, fetch the market again (D25), clear the goal and complete. A market that no longer buys the gas, or a siphon the command rejects, clears the goal; the plan chooses again. |
| `GatherAndSell` | One spare-time trip (slice 6.8). **Gathering:** [cmd] navigate towards its asteroid or gas giant (`GoalFlight`); there, wait for the cooldown, then [cmd] `ExtractResourcesCommand` at an asteroid or `SiphonResourcesCommand` (for `whatever sells`) at a gas giant, once per step, keeping every good a market it can reach buys. A source that no longer yields anything a market buys ends the trip. A full hold turns the trip to selling. **Selling:** choose the good that fetches most after fuel (with a full hold, even at a loss on the fuel) and record the sale in the goal; navigate there, dock, [API] sell it in batches of the market's trade volume, publishing `ShipCargoSoldEvent` for each, fetch the market again (D25), and clear the sale from the goal; the next step chooses the next. A market that no longer buys the good: the next step chooses again. Nothing left that pays for its fuel: clear the goal and complete. An extraction or siphon the command rejects clears the goal; the plan chooses again. |
| `TradeBetweenMarkets` | [cmd] navigate towards the buy market (`GoalFlight`: in BURN where the fuel allows it, otherwise CRUISE, D84; a ship left in DRIFT is switched out of it, slice 6.10c), by way of refuelling stops when it is beyond one tank (each stop's arrival refreshes that market), and dock. **Docked at the buy market:** with nothing bought yet, work the trip out again with the prices the arrival has just fetched (the flight there is spent, so only the fuel still ahead counts); when not even a unit earns the minimum, the trip no longer earns it a unit after fuel (`not_lucrative`), or the credits, its own and those no other trip holds back (D57), don't pay for a unit (`not_possible`), clear the goal (`TradeDropped`) and the plan chooses again from there. Otherwise buy in batches (D79): each [API] purchase takes the units of the next batch of the trade volume whose sale, as last seen at the sell market and each batch sold a step cheaper (`PriceSteps`), still earns `Trade.MinProfitPerUnit` over the price quoted now (`TradeRoutePlanner.UnitsWorthBuying`), up to the free hold and what the credits pay for with the fuel ahead kept back; it publishes `CargoPurchasedEvent`, logs `CargoBought`, fetches the market again (D25) and stores the goal with what the batch cost, holding back only what is left to buy; a restart goes on from what is aboard. The first batch whose units wouldn't earn the minimum ends the buying; then record the purchase in the goal and end the saving for that route, if any. Then navigate towards the sell market and dock. **Docked at the sell market:** when selling there no longer earns `Trade.MinProfitPerUnit` over what the cargo cost and another market pays more after fuel, move the sale there, once per trip (`TradeRerouted`); otherwise sell in batches of the market's trade volume (D79): [API] sell one, publishing `ShipCargoSoldEvent` and logging `CargoSold`, fetch the market again and store what it fetched, and go on while the quote still earns the minimum. When it no longer does, the rest goes where it fetches more after fuel, on the same once-per-trip terms (`TradeRerouted`), or with nowhere better is sold there all the same; a sale that never earned it sells anyway. Then clear the goal and complete. A market that doesn't buy the good, once the sale has moved: clear the goal (`TradeDropped`); the plan then sells the cargo where it can. **A market in another system** (slice 6.29, D96): a step through the gates (`GoalJumps`, as the `Jump` row's): [cmd] navigate to its system's gate (`GoalFlight`), and there the jump once the cooldown and the credit floor allow it; after it the next step goes on from the next gate, and in the market's system it flies there. At the buy market the trip is weighed on the map of the systems in reach when it sells in another system: the haul's fuel, its antimatter and the credit floor are kept back from the batches (`TradeRoutePlanner.KeptBackFor`, D63). A trip with nothing aboard that can't jump on (no way known any more, a refused jump, or a jump that would leave less than the floor) is dropped (`TradeDropped`, `no_way`, `jump_refused` or `not_possible`). One with its cargo aboard keeps it and waits, stepped each tick: for the way, which comes back an hour after a refusal (`JumpRefusals`), or at the gate for the credits; past `Health.Ship.MaxMinutesWithoutChange` that shows as `ShipStuck`. A sale moves only within its system. |
| `MoveToWaypoint` | One flight to a waypoint (D54). At the target (its arrival docked it): clear the goal and complete. Elsewhere: [cmd] navigate towards it (`GoalFlight`); out of the ship's CRUISE reach (**Drifting**), that is the fastest way, which cruises as far as it can and drifts the rest (D84), logging `DriftStarted` on the leg that drifts. The survey plan moves a ship that can only survey this way. |
| `Jump` | One jump (slice 6.11). Not at the system's gate: [cmd] navigate towards it (`GoalFlight`). At the gate: wait for the cooldown; when the credits after the antimatter (its price at the gate's market as last seen; fetched once if never seen) fall below `FleetExpansion.MinCreditReserve`, clear the goal (the plan holds the jump); docked, refuel when the gate sells fuel and the tank isn't full, then orbit; [API] jump to the destination gate, store the nav and the cooldown, store the credits, publish `ShipJumpedEvent`, log `Jumped`, clear the goal and complete. In the destination's system already: clear the goal and complete. A refused jump (`JumpRefusedException`): block the goal with `jump_refused` and log `ShipBlocked` at Warning; the plan chooses again. The jump is `GoalJumps`' (slice 6.28), which every flight between systems shares; a refused jump is also recorded in `JumpRefusals`, so no way goes through that gate for an hour. |
| `Warp` | One warp of an explorer (slice 6.31, D100, D101). In transit: wait for the arrival. In the destination's system: clear the goal and complete. Otherwise `GoalWarps`: docked at a market, [cmd] refuel when the tank isn't full, then orbit; in orbit at a market where a full tank would warp where this one can't, or in BURN, [cmd] dock first; short of the fuel where it can't refuel, [cmd] navigate to its system's nearest market (`GoalFlight`). Then set the flight mode (BURN where the fuel pays for it, CRUISE otherwise, D104) and [cmd] warp (`IWarpSubCommand`: [API] warp, store the nav and the fuel, publish `ShipInTransitEvent`, schedule the arrival for the goal), and log `Warped` with the fuel and seconds against those reckoned, a warning where they differ. A BURN warp refused for its fuel warps in CRUISE. A refused warp (`WarpRefusedException`): block the goal with `warp_refused`, log `ShipBlocked` at Warning, and record it in `WarpRefusals`, so no warp goes there for an hour. No fuel-safe warp (the tank short, or where the system lies unknown): clear the goal; the plan chooses again. A flight between systems of a ship with a warp drive (`GoalJumps`, the `DeployProbe`, `MoveToWaypoint` and `TradeBetweenMarkets` rows) takes the same step where its fastest way warps. |
| `ExploreSystem` | Scouting one system (slice 6.11). At the next stop: fetch its market (`MarketRefresher`) and its shipyard unless they were stored since the goal began (the arrival stores them; a jump doesn't), mark it visited, and record the visit in the goal; after the last stop clear the goal and complete. A fetch that fails is logged and the ship moves on. Before a flight, wait for the cooldown (a jump's); then [cmd] navigate towards the stop (`GoalFlight`). |
| `SurveyWaypoint` | One survey (slice 6.4). [cmd] navigate towards the asteroid (`GoalFlight`). Docked there: orbit. On cooldown: wait. In orbit: [API] survey, store the cooldown and the surveys (`SurveyKeeper`: `cached_surveys`, `Surveyed` per survey, `spacetraders_surveys_taken_total`), clear the goal and complete. A failed survey clears the goal too (the plan gives it again; a failure that repeats shows as `RepeatingError`). |
| `SupplyConstruction` | One construction trip (slice 6.6). [cmd] navigate towards the buy market (`GoalFlight`: through refuelling stops, in BURN where that strands nothing) and dock. **Docked at the market**, with the prices the arrival has just fetched: the units are the trip's, at most the free hold and what the site still needs less what the other construction trips carry; the trip is dropped (`ConstructionDropped`) when that is nothing (`not_needed`), the market no longer sells the material (`not_sold_here`), its supply is SCARCE or LIMITED (`low_supply`, D66), or the first batch would dip into the credit reserve (`over_budget`, D64; what the trip holds back is its own to spend); otherwise buy them in batches of the market's trade volume (D81): for each, [API] buy it at the price quoted then, publish `CargoPurchasedEvent` (`ForConstruction`: the ledger's `ConstructionBuy`), log `CargoBought`, fetch the market again (D25), and store the goal with what the batch cost, holding back only what is left to buy; a restart goes on from what is aboard. Before each batch it checks the market as the last refresh fetched it: when the supply has fallen to SCARCE or LIMITED, or the batch would dip into the reserve, it buys no more and takes what it has to the site (logged at Information). Then it records the purchase in the goal: the units it bought, what they cost. Then navigate towards the site and dock. **Docked at the site:** with none of the material aboard, clear the goal and complete; else supply as much as the site still needs, as cached (when that says none, it fetches the site once more), [API] supply, store the site and the hold the API answers with, publish `ConstructionSuppliedEvent`, log `ConstructionSupplied`, clear the goal and complete. A supply the API refuses (4800, 4801: `not_needed`; 4802: `wrong_location`) logs `ConstructionDropped` at Warning, fetches the site again and clears the goal, with the cargo aboard; the plan doesn't offer that ship the material again for 10 minutes. Every end books the trip (`TripBook`, `construction`): a loss, as supplying pays nothing. |
| `MineForShuttle` | A drone parked at a far asteroid (slice 6.18, D83). Elsewhere: [cmd] navigate towards the asteroid the fastest way (`GoalFlight`, D84): out of its CRUISE reach (**Drifting**) it cruises as far as it can and drifts the rest, logging `DriftStarted` on the leg that drifts; at the asteroid, record that the drift has ended. **At the asteroid** (orbiting first: the arrival docked it, and a transfer needs both ships in the same state): with cargo aboard and a shuttle with a `CollectOre` round there, in orbit, with room and not selling, [API] transfer each good (`POST my/ships/{ship}/transfer`), as much as the shuttle has room for, storing the drone's hold the API answers with and the shuttle's as it held and was handed, and logging `CargoTransferred`; a refused transfer is logged at Warning and fetches the shuttle's hold again. Otherwise, with room, wait for the cooldown, then [cmd] `MineResourceVolumeCommand` once per step with the best survey for its ore, keeping the ores a market buys within one tank (D71); with its hold full and no shuttle there, wait, without an API call. It never ends on its own: the mining plan gives it again while the point is open. |
| `CollectOre` | A shuttle's round of collecting (slice 6.18, D83). **Collecting:** [cmd] navigate towards the asteroid (`GoalFlight`); there, orbit, and wait without an API call while the drones hand over, until its hold is full, or no drone with a place there is at the asteroid: then record that it sells. **Selling:** [cmd] navigate towards the market and dock; [API] fetch its hold (the drones wrote the cache from what they handed over), [API] sell each good the market buys in batches of its trade volume, publishing `ShipCargoSoldEvent` and logging `CargoSold`, jettison what the market doesn't buy (D42), fetch the market again (D25), clear the goal and book the trip (`collecting`, `sold`, or `nothing_aboard`). |
| `Idle` | Unreachable. |

### Commands

- **`NavigateToWaypointCommand`:**
  - Already at the destination: it does nothing and logs a warning. It publishes no
    `ShipNavigationCompletedEvent`, because that would run the caller's goal step again without
    progress (B1, fixed).
  - Docked: it refuels if the waypoint sells fuel, then orbits.
  - In orbit, it sets the flight mode the command asks for, if any (`FlightMode`, slice 6.10c, slice 6.19;
    `FlightModeSubCommand`, which calls the API only when the ship's mode differs): the leg's, as every flight
    a goal plans asks for it (`GoalFlight`, D84: BURN, CRUISE or DRIFT). A probe asks for none: its executor
    switches a probe in DRIFT to CRUISE itself. The contract's commands don't send this command; they set the
    leg's mode themselves (below).
  - Then it navigates. A flight the fuel aboard can't pay for in the ship's flight mode (`FlightFuel`,
    from the cached positions: the distance rounded, at least 1, in CRUISE; twice that in BURN; 1 in DRIFT)
    isn't asked of the API, which would refuse it with a 400 (B62); it goes to the fallback at once, with a
    warning, as does a flight the API refuses for its fuel. The fallback flies a leg planned in BURN in CRUISE
    when the fuel aboard pays for that (D84), then tries DRIFT mode and intermediate markets, then schedules
    the arrival and publishes `ShipInTransitEvent`. Every flight a goal or the contract plans goes through
    refuelling stops when it is beyond one tank, and the fastest way where no chain of fuel markets reaches
    (D84), so the fallback is left for a ship whose fuel has run short of its plan. It leaves the ship in
    DRIFT, and the ship's next flight asks for its leg's mode, which switches it out of DRIFT (B47).
  - A navigate the API refuses because the ship is in transit (4200, 4214) or already at the destination
    (4204) means the cache has the ship in the wrong place: an earlier navigate went through at the API but
    lost its answer (B83). The API adapter raises `NavigateRefusedException` for those codes only, and
    `NavigateSubCommand` reads the ship's nav from the API instead ([API] `GET my/ships/{ship}`), with a
    warning, then goes on as if the navigate had answered: it stores the nav, publishes `ShipInTransitEvent`
    and schedules the arrival (at once for a ship that has landed), so the arrival docks it and resumes its goal.
- **`WarpSubCommand`** (slice 6.31): warps a ship in orbit to a waypoint of another system ([API] warp), stores the nav and
  the fuel it answers with, publishes `ShipInTransitEvent` and schedules the arrival for the goal, as a navigation does; the
  arrival goes on as below. A refusal is the API's `WarpRefusedException`, left to `GoalWarps`.
- **On arrival** (`NavigateToWaypointArrivedCommand`) it refreshes the market through `MarketRefresher`
  (publishing `MarketDataRefreshedEvent`; an answer without prices isn't stored, B62) and the shipyard
  (an answer without the ships for sale leaves the cached ones, B64), docks, and publishes
  `ShipNavigationCompletedEvent`.
- **Orbit, Navigate, Dock, Refuel and FlightMode** are DI sub-commands, not bus messages. Refuel publishes
  `ShipRefueledEvent`.
- **`MineResourceVolumeCommand`** extracts once per call at an ASTEROID, ASTEROID_FIELD or
  ENGINEERED_ASTEROID waypoint (B48, fixed: only the last two were accepted, so 56 of X1-DC53's 57
  asteroids were refused), with the best usable survey of the waypoint for its ore
  (`SurveySelection`: the largest share of the deposits, then the larger deposit, then the later
  expiry), or without one. An ore hound with a surveyor (slice 6.39, D120, asked on 2026-10-09: "have them survey until
  the desired mineral is found, then mine the survey", with no limit) surveys instead while no usable survey of the
  waypoint holds the ore: [API] `POST my/ships/{ship}/survey`, the surveys kept for every miner (`SurveyKeeper`, journaled
  `Surveyed`), the cooldown stored; the next call extracts with the best one that holds the ore, or surveys again. A
  survey that fails is logged as a warning, and that call extracts without one. It counts the extraction
  (`spacetraders_extractions_total`, with or without a survey), the survey's use, and logs `Extracted`. A survey the API refuses (4224
  exhausted, 4221 expired, 4220 not verified, or a 422 without a game error code when it can't read
  the survey, reason `rejected`, B51; mapped by the API adapter to `SurveyRefusedException`) is
  dropped and journaled as `SurveyEnded`, and nothing is extracted that step (B49, fixed: the survey
  would have been tried again on every step). A rejected survey is also logged as a warning with the
  API's response body. The survey goes back to the API as it was given out, its expiry in the API's
  own form (`…51.937Z`, B51). Other goods are jettisoned, but for a mining trip's (`KeepOtherOres`, D71): it keeps
  every other ore a market buys within one tank of the asteroid, a full tank's CRUISE flight without a refuelling stop.
  The contract's round trips keep only the contract's ore.
- **`SiphonResourcesCommand`** (slice 6.7) siphons once per call at the GAS_GIANT waypoint the ship is
  at, in orbit (a docked ship orbits first; the arrival docks it), off cooldown and with room in the
  hold, without a survey: the API's siphon call takes none. It stores the cargo and the cooldown,
  counts the yield in `spacetraders_extracted_units_total` (not in `spacetraders_extractions_total`,
  which the survey statistics read) and logs `Siphoned`. It keeps every good that a market the ship can
  carry it to from the gas giant buys (D33), whichever gas its trip is for, and jettisons the rest, which
  would fill the hold for good. Another waypoint type is refused, with a `ShipStateMismatchEvent`.
- **`ExtractResourcesCommand`** (slice 6.8) extracts once per call at the ASTEROID, ASTEROID_FIELD or
  ENGINEERED_ASTEROID waypoint the ship is at, for a spare-time trip, without a survey (the surveys stay
  for the drones, D35): in orbit (a docked ship orbits first), off cooldown and with room in the hold.
  It stores the cargo and the cooldown, counts the yield in `spacetraders_extracted_units_total` (not
  in `spacetraders_extractions_total`) and logs `Extracted` (`Target` `whatever sells`, no `Signature`).
  It keeps every good that a market the ship can carry it to buys, as a siphon does (D33), and jettisons
  the rest. Another waypoint type is refused, with a `ShipStateMismatchEvent`.
- **`MineResourceVolumeCommand` and `FulfillContractDeliveryCommand`**, used by the tick's contract
  work, dead-reckon arrival themselves and navigate without a goal id (B17). The mining and survey
  goals navigate with `NavigateToWaypointCommand`, which carries the goal id, so their arrivals wake
  them. The contract's flights go in CRUISE (B47, `CommandFlight`): straight to the asteroid or the
  delivery when the fuel aboard will do, otherwise to the first market on the way that sells fuel,
  one leg a tick. A ship the next tick finds at such a stop is in orbit, so it docks and refuels before
  it flies on; a docked ship fills its tank before it orbits.
- **`PatchShipNavCommand`** changes the flight mode; the probe executor sends it (a navigation that asks
  for a mode sets it itself).
- **Selling and buying** are direct API calls from the executors, which publish what they did.
- **Credits:** whatever changes the credits stores them in the cached agent and publishes
  `AgentCreditsChangedEvent` (`AgentCreditsUpdates`): refuels, sales, cargo and ship purchases, jumps,
  and contract payments (B7, fixed). Startup sync and agent registration write the credits
  without the event.
- **A ship in the wrong state** for a command (for example not in orbit) leads to a
  `ShipStateMismatchEvent`, which only writes the activity log.

### Arrivals and timers

1. Navigate stores an arrival in `scheduled_ship_events`, keyed by ship and goal id.
2. `ShipEventScheduler` loads all timers into memory, sleeps until the next one (or 30 s), deletes
   the row and publishes `ShipArrivedEvent`. It is not leader-gated.
3. `ShipArrivedEventHandler` continues only if the event's goal id matches the ship's active goal
   (B17). It then sends `NavigateToWaypointArrivedCommand`.
4. `NavigateToWaypointArrivedHandler` fetches the market and the shipyard there and docks the ship:
   the dock is what takes the ship out of transit in the cache. It then publishes
   `ShipNavigationCompletedEvent`, whose handler runs the goal's next step.

**A lost arrival** (B70): Wolverine drops a message after its last retry, and the timer was deleted
when it fired, so an arrival whose dock fails for good (as in a network outage of the game's API) is
gone, and the cache keeps the ship in transit. Every goal step would wait for it. So a goal step for a
ship stored in transit more than 5 minutes past its arrival time (`LostArrivals.Margin`) schedules
its arrival again, for its active goal, at most once every 5 minutes per ship, and logs a warning
("its arrival is scheduled again"); the arrival then runs from step 2. A restart did the same
through the startup sync, which stores every ship as the API has it.

Cooldown timers are never scheduled, and `ShipCooldownExpiredEvent` has no handler. Goals that
wait for a cooldown simply run again on a later tick.

### Names (`ShipNames`, slice 2.14)

Asked on 2026-10-04: "SHIPS are now named by the game in ascending order. Can we make custom names within the API which
should be type-number … Bonus points if there's a list of relevant names for each of the types, one of which is picked
per reset to call that type, e.g. all sattelites being called SPUTNIK-1, SPUTNIK-2 etc. … while SIPHON DRONE and MINING
DRONE are both EXCAVATORs, they should get different names." Your decision is D72: the name shows beside the symbol.

- **The game's symbol stays** what every API call, table, metric label (`ship`) and journal line keys a ship by
  (`SPECTER-4`): the API can't rename a ship. The name is the bot's own, worked out from the fleet, never stored.
- **A ship's type** (`ShipNames.TypeOf`) is the one it was bought as, while it is cached by that; after the next start's
  sync, which caches its registration role instead (B25), what its frame makes it: `FRAME_PROBE` a probe,
  `FRAME_FRIGATE` the command frigate, `FRAME_SHUTTLE` a light shuttle, `FRAME_LIGHT_FREIGHTER` a light hauler, a
  `FRAME_DRONE` a mining drone, a siphon drone or a surveyor by its mount, and so on. Both give a bought ship the same
  type, so it keeps its name across the restart.
- **Each type has a list of names** (`ShipNames.Lists`, one for every type a shipyard sells): probes after probes and
  telescopes (SPUTNIK, VOYAGER, …), mining drones after what digs (PICKAXE, MOLE, …), siphon drones after what sips
  (MOSQUITO, HUMMINGBIRD, …), surveyors after their instruments, the command frigate after flagships, shuttles after small
  birds, haulers after pack animals, and so on. No name is in two lists. Each server reset picks one name of each list,
  by its reset date (FNV-1a, so every start of the reset picks the same); on 2026-10-04 the command frigate is INTREPID,
  the probes MARINER, the mining drones PICKAXE and the siphon drones HUMMINGBIRD.
- **The number** counts the ships of the type in the order they joined the fleet, which is the order of the game's own
  numbers, in hexadecimal (SPECTER-F before SPECTER-10): MARINER-1 is the starting probe, MARINER-2 the next bought.
  Ships only join the fleet, so a name never changes during a reset.
- **A type with no list** (a frame no shipyard type has yet) is named after its registration role: `PATROL-1`.
- **Where it shows** (D72: beside the symbol): `ShipName` on every log line about a ship (`ShipNameEnricher`), and the
  `ShipPurchased` line says it; `spacetraders_ship_name_info{ship,name,type}`, which the SpaceTraders dashboard's Fleet and
  Roles tables show in a "name" column, and its journals in front of a line (gembernodes); the ship list of the internal
  API (`/status/ships`, `name`), which the WebUI's fleet page shows, and searches, and the ship's page.
- **The name book** (`IShipNameBook`, in memory) keeps the names for the log lines, which can't read the fleet: startup
  recovery, a purchase, the ship list and the metrics every 10 seconds tell it the fleet. A ship it hasn't been told of
  yet has no `ShipName`; before agent bootstrap has picked the agent, nothing has one.

---

## 5. Events

### Published at runtime

| Event | Published by | Handled by |
|---|---|---|
| `ShipInTransitEvent` | Navigate, startup recovery | Dashboard notification; `activity_logs` row |
| `ShipArrivedEvent` | `ShipEventScheduler` | `ShipArrivedEventHandler` → `NavigateToWaypointArrivedCommand` |
| `MarketDataRefreshedEvent` | Arrival at a market; the market watch; a refresh after a trade (D25) | `MarketPriceSampleHandler` → `market_price_samples`, one row per good (B19, fixed) |
| `ShipNavigationCompletedEvent` | Arrival, after docking (`NavigateToWaypointArrivedCommand`) | `ShipNavigationCompletedHandler` → one goal step |
| `ShipRefueledEvent` | Refuel | `LedgerEntryHandler` → `ledger_entries` (FuelPurchase) |
| `ShipJumpedEvent` | `GoalJumps`, for every jump: the exploring ships (slices 6.11, 6.30), the probes' flights to other systems (slice 6.28) and the traders' trips across systems (slice 6.29) | `LedgerEntryHandler` → `ledger_entries` (AntimatterPurchase, one unit of ANTIMATTER at the gate it left) |
| `WaypointChartedEvent` | `ExploreSystemGoalExecutor`, for every chart (slice 6.30, D99) | `LedgerEntryHandler` → `ledger_entries` (ChartReward, the credits after the chart less those before it; none for a chart that paid nothing) |
| `ShipCargoSoldEvent` | Mining, siphon, spare-time and trade executors; carries the market it was sold to (`WaypointSymbol`) | `LedgerEntryHandler` (TradeSell, with that market and the unit price since B57, and `spacetraders_goods_sold_units_total`); `activity_logs` row |
| `CargoPurchasedEvent` | Trade and construction executors | `LedgerEntryHandler` (TradeBuy, or ConstructionBuy for a construction trip's materials, slice 6.6; and `spacetraders_goods_bought_units_total`) |
| `ConstructionSuppliedEvent` | Construction executor, per supply (slice 6.6) | `activity_logs` row |
| `NewShipPurchasedEvent` | `ShipPurchaseService` | `LedgerEntryHandler` (ShipPurchase); `activity_logs` row |
| `ContractAcceptedEvent` | Contract plan | `LedgerEntryHandler` (ContractDeposit, unless it paid nothing); `activity_logs` row |
| `ContractFulfilledEvent` | `FulfillContractDeliveryCommand` | `LedgerEntryHandler` (ContractPayout); `activity_logs` row |
| `AgentCreditsChangedEvent` | Every credit change but sync and registration | `AgentCreditsSampleHandler` → `agent_credits_samples`; `CreditHistoryHandler` (in memory). There is no credit-drop alert: credits only drop when the bot spends them (D12) |
| `ShipStateMismatchEvent` | State-gated commands | `activity_logs` row |
| `TokenResetMismatchDetectedEvent` | Agent bootstrap | `AlertHandler` (webhook); `activity_logs` row |
| `ShipCooldownExpiredEvent`, `ApiUnavailableEvent`, `ApiAvailableEvent` | Scheduler, tick | Nothing |

### Handled but never published

- **Ledger and activity events:** repairs, mounts and modules (nothing calls those API
  operations).
- **Alerts:** contract deadlines, reset warnings, cache divergence.
- **Activity-log-only events:** arrivals, idle ships, assignments, low fuel, contract
  negotiation, acceptance and delivery, automation paused and resumed. (Construction supplies are
  published since slice 6.6.)
- **Contract plan events:** `DeliverableObtainedEvent` and `ContractDeliveryRecordedEvent`.

### Never dispatched

Domain aggregates (`Agent`, `Ship`, `Contract`) raise events into a list that nothing reads, and
production code doesn't use the aggregates at all. The events are published where the change
happens instead (B7, fixed).

### Wolverine details

- **Discovery:** Wolverine finds handlers by convention (class names ending in `Handler` or
  `Consumer`). The `Handle` methods on `ContractPlanService` are therefore not wired; the trading,
  survey, mining, siphon and construction plans have none (since slices 6.5, 6.4, 6.7 and 6.6). `DiValidationTests`
  checks this, because a plan that is switched off could otherwise still run from an event.
- **`InvokeAsync`** runs a command inline, and its exceptions reach the caller. Executors and
  the tick use it.
- **`PublishAsync`** goes through in-memory local queues. All events use it, as does
  `NavigateToWaypointArrivedCommand`.

---

## 6. Data

### Schema

- There are no EF migrations. `SpaceTradersDatabaseInitializer` creates the database and all
  of the model's tables when none of them exist yet; unlike `EnsureCreated`, other tables in the
  database don't stop it (B21). It doesn't upgrade an existing schema: a database from before
  slice 1.4 has to be dropped.
- Agent bootstrap seeds the settings of the agent it picks.
- A column or table added after the cluster's tables exist is added at every start by a statement
  that is safe to repeat (`AddedSchema`): `cached_surveys."Extractions"` (slice 6.4),
  `agent_settings."FollowsDefault"` and `next_run_settings` (D69), in one transaction with the
  one-off judging of the settings stored before D69 (see
  [How settings work](#how-settings-work)), `market_trades` (D133), and the covering index of
  `market_price_samples` on (`AgentId`, `WaypointSymbol`, `ObservedAt`) in place of the four-column one (B96). An index
  is changed the same way: created if missing, the old one dropped if there. `DatabaseInitializerTests` checks each
  against what the model creates.
- Wolverine stores nothing in the database.

### Agent scoping

- Every table but `scheduled_ship_events` and `next_run_settings` has an `AgentId` column: the agent's symbol and the
  server's reset date, such as `GEMBER@2026-09-27` (`AgentIdentity`). A token keeps the id it
  was first stored under. Where a table has a natural key, the id is part of it.
- EF filters every query on the active agent's id. `startup_snapshots`, `agent_credits_samples`,
  `scheduled_ship_events` and `next_run_settings` have no filter.
- The token itself is stored only in `stored_credentials`.
- The database keeps one agent: at startup, agent bootstrap deletes every other agent's rows,
  except their `runs` (`AgentDataCleanup`). Pruning then only has the active agent's rows to deal
  with. `next_run_settings` has no agent, so the cleanup leaves it (D69).
- PostgreSQL keeps a deleted row's space for the table's next rows, so the cleanup compacts each table
  it deleted rows from, `VACUUM (FULL, ANALYZE)`, right after the delete (B99). It logs the size on disk
  before and after, summed over the tables; a start that deletes nothing rewrites nothing. The
  database's size then follows the rows the run keeps, and the size guard with it.

### Retention

- `DataRetention` lists every table, with a policy that prunes it or the reason it can't grow
  without bound ("bounded"). `DataRetentionTests` fails for a table that isn't listed.
- `DataRetentionService` prunes each table in its own scope at start and then every 24 hours. A
  table that fails is logged and the others carry on.
- Pruning covers every agent's rows, so it doesn't wait for agent bootstrap. Next to it, agent
  bootstrap deletes every other agent's rows at startup, except their `runs`.
- Downsampling ranks the rows in one pass (`row_number()`). On 2.6 million samples (30 markets,
  20 goods, 90 days), the `NOT IN` it replaces didn't finish within 3 minutes; this takes about 5
  seconds, within the 30 s command timeout.

### Database size guard

`DatabaseSizeGuardService` keeps the bot from filling the Postgres volume it shares with every
other app (D8):
- It reads `pg_database_size` at start, before the rest of startup goes on, and then every 5
  minutes, and exports it as `spacetraders_db_size_bytes`.
- Each limit, `Database.SoftLimitMegabytes` (1024) and `Database.HardLimitMegabytes` (3072), is
  an anomaly while the database is above it, with rule `DbSizeSoftLimit` or `DbSizeHardLimit` and
  subject `database`. The journal logs `AnomalyRaised` when the database crosses a limit (Warning
  for the soft one, Error for the hard one) and `AnomalyCleared` when it is back under, and
  `spacetraders_anomaly_active` is 1 meanwhile. The other anomalies come from the health rules
  (section 12); these two stay in the guard, because the hard limit has to act before the tick
  starts.
- Above the hard limit it also switches `Automation.Enabled` off, and again at every check while
  the database stays above it (with an Error line each time it has to), so switching it back on
  only lasts once the database is smaller.
- `pg_database_size` counts the space PostgreSQL keeps for a table's next rows too. Within a run
  that space is reused; at a reset the cleanup gives the earlier agent's back (Agent scoping, B99).
- The guard remembers a raised limit in memory only, so every start logs `AnomalyRaised` again
  while the database is above it.

### Tables

| Table | Holds | Written by | Retention |
|---|---|---|---|
| `stored_credentials` | Agent tokens, active token marker | Agent bootstrap | bounded: the active agent's token |
| `cached_agents` | Agent (credits, HQ) | Sync, bootstrap, purchases, sales, refuels, contract payments | bounded: one row |
| `cached_ships` | Ship state and the active goal | Sync (game state only), ship commands, goal repository | bounded: one row per ship. Created with `fillfactor=50` and `autovacuum_vacuum_threshold=10`, so its frequent updates stay in place and VACUUM runs (B32) |
| `cached_contracts` | Contracts | Sync, bootstrap, contract plan, delivery | bounded: the agent's contracts |
| `cached_markets`, `cached_shipyards` | Market and shipyard JSON | Sync, arrivals, the explore plan; markets also the market watch and the refresh after a trade (D25), shipyards also purchases | bounded: one row per market or shipyard. The repositories store a row in one statement (`INSERT … ON CONFLICT … DO UPDATE`), so two writers at once update one row (B61). The API lists a shipyard's ships for sale only while one of our ships is there; an answer without them leaves a row that has them as it is (B64), as an answer without prices does a market's (B62) |
| `cached_waypoints`, `cached_systems` | Systems where ships are, with each waypoint's traits and modifiers (B34, fixed) | Sync (inserts, and fills in missing traits); scouting sets `LastObservedAt` | bounded: the systems the fleet has been in |
| `agent_settings` | Settings, each with whether it follows its default (`FollowsDefault`, D69) | Seed, `PUT /settings`, the control endpoints, the size guard, the reset monitor | bounded: one row per setting |
| `next_run_settings` | The values chosen for the next runs; no agent (D69) | `PUT /settings`, `PUT` and `DELETE /settings/next-run/{key}`, the control endpoints; `POST /settings/reset` empties it | bounded: at most one row per seeded setting |
| `ship_assignment_records` | Scout and contract assignment per ship | Scout and contract plans | bounded: one row per ship |
| `plan_states` | Plan JSON per plan type | All eleven plans, the role board included | bounded: one row per plan |
| `scheduled_ship_events` | Arrival timers | Navigate | bounded: deleted when fired |
| `activity_logs` | Activity log | `LogActivityHandler`: transit, state mismatch, token reset | `ActivityLog.RetentionDays` (30) |
| `ledger_entries` | Credit ledger, each row booked to the ship it is about (the contract's payments to `AGENT`); the metrics sum it by ship and category every 10 s (slice 2.16) | `LedgerEntryHandler`: refuels, sales, cargo and ship purchases, the jump gate's materials (`ConstructionBuy`, slice 6.6), contract payments; a sale and a cargo purchase with their market, good, units and unit price (sales since B57) | 30 days |
| `cached_surveys` | Surveys, with who took them, when, and how many extractions used them (`Extractions`, slice 6.4) | `SurveyKeeper`: the survey executor stores, extractions count, refusals remove | bounded: the survey plan removes expired surveys on every pass (journaling each), and an extraction refusal removes its survey |
| `leader_leases` | Leader lease | Leader election | bounded: one row |
| `api_endpoint_usages` | Call count per endpoint string | Every outbound call once the agent is known | bounded: one counter per endpoint |
| `runs` | Run summaries | Run lifecycle | 365 days, every agent's |
| `run_credit_highlights` | Start/end credits per run | Run lifecycle | 365 days |
| `startup_snapshots` | One full JSON snapshot per start and per discovery, with why (`Reason`) and what was new (`Discovered`) | Startup snapshot, discovery snapshots (slice 2.15) | the agent's first and the last 10 |
| `market_price_samples` | Price history | `MarketPriceSampleHandler`, one row per good on every market refresh; a market's samples are read from its covering index alone (B96) | 7 days raw, first per hour to 90 days |
| `agent_credits_samples` | Credits over time | `AgentCreditsSampleHandler`, on every credit change | 7 days raw, first per hour to 90 days |
| `ship_task_records` | Task timeline | Nothing | 30 days |
| `ship_goal_history` | Ended goals | Nothing | 30 days |
| `fleet_goals` | Fleet goals | Nothing | completed ones 30 days |
| `trade_opportunities` | Trade routes | Nothing | bounded: replaced as a whole |
| `cached_construction_sites` | Construction sites: the home system's jump gate, with each material's required and fulfilled units | `ConstructionSites` (slice 6.6): the construction plan's fetches, and every supply's answer | bounded: one row per site |
| `scheduled_runs` | Runs to start later | Nothing | bounded: deleted when promoted |

---

## 7. Settings and configuration

### How settings work

- Settings live in `agent_settings` and are read from the database on every use (no cache), so a
  change applies on the next read.
- **Defaults:** `DefaultSettingsSeed` holds every setting's default. Every plan is on by default
  (D69, asked on 2026-10-04; until then only the scout and contract plans were, D9).
- **A setting follows its default** while nobody has set it: seeded from its default, it gets the
  default as the running version has it at every start, so a default that changes reaches the agent
  that runs (`FollowsDefault`). Set through `SettingsRepository`, by these endpoints, the control
  endpoints, the size guard or the reset monitor, it keeps its value until it is set again. Of the
  settings stored before D69, the start that adds the column takes one whose value isn't its default
  as set, and lets the rest follow, with the plan switches that are off: D69 switched their defaults
  on. So that start switches on the plans the reset of 2026-10-04 13:00Z left off, and keeps what was
  changed before it. The `Runtime.*` status flags never follow.
- **The next run** is the agent the next server reset registers. It starts with the value chosen for
  it for each setting, else with the default (D69). A chosen value lasts until it is changed, for
  every run after; it belongs to no agent (`next_run_settings`). Only settings the seed holds can be
  chosen, and no status flag.
- `PUT /settings/{key}` with `{"value": "…"}` writes any key, even an unknown one, and for a setting
  the seed holds also chooses that value for the next runs (D69). The kill switch
  (`POST /control/automation/enable`, `/disable`) does the same for `Automation.Enabled`. When the
  bot sets a setting itself (the size guard and the reset monitor switch automation off), the next
  runs keep their value.
- `GET /settings/next-run` lists every setting a run starts with, the value the next run starts
  with and whether that is the default (`isDefault`). `PUT /settings/next-run/{key}` with
  `{"value": "…"}` chooses a value for the next runs only, and leaves the run that runs now alone;
  `DELETE /settings/next-run/{key}` gives the next runs the default again. Both answer 404 for a key
  the seed doesn't hold and for a status flag. For example, to trade at 200 credits a unit now and
  try 300 in the next run, `PUT /settings/Trade.MinProfitPerUnit` with `200`, then
  `PUT /settings/next-run/Trade.MinProfitPerUnit` with `300`; in that order, since the first also
  sets the next runs.
- `POST /settings/reset` gives every setting its default back, to follow it from then on, and
  forgets the values chosen for the next runs.
- Every change, whoever makes it (these endpoints, the control endpoints, the size guard, the
  reset monitor, a start that gives a setting its new default), is a `SettingChanged` journal line
  with `Setting`, `OldValue` and `NewValue` (`SettingsRepository`), and every change of a value
  chosen for the next runs a `NextRunSettingChanged` line, `(default)` where none is chosen. A key
  that may hold a secret (ending in `Url`, or naming a secret, password or API key) shows `(hidden)`
  instead of its value.
- The SpaceTraders dashboard's **Settings** table shows every setting with its value now, the value
  the next run starts with (D69) and what it does (`spacetraders_setting_info`, section 11): the
  switches first, on or off, then the rest by name; the `Runtime.*` status flags are left out. A
  value that may hold a secret is hidden there too.
  What a setting does comes from the running version's seed: a stored description is the one the
  setting was seeded with, which an older version may have written (slice 2.9).

### What each setting does

The seed holds 61 settings: the 47 that change what the bot does (8 of them the health rules'
thresholds), 2 that are read without changing it, and 12 status flags. Settings that nothing read, or only code that never runs, were
removed from it in slice 2.6 (B18, D10); `DefaultSettingsSeedTests` pins the list.

| Setting (default) | Effect |
|---|---|
| `Automation.Enabled` (true) | Off: no plans, goal steps or contract work, whatever would trigger them. Startup recovery skips. |
| `Automation.Plan.Scout.Enabled`, `.Contract.Enabled`, `.Explore.Enabled`, `.Roles.Enabled`, `.ProbeDeployment.Enabled`, `.Survey.Enabled`, `.Mining.Enabled`, `.Siphon.Enabled`, `.Construction.Enabled`, `.Trading.Enabled`, `.SpareTime.Enabled` (true, D69) | Off: the plan isn't bootstrapped, buys nothing and its ships' goals wait (D9). With the survey plan on, a ship that can survey only surveys (D20); with the spare-time plan on too, the command ship trades or mines and siphons when it has nothing to survey (D34–D37). With the role board on, every ship works for the plan of the role the board gives it instead (D38–D41). With the construction plan on, the largest hold builds the home system's jump gate while it needs materials (slice 6.6, D64–D68) |
| `Construction.Ships` (0) | The most ships that build the home system's jump gate while it needs materials, the largest holds that aren't drones, probes or the surveyor; 0 for every such ship (D93). The role board gives them the construction role; with the board off, the construction plan picks them (D65). Each takes a load only of what no other trip carries |
| `Roles.ReconsiderMinutes` (10) | Minutes between the role board's evaluations of the whole fleet; a new ship, a plan switched, the contract starting or stopping to want ore, the home gate starting or stopping to need materials, or a ship left without work weighs the roles at once (D41) |
| `Roles.HeadStartPercent` (20) | Percent more a ship's current role counts on the role board, so close calls don't flip back and forth (D41); 0 means none |
| `Roles.ChainValueSharePercent` (50) | Percent of the price difference to the pricier good a market makes from what a ship sells it that the role board counts, and that share again of the step after; fully while the market is SCARCE of it, not at ABUNDANT (D39); at most what the trip earns on a unit (D49); 0 means none |
| `Automation.CircuitBreaker.MaxGoalStepsPerMinute` (60) | Goal steps per ship per minute above which the circuit breaker blocks the goal |
| `Api.BadGatewayPauseMinutes` (3) | Minutes without any API call after a 502 |
| `Database.SoftLimitMegabytes` (1024), `Database.HardLimitMegabytes` (3072) | Database size above which the size guard warns, or switches automation off (D8) |
| `FleetExpansion.MinCreditReserve` (60000) | Credits every ship purchase must leave with no ship that trades: the floor of the credit reserve (D51). Seeded at 100,000 before slice 6.10b; a stored value stays as it is |
| `FleetExpansion.ReservePerTradingCargoUnit` (1000) | Credits the credit reserve grows by for every unit of hold on the ships that trade: the cargo ships, the command ship and any ship the role board has trading (D51); 0 means the floor only |
| `Mining.MaxDrones` (20) | Cap on drones bought by mining automation |
| `Mining.GateMinerIntervalMinutes` (30) | Minutes between the drones the mining plan buys for one ore of the jump gate's smelters, while the gate needs materials and a smelter of the ore has it below HIGH (slice 6.25, D92) |
| `Siphon.MaxDrones` (10) | Cap on the siphon drones the siphon plan keeps; it buys one only for a market short of a gas (D32) |
| `Survey.StockPerOre` (2) | Usable surveys the survey plan keeps of each ore at its asteroid; with that many for every ore, the surveyors wait until one runs out (D27) |
| `Trade.MinProfitPerUnit` (200) | Credits per unit, after the fuel for the whole trip, a trade trip must earn to be started, and to be carried on when prices change (D14); 0 means any profit, but see D15 |
| `Trade.FuelReserveCredits` (5000) | Credits a cargo purchase must leave, so ships can always buy fuel: below them only fuel is bought (D24) |
| `Trade.MaxHaulDistance` (5) | The trade reach, in jumps (D96): a trade route buys within that many jumps of the trader's system and sells within that many of the buy market's, through built gates (slice 6.29); the probes of the explored systems within it of home are bought at the probe tier, those of the systems beyond it after the drones and cargo ships that take turns (slice 6.28, D97); 0 or less means 5. The market views' queries over the never-written `trade_opportunities` read it too |
| `Trade.MaxPriceAgeMinutes` (30) | How old, in minutes, a market's prices may be for a trade route to buy or sell there at the prices seen, at home too (slice 6.29, D96); 0 or less means 30. Older prices still say where fuel is sold, and since slices 6.46 and 6.47 a market seen with prices is predicted after that (D131, D132) |
| `Trade.ResetSlackMinutes` (5) | Minutes before the server's next reset a trade trip must end by its estimated time; a longer trip doesn't start (slice 6.72, D152). Below 0 means 0; no number means 5 |
| `Prediction.MaxWeightPercent` (90) | How far a route trusts a market's predicted prices where no other agent trades: it ranks at that much of its rate (slice 6.47, D133) |
| `Prediction.MinWeightPercent` (10) | The least a route trusts a market's predicted prices, however much other agents trade around it (D133) |
| `Prediction.HalvingTrades` (10) | Other agents' transactions in a day, weighed by where they were, that halve the trust in a market's predicted prices (D133) |
| `Prediction.SystemSharePercent` (50) | What the other agents' transactions at the other markets of a market's system count for, in percent of those at the market itself (D133) |
| `Prediction.NeighbourSharePercent` (25) | What those in the systems one jump away count for, in percent of those at the market itself (D133) |
| `Prediction.ProbeFlowSharePercent` (10) | The share of what other agents trade at a market an hour, units times price over the last day, that counts towards where a roaming probe goes first (slice 6.48, D135) |
| `Explore.SystemsPerExplorer` (10) | The explore plan wants one explorer for every this many systems it knows, hasn't explored and reaches through built gates, or part of that (slice 6.30, D102); 0 buys none |
| `Explore.MaxExplorers` (5) | The most explorers the explore plan buys (D102); 0 for no cap |
| `Explore.RingWidth` (5) | The width, in jumps from home, of each ring the exploring ships take in turn (D114, slice 6.35, D117): 1 to 5 jumps first, then 6 to 10, and so on, the nearest to each ship first within a ring; 0 or less means 5. The trade reach's width until slice 6.35 |
| `Trade.ShipPurchases` (`SHIP_LIGHT_SHUTTLE,SHIP_LIGHT_HAULER,SHIP_LIGHT_HAULER`) | The cargo ships the trading plan buys, in order: the Nth while the fleet has fewer than N cargo ships (D21); beyond the list, the largest hold within the trade reach, not SCARCE (D112); empty buys none |
| `Trade.ShipPurchaseMinRouteProfit` (10000) | Credits a route must earn, from the shipyard, to count as work for a cargo ship beyond `Trade.ShipPurchases` (D88) |
| `Trade.ShipPurchaseWaitMinutes` (30) | Minutes such a route must have waited, every trader busy, before the trading plan buys a cargo ship beyond the list (D88) |
| `Trade.ShipPurchaseIntervalMinutes` (30) | Minutes after the trading plan last bought a cargo ship before its next one beyond the list goes before the probes in the order ships are bought in, once a route has waited for it; till then it takes its turn with the drones after the probes (slice 6.34, D116); 0 or less means 30 |
| `Market.RefreshMinutes` (5) | Minutes between refreshes of a market where one of our ships is (the market watch); 0 switches it off. Also how old a market's prices may get before a roaming probe flies there (slice 6.3); at 0 that is 5 |
| `ActivityLog.RetentionDays` (30) | Activity log retention |
| `Alerts.WebhookUrl` (empty) | Where alerts are posted, as `{"text": …}`. Only the token-reset alert can fire. |
| `Health.*` (8 settings) | The health rules' thresholds; see [Health rules](#12-health-rules). Changing one doesn't start a new run |

**The other 14:**

- **Read without changing what the bot does:**
  - the run's strategy label: `FleetExpansion.PreferredShipType`, `Automation.MiningShipPercentage`.
- **Status flags, not settings to tune** (moving them out of the settings is a separate cleanup):
  - Read by the endpoints but never written: `Runtime.Alert.ApiUnavailable`,
    `CacheDivergence`, `ContractDeadlinesApproaching`, `ResetUpcoming`.
  - Written by bootstrap: `Runtime.Alert.TokenResetMismatch`, and `Runtime.Reset.Next`, which the purchases are judged
    by (slice 6.70, D150) and the endpoints show.
  - Written but never read: `Runtime.TokenResetMismatchDetected`, `Runtime.AutomationPausedByReset`,
    `Runtime.Alert.AutomationDisabled`.
  - Read by nothing: `Runtime.Reset.Warning`, `Runtime.ApiUnavailable`,
    `Runtime.CacheDivergenceDetected`.
- **Read but not seeded:** `BudgetPolicy` reads `Construction.FabMatsBuyThreshold`,
  `FabMatsTransactionSize` and `HourlyBudgetCapEnabled`, and nothing uses the result. Code that
  never runs reads `Navigation.*` (`NavigationPlanningService`, never called) and
  `Maintenance.*` (`FleetMaintenancePlanner`, not registered); without a seeded value they read
  as 0 or false.

### Configuration (appsettings, user secrets, environment)

| Key | Used for |
|---|---|
| `ConnectionStrings:DefaultConnection` | PostgreSQL, for EF Core and Wolverine. Required. |
| `SpaceTraders:AccountToken`, `AgentName`, `AgentFaction`, `AgentToken` | Agent bootstrap and registration |
| `SpaceTradersApi:BaseUrl` | Game API base URL (`https://api.spacetraders.io/v2/`) |
| `SPACETRADERS_AGENT_TOKEN` | Initial agent data scope |
| `SPACETRADERS_INTERNAL_API_KEY` | Required `X-Api-Key` for the internal API when set |
| `WebUI:Origin` | CORS origin for the dashboard |
| `Metrics:Port`, `Metrics:Hostname` | Where `/metrics` is served: 9090 on all interfaces; 0 means no metrics server. Development uses `localhost` |
| `Serilog:*` | Log levels |
| `ASPNETCORE_ENVIRONMENT` | `Development`: user secrets and Swagger. `Production`: JSON logs. `Testing`: no database work. |

---

## 8. Outbound API client (`SpaceTraders.Infrastructure.SpaceTradersAPI`)

**Handler pipeline,** outermost first:

Steps 2 to 4 follow the API guide (https://spacetraders.io/api-guide/rate-limits, D3).

1. **`ApiRequestInitiatedHandler`** (slice 2.10): counts every request the bot initiates, once, as
   it starts, in `spacetraders_api_requests_initiated_total{method,endpoint}`, by route template
   like step 5. It comes before the pause and the budget, so a request still waiting for the
   budget, or one the pause refuses, counts here before step 5 counts it going out, or without it
   ever going out; a retry of a 429 counts again in step 5, not here. The dashboard's "API request
   rates" sets the two side by side.
2. **`OutagePauseHandler`:** a 502 comes from the API's DDoS protection, and the guide asks to
   wait a few minutes. So after a 502 no call goes out for `Api.BadGatewayPauseMinutes`
   (default 3): calls in that time fail at once with `ApiPausedException`. The first call after
   the pause goes out as usual; a success marks the API available, another 502 pauses again.
3. **`RateLimitResponseHandler`:** a 429 with `x-ratelimit-*` headers comes from the API's rate
   limiter: it waits until `x-ratelimit-reset` (else `retry-after`, else 1 s; at most a minute),
   but at least the backoff below (B89: the reset is often tens of milliseconds away, and five
   retries that soon could all be refused), and retries. A 429 without them comes from the cloud
   infrastructure: it backs off 1, 2, 4, 8 and 16 s. Either way it gives up after five retries. Every 429 is counted and logged at
   Warning with the limiter's headers (`x-ratelimit-*` and `retry-after`, "none" without them,
   B59), and the headers are recorded for `/status/rate-limit`. A 429 from the rate limiter also
   holds every other request back until its reset (`RequestBudget.PauseUntil`, B59), not for the
   refused request's backoff: the server's budget is empty for them too, and they used to go out
   and draw 429s of their own.
4. **`RateLimitingHandler`:** each request takes from `RequestBudget`, a singleton: 2 requests
   in any second and, once those are used, up to 30 more in any 60 seconds. It waits only when
   both are used. Each window is 100 ms longer (`JourneyMargin`, B59): a request that leaves a
   second after the one two before it can still reach the server less than a second after it. A
   new process starts with its burst spent (`RequestBudget.ForANewProcess`, B59), as the server
   still counts what the process before it sent in the last minute, so it goes at 2 a second for
   its first minute. Writes (anything but GET: moving a ship, trading) go before reads (D19): a read
   gives way while a write waits for the budget, leaves the last 10 of the burst to writes
   (`WriteReserve`), and stops giving way after 10 seconds (`MaxReadDelay`), so reads can't
   starve. A trade trip's requests go before both (slice 6.33, D115, asked on 2026-10-07: "if a
   trade ship docks/undocks/jumps/navigates/buys/sells it should not have to wait for a miner or a
   surveyor"): its goal steps and its flights' departures and arrivals mark them (`ApiPriority`, an
   `AsyncLocal` that flows into the handler), the refreshes of the markets it trades at included. A
   trade trip's request never gives way; any other write gives way while one waits, leaves the last 5
   of the burst to them (`TradeReserve`, within the writes' 10), and stops giving way after 10 seconds
   (`MaxWriteDelay`), so a busy trading fleet can't starve the miners; a read gives way to them as to
   any write. Time spent waiting is counted in `spacetraders_api_rate_limit_wait_seconds_total`, by
   `kind`: `read`, `write` or `trade`.
5. **`ApiRequestMetricsHandler`:** counts every request that goes out, retries included, in
   `spacetraders_api_requests_total{method,endpoint,status}`, with the route template as
   `endpoint` (`my/ships/{shipSymbol}/navigate`, `ApiEndpointTemplate`) and `error` as status when
   no response came. A 429 is also counted in `spacetraders_api_throttled_total{source}`:
   `rate_limiter` with the `x-ratelimit-*` headers, `infrastructure` without. Every 401 and 429
   also goes to `ApiResponseLog` (in memory, the last hour) for the API health rules.

**Other parts:**

- **Availability:** `ApiAvailabilityState` tracks availability and the pause after a 502. The
  tick does no work during the pause.
- **Alerts:** `WebhookAlertNotifier` posts alerts to `Alerts.WebhookUrl` and ignores errors.
- **Server reset:** every failed call goes through one place in `SpaceTradersApiClient`. A 401
  with "Token reset_date does not match the server", or the 503 the server answers while it resets
  ("The universe is being reset", B93), goes to `ServerResetMonitor`, which switches
  `Automation.Enabled` off, logs `ResetDetected` at Warning and stops the host. It ignores
  reports until startup has completed: agent bootstrap tries old tokens on purpose. Until the host
  has stopped, the messages in flight fail on the reset: Wolverine doesn't try them again, and
  `ServerResetLogFilter` leaves every line whose exception came from the reset out of the log.
- **Jumps** (slice 6.11): `POST my/ships/{ship}/jump` sends the destination gate's `waypointSymbol`, as API v2.3.0
  asks (B60: it sent the destination's `systemSymbol`; nothing jumped before slice 6.11). A client error from the jump (a 4xx other than
  401 and 429) comes back as `JumpRefusedException`, so the jump executor can tell a refused jump from an outage.
- **Tokens:** status, systems and waypoints calls go without a token, `register` uses the account
  token, and everything else uses the agent token.
- **Usage counts:** every call increments `api_endpoint_usages`, except the calls agent bootstrap
  makes before it knows the agent.
- **`ISpaceTradersPort`** has 43 operations:
  - status, agent and registration;
  - ships and cargo;
  - navigate, dock, orbit, flight mode, warp, jump and refuel;
  - buy, sell and jettison;
  - extract, survey and siphon;
  - contracts: list, accept, deliver, fulfil and negotiate;
  - systems, waypoints, markets, shipyards, jump gates, charts and construction;
  - ship purchase, repair, scrap, mounts and modules.

---

## 9. Internal HTTP API (`/spacetraders/api`)

**Authentication:** everything except `/health/*` needs `X-Api-Key` when
`SPACETRADERS_INTERNAL_API_KEY` is set, the SignalR hub included. When the key is unset,
everything is open. `/metrics` isn't on this port: see [Hosting](#hosting-spacetradersapiprogramcs).

| Group | Endpoints | Notes |
|---|---|---|
| Health | `GET /health/live`, `/ready`, `/startup`, `/automation`, `/rate-limit/history` | No key needed |
| Status | `GET /status/agent`, `/ships`, `/ships/{s}/diagnostics`, `/waypoints/{s}`, `/contracts`, `/rate-limit`, `/activity?page&size&ship`, `/mining-opportunities`, `/trading-routes`, `/startup-snapshots` (+ `/{id}/download`), `/system-alerts` | Cached data; `/ships` with each ship's `name` (slice 2.14); `/startup-snapshots` with each snapshot's `reason` and `discovered`, and the download named `startup-snapshot-…` or `discovery-snapshot-…` (slice 2.15); `/trading-routes` with the trading plan's routes in its order (slice 2.17), each with `buySystemSymbol`, `sellSystemSymbol` and `jumps` (slice 6.29), and why the other goods with a price gap aren't traded, `notTraded` (slice 2.18) |
| Status (empty) | `GET /status/trade-opportunities`, `/top-trade-routes` | Read tables that are never written; always 204, `[]` or zeros |
| Status (credit growth) | `GET /status/anomalies` | A heuristic over the credit samples: credits per hour over the last 24 hours against the last hour. Not the health rules' anomalies (section 12) |
| Universe | `GET /universe/systems`, `/jump-connections` | Jump connections are always `[]` |
| Runs and finance | `GET /runs/{id}/kpis`, `/finance/trade-routes` | KPIs is a stub; trade routes are always `[]` |
| Fleet | `GET /fleet/assignments`, `/activity`, `/activity/{ship}`, `/activity/{ship}/history`, `/goal-chains` | 5 s cache. History is always `[]` |
| Markets | `GET /markets/waypoints`, `/waypoints/{s}`, `/freshness`, `/goods/{s}/prices`, `/waypoints/{s}/prices`, `/best-routes` | Best routes always 204 |
| Shipyards | `GET /shipyards/waypoints`, `/waypoints/{s}`, `/freshness` | |
| Settings | `GET /settings`, `PUT /settings/{key}`, `POST /settings/reset`; `GET /settings/next-run`, `PUT /settings/next-run/{key}`, `DELETE /settings/next-run/{key}` | `PUT /settings/{key}` also sets the next runs; the `next-run` endpoints only the next runs, and answer 404 for a key a run doesn't start with (D69) |
| Control | `POST /control/automation/enable`, `/disable` | Sets `Automation.Enabled`, now and for the next runs (D69) |

**SignalR** (`/hubs/dashboard`): the server broadcasts `ReceiveInvalidation({Kind, Id, OccurredAt})`
for ships, activity, assignments, goal chains, contracts and markets. Clients can't call
anything.

---

## 10. WebUI (`SpaceTraders.WebUI`)

- **Stack:** React 19, Vite, TanStack Query, react-router and Tailwind. It is served by nginx at
  `/spacetraders/dashboard/`. nginx doesn't proxy the API; the ingress routes
  `/spacetraders/api` to the API service.
- **Configuration:** the container entrypoint writes `config.js` with the API base URL, the hub
  URL and the API key, so the key is readable by anyone who can load the dashboard (B22). In
  development, Vite proxies `/spacetraders/api` to `https://localhost:49305`.
- **Data fetching:** only GET requests, with the `X-Api-Key` header. Queries refetch after 30 s.
  SignalR refresh hints probably never match (B24).

**Routes and the endpoints they read:**

| Route | Reads |
|---|---|
| `/` Overview | `/status/agent`, `/status/ships`, `/status/rate-limit`, `/status/system-alerts` |
| `/plans` | `/fleet/goal-chains`, `/fleet/assignments`, `/fleet/activity`, `/status/mining-opportunities` |
| `/fleet`, `/fleet/:symbol` | `/status/ships`, diagnostics, waypoints; each ship's name beside its symbol, which the search finds too (slice 2.14) |
| `/markets` | Market and shipyard waypoints and freshness |
| `/snapshots` | Snapshots: when, why, what a discovery found, and a download of each |
| `/health` | `/status/rate-limit`, `/health/automation`, `/health/rate-limit/history` |
| `/settings` | `/settings` (read-only page) |

The seven pages in `src/Future` are not routed.

---

## 11. Logging and metrics

- **Logs:** console only. Kubernetes and Promtail pick them up, and Loki keeps them for 31 days.
  - Production writes JSON with the rendered message (`RenderedCompactJsonFormatter`: `@m`).
  - Information is for what happens: a ship docks, sells, is bought; a plan starts, advances,
    completes or starts waiting. What a tick finds when nothing changed (no idle ship, no budget,
    a plan already complete) goes to Debug, and so does the "starting" line of a ship command
    whose result line follows. An idle bot logs nothing at Information.
  - A flight logs two lines at Information (B53): `NavigateSubCommand` when it leaves (from, to,
    when it arrives) and `ShipNavigationCompletedHandler` when it lands (with what its goal did
    next), plus `RefuelSubCommand` when it refuels, which is a purchase. The steps between, each
    handler and sub-command saying the ship left, orbited, was woken, arrived, docked or had its
    market refreshed, log at Debug: they were about 80% of the bot's lines with twelve ships. A
    flight that fails still logs its warning or error.
  - One property name per concept: `ShipSymbol`, `ContractId`, `WaypointSymbol` (unless the
    message names a role, such as `Destination` or `SellWaypoint`), `GoalKind`.
  - Wolverine logs each handled message ("Successfully processed message …") under the message
    type's name, which the `Wolverine` level override doesn't reach. The Wolverine setup puts
    that line at Debug (`MessageSuccessLogLevel`, B29); the handlers log what happened themselves.
  - Every line logged during a tick carries `Tick`; a step's lines also carry its `Plan`, or its
    `ShipSymbol` (and `ContractId`). The game loop sets these with `ILogger.BeginScope`, which
    Serilog turns into properties.
  - Every line carries `ResetDate` (slice 2.13, D70): the server reset the agent was registered
    under, such as `2026-10-04`, read from the agent id (`SPECTER@2026-10-04`) by `ResetDateEnricher`.
    The bot registers the same symbol after every reset, so the agent's and its ships' symbols repeat
    from run to run; the reset date doesn't, and the dashboards' Loki queries filter on it. Lines
    logged before agent bootstrap has picked the agent (the start's first lines) have none.
  - A line about a ship, one with a `ShipSymbol` from its message or from the tick's scope, carries `ShipName`
    beside it (slice 2.14, D72): the name the bot gives the ship, such as `PICKAXE-2`, from the name book
    (`ShipNameEnricher`; see [Names](#names-shipnames-slice-214)). A ship the book hasn't been told of has none.
- **The journal:** one line per meaningful thing, with an `EventKind` property and a message that
  starts with it (`CargoSold: ship …`), so `{namespace="spacetraders"} | json | EventKind != ""`
  in Loki reads as a timeline of the run. `JournalEvents` names every kind:

  | Kind | Logged by | Properties |
  |---|---|---|
  | `ContractAccepted` | Contract plan | `ContractId`, `TradeSymbol`, `WaypointSymbol`, `Payment` |
  | `ContractDelivered`, `ContractFulfilled` | `FulfillContractDeliveryCommand` | `ContractId`, `ShipSymbol`, `TradeSymbol`, `Units`, `WaypointSymbol`; `Payment` |
  | `ShipPurchased` | `ShipPurchaseService` | `ShipSymbol`, `ShipType`, `WaypointSymbol`, `Cost`, `ShipName` (slice 2.14) |
  | `CargoBought`, `CargoSold` | Trade, mining, siphon and spare-time executors; `CargoBought` also the construction executor (slice 6.6) | `ShipSymbol`, `TradeSymbol`, `Units`, `WaypointSymbol`, `Cost` or `Revenue` |
  | `TradeStarted` | Trading plan | `ShipSymbol`, `TradeSymbol`, `Units`, `BuyWaypoint`, `SellWaypoint`, `SellPrice`, `FuelCost` (the whole trip, the flight to the buy market included), `ExpectedProfit`; `BuyPrice` for a purchase; `FeedsTradeSymbol` when the sell market makes a pricier good from it; for a purchase, `CreditsPerHour` and `TripMinutes`, the rate it was ranked by and the trip's time (D95); for a route across systems, `Jumps` and `AntimatterCost` (slice 6.29) |
  | `TradeRerouted` | Trade executor, at the sell market | `ShipSymbol`, `TradeSymbol`, `WaypointSymbol`, `SellPrice`, `SellWaypoint`, `NewSellPrice`, `FuelCost`, `Reason` |
  | `TradeDropped` | Trade executor | `ShipSymbol`, `TradeSymbol`, `WaypointSymbol`, `SellWaypoint`, `Reason`: `not_lucrative` (with `Units`, `BuyPrice`, `SellPrice`, `ExpectedProfit`, `MinProfitPerUnit`; when not even a unit earns the minimum, `BuyPrice`, `SellPrice`, `Margin` and `MinProfitPerUnit`), `not_possible` or `not_bought_here` (also when a market stops buying part way through a sale); for a trip to another system with nothing aboard, `no_way` or `jump_refused` (slice 6.29) |
  | `Surveyed` | `SurveyKeeper`, one per survey a ship takes (slice 6.4) | `ShipSymbol`, `WaypointSymbol`, `TradeSymbol` surveyed for, `Signature`, `Size`, `Deposits` (`COPPER_ORE x2, IRON_ORE`), `Expiration` |
  | `SurveyEnded` | `SurveyKeeper`: the survey plan for expired surveys, the extraction command for refused ones | `Signature`, `WaypointSymbol`, `Size`, `Reason` (`expired`, `exhausted`, `not_verified`), `Extractions` made with it, `ShipSymbol` that took it, `SurveyedAt` |
  | `Extracted` | `MineResourceVolumeCommand`, per extraction; `ExtractResourcesCommand`, per spare-time extraction (slice 6.8) | `ShipSymbol`, `Units`, `TradeSymbol` it got, `WaypointSymbol`, `Target` it mines for (`whatever sells` in spare time), `Signature` of the survey (empty without one) |
  | `MiningStarted` | Mining plan (a trip), contract plan (a miner joining, D23) | `ShipSymbol`, `TradeSymbol`, `WaypointSymbol` it mines at, `SellWaypoint`, `Reason` (`held_cargo`, `surveyed`, `low_supply`, `lowest_supply`, `uncovered`, `shared`, `wealth` for a market that only pays for the ore (slice 6.24), `collection` for a drone's place at a collection point (slice 6.18), `gate` for a drone bought for the jump gate's smelters (slice 6.25), `contract`); `ContractId` for the contract |
  | `CargoTransferred` | Drone executor at a collection point, per good handed over (slice 6.18, D83) | `ShipSymbol`, `TargetShipSymbol` (the shuttle), `TradeSymbol`, `Units`, `WaypointSymbol` (the asteroid) |
  | `CollectionStarted` | Mining plan, for each round of a collecting shuttle (slice 6.18, D83) | `ShipSymbol`, `WaypointSymbol` (the asteroid), `SellWaypoint`, `Reason` (`collection`) |
  | `Siphoned` | `SiphonResourcesCommand`, per siphon (slice 6.7) | `ShipSymbol`, `Units`, `TradeSymbol` it got, `WaypointSymbol`, `Target`: the gas its trip is for (`whatever sells` in spare time) |
  | `SiphonStarted` | Siphon plan (a trip) | `ShipSymbol`, `TradeSymbol`, `WaypointSymbol` it siphons at, `SellWaypoint`, `Reason` (`held_cargo`, `low_supply`, `lowest_supply`, `uncovered`, `shared`) |
  | `DriftStarted` | Mining and siphon executors, when a trip's way to a market out of its ship's CRUISE reach sets off on a leg in DRIFT (slice 6.10c, D45, D84); the move executor, when a ship that can only survey does so on its way to where most drones mine (D54); a drone parked at a far asteroid, on its way there (D83) | `ShipSymbol`, `WaypointSymbol` it leaves, `Leg` where the drift ends, `SellWaypoint` it is on its way to, `TradeSymbol`, `SourceWaypoint` it gathers at from there; for a move, `Destination`; for a parked drone, `SourceWaypoint` is the asteroid it is on its way to |
  | `GatheringStarted` | Spare-time plan (a trip, slice 6.8) | `ShipSymbol`, `WaypointSymbol` it gathers at, `Method` (`mines`, `siphons`) |
  | `GatheringInterrupted` | Survey and trading plans, taking a ship off a spare-time trip that fills its hold (D34, D37) | `ShipSymbol`, `WaypointSymbol` it gathered at, `Reason` (`survey`, which keeps the hold aboard; `trade`, which sells it first), `Units` aboard |
  | `RoleChanged` | Role board, for each ship whose role changes (slice 6.9) | `ShipSymbol`, `OldRole`, `NewRole` (`Survey`, `Mine`, `Siphon`, `Trade`, `Construct`, `Collect`, `None`), `Reason` (`only_role`, `survey_first`, `contract`, `coverage`, `gathers_first`, `construction`, `collection`, `most_profitable`, `no_work`, `no_role`); for a role chosen by profit, `CreditsPerHour` and `Job`: the trip that decided it |
  | `CargoJettisoned` | `CargoJettison`: the trading and spare-time plans, for cargo nothing will sell or use (D42) | `ShipSymbol`, `Units`, `TradeSymbol`, `WaypointSymbol`, `Reason` (`no_buyer`, `not_worth_the_fuel`) |
  | `TripEnded` | `TripBook`, when a trade, mining, siphon, spare-time, construction or collecting trip ends, and at each contract delivery (D46) | `ShipSymbol`, `Activity` (`trade`, `mining`, `siphoning`, `spare_time`, `contract`, `construction`, `collecting`), `Earned`, `Spent`, `FuelCost`, `AntimatterCost` (only for a trip that jumped, slice 6.29; its profit is after it), `Profit`, `Minutes`, `Reason` (`sold`, `delivered`, `interrupted`, `runaway`, `rejected`, `nothing_aboard`, `no_buyer`, `not_bought_here`, `not_lucrative`, `not_possible`; for construction `supplied`, or why it was dropped) |
  | `ConstructionStarted` | Construction plan, for each trip (slice 6.6) | `ShipSymbol`, `TradeSymbol`, `Units`, `BuyWaypoint`, `WaypointSymbol` (the site), `Reason` (`purchase`, with `BuyPrice`, `Cost` with its fuel and `FuelCost`; `held_cargo` for materials the ship already holds) |
  | `ConstructionSupplied` | Construction executor, per supply (slice 6.6) | `ShipSymbol`, `TradeSymbol`, `Units`, `WaypointSymbol`, and the site's `Fulfilled` and `Required` units of it afterwards |
  | `ConstructionDropped` | Construction executor, when a trip is given up (slice 6.6) | `ShipSymbol`, `TradeSymbol`, `WaypointSymbol` where the ship is, `SiteWaypoint`, `Reason` (`not_needed`, `not_sold_here`, `low_supply`, `over_budget`, at the market before it bought anything: D81); at Warning, when the API refused the supply, `WaypointSymbol` (the site), `Units` kept aboard and `Reason` (`not_needed`, `wrong_location`) |
  | `ProbeCalled` | Probe plan, when it sends a probe to a shipyard where a purchase waits for one of our ships (D30) | `ShipSymbol`, `WaypointSymbol`, `ShipType` the purchase is for |
  | `Jumped` | `GoalJumps`, per jump of any ship (slices 6.11, 6.28, 6.29) | `ShipSymbol`, `WaypointSymbol`: the gate it left, `Destination`: the gate it jumped to, `SystemSymbol` it is in now, `Cost` of the antimatter, `CooldownSeconds` the jump started (slice 6.29) |
  | `SystemExplored` | Explore plan, when an exploring ship, the command ship or an explorer, has scouted a system, or is in one with nothing to scout (slices 6.11, 6.30) | `ShipSymbol`, `SystemSymbol`, `Markets`, `Shipyards` |
  | `Charted` | `ExploreSystemGoalExecutor`, when an exploring ship has charted a waypoint (slice 6.30, D99) | `ShipSymbol`, `WaypointSymbol`, `WaypointType`, `Reward` in credits, `HasMarket`, `HasShipyard` |
  | `Discovered` | `GameStateSnapshots`, when the cache lists a ship type or good no snapshot of the run held, and a snapshot was saved (slice 2.15) | `Discovered`: each new ship type and good with where it is listed; `SnapshotId` |
  | `PlanStarted`, `PlanCompleted` | Scout, contract, probe and explore plans; the construction plan when it first sees the home gate need materials, and when it is complete (slice 6.6) | `Plan`, and the plan's ship, contract or system; the explore plan's start also `Purpose` (`explores`, `flies home to`), the `SystemSymbol` it goes to and its `Jumps`, its completion the systems `Explored`; for construction the site (`WaypointSymbol`) and, at the start, its `Materials` |
  | `PlanBlocked` | Contract plan (`unsupported_deliverable`, `no_ship_or_budget`, `no_asteroid`), probe plan (`waiting_for_credits`), explore plan (`waiting_for_credits`, with the jump's `WaypointSymbol`, `Destination`, `SystemSymbol`, `Price`, `Floor` and `Credits`; `no_way_home` at Warning) | `Plan`, `Reason` |
  | `ShipIdle` | `ShipStateJournal`, from the 10 s sample: `idle_at_start`, `new_ship`, `goal_ended` (with `PreviousGoal`) | `ShipSymbol`, `Reason` |
  | `ShipBlocked` | The circuit breaker (Warning); `GoalJumps`, for a jump the API refused (`jump_refused`, Warning, slices 6.11, 6.28) | `ShipSymbol`, `GoalKind`, `Reason`; a refused jump has `WaypointSymbol` and `Destination` instead of `GoalKind` |
  | `SettingChanged` | `SettingsRepository`; agent bootstrap, for a setting it gives its new default (D69) | `Setting`, `OldValue`, `NewValue` |
  | `NextRunSettingChanged` | `SettingsRepository`, for a value chosen for the next runs (D69) | `Setting`, `OldValue`, `NewValue`; `(default)` where none is chosen |
  | `ResetDetected` | `ServerResetMonitor` (Warning, B93) | `Detail` |
  | `ApiUnavailable`, `ApiAvailable` | The tick | `PausedUntil` |
  | `AnomalyRaised` | The health monitor (Warning) and the size guard | `Rule`, `Subject`; the monitor's also `Details` |
  | `AnomalyCleared` | The health monitor and the size guard | `Rule`, `Subject`; the monitor's also `ActiveMinutes` |

  Mining, siphoning, trading and spare time have no plan to start or complete. Mining journals each trip
  (`MiningStarted`, `DriftStarted` for a trip to a market out of CRUISE reach, `Extracted` per extraction,
  `CargoSold`), and each survey's life (`Surveyed`, then `SurveyEnded`); siphoning each trip
  (`SiphonStarted`, `DriftStarted` likewise, `Siphoned` per siphon, `CargoSold`); spare time
  each trip (`GatheringStarted`, `Extracted` or `Siphoned`, `CargoSold`, or `GatheringInterrupted`);
  trading journals each trip: `TradeStarted`, then `CargoBought` and `CargoSold`, with
  `TradeRerouted` or `TradeDropped` when prices change. Each of those trips ends with a `TripEnded` line: what it
  made after fuel (D46). Construction journals the gate (`PlanStarted`, `PlanCompleted`) and each trip:
  `ConstructionStarted`, `CargoBought`, then `ConstructionSupplied` or `ConstructionDropped`, and `TripEnded`
  (slice 6.6). The role board journals each role that changes
  (`RoleChanged`), and cargo that goes overboard because nothing will sell or use it is a
  `CargoJettisoned` line (D42). Exploring journals each jump (`Jumped`) and each system scouted
  (`SystemExplored`), between the explore plan's `PlanStarted` and `PlanCompleted`. A ship type or good
  new to the run is a `Discovered` line, with the snapshot taken for it (slice 2.15).
- **Metrics** on the metrics port (`Metrics:Port`, 9090), without the API key.
  `PrometheusAutomationMetrics` defines them all at startup, so a scrape lists every one, also
  before it has a value; prometheus-net adds its defaults (process, .NET and HTTP metrics, and the
  .NET meters, Wolverine's among them). Labels stay low-cardinality: a few per ship or contract
  at most.

  Every `spacetraders_*` series carries `reset_date` as its first label (slice 2.13, D70): the server
  reset the agent was registered under, such as `2026-10-04`, the same value as the log lines'
  `ResetDate`. The agent's symbol and its ships' symbols are the same in every run, so without it a
  counter of the new run looked like the old one reset, and a graph or an `increase()` across the
  reset mixed both runs. `ResetDateLabel` reads it from the agent id at every write; a reset ends the
  process, so a process has one value once agent bootstrap has set it. What is written before that
  (bootstrap's own API calls) carries an empty value, which Prometheus stores as no label. The three
  SpaceTraders dashboards filter every query on it with a "Reset" picker, the newest run first. Since slice 2.19 (D123,
  gembernodes) the SpaceTraders dashboard's "Compare with" picker lays another run over it: "Total value, two runs" and
  "Value gained per hour, two runs" draw the other run shifted so both start with their first sample at the same moment;
  Prometheus keeps 31 days, so runs up to about four weeks back can be compared.

  Every `spacetraders_*` counter series reaches Prometheus at 0 before it counts anything
  (`ZeroFirstCounter`, B43). Prometheus's `increase()` and `rate()` never count the value a series
  has when it is first scraped, so a series that held its first increment then (the contract's
  deposit and the first drone, booked before the pod's first scrape; any single 429 or breaker
  trip) never showed on the dashboard. A new series is published at 0, and what it counts waits
  until a scrape has exported that 0: up to two scrape intervals (2 minutes on the cluster). Locally,
  a new series shows its count from the second `curl` of `/metrics` after it appeared.

  A gauge without labels (`spacetraders_agent_credits`, `spacetraders_credit_reserve`, `spacetraders_db_size_bytes`,
  `spacetraders_server_next_reset_timestamp_seconds`) is the opposite: its 0 would be read as a
  value, so it has no series until the bot first sets it (B52); its `# TYPE` line is there from the
  start. Prometheus's first scrape of a new pod can come before the first sample, and the dashboard
  read 0 credits for a minute after a deploy, which "Value gained per hour" showed as a loss of the
  whole fleet's value, and an hour later as the same gain. Now that minute is a gap.

  | Metric | Labels | What it counts or shows | Updated |
  |---|---|---|---|
  | `spacetraders_agent_credits` | | The agent's credits, as cached | Every 10 s (`PrometheusMetricsService`) |
  | `spacetraders_plan_tick_seconds`, `spacetraders_plan_tick_ended_timestamp_seconds` | | How long the last plan tick took (every plan that is switched on, one after the other), and when it ended (Unix time), on the leader (slice 6.75, B94). The plans give the ships their work, so while a tick runs long, ships wait for it: a probe for its next market, a trader for its next route. `time()` minus the end is how long the running tick has taken so far, plus the loop's 5-second pause | At the end of each tick (`GameLoopService`) |
  | `spacetraders_plan_pass_seconds` | `plan` | How long each plan's last pass took (slice 6.75): which plan takes a tick's time. A plan switched off keeps its last pass's series | At the end of each pass |
  | `spacetraders_step_round_seconds` | | How long the last round of the step loop took: a goal step for every ship, the contract's work and a market's refresh (slice 6.75) | At the end of each round |
  | `spacetraders_trade_list_build_seconds` | | How long the trade list's last build took, its read of the markets included (slice 6.75). The worker builds again `Trade.ListRebuildSeconds` after each build ends | At the end of each build (`TradeListService`) |
  | `spacetraders_explore_systems_left`, `spacetraders_explore_explorers_wanted` | | The systems the explore plan knows, hasn't explored and reaches from home through built gates, and the explorers it wants for them: one for every `Explore.SystemsPerExplorer`, at most `Explore.MaxExplorers` (slice 6.30, D102), as its last pass counted them | Every 10 s, from the explore plan's state |
  | `spacetraders_credit_reserve` | | The credits a ship purchase must leave (D51): `FleetExpansion.MinCreditReserve`, and `FleetExpansion.ReservePerTradingCargoUnit` for every unit the ships that trade can carry; the dearest full hold a trader saves up for (D56); and what the trade and construction trips on their way to buy hold back (D57, D64) | Every 10 s |
  | `spacetraders_purchase_need_credits` | `plan`, `tier`, `position`, `ship_type`, `shipyard` | What each plan that buys ships would buy now (slice 6.10b, D43), one series per plan, worth the ship's price as cached; `tier` is its place in the order ships are bought in (`Contract`, `Surveyor`, `Coverage`, `SurveyorPerArea`, `CargoShips`, `HomeProbes`, `Construction`, `Explorer`, `TimedCargoShip`, `Probes`, `Alternating`, `FarProbes`, `MiningAbroad`) and `position` the same as a number, 1 first (D55 put `SurveyorPerArea` at 4, so the cargo ships moved from 4 to 5; slice 6.6 put `Construction` at 6, so probes moved to 7, the turns to 8; slice 6.28 added `FarProbes` at 9; slice 6.30 put `Explorer` at 7 and `MoreExplorers` at 10, so probes moved to 8, the turns to 9 and the far probes to 11; slice 6.33 put every explorer at 7 and dropped `MoreExplorers`, so the far probes moved to 10, D113; slice 6.34 put `TimedCargoShip` at 8, so probes moved to 9, the turns to 10 and the far probes to 11, D116; slice 6.40 added `MiningAbroad` at 12, D122; slice 6.44 put `HomeProbes` at 6, so `Construction` and everything after it moved up by one, D127). Construction's series is the gate's next load: the material as `ship_type`, its market as `shipyard`, worth the load with its fuel. A plan that needs nothing has no series | Every 10 s, from `PurchaseNeeds` |
  | `spacetraders_ships` | `role`, `state` | Ships by type as cached (B25) and by `DOCKED`, `IN_ORBIT` or `IN_TRANSIT` | Every 10 s |
  | `spacetraders_ship_status_since_timestamp_seconds` | `ship`, `role`, `state`, `goal`, `reason` | One series per ship. `goal` is the goal's kind, else the assignment's type (`Contract`), else `None`; `reason` says why a goal is blocked (`runaway`). The value is when the ship entered this combination (Unix time, since the start at the latest), so `time() - …` is the time in state | Every 10 s |
  | `spacetraders_ship_info` | `ship`, `location`, `activity` | One series per ship, always 1. `location` is the waypoint and its type, such as `X1-AB-A1 (ASTEROID)`, or in transit `→` and where it goes; `activity` is what the bot has it do: its goal in a few words (`scouting`; `drifting to X1-AB-B7 to mine GOLD_ORE` for a trip's drift, slice 6.10c; `drifting to X1-AB-B7` for the survey ship's move, D54; `buying FAB_MATS at X1-AB-F49 for X1-AB-I55` and `supplying FAB_MATS to X1-AB-I55` for a construction trip, slice 6.6), else its contract work (`mining COPPER_ORE` at the contract's source, `delivering COPPER_ORE` at its destination, `on the way to …` between them), else `idle`, or `blocked (…)` | Every 10 s |
  | `spacetraders_ship_name_info` | `ship`, `name`, `type` | One series per ship, always 1 (slice 2.14, D72): the name the bot gives it beside the game's symbol, such as `MARINER-2`, and the type that name is for: the shipyard type (`SHIP_PROBE`), else its registration role. No series before the agent is known. The Fleet and Roles tables' "name" column | Every 10 s |
  | `spacetraders_ship_arrival_timestamp_seconds` | `ship` | When a ship in transit arrives (Unix time); no series otherwise | Every 10 s |
  | `spacetraders_ship_cargo_units`, `spacetraders_ship_cargo_capacity_units` | `ship`, `good`; `ship` | A ship's hold per good aboard, and what it takes | Every 10 s |
  | `spacetraders_ship_value_credits` | `ship` | What was paid for a ship and the mounts and modules installed on it, from the ledger; 0 for a starting ship. The dashboard's "Total value" | Every 10 s |
  | `spacetraders_ship_ledger_credits` | `ship`, `category` | A ship's ledger since it joined the fleet, summed by ledger category (slice 2.16): what it earned positive (`TradeSell`, every sale, traded, mined or siphoned), what it spent negative (`ShipPurchase`, `TradeBuy`, `FuelPurchase`, `AntimatterPurchase`, `ConstructionBuy`, …). One series per category the ship has rows of, so summed by `ship` it is what the ship has made. The contract's payments are booked to `AGENT`, no ship, so no series has them. The ledger keeps 30 days, longer than a reset lasts. The dashboard's "Profit by ship" | Every 10 s, one query grouping the ledger by ship and category |
  | `spacetraders_contract_units_required`, `_units_fulfilled` | `contract`, `trade_symbol` | The accepted contracts' deliverables | Every 10 s |
  | `spacetraders_contract_deadline_timestamp_seconds` | `contract` | An accepted contract's deadline (Unix time) | Every 10 s |
| `spacetraders_construction_units_required`, `_units_fulfilled` | `site`, `trade_symbol` | The home system's jump gate (slice 6.6), per material: the units it needs and the units supplied, by anyone, as cached (complete or not). A material no longer cached loses its series. The dashboard's jump gate panels | Every 10 s |
  | `spacetraders_credits_earned_total` | `source` | Credits earned, by ledger category | With each ledger row (`LedgerEntryHandler`) |
  | `spacetraders_credits_spent_total` | `category` | Credits spent, by ledger category | With each ledger row |
  | `spacetraders_api_requests_initiated_total` | `method`, `endpoint` | Requests the bot initiated to the game API, by route template: once each, as it starts, before the pause after a 502 and the local budget, so retries don't count again (slice 2.10). Above `spacetraders_api_requests_total`, requests wait for the budget or the pause refuses them; below it, 429s are retried | Per request, as it starts |
  | `spacetraders_api_requests_total` | `method`, `endpoint`, `status` | Requests to the game API by route template, retries included | Per request |
  | `spacetraders_api_throttled_total` | `source` | 429s: `rate_limiter` or `infrastructure` | Per 429 |
  | `spacetraders_api_rate_limit_wait_seconds_total` | `kind` | Time requests waited for the local budget: `read` (GET, which gives way to writes, D19), `write` (which gives way to a trade trip's requests) or `trade` (a trade trip's request, a GET or not, which gives way to none; slice 6.33, D115) | Per request that waited |
  | `spacetraders_messages_handled_total` | `type` | Messages Wolverine handled without an error (`MessageMetricsMiddleware`) | Per message |
  | `spacetraders_goal_steps_total` | `kind` | Goal steps run | Per step |
  | `spacetraders_goal_breaker_trips_total` | `ship` | Goals the circuit breaker blocked | Per trip |
  | `spacetraders_extracted_units_total` | `ship`, `good` | Units extracted: each extraction's yield (`MineResourceVolumeHandler`, and `ExtractResourcesHandler` in spare time, slice 6.8), and each siphon's (`SiphonResourcesHandler`, slice 6.7), so the dashboard's mined panels show gases too | Per extraction or siphon |
  | `spacetraders_jettisoned_units_total` | `ship`, `good` | Units jettisoned: extracted goods the trip doesn't mine for; siphoned goods, and goods a spare-time extraction got, that no market the ship can reach buys; cargo nothing will sell or use (D42) | Per jettison |
  | `spacetraders_extractions_total` | `ship`, `surveyed` | Extractions, with a survey (`true`) or without one (`false`): many without one while a surveyor works means too few surveys (slice 6.4). Siphons aren't extractions here: they can't take a survey; nor are spare-time extractions (slice 6.8), which take none by design | Per extraction |
  | `spacetraders_surveys_taken_total` | `waypoint`, `size` | Surveys our ships took | Per survey |
  | `spacetraders_surveys_ended_total` | `waypoint`, `reason`, `used` | Surveys that ended: `expired`, `exhausted` or `not_verified`; `used` when any extraction used it. Many that expire unused mean too many surveys | Per survey |
  | `spacetraders_surveys_active` | `waypoint`, `used` | Usable surveys in the cache, used yet or not | Every 10 s |
  | `spacetraders_anomaly_active` | `rule`, `subject` | 1 while an anomaly is active, then 0: the health rules (section 12) and the size guard's limits | Every minute (health rules), every 5 minutes (size guard) |
  | `spacetraders_db_size_bytes` | | `pg_database_size` | Every 5 minutes (size guard) |
  | `spacetraders_server_next_reset_timestamp_seconds` | | When the server resets next (Unix time), from `GET /` | At agent bootstrap |
  | `spacetraders_market_observed_timestamp_seconds` | `system`, `waypoint`, `waypoint_type` | When the bot last refreshed a cached market | Every minute (`PrometheusMarketMetricsService`) |
  | `spacetraders_market_purchase_price`, `_sell_price`, `_trade_volume` | `system`, `waypoint`, `good`, `kind` | A good at a market as last seen: what the market charges, what it pays, its trade volume; `kind` is `EXPORT`, `IMPORT` or `EXCHANGE`. Only once a ship has been there, and only in home and the systems where a ship that doesn't explore is: a system the command ship has only explored keeps its markets' refresh times and its `spacetraders_system_*` summary below, not each good's series (slice 6.11; exploring has no limit, and at about a thousand series a system Prometheus would grow without end) | Every minute |
  | `spacetraders_market_supply`, `_activity` | `system`, `waypoint`, `good`, `kind` | Supply 1 `SCARCE` to 5 `ABUNDANT`; activity 0 `RESTRICTED`, 1 `WEAK`, 2 `GROWING`, 3 `STRONG`. The same systems as the prices | Every minute |
  | `spacetraders_shipyard_observed_timestamp_seconds` | `system`, `waypoint`, `waypoint_type` | When the bot last refreshed a cached shipyard | Every minute |
  | `spacetraders_shipyard_ship_type` | `system`, `waypoint`, `ship_type` | 1 for each ship type a shipyard sells | Every minute |
  | `spacetraders_shipyard_ship_price`, `_ship_supply` | `system`, `waypoint`, `ship_type` | A ship type's price and supply (1 to 5) as last seen, once a ship has been there | Every minute |
  | `spacetraders_shipyard_ship_fuel_capacity_units`, `_ship_cargo_capacity_units` | `system`, `waypoint`, `ship_type` | What a ship type's tank holds (its frame's `fuelCapacity`; 0 for a probe) and what its cargo holds take together, as the shipyard last listed it, once a ship has been there (slice 2.11) | Every minute |
  | `spacetraders_shipyard_ship_info` | `system`, `waypoint`, `ship_type`, `can`, `equipment` | One series per ship type a shipyard listed in full, always 1 (slice 2.11). `can` is what it could do in the fleet, judged as `spacetraders_ship_capabilities_info` judges a ship (`FleetRoles.PotentialRoles`, by its type, mounts, hold and tank), such as `Mine, Trade`, but `Probe` for a probe, which the probe plan buys and flies; `equipment` is its mounts, then its modules, each in symbol order and without its `MOUNT_` or `MODULE_` prefix, such as `MINING_LASER_I, MINERAL_PROCESSOR_I`, without the cargo holds (the hold shows them) and crew quarters; `none` without any. The markets dashboard's shipyards table | Every minute |
  | `spacetraders_system_info` | `system`, `state`, `gate`, `gate_state` | One series per system the bot knows (slice 6.11, `SystemOpportunities`), always 1. `state` is what the explore plan knows of it: `home`, `explored`, `to_explore`, `gate_under_construction`, `jump_refused`, `no_gate`, `gate_unknown`, or `cached` for one it has waypoints of but the plan doesn't know; `gate` its jump gate and `gate_state` (`active`, `under_construction`, `none`, `unknown`). The systems dashboard's table | Every minute (`PrometheusMarketMetricsService`) |
  | `spacetraders_system_jumps_from_home` | `system` | Jumps from home through built gates, one more to a gate still under construction; no series for a system no known gate leads to | Every minute |
  | `spacetraders_system_explored_timestamp_seconds` | `system` | When the command ship explored a system (Unix time); home's is when the plan first ran | Every minute |
  | `spacetraders_system_connection_info` | `system`, `to` | One series per connection the plan asked a gate for, always 1: `to` is the system the gate leads to | Every minute |
  | `spacetraders_system_facilities` | `system`, `kind` | A system's cached waypoints with a `market`, a `shipyard`, or still `uncharted` (their traits hidden, D62) | Every minute |
  | `spacetraders_system_probes` | `system` | Our probes in a system (slice 6.28), which keep its markets' prices fresh; no series for a system without one | Every minute |
  | `spacetraders_system_waypoints` | `system`, `type` | A system's cached waypoints by type (`ASTEROID`, `GAS_GIANT`, `JUMP_GATE`, ...) | Every minute |
  | `spacetraders_system_gathering_sites` | `system`, `good` | In how many of a system's waypoints a good can be mined, by the asteroids' deposit traits (as the mining plan reads them), or siphoned (each gas giant, for `HYDROCARBON`, `LIQUID_HYDROGEN` and `LIQUID_NITROGEN`). An uncharted asteroid doesn't count: its deposits are hidden | Every minute |
  | `spacetraders_system_raw_good_price` | `system`, `good`, `market` | The best price a market in a system pays for an ore or a gas it imports or exchanges, as last seen, and which market | Every minute |
  | `spacetraders_system_raw_good_supply` | `system`, `good` | The lowest supply of that ore or gas among the system's markets that buy it, 1 `SCARCE` to 5 `ABUNDANT`: the scarcer, the more a delivery pays | Every minute |
  | `spacetraders_system_trade_margin`, `_trade_volume` | `system`, `good`, `buy_at`, `sell_at` | The five best trades within a system, one per good: what a unit earns before fuel, buying where the good is cheapest and selling where it pays most, and the units one trade moves (the smaller of the two markets' trade volumes) | Every minute |
  | `spacetraders_good_supply_chain` | `good`, `made_from`, `used_for` | One series per good, always 1: the goods it is made from and the goods made from it, comma-separated (`GET market/supply-chain`) | Once per start |
  | `spacetraders_ship_role_info` | `ship`, `role`, `reason` | One series per ship on the role board (slice 6.9), always 1: its role (`Survey`, `Mine`, `Siphon`, `Trade`, `Construct`, `None`) and why (`survey_first`, `coverage`, `gathers_first`, `construction`, `most_profitable`, ...). Only while the board is on: switched off, the plans don't read its roles. The dashboard's roles table | Every 10 s, from the board's state |
  | `spacetraders_ship_role_credits_per_hour` | `ship`, `role` | What each role a ship could take but surveying and constructing would earn it per hour, by the board's estimate of its best trip; 0 for a role without a trip. Only while the board is on | Every 10 s |
  | `spacetraders_setting_info` | `setting`, `current`, `next_run`, `description` | One series per setting the agent has, always 1: its value now (`true` or `false` for a switch; `(hidden)` for a key that may hold a secret, as in `SettingChanged`), the value the next run starts with, hidden alike (D69; empty for a status flag or a key the seed doesn't hold), and what it does, from the running version's seed, else as stored. The dashboard's settings table (slice 2.9) | Every 10 s |
  | `spacetraders_ship_capabilities_info` | `ship`, `can` | One series per ship, always 1: the roles its equipment allows whichever plans are on (`FleetRoles.PotentialRoles`), in the order `Survey` (a surveyor mount, or a bought SHIP_SURVEYOR), `Mine` (a mining laser, or a bought mining drone or ore hound, with a hold and a tank), `Siphon` (a gas siphon, or a bought siphon drone, with a hold and a tank), `Trade` (a hold and a tank), `Construct` (a hold and a tank, and no drone, slice 6.6); `none` for a probe or a ship with none. Mining and siphon drones are both cached as EXCAVATOR, the game's registration role, which the `role` label of `spacetraders_ships` shows; this tells them apart (slice 6.10a). The fleet and roles tables' "can do" column | Every 10 s |
  | `spacetraders_goods_sold_units_total`, `spacetraders_goods_bought_units_total` | `system`, `waypoint`, `good` | Units our ships sold to, or bought from, a market, whoever traded them (trade, mining, siphon and spare-time trips; only traders buy). The same labels as the market gauges without `kind`, so what we sell into a market can be set against the supply, trade volume and price of what it makes (D50) | Per sale or purchase (`LedgerEntryHandler`) |
  | `spacetraders_trips_total`, `spacetraders_trip_profit_credits_total`, `spacetraders_trip_loss_credits_total` | `activity` | Trips that ended, and what they made or lost after fuel, by `trade`, `mining`, `siphoning`, `spare_time`, `contract` or `construction` (D46; construction only ever loses, slice 6.6): a trip adds its profit to one counter and 0 to the other, so both series exist and profit − loss is what the activity made. A contract's deposit and payout count as its profit; each delivery's round trip, its fuel as a loss | Per trip end (`TripBook`); contract payments in `LedgerEntryHandler` |

---

## 12. Health rules

The bot checks itself (`../PLAN.md` phase 3). `HealthMonitorService`, the last step of the startup
chain, evaluates every health rule (`IHealthRule`, in `SpaceTraders.Application/Health`) against the
bot's own state: at start, then every minute.

- **An anomaly** is a subject that breaks a rule: a ship, a contract, the agent, `api` or a log
  statement. When it starts, the journal logs `AnomalyRaised` at Warning, with `Rule`, `Subject`
  and `Details` (what the rule saw, its limit and the setting that holds it), and
  `spacetraders_anomaly_active{rule,subject}` turns 1. When the rule holds again, the journal logs
  `AnomalyCleared` (`ActiveMinutes`) and the metric turns 0. Grafana emails once an anomaly has
  been active for 15 minutes (gembernodes, slice 2.5).
- **Anomalies live in memory.** After a restart the first evaluation raises the ones still there
  again. A rule that throws is logged at Error; its anomalies stay as they are until it runs
  again, and the other rules carry on.
- **Clocks:** a rule that expects something within a time starts counting no earlier than when the
  monitor saw the bot able to work on the plan concerned: automation and the plan on, and API calls
  not paused after a 502, at every evaluation since (at most since the monitor started). Switching
  automation off and on, or a restart, never looks like a stall; after a restart detection starts
  over.
- **Every instance** runs the monitor, like the size guard and the metrics: the rules read the
  shared database.
- **Thresholds are settings** (`Health.*`); a missing, zero or negative value means the default.
  The defaults are Claude's, from the soak test (1.14) where there was data; they are yours to
  change.

| Rule | Subject | Intended behaviour (`PLAN.md` 3.2) | Broken when | Setting (default) |
|---|---|---|---|---|
| `ContractStalled` | contract | An accepted contract makes progress | The contract the bot works on gets no delivery for N hours, counted from the contract plan's last change (a delivery, or the plan starting or starting to wait). In the soak test a delivery took 23 to 69 minutes | `Health.Contract.MaxHoursWithoutProgress` (4) |
| `ContractLeftOpen` | contract | A fulfilled contract has no active plan or assignment (B9) | 5 minutes after a contract is fulfilled, the contract plan still holds it, or a ship still has an open assignment for it. Not while the contract plan is off: then nothing closes them, on purpose | — |
| `ContractDeadlineAtRisk` | contract | A deadline within N hours comes with at least X% delivered | From N hours before its deadline, the contract the bot works on has less than X% of its units delivered; or it missed its deadline, whatever was delivered | `Health.Contract.DeadlineHours` (24), `Health.Contract.MinDeliveredPercent` (50) |
| `ShipStuck` | ship | A ship with a goal changes state, unless it's in transit | A ship with work, not in transit, isn't updated by the bot (nav, cargo, fuel or cooldown: its `LastSyncedAt`) for N minutes, at two evaluations in a row. Counted from its arrival at the earliest. A blocked goal is `CircuitBreakerTripped`'s | `Health.Ship.MaxMinutesWithoutChange` (30) |
| `ShipLeftIdle` | ship | A ship without a goal is idle for at most N minutes, while work waits for it (D13) | A ship with no goal and no assignment, not in transit, stays so for N minutes while a plan that is on has work it could give that ship (below) | `Health.Ship.MaxIdleMinutes` (10) |
| `CircuitBreakerTripped` | ship | The circuit breaker hasn't tripped (slice 1.2) | A ship's goal is blocked (`runaway`), or the ship tripped the breaker in the last hour | — |
| `RepeatingError` | log statement | The same error repeats at most N times in 10 minutes | One statement (its class and message template) logs more than N warnings or errors in 10 minutes, since startup. Journal lines don't count: other rules watch what they report | `Health.Errors.MaxRepeatsIn10Minutes` (5) |
| `CreditsUnchanged` | agent | Credits change at least once a day while the fleet works (D13) | Ships have had work at every evaluation for N hours, and the credits didn't change in that time (no credit sample, B7) | `Health.Credits.MaxHoursUnchanged` (24) |
| `ApiUnauthorized` | `api` | No 401 or reset errors | The API answered a call with 401 in the last hour, since startup. A reset stops the host (slice 1.8), so this is a token the server rejects for another reason | — |
| `ApiThrottled` | `api` | At most one 429 an hour for every N ships (D149) | More 429s in the last hour, retries included, by source, than the fleet's ships divided by N, rounded down: none below N ships. A large fleet keeps the budget nearly full, and the API's limiter refuses some requests however closely the client keeps to it (B59) | `Health.Api.ShipsPer429PerHour` (10) |
| `DbSizeSoftLimit`, `DbSizeHardLimit` | `database` | The database stays under its limits (D8) | The size guard's own checks, every 5 minutes; see [Database size guard](#database-size-guard) | `Database.*` |

**Work** is a goal, or a contract assignment, of a plan that is on (`ShipStuck`,
`CreditsUnchanged`). For `ShipLeftIdle`, the work a plan has waiting, mirroring which ships it
treats as free (section 3):

- scout: the active plan's next stop, for the plan's ship;
- contract: the active plan's contract, for the plan's ship and, while units remain, for any other
  miner (D23); while the plan waits for a ship or budget, any miner. With the role board on, a miner is
  any ship that can mine and doesn't have the survey role (D40);
- survey: a target to survey, for a ship that can survey (D20), or, with the role board on, a ship with
  the survey role (slice 6.9), that the plan lists as able to reach it (B55); for a ship that can only
  survey, any target it can reach, as it surveys on (D52);
- probe deployment: a market whose prices are due, with no probe at it or on its way and no other
  ship of ours at it, for any probe of its system (slice 6.3, D29; slice 6.28); the starting probe is one
  (B25). A probe parked at its market while every market is watched is idle by design, and so is one the
  plan parks at a shipyard (slice 6.32, D110: the probe each shipyard market has in the plan's state, B74);
- mining: a low-supply opening without a ship (Pending), for a miner the plan lists as able to reach
  its asteroid (slice 6.4). A drone whose tank can't reach the open ones is idle by design;
- siphon: likewise, a gas opening without a ship, for a siphoner the plan lists as able to reach its
  gas giant (slice 6.7);
- trading: a lucrative route without a trader (Pending), for a ship the plan lists as able to take it:
  one it can fly, and that is lucrative from where the ship is (slice 6.5). A drone whose tank can't
  reach the open routes is idle by design;
- spare time: a place to mine or siphon, for a ship the plan lists with one (slice 6.8). The plan gives
  such a ship a trip at once, so only a plan that has stopped leaves it idle; one it lists as waiting has
  nowhere to gather and sell;
- construction: a load of materials for the home system's jump gate, for a builder the plan lists as one a
  load waits for (`ReadyShipSymbols`, slice 6.6): the order ships are bought in lets construction buy, and the
  credits pay for a load from where the builder is going. The plan gives a free one its load at once, so only a
  plan that has stopped leaves it idle; a builder waiting for credits, supply or trade volume trades meanwhile.

Without such work an idle ship is idle by design: in the first run (D9, D1) the starting probe,
the command ship after scouting and the drone after its contract. Likewise an idle fleet isn't
expected to change the credits.

**The contract the bot works on** is the contract plan's, while the plan is Active, waits for a ship
or budget (PendingBudget), or found no asteroid for its mineral; and while that contract is accepted
and unfulfilled. A contract whose deliverable isn't a mineral is parked by decision (D2; a gas too,
D31) and left out.

**In-memory signals,** all since the process started:

- `ErrorLog`: a Serilog sink (`ErrorLogSink`) hands it every warning and error without an
  `EventKind`, by class and template, for the last 10 minutes. The 429 handler logs a warning per
  retry, so a burst of 429s can raise `RepeatingError` next to `ApiThrottled`.
- `ApiResponseLog`: `ApiRequestMetricsHandler` records every 401 and 429, for the last hour.
- `GoalStepCircuitBreaker.LastTrips`: each ship's last trip.

---

## 13. Code that exists but never runs

This makes the codebase look bigger than what actually runs:

- `IdleGoalExecutor`, and 6 of the 17 goal kinds: `Idle`, `MineResource`, `SiphonResource`, `SellCargo`,
  `DeliverCargo` and `PatrolMarket` (`SupplyConstruction` runs since slice 6.6).
- `NavigationPlanningService`: registered, but never called.
- `FleetMaintenancePlanner`: not registered.
- `JumpGateCacheService`: no caller.
- `PurchaseShipCommand`: never sent.
- `ContractPlanService.LegacyContractShipPurchaseService`: never instantiated.
- `ShipEventScheduler.ScheduleCooldownExpiryAsync` and `CancelScheduledAsync`.
- `RunRepository.ScheduleRunAsync`.
- `ShipGoalRepository.UpdateGoalStatusAsync`.
- `ShipGoalHistoryRepository.AppendAsync`.
- `TradeOpportunityRepository.ReplaceAllAsync`.
- The `Stateless` package: referenced, but never used.
- The domain aggregates and their events.

---

## 14. Build, tests and deployment

**Images:**
- `Dockerfile.api`: SDK 10 publish, then the ASP.NET 10 runtime on port 8080, and the metrics on 9090.
- `Dockerfile.webui`: Node 22 build, then nginx 1.27 on port 80 with the runtime-config
  entrypoint.

**CI** (`.github/workflows/ci-spacetraders.yml` in the parent repository):
1. Builds the API.
2. Runs `dotnet test SpaceTraders.slnx --filter "Category!=Integration"`.
3. Runs the WebUI tests and build.
4. On `main`, pushes `ghcr.io/gemberkoekje/spacetraders-api` and `-webui`, tagged `latest` and
   with the commit SHA.

**Deployment:** there is no deploy step here. Flux deploys `apps/spacetraders/` from gembernodes
(slice 4.2), and an image reaches the cluster when its commit SHA goes into both deployments there.
- `spacetraders-api`: one pod, replaced with `Recreate`, so there are never two. Its startup probe
  is `/health/startup` (503 until the startup chain has completed), its liveness probe
  `/health/live` and its readiness probe `/health/ready`. Prometheus scrapes port 9090 through
  pod annotations; the Service only routes 8080.
- `spacetraders-webui`: nginx, probed on `/healthz`, which it doesn't log (B40).
- An ingress on the LAN only (D11): `/spacetraders/api` and `/spacetraders/dashboard` on
  http://192.168.1.231.

**Tests:**

| Project | Tests | Covers |
|---|---|---|
| `SpaceTraders.Domain.Tests` | ~63 | Aggregates, events, goal serialization, value objects |
| `SpaceTraders.Application.Tests` | ~700 | Plans (the trade arithmetic included), commands, executors, the health rules and their monitor, budget policy, retry and 429 handlers (NSubstitute, EF in-memory) |
| `SpaceTraders.Infrastructure.Tests` | ~72 | Repositories, the initializer and retention against Testcontainers PostgreSQL (`Category=Integration`) |
| `SpaceTraders.API.Tests` | ~145 | WebApplicationFactory tests in `Testing`: DI validation, bootstrap and run lifecycle, and a broken scenario per health rule in the real host. Also message storage and the agent cleanup against Testcontainers PostgreSQL (`Category=Integration`), and sandbox tests against the live API (`Category=Sandbox`, need `SPACETRADERS_AGENT_TOKEN`). |
| `SpaceTraders.Integration.Test` | 1 | Replays the contract plan from a captured snapshot. No category, so CI runs it. |

The `Category=Integration` tests ask Testcontainers whether it can reach Docker, the way it starts
its containers (`DOCKER_HOST`, the Unix socket, or Docker Desktop's named pipe on Windows), and skip
only when it can't (B36, fixed).

**WebUI tests:**
- `npm test` runs Vitest.
- `npm run test:e2e` runs Playwright against a running stack. Its test opens `/orchestration`,
  which no longer exists (B24).
