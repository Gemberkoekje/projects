# GemberFit: notes per phase

_To understand this, read [PLAN.md](PLAN.md) first (decisions and slices), then this file for where
the last phase stopped. In the backend, start with `GemberFit.Api/Program.cs`,
`GemberFit.application/Commands/IngestBatchHandler.cs` and
`GemberFit.infrastructure/MartenDb/MartenSetup.cs`. [DEPLOY.md](DEPLOY.md) covers the cluster._

## Slice 1a: backend ingest (2026-12-06)

The backend in `backend/` accepts Health Connect data from the phone and tells it what it has.
Nothing reads the data yet: the model comes in slice 2.

- `POST /api/ingest` takes a batch of records, hours of steps and deleted IDs (PLAN.md D17;
  example in [backend/samples/ingest.json](backend/samples/ingest.json)) and answers
  `{"records":5,"stepHours":1,"deleted":1}`.
- `GET /api/status` gives, per kind (`heartRate`, `restingHeartRate`, `heartRateVariability`,
  `sleep`, `exercise`, `steps`), the count and the latest moment. For steps, that is the end of the
  last minute with steps.
- `GET /healthz` answers `ok`, needs no token and touches no database.
- Every `/api` call needs `Authorization: Bearer <device token>`. The token is compared in fixed
  time, over SHA-256 hashes so the length doesn't leak. The API refuses to start without a token of
  at least 32 characters.
- Image workflow `.github/workflows/gemberfit-build-and-push.yml`; runtime-only `Dockerfile`;
  `docker-compose.yml` for local use.

### Running it locally

Docker Desktop must be running. From `GemberFit/backend`:

```powershell
Copy-Item .env.example .env
```

Fill in `.env`. Compose checks every variable even when only PostgreSQL starts, so both are needed:

- `POSTGRES_PASSWORD=gemberfit-dev`: this is what `appsettings.Development.json` expects.
- `GEMBERFIT_DEVICE_TOKEN`: any 32+ characters. Only the containerised API uses it; `dotnet run`
  takes the Development token below.

```powershell
docker compose up -d postgres
```

```powershell
dotnet run --project GemberFit.Api
```

The API listens on http://localhost:8089 with the Development token
`dev-token-only-for-local-runs-0123456789`. In a second PowerShell window:

```powershell
curl.exe http://localhost:8089/healthz
```

```powershell
curl.exe -X POST http://localhost:8089/api/ingest -H "Authorization: Bearer dev-token-only-for-local-runs-0123456789" -H "Content-Type: application/json" --data-binary "@samples/ingest.json"
```

```powershell
curl.exe http://localhost:8089/api/status -H "Authorization: Bearer dev-token-only-for-local-runs-0123456789"
```

Everything in containers instead (the API then uses `GEMBERFIT_DEVICE_TOKEN` from `.env`):

```powershell
dotnet publish GemberFit.Api -c Release -o publish; docker compose up -d --build
```

Stop with `docker compose down`, or `docker compose down -v` to drop the data as well.

### Tests

```powershell
dotnet test GemberFit.slnx
```

38 specs. `Postgres/MartenHealthDataStore_specs` start a Testcontainers `postgres:17`, so Docker
must be running. Each spec gets its own schema.

### Decisions made in this slice

All are in PLAN.md:

- **D17:** the ingest contract is typed per kind.
- **D13:** hours of steps are `StepsHour` documents; the 30-day re-sum on a steps deletion is
  proposed for 1c.
- **D16:** the API port moved to 8089.
- **D2:** a deletion uses Marten's soft delete. Queries leave deleted records out, and the row
  keeps `mt_deleted` and `mt_deleted_at`. A later upload of the same ID clears the mark (pinned by a
  spec).

### Gotchas

- **NUnit shares one fixture instance across its specs.** An instance field (such as the in-memory
  store) carries over from spec to spec. A spec class with state gets
  `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]`.
- **No `public partial class Program`.** Exposing it for `WebApplicationFactory` trips QW0005,
  S1118 and SA1106, and crashes a StyleCop analyzer (AD0001). Any public type of the API assembly
  names the entry point: the specs use `WebApplicationFactory<DeviceToken>`.
- **Marten hierarchy:** records are stored with `StoreObjects`, so each lands as its own subclass.
  The aliases in `MartenSetup` (`heart_rate`, `sleep_session`, …) sit in each row's `mt_doc_type`:
  never rename them. `Delete<HealthRecord>(id)` works without knowing the kind, which matters
  because a Health Connect deletion carries only the ID.
- **Offsets survive.** System.Text.Json keeps `DateTimeOffset` with its offset in the JSON, and
  ordering by `End` is by instant, not by text (pinned by a spec with +01:00 and +02:00).
- **`StepsHour` IDs are UTC hours** (`2026-12-05T08:00Z`). The start must be a whole UTC hour with
  exactly 60 minute totals, or the whole batch is refused.
- **Compose needs every `:?` variable**, even for `docker compose up -d postgres` (as in Kluskat).
- **Port 8090 is taken** on the dev machine by another container; hence 8089.
- Implicit usings are off: `System.IO` and friends need a `using`.

### File map

`backend/`:

- `GemberFit.core/Health/`: `HealthRecord` (abstract: id, origin, start, end, received) and its
  kinds `HeartRate` (+ `HeartRateSample`), `RestingHeartRate`, `HeartRateVariability`,
  `SleepSession` (+ `SleepStage`), `ExerciseSession`; `StepsHour`; `HealthDataBatch`; `RecordType`.
- `GemberFit.application/`:
  - `Commands/IngestBatch` (+ `StepsHourUpload`) and `IngestBatchHandler`, which stamps, validates
    the whole batch, dedupes and saves.
  - `Queries/GetSyncStatus` and its handler.
  - `Ports/IHealthDataStore`.
  - `ReadModels/` (`IngestReceipt`, `SyncStatus`, `RecordTypeStatus`).
- `GemberFit.infrastructure/`: `MartenDb/MartenSetup` (the one Marten configuration, shared with
  the specs) and `Adapters/MartenHealthDataStore`.
- `GemberFit.Api/`:
  - `Program.cs`: composition root and routes.
  - `Auth/` (`DeviceToken`, `DeviceTokenFilter`).
  - `Contracts/`: the JSON shapes, polymorphic on `type`.
  - `Endpoints/`: ingest, status, and `Problems` for 400s.
- `GemberFit.test/`:
  - `Models/`, `Commands/`, `Web/` (the API over HTTP with the store in memory).
  - `Postgres/` (Testcontainers).
  - `TestHelpers/`.
- `samples/ingest.json`: the documented example, loaded by `Web/Api_specs`.
- `Dockerfile`, `docker-compose.yml`, `.env.example`.

### Next

- **Slice 1b** in gembernodes: namespace `gemberfit`, `apps/gemberfit/`, the Caddy entry, after the
  one-time steps in DEPLOY.md (database, 1Password item).
- **Slice 1c:** the Android app.
