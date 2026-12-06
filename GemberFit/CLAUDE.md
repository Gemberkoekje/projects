# GemberFit: repo conventions

A personal Android app plus a .NET backend on gembernodes that suggests a daily session from Health
Connect data. Read [PLAN.md](PLAN.md) first (decisions D1–D17 and the slices), then
[NOTES.md](NOTES.md) for where the last phase stopped. [DEPLOY.md](DEPLOY.md) covers the cluster;
[docs/design/](docs/design/) is the original design package (PLAN.md wins where they differ).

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
- The JSON contract is `samples/ingest.json`, loaded by `Web/Api_specs`: change both together.
- Marten subclass aliases in `MartenSetup` are stored per row: add new ones, never rename.
- Dutch UI, English code (D11). Test methods are snake_case English sentences.
- Mocks before screens (D12). One slice per PR; stop for review after each.
- Every phase ends with a written summary appended to NOTES.md.
