# GemberFit: plan

_To understand this, read this file first, then the build brief
[docs/design/brief.md](docs/design/brief.md) and the screens in
[docs/design/mockups/](docs/design/mockups/). Where this file and the brief disagree, this file
wins: its decisions say what changed and why._

GemberFit is a personal Android app with a backend on gembernodes. Every day it estimates fitness
and fatigue from Health Connect data and suggests a session sized to that. The brief has the full
design: principles, model formulas, exercise ladders, screens and milestones.
[docs/design/](docs/design/) is an unchanged copy of the design package of 2026-12-06 (its README
says `docs/...` where this copy has `docs/design/...`).

## Status

| Slice | What | State |
|---|---|---|
| 0 | This plan, the design package, the Instellingen mock | done (projects#312) |
| 1a | Backend: ingest on Marten, device token, `/healthz`, image workflow | done (projects#313) |
| 1b | gembernodes: database, 1Password item, Caddy name, deployment | done (gembernodes#342) |
| 1c | Android app: Instellingen, Health Connect access, backfill, hourly sync | in review (projects#314) |
| 2 | Model: cleaning, step-lock, load, coverage, buffer, fatigue, readiness | planned |
| 3 | Plan and indoor player | planned |
| 4 | Outdoor player | planned |
| 5 | Feedback and progression | planned |
| 6 | Voortgang and the daily message | planned |

Each slice is one PR (1b in gembernodes). Work stops after each one for review. Slices 1a–1c
together are the brief's milestone 1; its "Done when" is checked after 1c. Slices 2–6 are the brief's
milestones 2–6.

## Decisions

Decisions marked _(default)_ were not asked; say so if you want one changed.

- **D1 LAN and Tailscale only** (2026-12-06). The API answers at
  `https://gemberfit.lan.gemberkoekje.nl` through Caddy (gembernodes
  `infrastructure/lan-proxy/Caddyfile`), like Kasboek: health data gets no Gateway listener or
  HTTPRoute, ever. Away from home the phone reaches it over Tailscale. Without Tailscale, syncs catch
  up at home: Health Connect's change tokens last 30 days, and sessions play from the cached plan.
  Replaces the brief's "Ingress on ingress-nginx" and settles its exposure question.
- **D2 Marten, not EF Core** (2026-12-06). As in Kluskat, Kasboek and DatumPrikker: a document
  store only, no event store, behind Marten-free ports. Marten creates its schema at startup, so
  there are no migrations. The brief's tables become documents:
  - Each Health Connect record is one document keyed by its Health Connect ID. A retried upload
    overwrites it; a deletion marks it deleted (Marten's soft delete: queries leave it out, and a
    later upload of the same ID brings it back). A heart-rate record keeps its samples as an array.
  - Steps per minute: see D13.
  - `daily_metrics`, `plan`, `session_log`, `stop_event`, `checkin`, `exercise` and
    `exercise_state` become one document type each, with the brief's fields.
- **D3 Devices** (2026-12-06): a Samsung Galaxy S24 FE on Android 17 (One UI) and a Xiaomi Smart
  Band 11 Active through Mi Fitness. minSdk 34 stays, since Health Connect is built in from
  Android 14.
  - One UI puts unused apps to sleep, which would stop the hourly sync. Instellingen shows whether
    GemberFit is exempt and opens the setting.
  - Samsung Health may write phone steps to Health Connect as well. Health Connect's app priority
    keeps them from being counted twice in the step totals (D13).
- **D4 Indoor and outdoor balanced over the week, using the forecast** (2026-12-06). Replaces step 1
  ("Kind") of the brief's planner, which picked outdoor whenever there was a dry window, so
  strength sessions would mostly land on rainy days.
  - The target is a number of strength sessions per week (Monday to Sunday), set in Instellingen,
    3 by default.
  - Each morning the planner looks at the forecast for the rest of the week. When the remaining
    strength sessions only just fit in the remaining days, strength goes first. Otherwise outdoor
    takes the dry days, earliest first while dry days are scarce. Example: dry Monday to Wednesday
    and wet from Thursday puts the outdoor sessions early in the week and the strength sessions
    late.
  - The other kind is always offered as the alternative, and readiness still decides light and
    rest days. The exact rule is written and unit-tested in slice 3.
- **D5 No extra backup job.** The nightly `pg_dumpall` (01:00 UTC, gembernodes
  `infrastructure/postgresql-backup/`) includes every database, and the NAS copies offsite every
  night. Replaces the brief's CronJob.
- **D6 Image and deploy as for Kluskat.** `ghcr.io/gemberkoekje/gemberfit:<commit sha>`, built by
  `.github/workflows/gemberfit-build-and-push.yml` (copied from Kluskat's). Deploying is an
  image-bump PR in gembernodes. Settles the brief's registry question.
- **D7 Weather from Open-Meteo** _(default)_: no API key, and it serves the KNMI model. The home
  coordinates are config in the 1Password item, not in Git.
- **D8 The APK is built and signed in Android Studio** _(default)_ and sideloaded. The release
  keystore and its passwords are backed up in 1Password: without them, every update needs an
  uninstall first.
- **D9 One 1Password item, `gemberfit-secrets`**, with these exact field labels:
  `ConnectionStrings__Postgres` and `Auth__DeviceToken` (slice 1b), `Weather__Latitude` and
  `Weather__Longitude` (slice 3), `Anthropic__ApiKey` (slice 6). A new 1Password field defaults to
  the label `text`: rename it, or the pod won't start.
- **D10 Layout: the Kluskat template, without web pages** _(default)_.
  - `GemberFit/backend/`: `GemberFit.core` ← `.application` ← `.infrastructure` ← `.Api`, plus
    `GemberFit.test`. A Minimal API host, one record and one handler per command or query, inline DI
    in `Program.cs`, Qowaiv `Result` for expected failures, warnings are errors, central package
    management and lock files.
  - `GemberFit/android/`: the Kotlin app (Gradle, Jetpack Compose, WorkManager; Room from
    slice 3, D21).
- **D11 Dutch UI, English code**, as in DatumPrikker.
- **D12 Mocks before screens.** Instellingen is mocked in slice 0
  ([mock/instellingen.html](mock/instellingen.html)), because slice 1c needs it. Oefeningen and the
  states the design package doesn't show get mocks before slice 3: rest between sets, warm-up and
  cool-down, session done, and "ik voel me weer goed" after an unwell stop.
- **D13 Steps are re-summed per hour, not stored per record** _(default)_. The per-minute totals
  come from `aggregateGroupByDuration`, which applies Health Connect's app priority but carries no
  record IDs, so the brief's "upsert on the Health Connect ID" can't cover them. When the Changes API
  reports a steps change, the app sums the hours it touches again and uploads them; the backend
  overwrites per minute.
  - In 1a the backend keeps one `StepsHour` document per UTC hour (60 minute totals), replaced as a
    whole.
  - A steps deletion carries only a record ID, which no hour knows. On any steps deletion the app
    sums the last 30 days again (721 whole hours, zeros included, about 100 KB). Settled in 1c
    (D18).
- **D14 The first backfill runs with the app open** _(default)_. Health Connect limits background
  reads more strictly. After that, the hourly sync runs in the background with
  `READ_HEALTH_DATA_IN_BACKGROUND`.
- **D15 "Er doet iets pijn" loses "volgende keer vraag ik waar"** _(default)_. The Te veel mock
  promises a question the brief doesn't have in v1.
- **D16 Local ports** _(default)_: PostgreSQL on **5438**, the API on **8089** (Kluskat uses
  5434/8082, CharacterCreator 5435/8084, DatumPrikker 5436/8086, Klaverjas 5437/8088). 8090 was
  the first pick, but another container on the dev machine holds it.
- **D17 The ingest contract is typed per kind** _(default, slice 1a)_. Replaces the brief's
  `{type, hcId, origin, start, end, zoneOffset, payload}`; the example is
  [backend/samples/ingest.json](backend/samples/ingest.json).
  - Each record has its own fields by `type` (`heartRate`, `restingHeartRate`,
    `heartRateVariability`, `sleep`, `exercise`) instead of a free `payload`.
  - Times are ISO 8601 with the record's own offset, so no separate `zoneOffset`. The phone's
    offset is used when Health Connect has none.
  - One bad part refuses the whole batch: a 400 with every reason, and nothing is saved.
  - Within a batch, upserts go before deletions, and the last copy of an ID wins.
  - The 200 with its counts is the confirmation the app waits for before it stores its change
    tokens. The brief's "highest accepted change position" doesn't apply: change tokens are per
    record type and opaque.
  - Values are never judged at ingest. Cleaning is the model's job in slice 2.
- **D18 Change tokens and the backfill** _(default, slice 1c)_.
  - Two change tokens: one for the five kinds of records, one for steps (D13). Both are taken
    before the backfill starts, so nothing written meanwhile is missed.
  - The backfill goes back from that moment a week at a time, newest week first. It stops after 8
    empty weeks in a row or after 52 weeks. Its place is kept, so closing the app only pauses it.
  - A token is stored only after the backend's 200 (D17). A failed upload is sent again whole at
    the next run; the backend's upserts make that harmless.
  - Changes are reduced first (the last change per ID wins). Uploads carry at most 500 records or
    168 hours each, with the deletions in the last one.
  - An expired records token: a new token first, then the last 30 days are read again. A record
    deleted while the token was expired stays on the backend. An expired steps token, or any steps
    deletion: the last 30 days of hours are summed again.
  - Reads start a day early, so a record across a week boundary is read whichever way Health
    Connect filters interval records.
- **D19 The device token is encrypted with an Android Keystore key** _(default, slice 1c)_.
  AES-GCM, the key never leaves the phone, the ciphertext sits in SharedPreferences. Jetpack's
  security-crypto did this but is deprecated. Backups and device transfers are off, so a new phone
  gets the key from 1Password again.
- **D20 Current versions** _(slice 1c)_: AGP 9.5.3 with its built-in Kotlin, Gradle 9.9.3, Kotlin
  2.5.0, Compose BOM 2026.12.00, Health Connect 1.1.0, WorkManager 2.12.0, OkHttp 5.5.1.
  `compileSdk` 37.2 (Compose 1.13 asks for 37.1 or later), `targetSdk` 37 (Android 17, D3),
  `minSdk` 34. AGP 9.5 needs Android Studio Rabbit 2 (2026.2.2) or newer. The ebi-cs-android
  project was used only for its layout, since it was never tested on a phone.
- **D21 No Room yet** _(default, slice 1c)_. Settings and the sync's place fit in SharedPreferences.
  Room (D10) comes with the cached plan in slice 3.
- **D22 What the Instellingen mock leaves open** _(default, slice 1c)_.
  - The maximum heart rate is 208 − 0.7 × age (the brief), or a value filled in with "Zelf
    invullen". The mock's "Gaat vanzelf omhoog als je bandje een hogere hartslag meet" waits for
    slice 2, which measures it.
  - Strength sessions per week: 0 to 7.
  - While the backfill runs, the Synchroniseren card says how far back it is.
  - The app opens on Instellingen until it is connected. Vandaag, Voortgang and Oefeningen are
    placeholders until their slices.
  - Connecting to another server address sends everything again; a new key for the same address
    doesn't.

## Slices

### 0. This plan

- The design package in [docs/design/](docs/design/).
- This file.
- [mock/instellingen.html](mock/instellingen.html): Instellingen at first start and once connected.

Done when the mock and the decisions are approved.

### 1a. Backend: ingest

- The solution as in D10, Marten, and a `docker-compose.yml` for local PostgreSQL (D16).
- `POST /api/ingest` with a batch of records, hours of steps and deleted IDs (D17): upserts by
  Health Connect ID, marks deletions, and confirms the batch so the app may store its new change
  token. Steps arrive per minute, an hour at a time (D13).
- `GET /api/status`: per record type, the count and the latest time. Instellingen shows it, and it
  is how milestone 1 gets checked.
- Every `/api` call needs the device token as a bearer header, compared in fixed time. `/healthz`
  is anonymous and touches nothing.
- Tests: a retried batch changes nothing, a deletion removes the record from the status, a wrong
  token is refused.
- The image workflow (D6).

### 1b. gembernodes

- The namespace, `apps/gemberfit/` (Deployment with one replica and `Recreate`, Service,
  `OnePasswordItem`), the Caddy entry for `gemberfit.lan.gemberkoekje.nl`, MAP.md and NOTES.md.
- `apps/gemberfit/README.md` with the steps done by hand: the role and database on the shared
  PostgreSQL, as in Kluskat's README, and the 1Password item (D9).

Done when `https://gemberfit.lan.gemberkoekje.nl/healthz` answers at home and over Tailscale.

### 1c. Android app: sync

- The Gradle project, the theme from the mockups (colours, Space Grotesk and Inter bundled).
- Instellingen as mocked. The device token is kept in encrypted storage.
- Health Connect access for the six record types, plus background reads and history.
- The backfill in 7-day chunks with the app open (D14), then a change token per record type.
  WorkManager syncs about every hour; when a token has expired, it reads the last 30 days instead.
- Every record keeps its data origin and zone offset.

Done when (the brief's milestone 1) a week of real heart rate, steps and sleep arrives with no
duplicates after forcing several retries, and a record deleted in Health Connect disappears from the
backend.

### 2–6

As in the brief's milestones 2–6, with D4 in slice 3 and the mocks of D12 before it. Slice 2 starts
with the points below.

## To settle in slice 2, with real data

- **No all-day heart rate** (found while checking 1c, 2026-12-06). Mi Fitness writes heart rate to
  Health Connect only during workouts on the band, and no resting heart rate or HRV (open
  questions). The brief's model leans on what's missing:
  - Daily load (Banister TRIMP) sums all-day heart rate.
  - Its resting value is the 14-day median of resting heart rate.
  - Coverage counts the waking hours with heart rate.
  - Readiness takes points off when resting heart rate is up.

  Steps, sleep and workout heart rate do arrive. To decide before slice 2:
  - Load from workouts only, with readiness from sleep, steps and session feedback. This would
    also settle "Sitting outweighs training" below.
  - Or replace Mi Fitness with Gadgetbridge. Paired with the band on 2026-12-06 and synced through
    GemberFit to the backend:
    - It supports the Smart Band 11 Active since release 2026.11.0, as "mostly supported" but
      experimental and not heavily tested.
    - Pairing needs the band's key from Xiaomi's server, which Mi Fitness logs as `encryptKey` (32
      hex digits; `authKey` is null for this band). Mi Fitness then loses its Nearby devices
      permission so it can't connect. Unpairing in Mi Fitness or a factory reset makes the key
      invalid.
    - All-day heart rate arrives, with the band's history back to 2026-12-01, on the same clock as
      Mi Fitness's workout. A record breaks at local midnight, at gaps over 15 minutes and at
      Gadgetbridge's sync slices.
    - The band stays on "smart" heart rate (the user's choice, for battery): every 10 minutes at
      rest and during sleep, every minute when moving, about 220–360 samples a day. Slice 2 lets a
      sample stand for the minutes up to the next one, at most 15, instead of the brief's
      every-minute setting.
    - Resting heart rate arrives only as today's value, stamped with the time of each Gadgetbridge
      sync: 69 twice on the evening of 2026-12-06, 59 the next morning. Slice 2 takes the last
      value of each day, or works resting heart rate out from the night's heart rate.
    - Sleep arrives with stages, but only for nights Gadgetbridge fetched itself; the nights Mi
      Fitness had already taken stayed with Mi Fitness. The first night (2026-12-07, 00:53–06:47)
      came out as 107 minutes light, 125 deep and 121 REM: more deep and REM than Mi Fitness's
      nights. Watch this before readiness leans on stages.
    - Nothing reaches the backend until Gadgetbridge fetches from the band: by hand, or with
      Settings → Automations → Auto fetch activity data, which fetches on screen unlock.
    - No HRV for Xiaomi bands, which the brief already treats as optional.
    - Still open: whether workouts write a second heart-rate series. Mi Fitness's workout already
      overlaps Gadgetbridge's samples, so slice 2 must count each minute once across records and
      apps.

  Milestone 1's "a week of real heart rate" can only be met for workouts while Mi Fitness is the
  source.

- **Skipped weeks.** The brief's rules disagree. During a week off, fatigue falls faster than the
  buffer, so readiness rises to "may progress, 1.15×". The session baseline, the median of the last 6
  completed sessions, doesn't shrink with time, although the brief says it does. Only the ramp guard
  shrinks the next session, and after a full week off it drops it to an undefined "small floor".
  Proposal: shrink the baseline with the days since the last completed session (never below the
  10-minute easy session), and keep the ramp guard only as a cap on growth.
- **Sitting outweighs training.** The load counts every waking minute above resting heart rate.
  With a resting heart rate of 60 and a maximum around 185, sitting at 72 bpm for 16 hours adds about
  70 TRIMP, while a 15-minute session at 115 bpm adds about 10. Skipping sessions then barely moves
  the buffer. Proposal: a configurable heart-rate floor below which minutes count zero.
- **First start.** With no history the buffer is 0, and readiness divides by it; there is no session
  baseline either. Proposal: seed buffer and fatigue from the backfilled history, and start with the
  10-minute easy session.

## Open questions

- [x] Can the Smart Band 11 Active measure heart rate every minute all day, and does Health Connect
      show those readings? The band measures it (Mi Fitness shows six days of it), but Mi Fitness
      3.60 writes heart rate to Health Connect **only for a workout recorded on the band**: 174
      samples for a 3-minute walk, about one a second. It doesn't ask for resting heart rate or
      heart-rate variability at all. Checked on the phone on 2026-12-06. See "No all-day heart
      rate" below.
- [ ] Is Tailscale on the phone set to always-on? Otherwise syncs only happen at home.
- [ ] Is a Dutch text-to-speech voice installed? Instellingen → Signalen shows it, and "Geluid
      testen" plays it.
- [ ] Age, for the maximum heart rate: entered in Instellingen from slice 1c, used from slice 2.
- [ ] The three model points above, in slice 2.
