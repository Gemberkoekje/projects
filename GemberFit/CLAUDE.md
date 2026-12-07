# GemberFit: repo conventions

A personal Android app plus a .NET backend on gembernodes that suggests a daily session from Health
Connect data. Read [PLAN.md](PLAN.md) first (decisions D1–D46 and the slices), then
[NOTES.md](NOTES.md) for where the last phase stopped. [DEPLOY.md](DEPLOY.md) covers the cluster;
[docs/design/](docs/design/) is the original design package (PLAN.md wins where they differ).

- Dutch UI, English code (D11). Test methods are snake_case English sentences.
- Mocks before screens (D12). One slice per PR; stop for review after each.
- Every phase ends with a written summary appended to NOTES.md.

## Backend (`backend/`)

The Kluskat template without web pages (PLAN.md D10): `GemberFit.core` ← `.application` ←
`.infrastructure` ← `.Api` (Minimal API), plus `GemberFit.test`. One record and one handler per
command or query, Qowaiv `Result` for expected failures, `Clock.UtcNow()` for time, Marten behind
Marten-free ports (`I…Store` in `application/Ports`), inline DI in `Program.cs`, config via the
colon-path indexer. Warnings are errors; tune a rule only in `.globalconfig` with a
`[Justification: …]`. Implicit usings are off.

The model (`core/Model`) and the planner (`core/Planning`) are pure functions of the stored data:
the same data gives the same rows and the same plan. Keep them free of I/O and of the clock.

```bash
dotnet build GemberFit.slnx
```

```bash
dotnet test GemberFit.slnx
```

- `dotnet test` needs Docker: `Postgres/` specs use a Testcontainers `postgres:17`.
- Local PostgreSQL on **5438**, the API on **8089** (`docker compose up -d postgres`, then
  `dotnet run --project GemberFit.Api`; NOTES.md has the `.env` and curl steps).
- Health data is LAN + Tailscale only: never a Gateway listener or HTTPRoute (D1).
- The JSON contracts are `samples/ingest.json`, `samples/events.json`, `samples/plan.json` and
  `samples/exercises.json`, loaded by `Web/Api_specs` and by the app's `ContractTest`: change the
  backend, the app and the samples together. The plan and library samples repeat the exercise
  texts, so a text change touches them too.
- Marten document and subclass aliases in `MartenSetup` are stored per row or name a table: add new
  ones, never rename.
- The exercise library is `GemberFit.core/Planning/exercises.json`, embedded in the assembly. Session
  logs refer to its ids, so an id never changes; `ExerciseLibrary_specs` checks the rules.
- A band, a door anchor, a fitness ring and a mat are `Gear` the user switches on (D46). Every ladder keeps a rung
  that needs none of them, and the planner skips rungs whose gear is off.

## App (`android/`)

Kotlin, Jetpack Compose, WorkManager; AGP 9.5 with built-in Kotlin (D20). Build with Android
Studio's JDK (since the Rabbit 2 update it lives in `Android Studio1`), from `android/`:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"; .\gradlew.bat test assembleDebug lintDebug
```

- The JSON shapes are in `api/Dto.kt`; `ContractTest` reads `backend/samples/ingest.json`,
  `plan.json`, `events.json` and `exercises.json`.
- Room (D43) holds the cached plan, the exercise library for Oefeningen (D51, one JSON row) and the
  event queue. Its schema is exported to `app/schemas/`: a
  new database version needs a migration from the last file there, never a destructive fallback,
  because the queue may hold sessions the backend hasn't got.
- Events leave the queue only after the backend's 200 (`AppGraph.sendEvents`), like the change
  tokens.
- The indoor player's rules live in `player/SessionPlayer.kt`, free of Android types and tested on
  the backend's sample plan; the screen only ticks it and plays its cues.
- `SyncEngine` stores a change token only after the backend's 200 (D18). Keep it free of Android
  types so it stays testable on the JVM with the fakes in `src/test/.../sync/Fakes.kt`.
- The screens follow the mock's CSS one to one (`ui/Components.kt`); new screens get a mock first.
- Every exercise has a moving figure in `assets/figures.json` (D48): a new exercise in the backend's
  library needs one, and `FigureTest` fails until it has. `mock/figuren.html` previews the file; its
  drawing code and `ui/figure/` are two copies, so change both.
- `local.properties` (the SDK path) and `keystore.properties` (release signing, NOTES.md) are
  git-ignored; never commit a keystore.
