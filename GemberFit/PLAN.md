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
| 2 | Model: cleaning, step-lock, load, coverage, buffer, fatigue, readiness | done (projects#318) |
| 3 | The plan for slice 3 and its mocks | done (projects#319) |
| 3a | Backend: exercise library, planner, plan and events | done (projects#320) |
| 3b | App: Vandaag and the cached plan | done (projects#322) |
| 3c | App: indoor player, stop and the offline queue | done (projects#323) |
| 3c+ | App: the voice explains each exercise; the clock waits for it | done (projects#324) |
| 3d | The plan for slice 3d (how each exercise is done) and its mock | done (projects#325) |
| 3d1 | Backend: the written explanations and the library | done (projects#326) |
| 3d2 | App: the moving figures and the explanations | done (projects#327) |
| 3d3 | App: Oefeningen | done (projects#329) |
| 4 | The plan for slice 4 (outdoors, weather, the week balance) and its mock | done (projects#330) |
| 4a | Backend: the forecast, the week balance and the walk | in review |
| 4b | App: the player in a foreground service | planned |
| 4c | App: the walk on Vandaag and the walk player | planned |
| 5 | Feedback and progression | planned |
| 6 | Voortgang and the daily message | planned |

Each slice is one PR (1b in gembernodes). Work stops after each one for review. Slices 1a–1c
together are the brief's milestone 1; its "Done when" was met on 2026-12-07 (NOTES.md). Slice 2 is
milestone 2, slices 3a–3c are milestone 3, and slices 4–6 are milestones 4–6. Slice 3d isn't in
the brief: the user asked for it on 2026-12-07, to come before slice 4 (D52).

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
    rest days. The exact rule is written and unit-tested in slice 4 (D33).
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
  `Weather__Longitude` (slice 4, D33), `Anthropic__ApiKey` (slice 6). A new 1Password field defaults to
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
  cool-down, session done, and "ik voel me weer goed" after an unwell stop. Changed by D44.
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
- **D33 Slice 3 is indoor only** (2026-12-07, the user's choice). The weather (D7), the week balance
  (D4), `Weather__Latitude` and `Weather__Longitude` (D9) and the outdoor card on Vandaag come in
  slice 4 with the outdoor player, so the app never suggests something it can't play yet. Until then
  the planner offers an indoor session every day readiness allows, or rest. The strength sessions
  per week setting isn't used yet.
- **D34 Sessions are sized in minutes** (2026-12-07, the user's choice). Replaces the brief's target
  session load. With D25's floor an easy indoor session can measure close to zero TRIMP, so a
  baseline of measured session loads would collapse.
  - The session baseline is the median planned length of the last 6 completed sessions.
  - Readiness 70–100 gives 1.15 × the baseline, 40–69 gives 0.9 ×, 25–39 gives 0.6 ×, and under 25
    it's a rest day (the brief's table). Rounded to whole minutes, at least 10 and at most 45.
  - Progress lives in each exercise's target and level (slice 5). The day's load from heart rate,
    sessions included, keeps driving readiness.
  - Completed means played to the end. A stopped or ended session counts in the week's minutes
    (D35) but not in the baseline.
- **D35 After a break the baseline shrinks** (2026-12-07, the user's choice). Settles "Skipped
  weeks".
  - From the 4th day without a completed session, the baseline drops by 5% of its value before the
    break, each day, never below 10 minutes. A week off is about −20%, two weeks about −55%.
  - The brief's ramp guard only caps growth: the planned minutes of a week (Monday to Sunday) stay
    within 110% of the minutes done in the last week that had sessions, plus 10 minutes. When the
    cap is used up, the day is a rest day with the 10-minute option.
  - _Default:_ "the last week that had sessions", not simply last week. After a week off, last week
    would cap the next one at 10 minutes and count the break twice. In the first week there is no
    cap; the 10-minute start (D36) holds it down.
- **D36 The first session is 10 minutes** (2026-12-07, the user's choice). With no completed
  sessions the baseline is 10 minutes. Settles "No session baseline at first start".
- **D37 The plan's readiness** _(default, slice 3)_ uses buffer and fatigue at the end of yesterday,
  the last complete day (D29), with the resting heart rate and sleep of the night that ends today.
  That is the number on Vandaag. An unwell stop caps it (D41).
- **D38 What a session is** _(default, slice 3)_.
  - 2 minutes of warm-up and 2 of cool-down from the cardio ladder, counted in the minutes.
  - In between, one exercise each for push, legs, pull, hinge and core at its current level (D39),
    played in rounds: each exercise once, 30 seconds of rest after each, a minute after a round.
    Calves join from 20 minutes.
  - A set takes 3 seconds a repetition (set per exercise in the library) or its seconds, plus 10 to
    get ready. The first round is always whole. After it the planner adds sets, so the last round
    may be partial, while the length in whole minutes stays within the minutes asked. The length
    shown is the computed one, and the session log records it as planned (D34's baseline).
  - An exercise done on each of the last two days is replaced by its easier version on the third.
    At the bottom of a ladder it stays. This is the brief's "avoiding the same exercise three days
    running".
  - "Lichter maken" is 10 minutes of the easier version of each exercise; at the bottom of a ladder,
    60% of the target. "Makkelijker" in the player does the same for one set. A rest day's "Toch 10
    minuten rustig bewegen" plays the lighter session.
- **D39 The exercise library is seed data in the backend** _(default, slice 3)_.
  - A JSON file in `GemberFit.core`, read at startup, with the brief's seven ladders. Each exercise
    has a stable ID (`push-wall`), a Dutch name and instruction, position, equipment, pattern,
    level, reps or seconds, a range and seconds per repetition. Easier and harder follow from the
    ladder order. The Dutch texts are written in 3a and reviewed there.
  - The library isn't stored in PostgreSQL, because the code owns it. Everything starts at the bottom
    of its ladder and of its range, apart from pull's stand-in for the band (D46). What changes per
    exercise comes from the session logs (D45), not from a stored state; slice 5 adds moving up.
  - The rung a ladder starts at is marked `"start": true` in the JSON, so starting a ladder higher
    is a one-line change.
  - A plan carries the texts of the exercises it uses, so the phone needs no copy of the library.
- **D40 Today's plan** _(default, slice 3)_.
  - One `Plan` document per local day: indoor or rest, the readiness, a headline and reasons, the
    session, the lighter session, and a version that goes up when it changes.
  - It is made after every model run (D31) and after events arrive, until the first session of the
    day is logged; then it stays. So last night's sleep, synced in the morning, still counts.
    `GET /api/plan` returns today's.
  - The headline is a fixed text per readiness band until Claude writes it in slice 6: "Je mag iets
    meer doen" (70–100), "Gewone training" (40–69), "Rustig aan vandaag" (25–39), "Rustdag" (0–24).
  - At most four reasons, fixed texts as well, in this order:
    - an unwell stop (D41), the week cap (D35) and a break (D35), when they change the plan;
    - yesterday's load against the median of the 14 days before: heavier from 1.5 ×, much heavier
      from 2.5 × (the mock's "veel zwaarder"), lighter under 0.5 ×;
    - the resting heart rate against its baseline (D26);
    - last night's sleep;
    - yesterday's band coverage.

    Without last night's resting heart rate or sleep, a grey note says so; without any rows, one
    note says there is no band data yet.

    One that lowers readiness gets the ginger dot, a normal one teal, a data note grey (the Vandaag
    mock).
  - "Lichter maken" and "Rustdag" are choices on the phone. The backend sees them only in a session
    log.
  - The app fetches the plan when Vandaag opens, after every sync (once the model's 30 seconds have
    passed), and with "Opnieuw proberen".
- **D41 An unwell stop means rest until "Ik voel me weer goed"** _(default, slice 3)_. The brief's
  safety rule comes with the stop button, not in slice 5 (replaces D29's "until slice 5").
  - After a "Duizelig, pijn op de borst of onwel" stop, every plan is a rest day without the
    10-minute option, with readiness at most 25. This lasts until the app sends "Ik voel me weer
    goed".
  - The other reasons are stored but change nothing until slice 5, although the stop screen already
    says what they will do.
- **D42 The indoor player runs on screen, with the screen kept on** _(default, slice 3)_.
  - Voice (Android TextToSpeech, nl-NL) and beeps follow the cue mode in Instellingen.
  - A foreground service, so cues go on with the screen off, comes with the outdoor player in slice
    4; the indoor player moves onto it then.
  - A pause button replaces the mock's back arrow, and the phone's back button pauses too.
- **D43 Events and the offline queue** _(default, slice 3)_.
  - Room arrives (D21) for the cached plan and the queue. Settings stay in SharedPreferences.
  - A session puts one `SessionLog` in the queue when it ends. It holds:
    - the plan's date and version, and the variant (proposal, lighter, rest-day option);
    - start, end and planned minutes;
    - how it ended: completed, ended or stopped;
    - per exercise, the planned target and, per set, the exercise played, its target and what was
      done (D45);
    - the stop (reason, second, exercise) when there was one.
  - "Ik voel me weer goed" is a `FeelFine` event.
  - Every event has an ID made on the phone, so a resend overwrites it, as in D17.
    `POST /api/events` takes a batch, and the app removes events only after the 200. It sends them
    after a session, with every sync, and when it opens.
  - Vandaag shows the session as done straight away, before the upload.
- **D44 Mocks per slice** (2026-12-07; changes D12). The slice 3 mocks are
  [mock/training.html](mock/training.html) ([picture](mock/training.png)): the states of Vandaag and
  of the indoor player that the design package doesn't show. Oefeningen moves to slice 5, where
  exercises are paused and re-enabled; its mock comes before that slice. Changed by D50.
- **D45 What you did, not what was asked** (2026-12-07, the user's wish). The user often holds a
  plank for a few seconds where an app asks for half a minute, and wants the app to know that, so
  the next session asks for what works instead of a struggle every time.
  - A session log keeps, per set, what was actually done: the repetitions or the seconds held. In
    the player, − and + next to the number change the repetitions before "Klaar, volgende". "Klaar"
    before a timed exercise reaches 0:00 keeps the seconds held (slice 3c; the mock shows it).
  - The next target follows that. When the best set in the last session stayed under the target,
    the next target is that best set, even below the bottom of the range. When a set reached the
    target, the target stays; going up comes in slice 5.
  - Only sessions of the proposal count; a lighter session or a "Makkelijker" set doesn't lower a
    target. A "Makkelijker" set is one of the rung below, or at the bottom of a ladder one with a
    lower target than planned, so the log tells them apart without a flag.
  - So each exercise's state comes from the session logs, and D39's `ExerciseState` document isn't
    needed. Like the model (D31), the plan is a pure function of the stored data.
- **D46 Only the equipment you have** (2026-12-07, the user's wish). A band, a door anchor, a
  fitness ring and a mat are switched on in Instellingen → Materiaal ([mock](mock/instellingen.html)).
  All are off until switched on. Money is tight, so the band, the anchor and the mat stay off for
  now. The user already has a fitness ring (a flexible ring that is squeezed or pulled apart).
  Furniture (a chair, the counter, a wall, a table) is always there.
  - The profile (`PUT /api/profile`, D30) carries `hasBand`, `hasDoorAnchor`, `hasRing` and
    `hasMat`. A change remakes today's plan, as a new age does.
  - The planner skips a rung whose equipment is off. A ladder starts at its marked rung, or else
    at the nearest rung below it that the user can do, or else the nearest above it. "Makkelijker"
    goes to the nearest such rung down. Every ladder keeps a rung that needs nothing.
  - Rowing needs the band and the anchor. Below it, the pull ladder gained two rungs that stand in
    until then. "Fitnessring uit elkaar trekken" (standing) needs the ring. "Armen heffen op je buik"
    (lying on the bed) needs nothing. With the band and the anchor, the ladder starts at the light band
    row as before. The ring can't be fixed to a door, so it can't stand in for the rows themselves,
    the Pallof press or the good morning.
  - The brief's "never the floor" becomes "the floor only on a mat".
    - With a mat, the moves done lying down move from the bed to the mat (`whereOnMat`): the bridges,
      the dead bug and the arm raise.
    - Two mat rungs join their ladders: push-ups from the knees (push, the top rung) and the bird dog
      (core, between the dead bug and the Pallof press). They sit high, so they matter once slice 5
      moves up a ladder.
  - The app's switches come in 3b. Until then the backend has no equipment, which is the user's case.
- **D47 How an exercise is explained** (2026-12-07, the user's wish: "so I know what to do"). Every
  exercise in the library gets a written explanation in three parts, in Dutch:
  - `setup`, the starting position in one sentence ("Uitgangshouding");
  - `steps`, the movement in 2 to 4 short steps ("Zo doe je het");
  - `watch`, 1 or 2 things to watch ("Let op"), such as a straight back or knees above the feet.
  - No breathing or tempo part: the user left it out, and the figure shows the tempo (D48).
  - The existing `how` stays: the voice reads it out the first time an exercise comes up (3c+).
    Where it no longer matches the steps, it is rewritten to match.
- **D48 A moving line figure per exercise** (2026-12-07, the user's choice of three). A simple side
  view of a person, in lines and a round head, does the movement in a loop
  ([mock](mock/oefeningen.html), [picture](mock/oefeningen.png)).
  - We draw it ourselves, so no copied pictures or videos, and the app needs no download and
    works offline.
  - A figure is a few key poses: where the hip is, the angle of the trunk and head, and where the
    hands and feet are. Elbows and knees follow (two-bone IK), so hands stay on the wall and feet
    on the floor. Between the poses it eases, and the last pose runs back into the first.
  - One loop takes the exercise's `secondsPerRep`. A hold such as the plank stands in its position
    and only breathes, and cardio steps take about a second.
  - Side view by default. The far arm and leg are darker. A movement that goes sideways is drawn
    from the front: the fitness ring, stepping to the side, jumping jacks without the jump.
  - The chair, wall, counter, table, bed, mat and ring are plain shapes. Exercises use ginger, the
    cool-down teal, as in the player.
  - The poses for all 32 exercises are one JSON file in the app (`assets/figures.json`), drawn
    with Compose's Canvas. The format is the mock's script, so the mock page previews it. A test
    checks that every exercise in the library has a figure.
- **D49 Where the explanation shows** (2026-12-07, the user picked all four):
  - **In the player**, during a set, the warm-up and the cool-down: the figure takes the place of
    the `how` text in the stage. A tap on it, or on "Uitleg", opens the explanation as a sheet.
    The sheet doesn't stop the clock; the pause button does.
  - **During a rest**: the rest becomes a narrow bar with the clock. Under it, the next exercise
    shows with its figure, starting position and steps, so you can see what comes while you catch
    your breath.
  - **On Vandaag**: every row of the proposal opens the same explanation, as a screen with back.
  - **In Oefeningen** (D50).
- **D50 Oefeningen, read-only, now** (2026-12-07; changes D44). The tab shows all 32 exercises.
  - They are grouped by ladder (Duwen, Benen, Trekken, Heupen, Romp, Kuiten, Cardio, Afkoelen) and
    ordered from easy to hard.
  - "In je training" marks the rung the planner picks today for that ladder (D45, D46).
  - An exercise whose equipment is off is grey, with what it needs ("Elastiek nodig"). Its
    explanation still opens.
  - A tap opens the explanation, with "Trekken · trede 2 van 6".
  - Pausing and re-enabling exercises stays in slice 5.
- **D51 The library over the API** _(default, slice 3d)_.
  - The plan's exercises carry `setup`, `steps` and `watch`, so the player has them from the
    cached plan.
  - `GET /api/exercises` gives every exercise with its texts, ladder, level and equipment, whether
    it is available with the user's equipment, and whether it is the current rung. The app keeps
    the answer in Room (version 3, migrated from 2), so Oefeningen works offline, and fetches it
    again with the plan.
- **D52 Slice 3d comes before slice 4** (2026-12-07, the user's choice), because the user trains
  indoors now. Slice 4 itself doesn't change.
- **D53 The walk: easy, with brisk stretches** (2026-12-07, the user's choice). The outdoor session
  starts as a walk, not the brief's walk/jog. Jogging comes when slice 5 moves the walk up its
  ladder (walking with brisk stretches → 30 s jog / 2:30 walk → 1:00 / 2:00 → onward).
  - 3 minutes easy, then 2 minutes brisk and 3 easy, repeated. The last easy stretch takes what is
    left over and is at least 3 minutes. 20 minutes: 3 easy, then three times 2 brisk and 3 easy,
    with the last easy stretch 5 minutes.
  - A walk under 11 minutes has no brisk stretch.
  - "Lichter maken" is 10 minutes easy. "Makkelijker" doesn't exist outdoors; "Verder rustig"
    (the brief's "Rest wandelen") turns the brisk stretches still to come into easy ones.
  - No GPS, route or pace (the brief). The band's heart rate and steps count the walk's load
    afterwards, as for every day.
- **D54 A walk's length** (2026-12-07, the user's choice). Walks get their own baseline: the
  median planned length of the last 6 completed walks, 20 minutes until there are any. Readiness
  scales it as for indoor (D34): 1.15, 0.9 or 0.6 ×, whole minutes, at least 10 and at most 60.
  - _Default:_ D35 applies per kind. The week cap compares walk minutes with the walk minutes of the
    last week that had walks, and strength minutes likewise, so 20-minute walks don't use up the
    indoor sessions' cap. The first week of walks has no cap.
  - _Default:_ a break is days without any completed session, indoor or outdoor, and it shrinks both
    baselines.
- **D55 Dry is dry between 08:00 and 20:00** (2026-12-07, the user's choice). The brief's window:
  walking in the dark is fine. A day suits a walk when the forecast has a dry stretch at least as long
  as the walk between 08:00 and 20:00, and not yet over when the plan is made.
  - _Default:_ an hour is dry when it has under 0.1 mm of rain and a rain chance under 40%.
  - _Default:_ no limits on cold or wind.
  - The forecast is Open-Meteo's `knmi_seamless` (D7): hourly rain, rain chance and temperature for
    7 days. On 2026-12-07 every field was filled for all 168 hours. The backend fetches it every
    hour and keeps the latest. Without `Weather__Latitude` and `Weather__Longitude`, or without a
    forecast younger than 6 hours, no day counts as dry: the planner proposes indoor as now.
- **D56 The week balance** (2026-12-07; settles D4 with the user's choice for wet days). The strength
  target (Instellingen, 3 by default) is a minimum. Wet days are strength days, also once the target
  is met, as in slice 3. Dry days are walks, as long as the strength sessions still fit.
  - Each time the plan is made, the planner lays out the rest of the week (today to Sunday):
    1. Wet days are strength.
    2. When the wet days hold fewer strength sessions than are still to do, some dry days become
       strength as well. Of the possible layouts it takes the one with the fewest strength days in a
       row, and of those the one with the walks earliest, because the forecast is surest early.
    3. The other dry days are walks.
  - Today's kind is the first day of that layout. Readiness still makes a day light or rest (D34),
    and the cap still applies (D54).
  - _Default:_ a strength session done this week is any logged indoor session, finished or not.
  - Example, the forecast for De Bilt on 2026-12-07 with nothing done yet: Monday, Tuesday, Friday and
    Saturday are dry, Wednesday, Thursday and Sunday wet. Three wet days hold the three strength
    sessions, so all four dry days are walks. A dry week would get strength on Wednesday, Friday and
    Sunday.
  - The layout changes with the forecast and with what was done. Vandaag shows it as the week
    (D58), with the days still to come marked as expected.
- **D57 Every plan offers both kinds** (_default_, the brief: "the other kind is always offered").
  - An outdoor day shows the weather under the walk: "Droog de hele dag · 6°C" or "Droog van 12:00
    tot 16:00 · 7°C". Under it is "Of binnen: krachttraining" with its minutes.
  - An indoor day shows the walk as "Of naar buiten" with the weather, also when it rains: "Regen de
    hele dag · 9°C" or "Regen vanaf 11:00 · 8°C".
  - The rest day keeps its 10 indoor minutes (D38), and the unwell rest offers nothing (D41).
  - The plan carries both sessions, the lighter version of each, the weather line and the week's
    layout, so the phone can switch without the network.
- **D58 The week on Vandaag** (_default_, mock state 1). A row of seven days under the proposal:
  a done day has a tick, today is outlined, and the days still to come show what the layout expects
  (kracht, buiten) with a drop on wet days. A tap does nothing.
- **D59 The player runs in a foreground service** (_default_; D42 said so for slice 4).
  - Both players, indoor and the walk, so cues go on with the screen off and the phone in a pocket.
    A notification shows the phase and the clock, with "Pauze".
  - Type `mediaPlayback`, because the service plays the cues. Unlike `health` it needs no new
    permission. Android asks once for notifications when the first session starts.
  - A partial wake lock keeps the clock exact with the screen off. Voice and beeps duck other
    audio (music, podcasts) instead of pausing it.
  - The indoor player keeps the screen on as now. The walk lets it go off.
- **D60 The walk player** (mock states 3–6). As the design package's Wandelen/joggen screen, with
  "STEVIG" and "RUSTIG" for "JOGGEN" and "WANDELEN":
  - the stretch ("Stuk 2 van 3"), the phase word, the clock and what comes next;
  - the bar of stretches, and the cue mode buttons, which change the setting in Instellingen;
  - "Pauze", "Verder rustig" and the stop button, with the same stop screen as indoors.
  - Three short beeps before each change; one long beep is brisk, two long are easy. Voice: "Stevig
    wandelen, twee minuten." / "Rustig wandelen, drie minuten." / "Je bent halverwege." / "Nog
    één minuut." / "Klaar. Goed gedaan."
  - The log records each stretch done, "Verder rustig" and when, and a stop, like an indoor log
    (D43), as variant `walk` or `lighterWalk`.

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

### 3. Plan and indoor player

The brief's milestone 3 with D33–D44: this plan with its mocks, then three PRs.

#### 3a. Backend: planner and events

- **`GemberFit.core`**: the exercise library (D39) and the planner as pure functions (D34–D38,
  D40, D41, D45). Unit tests on made-up histories:
  - a first start;
  - breaks of 3, 7 and 14 days;
  - the weekly cap;
  - three days in a row;
  - an unwell stop and "Ik voel me weer goed";
  - a plank held 4 seconds of 20;
  - with and without a band, door anchor and mat (D46).
- **`.application`**:
  - `MakePlan`, run after each model run and after events;
  - `GetPlan` and `SaveEvents`;
  - ports `IPlanStore` and `IEventStore`.
- **`.infrastructure`**: Marten documents `Plan`, `SessionLog` and `FeelFine`.
- **`.Api`**: `GET /api/plan` and `POST /api/events`.
- Checked on a copy of the real data: today's plan.

#### 3b. App: Vandaag

- Room with the cached plan (D43).
- Vandaag as mocked, in all six states. Once connected, the app opens on Vandaag (changes D22).
- Fetching the plan (D40), "Lichter maken" and "Rustdag".
- Instellingen → Materiaal with its four switches, sent with the profile (D46).

#### 3c. App: indoor player and stop

- The player as designed and mocked (D38, D42):
  - warm-up, exercises with reps or time, rest, pause, cool-down, done;
  - "Makkelijker";
  - voice and beeps.
- The stop button and the stop screen (with D15), and the 2-minute cool-down after a stop.
- The event queue and its upload (D43), and "Ik voel me weer goed" (D41).

Done when (the brief's milestone 3) a full indoor session runs in airplane mode and its log syncs
afterwards, and so does a second, stopped session with its reason.

### 3d. How each exercise is done

D47–D52: this plan with its mock ([mock/oefeningen.html](mock/oefeningen.html)), then three PRs.

#### 3d1. Backend: the written explanations and the library

- **`GemberFit.core`**: `setup`, `steps` and `watch` for all 32 exercises in `exercises.json`
  (D47). `ExerciseLibrary_specs` checks that each one has a starting position, 2 to 4 steps and 1
  or 2 things to watch.
- **`.application`**: a `GetExercises` query that uses the planner's rung choice per ladder (D50).
- **`.Api`**: the plan's exercises carry the three texts; `GET /api/exercises` (D51).
- `samples/plan.json` gains the texts, and `samples/exercises.json` is new; both are read by the
  app's `ContractTest`.
- The gembernodes image bump.
- The user reads the 32 texts in the PR: that answers the open question about Dutch texts that
  read wrong.

#### 3d2. App: the moving figures and the explanations

- The figure: drawn with Compose's Canvas from `assets/figures.json`, poses for all 32 (D48). A
  test checks that every id in the backend's `exercises.json` has a figure.
- The explanation as a sheet in the player and as a screen from Vandaag (D49).
- The player: the figure in the stage for a set, the warm-up and the cool-down, and the rest with
  the next exercise.
- Vandaag: the rows of the proposal open the explanation.

#### 3d3. App: Oefeningen

- The library from `GET /api/exercises`, kept in Room version 3 (D51).
- The Oefeningen tab, and the exercise screen with its rung (D50).

Done when every exercise in a session shows its figure and its explanation, in the player and from
Vandaag, and Oefeningen lists all 32 with the phone offline.

### 4. Outdoors, the weather and the week balance

The brief's milestone 4 with D53–D60: this plan with its mock ([mock/buiten.html](mock/buiten.html),
[picture](mock/buiten.png)), then three PRs.

#### 4a. Backend: the forecast, the week balance and the walk

- **`GemberFit.core`**, pure and unit-tested:
  - the dry stretches of a day from a forecast (D55);
  - the week's layout (D56), tested on the De Bilt example, a dry week, a wet week, a week where
    the strength sessions only just fit, and a forecast that is missing or old;
  - the walk's stretches and baseline (D53, D54), and the per-kind cap and the shared break;
  - the plan with both kinds, the weather line and the week (D57, D58).
- **`.application`**: a `FetchForecast` command and the port `IForecastStore`; `MakePlan` reads the
  forecast. A changed forecast remakes the plan, as new data does (D40).
- **`.infrastructure`**: an Open-Meteo client (`AddHttpClient`) and a Marten document `Forecast`
  (the latest only). A hosted service fetches every hour, only when the coordinates are set.
- **`.Api`**: the plan's JSON gains `kind: outdoor`, the walk and the lighter walk, the weather line
  and the week; `POST /api/events` takes walk logs. `samples/plan.json` and `samples/events.json`
  change with it, and the app's `ContractTest` reads them.
- **gembernodes**: the image bump, and two new fields in the `gemberfit-secrets` item,
  `Weather__Latitude` and `Weather__Longitude` (D9), rounded to two decimals (about a kilometre).
- Checked on a copy of the real data: today's plan and the week's layout.

#### 4b. App: the player in a foreground service

- The indoor player moves into a foreground service (D59), with its notification, the wake lock
  and ducking. The notification permission is asked at the first start.
- Checked on the phone: an indoor session's cues come on time with the screen off and music
  playing.

#### 4c. App: the walk on Vandaag and the walk player

- Vandaag as mocked: the walk as proposal or as "Of naar buiten", "Of binnen", the weather line and
  the week (D57, D58). Room keeps the new plan fields; the plan JSON only grows, so no new database
  version unless a column is needed.
- The walk player (D60) on the service from 4b, the stop screen, and the walk log in the queue.

Done when (the brief's milestone 4, with D53's walk): a 20-minute walk runs with the screen off and
music playing, with every cue on time, and its log syncs afterwards.

### 5–6

As in the brief's milestones 5 and 6. Every new screen gets a mock first (D44).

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
- [x] The planner points for slice 3: indoor only (D33), minutes (D34), breaks (D35), the first
      session (D36).
- [ ] Starting levels. Every ladder starts at its easiest exercise (D39), and nothing moves up
      before slice 5. The library is in
      [backend/GemberFit.core/Planning/exercises.json](backend/GemberFit.core/Planning/exercises.json):
      say which ladders should start higher, and which Dutch texts read wrong.
