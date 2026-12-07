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
| 1c | Android app: Instellingen, Health Connect access, backfill, hourly sync | done (projects#314) |
| 2 | Model: cleaning, step-lock, load, coverage, buffer, fatigue, readiness | built, in review |
| 3 | Plan and indoor player | planned |
| 4 | Outdoor player | planned |
| 5 | Feedback and progression | planned |
| 6 | Voortgang and the daily message | planned |

Each slice is one PR (1b in gembernodes). Work stops after each one for review. Slices 1a–1c
together are the brief's milestone 1; its "Done when" was met on 2026-12-07 (NOTES.md). Slices 2–6 are the brief's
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
  Band 11 Active, through Gadgetbridge since 2026-12-07 (D23). minSdk 34 stays, since Health
  Connect is built in from Android 14.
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
- **D23 Gadgetbridge instead of Mi Fitness** (2026-12-07). Mi Fitness 3.60 writes heart rate to
  Health Connect only for workouts on the band, and no resting heart rate or HRV. Gadgetbridge's
  Health Connect export writes the band's all-day heart rate, resting heart rate, sleep with stages
  and steps. Found while checking 1c; the details are in NOTES.md.
  - Gadgetbridge supports the Smart Band 11 Active since release 2026.11.0, as "mostly supported"
    but experimental and not heavily tested.
  - Pairing takes the band's key from Mi Fitness's log (`encryptKey`, 32 hex digits). Mi Fitness
    keeps the pairing but loses its Nearby devices permission. For a firmware update, Mi Fitness
    may connect again for a while. Unpairing there or a factory reset makes the key invalid.
  - The band stays on "smart" heart rate (the user's choice, for battery): every 10–11 minutes at
    rest and asleep, every minute when moving. That is about 220–360 samples a day.
  - Nothing arrives until Gadgetbridge fetches from the band. It fetches on screen unlock with
    Settings → Automations → Auto fetch activity data.
  - Gadgetbridge stamps resting heart rate with the time of each sync. It writes no HRV for Xiaomi
    bands, which the brief already treats as optional. Its first night came out with more deep
    sleep and REM than Mi Fitness's nights, so watch the stages before leaning on them.
- **D24 Heart rate per minute** _(default, slice 2)_. Every live heart-rate sample of every app, kept
  between 35 and 220 bpm and averaged per minute. A minute then counts once across records and
  apps, such as Mi Fitness's old workout over Gadgetbridge's samples. The spike filter is the
  brief's: more than 35 bpm from the median within ±5 minutes. Gaps of up to 15 minutes are filled
  by interpolation, not the brief's 10, because "smart" measures every 10–11 minutes at rest
  (D23). Longer gaps count as no coverage.
- **D25 A load floor at 30% of heart-rate reserve** (2026-12-07, the user's choice). A waking minute
  adds TRIMP only when r ≥ 0.3, which is about 97 bpm with a resting 59 and a maximum of 185. Below
  that it adds nothing. On the real days with the brief's formula:

  | Day | Steps | No floor | Floor at 30% |
  |---|---|---|---|
  | Wed 2 Dec | 5,338 | 169 | 24 |
  | Thu 3 Dec, mostly sitting | 1,461 | 121 | 1 |
  | Fri 4 Dec | 859 | 123 | 1 |
  | Sat 5 Dec, two walks | 5,878 | 167 | 23 |
  | Sun 6 Dec | 7,399 | 126 | 7 |

  A 15-minute session at 115 bpm adds about 10, so training now moves the buffer, and slow
  strolling doesn't count. `Model:LoadFloor` is config. Settles "Sitting outweighs training".
- **D26 Resting heart rate is worked out per night** (2026-12-07, the user's choice). It is the
  lowest 30-minute average of the per-minute heart rate during a sleep session, and it belongs to
  the day the night ends.
  - The first five nights gave 62, 64, 56, 57 and 57. On 2026-12-07 the band said 59.
  - The band's resting-heart-rate records are kept but not used.
  - The brief's HR rest is the 14-day median of these values. Until there is a night, the first
    night's value stands in.
- **D27 Step-lock is tested on a sample day** (2026-12-07, the user's choice). The brief's rule
  stays: at least 90 steps a minute and heart rate within 5 bpm of it for 3 minutes in a row, then
  those minutes count half.
  - The real 5 December has no lock. Its two walks run at about 110 steps a minute, with heart
    rate rising from 70 to 124 and from 83 to 131. Only 2 minutes in a row came within 5 bpm.
  - Milestone 2's check changes accordingly (slice 2 below).
  - The per-day override from Voortgang comes in slice 6.
- **D28 Days, coverage and missing data** _(default, slice 2)_.
  - A day is a local day in `Model:TimeZone`, Europe/Amsterdam. Records keep their offsets, but
    steps come per UTC hour without one, so a single zone keeps steps and heart rate on the same
    clock. A travel day is off by the time difference; fine for v1.
  - Awake means outside every sleep session. A day's sleep is the asleep stages (light, deep, REM,
    sleeping) of the sessions that end on it, or a session's whole length when it has no stages.
  - Coverage is the covered waking minutes divided by 60; low is under 11 hours (brief). Full days
    so far have 14–17 hours.
  - On a low-coverage day, the uncovered waking minutes get their steps times a factor. The factor
    is the TRIMP per step over all fully covered waking hours in the history; hours, not the brief's
    days, because there are few full days yet. `load_source` is `hr+steps`.
  - A day without heart rate is steps times the factor (`steps`). A day without either takes the
    median load of the 14 days before (`estimate`), never zero (brief). The check-in that replaces
    an estimate comes in slice 5.
- **D29 Buffer, fatigue and readiness** _(default, slice 2)_.
  - The model starts at the first day with any data. Steps go back to 2026-10-15, heart rate to
    2026-12-01, so the buffer has warmed up on steps-only days.
  - Buffer and fatigue start at the mean load of the first 7 days. When the buffer is 0, readiness
    is 60. Settles "First start".
  - Readiness is the brief's, without the "unwell" cap until slice 5 brings stop events.
  - The maximum heart rate comes from the app (D30). It is raised to the highest clean heart rate
    held for 2 minutes in a row when that is higher (128 so far).
  - Today is computed too and marked incomplete; the planner (slice 3) works from yesterday.
- **D30 The app sends its profile** _(default, slice 2)_. The backend needs the age that Instellingen
  keeps (D22).
  - The app sends age, the max-HR override and strength sessions per week to `PUT /api/profile`
    when it connects and after a change. The backend keeps them in one document.
  - `GET /api/status` gains the maximum heart rate in use and where it comes from: estimated,
    entered or measured.
  - Instellingen shows that value, which fulfils the mock's "Gaat vanzelf omhoog als je bandje een
    hogere hartslag meet".
- **D31 When the model runs** _(default, slice 2)_. Always a full recompute of all history, never an
  update, so the result depends only on the data.
  - It runs 30 seconds after the last ingest that saved something, after local midnight, and on
    `POST /api/metrics/recompute`. That call answers with the number of days and a fingerprint of
    every row, which is how milestone 2 gets checked.
  - Rows carry `model_version`, which a formula change bumps.
  - The constants are config under `Model:` (brief).
- **D32 No screen in slice 2** (2026-12-07, the user's choice). `GET /api/metrics?from=&to=` gives
  the days, and NOTES.md gets a ready-made command.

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

### 2. Model

The brief's milestone 2 with D23–D32, backend first:

- **`GemberFit.core`**: pure functions, unit-tested on fixed sample days.
  - Heart rate per minute: cleaning, spikes and gaps (D24).
  - The step-lock check (D27) and resting heart rate per night (D26).
  - TRIMP with the floor (D25), coverage and the steps fallback (D28).
  - Buffer, fatigue and readiness (D29).
- **`.application`**: a `RecomputeMetrics` handler over the ports, plus queries for the days and the
  profile.
  - `IHealthDataStore` gains a read of the history.
  - New ports: `IDailyMetricsStore` and `IProfileStore`.
- **`.infrastructure`**: Marten documents `DailyMetrics` (one per local day, the brief's fields) and
  `Profile`.
- **`.Api`**:
  - `PUT /api/profile`, `GET /api/metrics` and `POST /api/metrics/recompute`.
  - The status gains the maximum heart rate (D30).
  - A hosted service runs the model (D31).
- **The app**: sends the profile and shows the maximum heart rate in Instellingen (D30).
- **Tests**: the sample days (one with a step-lock), a recompute twice, the Postgres documents and the
  API.

Done when (the brief's milestone 2, changed by D27):
- recomputing all history twice gives identical `daily_metrics`, the same fingerprint from
  `POST /api/metrics/recompute`;
- the sample day with a lock shows step-lock minutes;
- the real Saturday 5 December counts both walks in full.

### 3–6

As in the brief's milestones 3–6, with D4 in slice 3 and the mocks of D12 before it.

## To settle in slice 3

- **Skipped weeks.** The brief's rules disagree. During a week off, fatigue falls faster than the
  buffer, so readiness rises to "may progress, 1.15×". The session baseline, the median of the last 6
  completed sessions, doesn't shrink with time, although the brief says it does. Only the ramp guard
  shrinks the next session, and after a full week off it drops it to an undefined "small floor".
  Proposal: shrink the baseline with the days since the last completed session (never below the
  10-minute easy session), and keep the ramp guard only as a cap on growth. Moved here from slice 2,
  because the baseline belongs to the planner.
- **No session baseline at first start.** With no completed sessions the baseline is empty.
  Proposal: start with the 10-minute easy session. Buffer and fatigue are seeded in slice 2 (D29).

## Open questions

- [x] Can the Smart Band 11 Active measure heart rate every minute all day, and does Health Connect
      show those readings? The band measures it (Mi Fitness shows six days of it), but Mi Fitness
      3.60 writes heart rate to Health Connect **only for a workout recorded on the band**: 174
      samples for a 3-minute walk, about one a second. It doesn't ask for resting heart rate or
      heart-rate variability at all. Checked on the phone on 2026-12-06. Hence Gadgetbridge (D23).
- [ ] Is Tailscale on the phone set to always-on? Otherwise syncs only happen at home.
- [ ] Is a Dutch text-to-speech voice installed? Instellingen → Signalen shows it, and "Geluid
      testen" plays it.
- [ ] Age, for the maximum heart rate: entered in Instellingen from slice 1c, sent to the backend
      and used from slice 2 (D30).
- [x] The model points for slice 2: all-day heart rate (D23), sitting (D25), first start (D29).
      Skipped weeks moved to slice 3.
