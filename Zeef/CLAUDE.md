# Zeef — repo conventions

The software & games path of the home media stack: search through Prowlarr, five sieves, download
through qBittorrent, a mandatory ClamAV scan, then a hardlink into `Software/` or `Games/`. Read
[DESIGN.md](DESIGN.md) first (§4 the sieves, §7 the app), then [NOTES.md](NOTES.md) for where the
last phase stopped. [DEPLOY.md](DEPLOY.md) covers the cluster; the manifests are in gembernodes
`apps/zeef/`.

## Template

Kluskat is the template: layering `Zeef.core` ← `.application` ← `.infrastructure` ← `.WebApp`
(+ `Zeef.test`), one record + one handler per file, Marten behind Marten-free ports, inline DI in
`Program.cs`, config via the colon-path indexer, the analyzer stack in `Directory.Build.props`,
severities in the single `.globalconfig`. **Warnings are errors.**

## Deltas

- **The sieves are pure** (`Zeef.core/Sieves`): no I/O, no clock (`now` is a parameter), and every
  rejection or point comes with a Dutch reason the UI shows as-is. A new rule gets a spec.
- **The pipeline is the only place that talks to qBittorrent, the share and ClamAV**
  (`DownloadPipeline`), one step per state, driven by the worker tick. Every step must be safe to
  run twice: a crash between the side effect and the saved event replays it.
- **Nothing reaches `Software/` or `Games/` without a clean scan**, and a ClamAV hit is never
  releasable. Keep `ClamAv:MaxStreamBytes` equal to clamd's `StreamMaxLength` (gembernodes
  `apps/zeef/clamav.yaml`).
- **Torrent paths are hostile.** Go through `NfsHardlinkSoftwareLibrary.Inside` for every path.
- **One password** (`Auth:Password`), a year-long sliding cookie, a fallback policy closing every
  page, a rate limit on the sign-in page. LAN only: no public route, ever.
- Dutch UI and reasons; English technical names. Test methods are snake_case English sentences.
- **The pages work without JavaScript.** Folding is `<details>` or a checkbox and its label,
  Bezig refreshes with a meta refresh; `wwwroot/js/site.js` only adds confirmations
  (`data-bevestig`) and a busy state (`data-bezig`). Every button posts a form and redirects (PRG).
- **Failures are error messages.** A Qowaiv `Result<T>` with only an Info or Warning message counts
  as valid, so `Result.WithMessages<T>(ValidationMessage.Info(...))` throws.
- **A `DateTime` in a Marten query goes through `StoredTime.Of`**: Marten compares it as
  `timestamp without time zone`, and Npgsql refuses a UTC value there.
- Local PostgreSQL on **5438**, web on **8092**, ClamAV on 3310 (fill in `.env`, then
  `docker compose up -d postgres clamav`, then run the WebApp).

## Working here

```bash
dotnet build Zeef.slnx
```

```bash
dotnet test Zeef.slnx
```

The page specs (`Zeef.test/Web/Pages_specs.cs`) start a PostgreSQL 17 container through
Testcontainers, so Docker must be running.

- Qowaiv.DomainModel aggregates are immutable: continue with `result.Value`, never with the
  instance you called the mutation on.
- Events are frozen by `SoftwareDownloadEvent_schema_guard_specs`: add a new event (and list it in
  `MartenSetup.EventTypes`), never change one.
- Show a mock before building or restyling a page (`mock/`).
- Every phase ends with a written summary added to the top of `NOTES.md`.
