# GemberFit: repo conventions

A personal Android app plus a .NET backend on gembernodes that suggests a daily session from Health
Connect data. Read [PLAN.md](PLAN.md) first (decisions D1–D44 and the slices), then
[NOTES.md](NOTES.md) for where the last phase stopped. [DEPLOY.md](DEPLOY.md) covers the cluster;
[docs/design/](docs/design/) is the original design package (PLAN.md wins where they differ).

- Dutch UI, English code (D11). Test methods are snake_case English sentences.
- Mocks before screens (D12). One slice per PR; stop for review after each.
- Every phase ends with a written summary appended to NOTES.md.

## Backend (`backend/`)

The Kluskat template without web pages (PLAN.md D10): `GemberFit.core` ← `.application` ←
`.infrastructure` ← `.Api` (Minimal API), plus `GemberFit.test`. One record and one handler per
command or query, Qowaiv `Result` for expected failures, `Clock.UtcNow()` for time, Marten behind
the Marten-free `IHealthDataStore` port, inline DI in `Program.cs`, config via the colon-path
indexer. Warnings are errors; tune a rule only in `.globalconfig` with a `[Justification: …]`.
Implicit usings are off.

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
- The JSON contract is `samples/ingest.json`, loaded by `Web/Api_specs` and by the app's
  `ContractTest`: change the backend, the app and the sample together.
- Marten subclass aliases in `MartenSetup` are stored per row: add new ones, never rename.

## App (`android/`)

Kotlin, Jetpack Compose, WorkManager; AGP 9.5 with built-in Kotlin (D20). Build with Android
Studio's JDK (since the Rabbit 2 update it lives in `Android Studio1`), from `android/`:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"; .\gradlew.bat test assembleDebug lintDebug
```

- The JSON shapes are in `api/Dto.kt`; `ContractTest` reads `backend/samples/ingest.json`.
- `SyncEngine` stores a change token only after the backend's 200 (D18). Keep it free of Android
  types so it stays testable on the JVM with the fakes in `src/test/.../sync/Fakes.kt`.
- The screens follow the mock's CSS one to one (`ui/Components.kt`); new screens get a mock first.
- `local.properties` (the SDK path) and `keystore.properties` (release signing, NOTES.md) are
  git-ignored; never commit a keystore.
