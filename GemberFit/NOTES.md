# GemberFit: notes per phase

_To understand this, read [PLAN.md](PLAN.md) first (decisions and slices), then this file for where
the last phase stopped. In the backend, start with `GemberFit.Api/Program.cs`,
`GemberFit.application/Commands/IngestBatchHandler.cs` and
`GemberFit.infrastructure/MartenDb/MartenSetup.cs`. For the model, start with
`GemberFit.core/Model/DailyModel.cs` and `GemberFit.application/Commands/RecomputeMetricsHandler.cs`.
In the app (`android/app/src/main/kotlin/...`), start with `sync/SyncEngine.kt`, `AppGraph.kt`,
`ui/settings/SettingsScreen.kt` and `ui/today/TodayScreen.kt`.
[DEPLOY.md](DEPLOY.md) covers the cluster._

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

## Slice 1b: gembernodes (2026-12-06)

Done in gembernodes#342; that repo's `apps/gemberfit/README.md` and NOTES.md have the details.

- Namespace `gemberfit`, one replica with `Recreate`, the `gemberfit-secrets` OnePasswordItem, a
  ClusterIP Service, and the Caddy name `gemberfit.lan.gemberkoekje.nl` (LAN and Tailscale only,
  D1).
- The first image was `7af5c0ed`, the merge of slice 1a.
- Checked: `/healthz` answers at home and over Tailscale; `/api/status` refuses a call without the
  token and gives zero counts with it; Marten created its tables owned by the `gemberfit` role.

## Slice 1c: Android app (2026-12-06)

The app in `android/` reads the six kinds of data from Health Connect and keeps the backend up to
date: first the history (the backfill, with the app open), then every hour in the background.
Instellingen is the only real screen; the other three tabs are placeholders.

- **Instellingen** follows [mock/instellingen.html](mock/instellingen.html): Verbinding until
  connected (Verbinden checks the address and key with `GET /api/status`), then Synchroniseren,
  Health Connect, Over jou, Trainingen, Signalen and Telefoon.
- **The sync** (`sync/SyncEngine.kt`, D18): change tokens first, then the backfill week by week,
  then changes. Tokens move only after the backend's 200.
- **The hourly run** is a WorkManager job (`sync/SyncWorker.kt`) with a network constraint. While
  the app is open it also syncs on start, after Verbinden or access given, and every 15 minutes.
- **The device token** is encrypted with an Android Keystore key (D19).

### Building and installing

Android Studio Rabbit 2 (2026.2.2) or newer opens `GemberFit/android` (AGP 9.5.3 needs it, D20).
From the command line, with Android Studio's own JDK, from `GemberFit/android`:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"
```

```powershell
.\gradlew.bat test assembleDebug
```

The update to Rabbit 2 installed Android Studio in `Android Studio1` and left a partial `jbr` in the
old `Android Studio` folder ("could not open `...\jbr\lib\jvm.cfg`"). Use the `jbr` of the folder
that has `jbr\lib\jvm.cfg`.

The first build downloads Gradle 9.9.3 and installs the SDK platforms 37.0 and 37.2 by itself. It
needs `local.properties` with `sdk.dir`; Android Studio writes it, or by hand:
`sdk.dir=C\:\\Users\\<you>\\AppData\\Local\\Android\\Sdk`.

To install, turn on USB debugging on the phone (Settings › About phone › Software information, tap
Build number seven times, then Developer options › USB debugging) and connect it:

```powershell
.\gradlew.bat installDebug
```

Then in the app:

1. **Apparaatsleutel:** the `Auth__DeviceToken` field of the `gemberfit-secrets` item in 1Password
   (copy it in the 1Password app on the phone). Keep the server address. Tap Verbinden.
2. **Toegang geven:** allow everything, including "Lezen op de achtergrond" and "Gegevens ouder
   dan 30 dagen".
3. **Nooit laten slapen:** allow, so One UI doesn't put the app to sleep (D3).
4. Leave the app open while the Synchroniseren card says "Eerdere gegevens ophalen". Closing it only
   pauses the backfill.

### Release builds (D8)

A debug build is fine for trying it out. A release build needs a keystore, made once:

```powershell
& "C:\Program Files\Android\Android Studio\jbr\bin\keytool.exe" -genkeypair -v -keystore gemberfit-release.jks -alias gemberfit -keyalg RSA -keysize 4096 -validity 36500
```

Put it in `GemberFit/android` (git-ignored, as is `*.jks`) with a `keystore.properties` next to it:

```properties
storeFile=gemberfit-release.jks
storePassword=<the store password>
keyAlias=gemberfit
keyPassword=<the key password>
```

Back both up in a 1Password item `gemberfit-release-keystore`: the `.jks` as an attached file and
the fields `storePassword`, `keyAlias` and `keyPassword`. The cluster never uses this item. Then
`.\gradlew.bat assembleRelease` writes `app/build/outputs/apk/release/app-release.apk`. Going from a
debug build to a release build needs one uninstall, since the signatures differ: the key and the
Health Connect access have to be given again, and the backfill runs again (harmless).

### Checking milestone 1

The brief's "Done when", with the backend's status as the measure:

```powershell
curl.exe -s https://gemberfit.lan.gemberkoekje.nl/api/status -H "Authorization: Bearer <Auth__DeviceToken>"
```

- **A week of data:** `heartRate`, `steps` and `sleep` have counts, and the card shows "Gegevens
  vanaf" a week or more back.
- **No duplicates after retries:** make the app send everything again and compare the backend
  before and after. How it was done on 2026-12-07:
  - Fingerprint the backend: one line per document, its id and
    `md5((data - 'ReceivedOn')::text)` for `mt_doc_healthrecord` (with `mt_deleted`), and
    `md5((data->'Minutes')::text)` for `mt_doc_stepshour`, through
    `kubectl exec -i -n postgresql postgres-1 -c postgres -- psql -U postgres -d gemberfit`.
  - Clear the sync position without touching the connection: `adb shell am force-stop
    nl.gemberkoekje.gemberfit`, then run a small script with `adb shell run-as
    nl.gemberkoekje.gemberfit sh <script>` that deletes the keys `Settings.resetSync()` removes from
    `shared_prefs/gemberfit.xml` (a `sed -i '/name="<key>"/d'` per key). Then open the app.
  - For a failed sync: `adb shell svc wifi disable` and `svc data disable` before opening the app,
    `enable` afterwards. Fingerprint again: only the hour in progress may differ.
- **A deletion arrives:** delete one entry in Health Connect (Data and access › a kind › an entry ›
  delete), tap "Nu synchroniseren": that kind's count drops by one.

### Decisions made in this slice

All are in PLAN.md: **D18** change tokens and the backfill, **D19** the Keystore, **D20** versions,
**D21** no Room yet, **D22** what the mock left open. D13's 30-day re-sum on a steps deletion is
settled.

### Gotchas

- **Compose 1.13 needs `compileSdk` 37.1 or later.** With plain `release(37)` the build stops in
  `checkDebugAarMetadata`; the build file asks for `minorApiLevel = 2`.
- **AGP 9 has Kotlin built in:** no `org.jetbrains.kotlin.android` plugin, only the Compose and
  serialization compiler plugins.
- **Use Android Studio's JDK** (21 before Rabbit 2, 25 since; both build). The system Java (26) is
  newer than this Gradle supports.
- **The old `BasicTextField(value, onValueChange)` is deprecated** in Compose 1.13; the inputs use
  `TextFieldState`, and the key `BasicSecureTextField`.
- **The backend's status gives `0001-01-01` as "latest" for an empty kind:** the app goes by
  `count`, never by that date.
- **Health Connect's steps aggregate goes per day** (1,440 one-minute buckets a call); the backfill
  asks seven times a week.
- **Unit tests run on the JVM** (`isReturnDefaultValues`). Health Connect's record classes work
  there, so the mapping is tested; the Keystore, WorkManager and the screens are not.
- **The unit tests read `../../backend/samples/ingest.json`**: the contract test fails if the app
  and the backend drift apart.
- **Samsung's speech engine is private to Samsung apps.** The log says "not allowed to bind to
  private engine", and Android falls back to Google's engine. That is fine, not a bug.
- **adb reads the app's state** in a debug build without the key:
  `adb shell run-as nl.gemberkoekje.gemberfit cat shared_prefs/gemberfit.xml` (the device token is in
  `gemberfit-vault.xml`, encrypted). Take screenshots with `adb shell screencap -p /sdcard/x.png`
  and `adb pull`: PowerShell's `>` breaks binary output.
- **Pinging the server from the phone fails even when the API answers**, so `ping` is no test of
  reachability; the app's own sync is.
- **Pass anything with quotes or `|` to `adb shell` as a script file**, pushed to `/data/local/tmp`.
  PowerShell 5.1 mangles such arguments.

### Checked on the phone (2026-12-06)

On the Galaxy S24 FE (SM-S721B, Android 17):

- The backfill reached back to 15 October and stopped after 8 empty weeks. It brought in 321 hours
  of steps, 4 nights of sleep (Mi Fitness), an exercise (Samsung Health) and one heart-rate record.
- The change sync works. A 3-minute workout on the band arrived as an exercise plus a heart-rate
  record with 174 samples, a second after "Nu synchroniseren".
- **Mi Fitness writes heart rate only for workouts, and no resting heart rate or HRV.** Hence
  Gadgetbridge (PLAN.md D23).

### Checked on the phone (2026-12-07): milestone 1 done

- **Gadgetbridge replaced Mi Fitness** on the band (PLAN.md D23). What it delivered:
  - **Heart rate:** all-day, with the band's history back to 2026-12-01. It runs on the same clock
    as Mi Fitness's workout, so it isn't shifted by the time zone.
  - **Its records:** a heart-rate record breaks at local midnight, at gaps over 15 minutes and at
    Gadgetbridge's sync slices.
  - **Resting heart rate:** one record per Gadgetbridge sync, holding that day's value: 69 twice on
    the evening of 2026-12-06, 59 the next morning.
  - **Sleep:** with stages, but only for nights Gadgetbridge fetched itself. The nights Mi Fitness
    had already taken stay with Mi Fitness. The first night (2026-12-07, 00:53–06:47) came out as
    107 minutes light, 125 deep and 121 REM.
  - **Still unknown:** whether a workout recorded through Gadgetbridge writes a second heart-rate
    series. Per-minute averaging (PLAN.md D24) counts each minute once either way.
- **A week of data:** the user accepted the five days from 2026-12-01 as the week. Heart rate,
  steps and sleep all arrived; one night is missing because the band was off.
- **A deletion arrives:** Mi Fitness's workout heart rate (174 samples), deleted in Health Connect,
  was soft-deleted in the backend at the next sync.
- **No duplicates after retries:** three full resends of the backfill, done as described above:
  - a plain resend (16 seconds, back to mid-August, then 8 empty weeks);
  - a resend with Wi-Fi and mobile data cut after the second week;
  - a resend with the network off from the start.

  Before and after, the backend held the same 26 records and 371 step hours, with identical
  content. The deleted record stayed deleted. Only the step hour in progress changed. With the
  network off, the app showed "unreachable" within 3 seconds and kept its place. Reopened online,
  it finished in 10 seconds.
- **A cut in the middle of a request doesn't fail fast.** The upload waits up to the 60-second read
  timeout. A 25-second Wi-Fi gap didn't fail at all: the open connection carried on afterwards.

### File map

`android/` (Gradle: `settings.gradle.kts`, `gradle/libs.versions.toml`, `app/build.gradle.kts`):

- `app/src/main/kotlin/nl/gemberkoekje/gemberfit/`:
  - `GemberFitApp`, `AppGraph` (the long-lived objects; runs while open), `MainActivity`,
    `PrivacyActivity` (Health Connect's "why" link).
  - `api/`: `Dto` (the JSON contract), `GemberFitApi` (OkHttp; `ApiResult`).
  - `health/`: `HealthSource` (what the sync needs, and `collapse`), `HealthConnectSource` (the
    mapping, origin and offsets), `HealthAccess` (permissions).
  - `sync/`: `SyncEngine`, `SyncState`, `StepHours`, `SyncWorker` (+ `SyncScheduler`).
  - `settings/`: `Settings` (SharedPreferences, also the `SyncState`), `DeviceTokenVault`.
  - `profile/MaxHeartRate`, `sound/SoundCheck` (Dutch voice and beeps).
  - `ui/`: `theme/Theme` (colours, Space Grotesk and Inter), `Components` (the mock's building
    blocks), `AppScreen` (tabs), `settings/` (`SettingsScreen`, `SettingsViewModel`, `SyncTexts`).
- `app/src/main/res/`: `font/` (both variable fonts; licences in `assets/licenses/`), the launcher
  icon, `xml/data_extraction_rules.xml`.
- `app/src/test/kotlin/...`: 57 tests: the sync with fakes, steps hours, collapse, the mapping,
  the API over MockWebServer, the contract, times, texts, the maximum heart rate.

### Next

- **Slice 2:** the model, as planned in PLAN.md (D23–D32 and "2. Model"). Enter your age in
  Instellingen first: the maximum heart rate comes from it.

## Slice 2: the model (2026-12-07)

The backend turns the stored health data into one row per local day (PLAN.md D23–D32). Each row
holds load, buffer, fatigue, form, readiness, coverage, steps, step-lock minutes, sleep, resting
heart rate and the maximum heart rate used. The app sends its profile and shows the maximum heart
rate the backend uses. There is still no screen for the days (D32).

- **`PUT /api/profile`** takes `{"age":40,"maxHeartRateOverride":0,"strengthPerWeek":2}` and answers
  with the stored profile. 0 means "not filled in". Out of range is a 400: age 10–100, maximum
  120–230, strength 0–7. A changed profile asks for a run.
- **`GET /api/metrics?from=2026-12-01&to=2026-12-07`** gives `{"days":[…]}`, one row per local day.
  Either end may be left out. Today's row has `"complete": false`.
- **`POST /api/metrics/recompute`** runs the model over all history now. It answers with the number
  of days, the first and last day, a fingerprint (SHA-256 over every row), the model version and the
  maximum heart rate.
- **`GET /api/status`** gains `"maxHeartRate":{"value":180,"source":"estimated"}`. The source is
  `default`, `estimated`, `entered` or `measured`.
- **When it runs:** 30 seconds after the last ingest that stored anything or a changed profile, and
  every night at 00:01 local time. A failed run is logged as an error; the API carries on.
- **Settings:** every number of the model is a `Model:*` key in `appsettings.json`, with the same
  defaults in `ModelSettings`. Nothing there is secret. An unknown `Model:TimeZone` stops the API at
  startup.
- **JSON names:** `loadSource` is `heartRate`, `heartRateAndSteps`, `steps` or `estimate`. These
  are D28's `hr`, `hr+steps`, `steps` and `estimate`.

### Running it locally

Start PostgreSQL and the API and send the sample, as in slice 1a. Then, in a second PowerShell
window, from `GemberFit/backend`:

```powershell
curl.exe -X POST http://localhost:8089/api/metrics/recompute -H "Authorization: Bearer dev-token-only-for-local-runs-0123456789"
```

```powershell
curl.exe "http://localhost:8089/api/metrics?from=2026-12-01" -H "Authorization: Bearer dev-token-only-for-local-runs-0123456789"
```

A profile, sent with `Invoke-RestMethod` because PowerShell 5.1 mangles quotes passed to
`curl.exe`:

```powershell
Invoke-RestMethod -Method Put http://localhost:8089/api/profile -Headers @{ Authorization = "Bearer dev-token-only-for-local-runs-0123456789" } -ContentType "application/json" -Body '{"age":40,"maxHeartRateOverride":0,"strengthPerWeek":2}'
```

```powershell
curl.exe http://localhost:8089/api/status -H "Authorization: Bearer dev-token-only-for-local-runs-0123456789"
```

The days as a table:

```powershell
(Invoke-RestMethod "http://localhost:8089/api/metrics?from=2026-12-01" -Headers @{ Authorization = "Bearer dev-token-only-for-local-runs-0123456789" }).days | Format-Table date, load, loadSource, buffer, fatigue, readiness, coverageHours, steps, stepLockMinutes, sleepMinutes, restingHeartRate
```

### On the cluster, after deploy

No new 1Password fields or secrets. The model settings come from `appsettings.json` inside the
image. Marten creates the two new tables, `mt_doc_daily_metrics` and `mt_doc_profile`, on first
use.

1. Merge the PR, then bump the image tag in gembernodes (DEPLOY.md, "Every deploy").
2. Build and install the new app as in slice 1c ("Building and installing"), and open it. It sends
   the profile while it is open. Enter your age in Instellingen if it is empty.
3. Within a minute, the pod log shows a run:

   ```powershell
   kubectl -n gemberfit logs deploy/gemberfit | Select-String "Recomputed|Profile changed"
   ```

4. Check by hand, with the `Auth__DeviceToken` field of the `gemberfit-secrets` item in 1Password
   in place of `<Auth__DeviceToken>`:

   ```powershell
   curl.exe -s -X POST https://gemberfit.lan.gemberkoekje.nl/api/metrics/recompute -H "Authorization: Bearer <Auth__DeviceToken>"
   ```

   ```powershell
   curl.exe -s "https://gemberfit.lan.gemberkoekje.nl/api/metrics?from=2026-12-01" -H "Authorization: Bearer <Auth__DeviceToken>"
   ```

   A second recompute gives the same fingerprint, unless new data arrived in between.

### Checked on a copy of the real data (2026-12-07)

The cluster database, restored into a local `postgres:17` and run with this build:

- **54 days**, 2026-10-15 to 2026-12-07. 47 are `steps` (before the band's all-day heart rate), 5
  are `heartRate`, 2 are `heartRateAndSteps` (1 December with 4.65 hours of coverage, and today).
- **Recomputing is stable.** Four runs gave the same fingerprint
  (`fcd513b984b3f95b72349eedc9717485902e956ac3788bd1dfa94de4e72c15fa`). The stored rows were
  identical too (same md5 over all `mt_doc_daily_metrics` data).
- **Saturday 5 December counts both walks in full:** 0 step-lock minutes, load 18.07 from heart
  rate, 15.2 hours of coverage, 5,878 steps, readiness 80. No day in the history has a step-lock.
- **Resting heart rate per night:** 62.5, 64, 56.3 and 57.3 for 2–5 December, and 56.9 on 7
  December. No night ends on 6 December. The baseline on 7 December is 59.9.
- **Maximum heart rate:** 185 (`default`), because the profile on the cluster has no age yet. Nothing
  measured is higher.
- **Loads are lower than D25's table** (18 instead of 23 on 5 December). The table used the band's
  resting 59; the model uses the night baseline, 62.5 on 5 December, so fewer minutes clear r ≥ 0.3.
  Quiet days (3 and 4 December) come out at 0.
- **Readiness sits at 100 through the steps-only weeks.** The loads there are under 1, so the buffer
  stays well above fatigue. It drops to 75–80 after the walks of 5 and 6 December.
- The runtime image `mcr.microsoft.com/dotnet/aspnet:10.0` has `/usr/share/zoneinfo/Europe/Amsterdam`.

### Tests

136 backend specs (Postgres included) and 63 app tests, all green; the app's lint finds nothing.
The "done when" checks are specs too:
`Model/DailyModel_specs.the_sample_day_with_a_lock_shows_step_lock_minutes`,
`the_real_saturday_counts_both_walks_in_full` (5 December rebuilt from the samples D27 describes),
`Commands/RecomputeMetrics_specs` and `Web/Api_specs` (recompute twice over HTTP).

### Decisions made in this slice

Beyond D23–D32:

- **The spike filter's median includes the minute itself.** Without it, the median of a sparse
  window is its neighbours alone: a lone reading 35 bpm above a walk's start is then dropped, which
  threw away real samples on 5 December.
- **The resting baseline is the median of the nights before the day** (the 14 days before it), not
  including the day's own night. Then the latest earlier night, then the first night, then 60. A day
  is not compared with itself.
- **No sleep penalty without a sleep session.** A missing night (band off) is not a short night.
- **No age:** the maximum heart rate is 185 with source `default`, so the model runs before
  Instellingen is filled in.
- **The steps factor falls back to 0.003 TRIMP per step** (`Model:DefaultStepsFactor`) while there
  is no fully covered waking hour.
- **One maximum heart rate for all days.** A higher measured maximum raises it for the whole
  history, which keeps the run a pure function of the data (D31).
- **The status's maximum heart rate** combines the stored profile with the measured value of the
  last run, so it is right before the first run too.
- **`RecomputeMetrics` carries a reason** ("on request", "after new data", "after midnight") that
  the log line names.
- **The app sends the profile** 2 seconds after the last change, while the app is open and at the
  start of every sync, but only when it differs from the last one the backend accepted. A failed
  send is retried that way.

### Gotchas

- **C# 14 binds `array.Contains` to a span overload**, which Marten's LINQ can't translate. Use
  Marten's `IsOneOf` in queries.
- **Sonar S4457:** an `async` method with argument checks fails the build. Check in a plain method
  and `await` in a private one, or leave the check out where binding guarantees the value.
- **Sonar S2094:** an empty record fails the build; `RecomputeMetrics` got its `Reason`.
- **CA2213:** the hosted service may not hold an undisposed `IDisposable`. `ModelTrigger` uses a
  `Channel`, so it has nothing to dispose.
- **`Clock.SetTimeForCurrentContext` must wrap the `await`**, as in `RecomputeMetrics_specs`.
  Returning the task out of the `using` block resets the clock before the handler reads it.
- **Python's `write_text` writes CRLF on Windows.** Check `git ls-files --eol` after scripted edits.
- **Readiness per row uses the night that ends on that day.** Slice 3 decides which day the planner
  reads (D29 says yesterday).
- Log lines show dates in the server's culture (`12/07/2026` in the container).

### File map

`backend/`:

- `GemberFit.core/Model/`: the model as pure functions.
  - `DailyModel` (the day loop; `Version`), `DayMeter` (coverage, load and the steps factor per
    day), `Readiness`, `MetricsFingerprint`.
  - `HeartRateSeries` (per minute, spikes, gaps), `StepCounts`, `StepLock`, `SleepDays`,
    `RestingHeartRates`, `Trimp`, `MaxHeartRate` (+ `MaxHeartRateSource`), `Minutes`, `Stats`.
  - `ModelSettings` (every `Model:` key), `Profile`, `HealthHistory`, `DailyMetrics` (the row),
    `LoadSource`.
- `GemberFit.application/`:
  - `Commands/RecomputeMetrics` and `SaveProfile` with their handlers; `IngestBatchHandler` now
    asks for a run.
  - `Queries/GetMetrics`; `GetSyncStatusHandler` adds the maximum heart rate.
  - `Ports/IDailyMetricsStore`, `IProfileStore`, `IModelTrigger`; `IHealthDataStore.HistoryAsync`.
  - `ReadModels/MetricsPage`, `RecomputeReceipt`.
- `GemberFit.infrastructure/`: `Adapters/MartenDailyMetricsStore` (replaces all rows in one
  session), `MartenProfileStore`, `MartenDb/ProfileDocument`; `MartenHealthDataStore.HistoryAsync`.
- `GemberFit.Api/`:
  - `Model/`: `ModelConfiguration` (reads `Model:*`), `ModelSchedule`, `ModelTrigger`, `ModelRunner`
    (the hosted service).
  - `Endpoints/`: `ProfileEndpoint`, `MetricsEndpoint`, `RecomputeEndpoint`.
- `GemberFit.test/`: `Model/` (one spec class per part), `Commands/`, `Queries/ModelQueries_specs`,
  `Postgres/MartenModelStores_specs`, more `Web/Api_specs`; `TestHelpers/ModelFixtures` builds the
  sample days.

`android/app/src/main/kotlin/nl/gemberkoekje/gemberfit/`:

- `api/Dto` (`MaxHeartRateDto`, `ProfileDto`), `api/GemberFitApi.putProfile`.
- `AppGraph` (`pushProfile`, `profileChanged`), `settings/Settings` (`profile`, `sentProfile`).
- `profile/MaxHeartRate.shown` and `ui/settings/SettingsScreen` (the text under the maximum heart
  rate).

### Next

- Review this PR. After the merge: the image bump in gembernodes, then the cluster steps above.
- **Slice 3:** the plan and the indoor player. First settle "To settle in slice 3" in PLAN.md, then
  the mocks (D12).

### Deployed (2026-12-07)

projects#318 and gembernodes#345 were merged. The app sent the profile (age 40, 3 strength sessions
a week), and the backend recomputed with a maximum heart rate of 180 (`estimated`). The loads rose
with it, for example 21.3 on 5 December instead of 18.1. Readiness stayed between 76 and 81 over the
last three days.

## Slice 3 planned (2026-12-07)

_To understand this, read PLAN.md D33–D44 and "3. Plan and indoor player", then open
[mock/training.html](mock/training.html) (or [mock/training.png](mock/training.png)). The design
package's `Main`, `IndoorSession` and `TooMuch` mockups stay the reference for what they show._

- **The user chose:**
  - slice 3 is indoor only, so the weather and the week balance move to slice 4 (D33);
  - sessions are sized in minutes, not TRIMP (D34);
  - the baseline shrinks 5% a day from the 4th day off (D35);
  - the first session is 10 minutes (D36).
- **Defaults to look at:**
  - The weekly cap compares with the last week that had sessions (D35).
  - An unwell stop already locks the plan to rest in slice 3 (D41). The other stop reasons wait
    for slice 5, although the stop screen already promises their effect.
  - The indoor player keeps the screen on; the foreground service comes in slice 4 (D42).
  - Every ladder starts at its easiest exercise (D39, open question).
- **Mocks** (D44): six states of Vandaag and six of the player. Oefeningen moved to slice 5.
- **The picture** is rendered with headless Edge, from `GemberFit/`:

  ```powershell
  & "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless=new --hide-scrollbars --window-size=3100,2080 --screenshot="$PWD\mock\training.png" "file:///$($PWD -replace '\\','/')/mock/training.html"
  ```

### Next

- Review the plan and the mocks. After the merge: **slice 3a**, the backend planner and events.

## Slice 3a: planner and events (2026-12-07)

_To understand this, read PLAN.md D33–D45, then `backend/GemberFit.core/Planning/Planner.cs` and
the parts it calls (`PlanDay`, `SessionSize`, `Targets`, `SessionBuilder`, `PlanReasons`). Then read
`Planning/Planner_specs.cs`, which walks through every rule on a made-up history._

### What it does

- **The exercise library** (D39) is `GemberFit.core/Planning/exercises.json`, embedded in the
  assembly. It holds the brief's seven ladders (push 4, legs 5, hinge 4, pull 4, core 4, calves 3,
  cardio 3) and a cool-down. Every exercise has Dutch texts, a range, seconds per repetition, a
  position and equipment. `ExerciseLibrary` reads it and checks the rules. A broken file fails the
  specs and the API's start.
- **The planner** (`Planner.Make`) is a pure function. Its inputs are the model's rows, every
  session log, every "Ik voel me weer goed", today's stored plan, the library and the settings.
  - Readiness follows D37 and is capped at 25 after an unwell stop (D41).
  - The minutes follow D34–D36: the median of the last 6 completed proposals, shrunk after a break,
    times the band's factor, within the week cap.
  - The session follows D38, with targets from the logs (D45).
  - The plan has a headline and up to four reasons (D40).
  - The version goes up only when the content changes. After the day's first session the plan stays
    as it was and is marked `done`.
- **`GET /api/plan`** returns today's plan, and makes it first when there is none yet.
- **`POST /api/events`** takes session logs and feel-fine events (`samples/events.json`).
  - Each event is stored by the phone's id, so a resend changes nothing. One bad event refuses the
    whole batch, and a batch holds at most 500.
  - Today's plan is then made again. The receipt carries its version.
- **The plan is also made again** after every model run (after new data, after midnight) and after
  `POST /api/metrics/recompute`.
- **Settings:** every number is a `Plan:*` key in `appsettings.json`, with the same defaults in
  `PlanSettings`. Nothing there is secret.

### The plan's JSON

The app's Vandaag (3b) and player (3c) read this. Enums are camelCase text.

- `kind` is `indoor` or `rest`. Next to it are `readiness`, `headline`, `reasons` (each with a
  `tone` of `lowers`, `normal` or `note`, and a `text`), `targetMinutes`, `unwell`, `done` and
  `version`.
- `session` is the proposal, and `lighter` is "Lichter maken", which a rest day's 10-minute option
  plays too.
  - A rest day has an empty `session`. After an unwell stop `lighter` is empty as well.
  - Each holds `minutes`, `seconds`, `rounds`, `warmUp`, `coolDown`, `items` and `steps`.
- Each item holds the `exercise` (`id`, `name`, `how`, `where`, `metric`, `target`, `perSide`,
  `secondsPerRep`) and its `easier` version for "Makkelijker", plus `sets`.
- `steps` is the player's script, in order: `warmUp`, `set`, `rest` and `coolDown`. Each step has
  its `seconds`, and a set also has `exerciseId`, `round` and `set`.

### Running it locally

From `GemberFit/backend`, start PostgreSQL and the API as in slice 1a:

```powershell
docker compose up -d postgres
```

```powershell
dotnet run --project GemberFit.Api
```

In a second PowerShell window, from `GemberFit/backend`, get today's plan:

```powershell
Invoke-RestMethod http://localhost:8089/api/plan -Headers @{ Authorization = "Bearer dev-token-only-for-local-runs-0123456789" } | ConvertTo-Json -Depth 8
```

Send the sample events (a completed session, a stopped one and a feel-fine). A second send answers
the same:

```powershell
Invoke-RestMethod -Method Post http://localhost:8089/api/events -Headers @{ Authorization = "Bearer dev-token-only-for-local-runs-0123456789" } -ContentType "application/json" -Body (Get-Content -Raw samples\events.json)
```

The plan as a list:

```powershell
(Invoke-RestMethod http://localhost:8089/api/plan -Headers @{ Authorization = "Bearer dev-token-only-for-local-runs-0123456789" }).session.items | ForEach-Object { "{0} {1} x{2}" -f $_.exercise.name, $_.exercise.target, $_.sets }
```

### On the cluster, after deploy

**No new 1Password fields or secrets.** The planner's settings come from `appsettings.json` inside
the image. Marten creates three new tables on first use: `mt_doc_plan`, `mt_doc_session_log` and
`mt_doc_feel_fine`.

1. Merge the PR, then bump the image tag in gembernodes (DEPLOY.md, "Every deploy").
2. After the pod restarts, the next model run makes today's plan. That is 30 seconds after the next
   sync, or at 00:01. The log shows it:

   ```powershell
   kubectl -n gemberfit logs deploy/gemberfit | Select-String "Plan "
   ```

3. Check by hand. Put the `Auth__DeviceToken` field of the `gemberfit-secrets` item in 1Password
   in place of `<Auth__DeviceToken>`:

   ```powershell
   curl.exe -s https://gemberfit.lan.gemberkoekje.nl/api/plan -H "Authorization: Bearer <Auth__DeviceToken>"
   ```

   **Don't send `samples/events.json` to the cluster.** Its sessions would count as real ones:
   they would freeze today's plan and set targets.

### Checked on a copy of the real data (2026-12-07)

The cluster database was restored into a local `postgres:17` and run with this build. The dump was
deleted afterwards.

- **Today's plan:** indoor, readiness 69, "Gewone training", 10 minutes (the first session, D36).
  - The session is 626 seconds: one round, then push-ups once more.
  - The reasons are "Gisteren veel zwaarder belast dan normaal", "Rusthartslag 57, normaal voor
    jou", "Korte nacht: 5 uur 53" and "Bandje gisteren 15 uur gedragen". That is the mock's first
    state, apart from "veel".
  - "Veel zwaarder" is right by the numbers, but it doesn't mean much yet. The 14 days before
    6 December are mostly from the steps-only weeks, with loads under 1, so 8.1 on 6 December is
    many times their median. It settles after two weeks of all-day heart rate.
- **Stable:** a second recompute kept the fingerprint (`6c2df289…`) and plan version 1.
- **The sample events froze it:** version 2, `done`.

### Tests

233 backend specs, all green, Postgres included (97 new):

- `Planning/ExerciseLibrary_specs`;
- `Planning/Planner_specs`, which covers every case of 3a's list, including the 4-second plank;
- `Planning/SessionBuilder_specs`;
- `Training/SessionLog_specs`;
- `Commands/PlanCommands_specs`;
- `Postgres/MartenPlanStores_specs`;
- more `Web/Api_specs`.

### Decisions made in this slice

Beyond D33–D45; PLAN.md's D38, D39, D40 and D45 now say the first five.

- **The session is laid out by sets, not whole rounds.** The first round is always whole. After it,
  sets are added while the length in whole minutes stays within the minutes asked. With whole
  rounds only, a 12-minute target came out at 9 minutes, and the baseline would stall.
- **Each ladder's starting rung is marked `"start": true`** in the JSON. The open question about
  starting levels is then a one-line change, and the spec for three days in a row can use a ladder
  that starts higher.
- **The reasons gained** the unwell stop, the week cap ("Weekgrens: nog 16 minuten deze week",
  "Weekgrens bereikt: 70 van 76 minuten") and a break ("7 dagen geen training: iets korter"). Each
  is named before the data. Missing data gets a grey note. "Veel zwaarder" starts at 2.5 ×.
- **A "Makkelijker" set** at the bottom of a ladder has the same exercise id but a lower target, and
  that is how the log tells it apart (D45).
- **The week cap's "rest day"** has the headline "Rustdag", even at a high readiness. The reason
  explains why.
- **The first session is exactly 10 minutes**, with no readiness factor (D36).
- **The baseline counts completed proposals only.** A lighter session or a rest-day option still
  ends a break, because any completed session counts as training.
- **An unwell stop changes even a plan that is done** (D41 before D40). Once the user feels fine, a
  frozen unwell plan is made again and stays done.
- **Sessions dated after today are ignored**, so a phone clock running ahead can't freeze today's
  plan.
- **The push ladder's table** is equipment `table`, which the brief's equipment list lacks.
- **Events reuse the core records** as their JSON (`EventsRequest`). The backend fills
  `receivedOn`, and a missing list or `stop` becomes empty.

### Gotchas

- **StyleCop SA1119** calls the brackets in `(log with { … }).Method()` unnecessary. Use a local
  variable instead.
- **Name lookup in specs:** inside `GemberFit.test.Commands`, `Commands.MakePlan` looks in the spec
  namespace and fails. A helper method named like a command type hides the type. The handler
  helpers are called `NewMakePlan()` and so on.
- **`Readiness` inside `PlanDay`** is both a property and the model's type, so the call is
  `global::GemberFit.core.Model.Readiness.Of`.
- **System.Text.Json writes get-only properties**, so `SessionLog.Completed` has `[JsonIgnore]`.
- **Proj0023** refuses backslashes in an `EmbeddedResource` path. **SA1642** wants a constructor
  summary to start with "Initializes a new instance".
- **Two plan runs at the same moment** (a model run and an events post) can both store the next
  version, and the last one wins. That is fine with one user and one phone.
- The mock board now has seven player screens, so it renders at 3100 px wide.

### File map

`backend/`:

- `GemberFit.core/Planning/`:
  - the library: `exercises.json`, `ExerciseLibrary`, `Exercise`, `Pattern`, `Metric`, `Position`
    and `Equipment`;
  - the planner: `Planner` (with its `Version`), `PlanDay`, `SessionSize`, `Targets`,
    `SessionBuilder`, `PlanReasons` and `PlanSettings`;
  - the plan's records: `Plan`, `PlannedSession`, `PlanItem`, `PlanExercise`, `PlanStep`,
    `PlanReason`, `PlanningHistory`, plus the enums `PlanKind`, `PlanStepKind` and `ReasonTone`.
- `GemberFit.core/Training/`: `SessionLog`, `ExerciseLog`, `SetLog`, `SessionStop`, `FeelFine` and
  `TrainingEvents`, with the enums `SessionVariant`, `SessionOutcome` and `StopReason`.
- `GemberFit.application/`:
  - `Commands/MakePlan` and `SaveEvents`, each with its handler;
  - `Queries/GetPlan` with its handler;
  - `Ports/IPlanStore` and `IEventStore`;
  - `ReadModels/EventsReceipt`.
- `GemberFit.infrastructure/`: `Adapters/MartenPlanStore` and `MartenEventStore`, and three aliases
  in `MartenSetup`.
- `GemberFit.Api/`:
  - `Endpoints/PlanEndpoint` and `EventsEndpoint`; `RecomputeEndpoint` makes the plan too;
  - `Contracts/EventsRequest` and `Model/PlanConfiguration`;
  - `ModelRunner` makes the plan after each run;
  - `appsettings.json` gained `Plan:`.
- `samples/events.json`: the events contract.
- `GemberFit.test/`: `Planning/`, `Training/`, `Commands/PlanCommands_specs`,
  `Postgres/MartenPlanStores_specs`, `TestHelpers/PlanFixtures` and `InMemoryPlanStores`, and more
  `Web/Api_specs`.

`mock/training.html` and `.png` gained the repetitions screen with − and + (D45).

### Next

- Review this PR. It contains projects#319's commit while that PR is open. Say which ladders should
  start higher, and which Dutch texts read wrong (PLAN.md, open questions).
- After the merge: the image bump in gembernodes, then the cluster steps above.
- **Slice 3b:** Vandaag in the app, with Room and the cached plan.

## Equipment switches (D46, 2026-12-07)

_To understand this, read PLAN.md D46, then `backend/GemberFit.core/Planning/Gear.cs` and
`ExerciseLibrary.StartOf`/`Easier`. `Planning/ExerciseLibrary_specs` and the equipment cases in
`Planning/Planner_specs` show the rules._

projects#320 (slice 3a) was merged and its image went to gembernodes#346 before this change. This
PR is backend only. The app's switches come in slice 3b, as mocked.

### What it does

- **The profile** (`PUT /api/profile`) takes `hasBand`, `hasDoorAnchor`, `hasRing` and `hasMat`,
  and answers with them. A missing flag is false, so today's app, which doesn't send them yet, means
  no equipment. The user has a fitness ring; the rest stays off for the foreseeable future.
  - A change asks for a recompute, as a new age does. The recompute makes today's plan again.
- **The planner** gets the gear from the profile (`PlanningHistory.Gear`).
  - A ladder starts at its marked rung, or else at the nearest rung below it that needs no missing
    equipment, or else the nearest above it.
  - "Makkelijker" and the lighter session take the nearest such rung down.
- **The library**:
  - Pull gained two rungs below the band rows:
    - "Armen heffen op je buik" (`pull-prone-y`), lying on the bed, which needs nothing;
    - "Fitnessring uit elkaar trekken" (`pull-ring-apart`), standing, which needs the ring.

    Without a band and a door anchor, pull is the ring pull-apart, or with no ring the arm raise.
    With both, pull starts at the light band row as before, and the rung below is its "Makkelijker".
  - Every exercise done lying down has `whereOnMat: "Op de mat"`. With a mat, the plan shows that
    instead of "Op bed".
  - Two mat rungs: `push-knees` (push-ups from the knees, push level 5) and `core-bird-dog` (core
    level 4; the Pallof press moved to 5). They sit high, so no plan uses them before slice 5 moves
    up a ladder.
  - New rules, checked by `Validate`:
    - every exercise lying down has a place on the mat, and no other exercise has one;
    - the floor and the mat go together;
    - every ladder has a rung that needs no band, anchor, ring or mat.

### On the cluster, after deploy

**No new 1Password fields or secrets.** The profile document gains four fields. Old documents read
them as false, and Marten needs no migration. Bump the image in gembernodes after the merge, as in
"Every deploy" in DEPLOY.md.

To check, put the `Auth__DeviceToken` field of the `gemberfit-secrets` item in 1Password in place of
`<Auth__DeviceToken>`. Today's plan should have the arm raise as the third exercise, until the app
sends `hasRing` (slice 3b):

```powershell
curl.exe -s https://gemberfit.lan.gemberkoekje.nl/api/plan -H "Authorization: Bearer <Auth__DeviceToken>"
```

Locally, the same check against `http://localhost:8089`, and switching equipment on by hand. This
replaces the stored profile, so send your real age and sessions per week with it:

```powershell
Invoke-RestMethod -Method Put http://localhost:8089/api/profile -Headers @{ Authorization = "Bearer dev-token-only-for-local-runs-0123456789" } -ContentType "application/json" -Body '{ "age": 40, "strengthPerWeek": 3, "hasBand": false, "hasDoorAnchor": false, "hasRing": true, "hasMat": false }'
```

### Tests

251 backend specs, all green, Postgres included (18 new):

- `ExerciseLibrary_specs`: starts and "Makkelijker" with and without gear, and the new rules;
- `Planner_specs`: the band row, the ring, the arm raise, the mat's place, a new version on a
  switch, and three days in a row stepping down to the ring;
- `SaveProfile_specs`, `PlanCommands_specs` and `Api_specs`: the flags arrive and reach the plan.

### Decisions

- **One flag per piece of equipment in the profile, not a list.** `Profile` stays a record that
  compares by value, so sending the same profile again still changes nothing. New equipment means a
  new flag in the backend and the app.
- **Furniture is always there.** A chair, the counter, a wall and a table get no switch.
- **Rowing needs the band and the anchor together**, because every band row is fixed to the door. A
  band alone opens only the good morning, near the top of hinge.
- **The fitness ring stands in for pulling only.** It can be pulled apart in front of the chest (the
  band pull-apart's motion) but not fixed to a door, so the rows, the Pallof press and the good
  morning still need the band. It sits between the arm raise and the band rows, so it is the
  "Makkelijker" of the light band row once there is a band.
- **The mat moves the lying moves, by label only.** The instructions say "Op je rug" or "Op je buik"
  without naming the bed, so one exercise and one id serve both places, and the targets carry over.
- **Without equipment the first plan changes.** Pull is 8 arm raises (or 8 ring pull-aparts)
  instead of 10 band rows, so the first 10-minute session on the real data comes to 620 seconds
  instead of 626.

### File map

`backend/`:

- `GemberFit.core/Planning/`: `Gear` (new); `Equipment.Mat` and `Ring`, `Position.Floor`,
  `Exercise.WhereOnMat`; `ExerciseLibrary` (`StartOf` and `Easier` take the gear, plus the new rules);
  `PlanExercise.Of` and `SessionBuilder` take the gear; `PlanningHistory.Gear`, `PlanDay.Gear`;
  `exercises.json`.
- `GemberFit.core/Model/Profile`, `application/Commands/SaveProfile` with its handler, and
  `infrastructure/MartenDb/ProfileDocument`: the four flags.
- `GemberFit.application/Commands/MakePlanHandler`: reads the profile.
- `GemberFit.test/`: `Planning/ExerciseLibrary_specs`, `Planner_specs`, `SessionBuilder_specs`,
  `Commands/SaveProfile_specs`, `PlanCommands_specs` and `Web/Api_specs`.

`mock/instellingen.html` and `.png`: the Materiaal card (the picture renders at 926 × 1710).

### Next

- Review the Materiaal mock. Slice 3b builds it with Vandaag.
- Equipment beyond these four only if the user wants it (the PR lists cheap ideas).

## Slice 3b: Vandaag (2026-12-07)

_To understand this, read PLAN.md D40 and D43 and the Vandaag states in
[mock/training.html](mock/training.html). Then in the app read `ui/today/TodayTexts.kt` (which card
shows when), `ui/today/TodayScreen.kt`, the plan part of `AppGraph.kt` (`refreshPlan`,
`modelWillRun`) and `plan/PlanCache.kt`._

### What it does

- **Vandaag** shows today's plan as mocked, in all six states:
  - the proposal, with "Lichter maken" and "Rustdag";
  - lighter, with "Terug naar het voorstel (16 min)";
  - the planner's rest day, and "Rustdag gekozen" with "Toch het voorstel";
  - the unwell rest, with the safety box;
  - done;
  - no plan on the phone, with why ("niet bereikbaar", a wrong key, a server error) and "Opnieuw
    proberen".

  Above the card: the date in Dutch, the readiness ring, the headline and the reasons with their
  dots.
- **The plan is kept on the phone** in Room (`gemberfit.db`, D43), one row per day, so Vandaag works
  without the server. Rows older than a week are dropped.
- **"Lichter maken" and "Rustdag" stay on the phone**, in their own table, so a newer version of the
  plan doesn't undo them. The backend hears about them in the session log (3c).
- **The app fetches the plan:**
  - when Vandaag opens and with "Opnieuw proberen";
  - 35 seconds after an upload that saved something, or after a new profile (the backend runs the
    model 30 seconds later and makes the plan again, D31);
  - after the hourly sync;
  - a minute past midnight while Vandaag is open.
- **Instellingen → Materiaal** has the four switches (Elastiek, Deuranker, Fitnessring, Matje). They
  go to the backend with the profile (D46), and the plan changes about 35 seconds later.
- **Still disabled until 3c:** "Start training", "Toch 10 minuten rustig bewegen" and "Ik voel me
  weer goed". An unwell rest can only follow a stop, which also comes in 3c.

### Running it

No backend change for the cluster: only a spec and `backend/samples/plan.json` are new, so the
gembernodes image needs no bump. **No new 1Password fields or secrets.** The app already holds the
device token (the `Auth__DeviceToken` field of the `gemberfit-secrets` item); a fresh install asks
for it under Verbinding, as in "Slice 1c".

Build and install from `android/`, with the phone on USB:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"; .\gradlew.bat test assembleDebug lintDebug
```

```powershell
.\gradlew.bat installDebug
```

`adb` isn't on the PATH here. It is
`C:\Users\arie_\AppData\Local\Android\Sdk\platform-tools\adb.exe`, and a screenshot needs the phone
unlocked:

```powershell
& "C:\Users\arie_\AppData\Local\Android\Sdk\platform-tools\adb.exe" shell screencap -p /sdcard/gf.png
```

To check on the phone:

1. Open the app: Vandaag shows today's plan. On the cluster it is version 1 of 2026-12-07,
   10 minutes, with the arm raise ("Armen heffen op je buik") as pull.
2. Instellingen → Materiaal → Fitnessring on. Back on Vandaag, within a minute pull becomes
   "Fitnessring uit elkaar trekken". Reopening Vandaag after 35 seconds fetches it too.
3. "Lichter maken" shows "Makkelijke versies", and the link goes back. "Rustdag" shows "Rustdag
   gekozen", and "Toch het voorstel" goes back. The choice survives closing the app.
4. Airplane mode, then reopen: the same plan still shows.

### Tests

- Backend: 252 specs (1 new). `Api_specs` reads `samples/plan.json` and writes it back. It must come
  out the same, so the sample can't drift from the contract.
- App: 75 tests (12 new):
  - `TodayTextsTest`: which card shows, the date, the list texts and why there is no plan;
  - `ContractTest`: the plan sample reads, writes back unchanged, and an unknown kind reads as none;
  - `GemberFitApiTest`: `GET api/plan`, and the profile with the equipment flags.
- On the phone (2026-12-07): with Fitnessring on, today's plan came back with "Fitnessring uit
  elkaar trekken". The proposal, lighter, "Rustdag gekozen" and Materiaal looked as mocked.
  [docs/screenshots/slice-3b.png](docs/screenshots/slice-3b.png) shows those cards only: the repo is
  public, so the readiness card with real readings stays out.

### Decisions made in this slice

- **The unwell card comes before done.** On the day of an unwell stop the plan is both, and the
  safety box matters more.
- **The planner's rest day ignores the day's choice.** It has no "Lichter maken" or "Rustdag", only
  the 10-minute option.
- **The done card says "✓ Hele lichaam" without minutes.** The plan only says that a session is
  logged, not which one. 3c knows the session it played and adds the minutes from its own log.
- **"Rustdag gekozen" is labelled "Rust"**, not the mock's "Voorstel · Rust": it is the user's
  choice, not the proposal.
- **A plan with a kind or tone this app doesn't know still reads**: the field falls back to its
  default (`coerceInputValues`). So a backend deployed before the app is installed can't break
  Vandaag.
- **`samples/plan.json` comes from the planner**: a first start with the fitness ring, plus three
  sample reasons, one in each tone.
- **Room exports its schema** to `android/app/schemas/`. Slice 3c adds the event queue as database
  version 2 and migrates from that file, so the cached plan and choices survive.
- **One mutex around fetching.** The in-app wait after an upload and the hourly worker can both reach
  the 35 seconds. The second one skips if a fetch came after the model ran, within the last minute.

### Gotchas

- KSP 2.3.15 with Room 2.8.5 works with AGP 9.5's built-in Kotlin: no `kotlin-android` plugin
  needed. KSP 2.3 no longer follows the Kotlin version.
- `plan` is an SQLite keyword (`EXPLAIN QUERY PLAN`), so the DAO quotes the table name.
- The worktree session refuses Bash commands it can't verify, such as heredocs and `git -C ..`.
  Write a script to the scratchpad and run `python -I script.py <absolute path>`.

### File map

`android/`:

- `gradle/libs.versions.toml`, `build.gradle.kts`, `app/build.gradle.kts`: Room, KSP and the Room
  plugin with `schemaDirectory`.
- `app/schemas/.../1.json`: the Room schema.
- `api/Dto.kt`: `PlanDto` and its parts, `ProfileDto`'s four flags, `coerceInputValues`.
  `api/GemberFitApi.kt`: `plan()`.
- `plan/PlanDatabase.kt` (entities, DAO, database) and `plan/PlanCache.kt` (`DayChoice`,
  `PlanFetch`).
- `AppGraph.kt`: the database, `refreshPlan`, `refreshPlanAfterModel` and `modelWillRun`.
  `sync/SyncWorker.kt` fetches after the hourly sync.
- `ui/today/`: `TodayTexts.kt`, `TodayViewModel.kt` and `TodayScreen.kt`. `ui/AppScreen.kt` shows
  Vandaag.
- `ui/theme/Theme.kt`: Vandaag's colours and text styles. `ui/Components.kt`: `ToggleRow`.
- `settings/Settings.kt`, `ui/settings/SettingsViewModel.kt`, `SettingsScreen.kt`: Materiaal.
- Tests: `ui/today/TodayTextsTest.kt`, `api/ContractTest.kt` and `api/GemberFitApiTest.kt`.

`backend/`: `samples/plan.json`; `GemberFit.test/Web/Api_specs.cs` and the test project's copy of
the sample.

### Next

Slice 3c: the indoor player, the stop, and the event queue with "Ik voel me weer goed".

## Slice 3c: indoor player, stop and the offline queue (2026-12-07)

_To understand this, read PLAN.md D38, D41–D43 and D45, the player states 7–12 in
[mock/training.html](mock/training.html) and the design's
[TooMuch.dc.html](docs/design/mockups/TooMuch.dc.html). Then in the app read
`player/SessionPlayer.kt` (the whole session, without Android), `ui/player/PlayerViewModel.kt` (ticks
it, plays its cues, queues its log), `plan/EventQueue.kt` and the events part of `AppGraph.kt`
(`sessionEnded`, `feelFine`, `sendEvents`)._

### What it does

- **"Start training" plays the session** on screen, full screen without the tabs, with the screen
  kept on (D42):
  - warm-up, rests and cool-down are clocks that move on by themselves, with "Overslaan";
  - a set with repetitions shows the target, with − and + for what was done, and "Klaar, volgende"
    (D45);
  - a set on time shows "Start" first; at 0:00 it moves on by itself, and "Klaar, volgende" before
    then keeps the seconds held (D45);
  - "Makkelijker" plays the rung below for this set, or at the bottom of a ladder a lower target;
    "Normale versie" goes back;
  - the top bar has pause, "Oefening 2 van 5 · nog 7:40" and the voice button; the bars show which
    exercises are done;
  - the summary lists what was done per exercise: reached in teal ("8 · 8 ✓"), under the target in
    ginger ("6 van 8"), with the "makkelijker" tag.
- **Pause**: the pause button, the phone's back button or leaving the app stops the clock. The sheet
  has "Verder" and "Training beëindigen", which asks no reason.
- **"Te veel, ik kan niet meer"** stops the clock and opens the stop screen: four reasons (D15 drops
  "volgende keer vraag ik waar"), then "2 min rustig lopen om af te koelen" (two minutes of the
  cool-down, without the red button) or "Training beëindigen". "Duizelig, pijn op de borst of
  onwel" shows the safety box and only offers the end.
- **Voice and beeps** follow Instellingen → Signalen: the exercise at each step, "Halverwege." and
  "Nog vijf seconden." in the warm-up and cool-down, three beeps before the end of a rest or a set on
  time, a long beep at 0:00, "Klaar. Goed gedaan." at the end.
- **The voice explains each exercise the first time it comes up** in the session, so the phone can
  stay on the floor: the plan's "how" text after the name and target (for a set on time before "Tik
  op start."), for the warm-up, every exercise, the cool-down and a "Makkelijker" rung. The warm-up
  and cool-down clocks wait until the explanation has been said.
- **The session log goes in a queue** on the phone (Room version 2, D43) and is sent at once, with
  every sync and when the app opens. It leaves the queue only after the backend's 200; then the app
  fetches the plan the backend has just made.
- **Vandaag knows before the backend does**: after a session the card says "✓ Hele lichaam, 10 min",
  with "Nog niet verstuurd. Gaat vanzelf zodra de server bereikbaar is." while it waits. An unwell
  stop shows the unwell card at once.
- **"Toch 10 minuten rustig bewegen"** on a rest day plays the lighter session, and **"Ik voel me
  weer goed"** sends a feel-fine event (D41). Until the backend has it, the card says "Doorgegeven.
  Zodra de server bereikbaar is, komt er een nieuw voorstel."

### Running it

No backend change: the backend took sessions and feel-fines since 3a, so the gembernodes image needs
no bump. **No new 1Password fields or secrets.** The app already holds the device token (the
`Auth__DeviceToken` field of the `gemberfit-secrets` item).

Build and install from `android/`, with the phone on USB:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"; .\gradlew.bat test assembleDebug lintDebug
```

```powershell
.\gradlew.bat installDebug
```

The first start after the update migrates the database from version 1 to 2; the cached plan and the
day's choice stay.

To check on the phone (the brief's milestone 3):

1. Turn on airplane mode. Vandaag → "Start training" (or "Lichter maken" first). Play the session
   to the end. The summary says "Opgeslagen op je telefoon. Wordt verstuurd zodra de server
   bereikbaar is.", and after "Naar vandaag" the card says "✓ Hele lichaam, 10 min" with "Nog niet
   verstuurd".
2. Turn airplane mode off and open the app. The note goes within a few seconds. On the cluster:

   ```powershell
   kubectl -n gemberfit logs deploy/gemberfit | Select-String "session logs"
   ```

   shows "Stored 1 session logs and 0 feel-fine events", then "Plan … made after events: … done True"
   when the plan changed.
3. A second, stopped session needs another day: once a session is logged, Vandaag shows the day as
   done until midnight (D40). Start it, tap "Te veel, ik kan niet meer", pick a reason, and end or
   cool down. It syncs the same way.
4. Only to try the unwell path: a stop with "Duizelig, pijn op de borst of onwel" makes every plan a
   rest day (D41) until "Ik voel me weer goed".

Cues need a Dutch voice: Instellingen → Signalen → "Test geluid" says whether there is one.

### Tests

- App: 123 tests (48 new):
  - `SessionPlayerTest` (28) plays the backend's sample plan: a full session and its log, fewer
    repetitions, a set on time with and without "Start", "Makkelijker" on a ladder and at its bottom,
    pause, ending, the stop with its second and exercise, the cool-down after a stop, the unwell end,
    the cues with their order, the explanations (once each, before "Tik op start", for a
    "Makkelijker" rung and the cool-down), the clock waiting for them (and at most 30 seconds), the
    header, the bars and "Hierna";
  - `EventQueueTest` (with an in-memory DAO): one batch after the 200, nothing lost without the
    server or on a server error, a refused batch one by one, sent events kept a week;
  - `LocalDayTest`: today's session and whether it waits, unwell until "Ik voel me weer goed";
  - `StopTextsTest`, and `TodayTextsTest` for the done card's minutes and the phone's own events;
  - `ContractTest` reads `backend/samples/events.json` and writes it back unchanged;
    `GemberFitApiTest` posts to `api/events`.
- On the phone (2026-12-07): the update migrated `gemberfit.db` from version 1 to 2 with the plan
  kept and an empty `event_queue`. The player screens were tapped through on today's real plan, then
  the app was force-stopped, so nothing was logged.
  [docs/screenshots/slice-3c.png](docs/screenshots/slice-3c.png) shows the player only: Vandaag holds
  real readings and the repo is public. With the explanations in, the warm-up clock stood at 2:00
  for the first seconds and started when the words ended.

### Decisions made in this slice

- **The session is plain Kotlin** (`SessionPlayer`): the screen hands it the milliseconds that
  passed and plays the cues it returns, so every rule runs in a JVM test. The view model ticks four
  times a second on `SystemClock.elapsedRealtime`.
- **"Nog 7:40" is planned time**: what is left of this step plus the planned seconds of the steps
  after it. A set with repetitions counts its planned seconds while it waits.
- **The bars**: ginger for the exercise on screen (during a rest, the one just done), teal for one
  with a set played. In the second round the others stay teal.
- **"Doel was 8"** shows only when − or + changed the number. − and + go from 0 to 999.
- **"Makkelijker" resets the set**: the number or the clock starts again at the easier target, and a
  set on time needs "Start" again.
- **The stop second leaves pauses out**, as `SessionStopDto` says. The stop's exercise is the one on
  screen; during a rest the one just done; in the warm-up or cool-down their own exercise. Nothing in
  the backend uses it before slice 5 (D41).
- **The stop screen starts with nothing chosen** (the design pre-picks "Buiten adem"), and its
  buttons wait for a reason. Back returns to the pause sheet.
- **After an unwell stop there is no cool-down button**: the safety box says to sit down.
- **The cool-down after a stop is always 2:00** of the session's cool-down exercise, as the button
  says, whatever the planned cool-down. "Training beëindigen" during it keeps the session stopped,
  with its reason.
- **The "Buiten adem" text drops the walking and jogging rounds**: there are none before slice 4.
- **The cue modes**: Stem speaks and doesn't beep, Piepjes beeps where the voice would speak, Beide
  does both. Without a Dutch voice words become beeps. The voice button mutes the rest of this
  session only.
- **Explanations come from the plan's `how`, once per exercise id per session** (asked for on
  2026-12-07, so the screen can stay out of sight). Set 2 and the easier wall plank (same id) say only
  name and target. Better texts, pictures or animation belong to the exercise screens (slice 5, D44).
- **A new step cuts off the words of the step before** (`Cue.Say.flush`): "Klaar, volgende",
  "Overslaan", "Start" and "Makkelijker" stop an explanation still being read. `CuePlayer` counts
  generations and skips what was queued before.
- **The warm-up and cool-down clocks wait for their explanation** (`Cue.Say.hold`): the voice calls
  `SessionPlayer.spoken` when the words end, are cut off or become a beep; in Piepjes mode or muted
  the clock starts at once. After 30 seconds it starts anyway, should the voice never report. Rests
  don't wait: their words are short and the rest is for resting. A set on time already waits for
  "Start".
- **Back**: playing pauses, the pause sheet goes on ("Verder"), the stop screen returns to the pause
  sheet, the summary goes to Vandaag. Leaving the app pauses (D42: no service before slice 4).
- **The summary's minutes are the backend's** `SessionLog.MinutesDone`: the planned minutes when
  completed, otherwise as long as it lasted, pauses included, at most the planned ones. Vandaag's done
  card uses the same.
- **Sent events stay a week**, so Vandaag can tell from the phone alone what happened today. A batch
  holds at most 100 events (the backend takes 500).
- **A batch refused with 400 goes again one event at a time**, and an event the backend refuses on
  its own is dropped. Otherwise one bad log (say a session paused overnight, which ends more than a
  day after it started) would hold up every later event. Other failures keep everything queued.
- **The unwell card comes from the plan or the phone**: `plan.unwell` or an unwell stop on the phone
  without a feel-fine after it. After "Ik voel me weer goed" the card stays until the backend's new
  plan arrives, with the note instead of the button.

### Gotchas

- **A session lives in an activity-scoped view model.** It survives a rotation and Vandaag, not the
  app being killed: then nothing is logged. Slice 4's foreground service fixes that.
- **Text-to-speech needs a moment to start.** `CuePlayer` is made when a session starts and waits up
  to 3 seconds for the first words, else it beeps. `speech.stop()` before then only logs "stop
  failed", so a cut-off skips it.
- **`UtteranceProgressListener` runs on the engine's thread**, and its `onError(String)` is abstract
  but deprecated: the override carries `@Deprecated` so warnings-as-errors passes. `onStop` also
  fires for words cut off by `stop()`, which is what lets a held clock go on mute.
- **`am start` on a locked phone still opens the database**, so a migration can be checked without
  unlocking: copy `databases/gemberfit.db` plus `-wal` and `-shm` with `adb exec-out run-as … cat` and
  read `PRAGMA user_version`. The copy holds the cached plan with real readings: delete it straight
  after.
- PowerShell mangles nested quotes in `python -c`: write the script to a file.

### File map

`android/`:

- `player/SessionPlayer.kt`: the session (steps, sets, stop, log, summary) and `PlayerView`.
  `player/Cues.kt`: the cue modes. `player/StopTexts.kt`: the stop screen's words.
- `ui/player/PlayerViewModel.kt` and `ui/player/PlayerScreen.kt`: player, pause sheet, stop screen,
  summary. `sound/CuePlayer.kt`: voice and beeps.
- `plan/PlanDatabase.kt`: `EventRow`, `EventDao`, database version 2 with an auto-migration.
  `app/schemas/.../2.json`. `plan/EventQueue.kt`: the queue, its sending (`send`) and `LocalDay`.
- `api/Dto.kt`: the session log, feel-fine and receipt. `api/GemberFitApi.kt`: `postEvents`.
- `AppGraph.kt`: `events`, `sessionEnded`, `feelFine`, `sendEvents` (after a session, with every
  sync, when the app opens).
- `ui/AppScreen.kt`: the player full screen while a session runs. `ui/today/`: the start buttons,
  "Ik voel me weer goed", the done card's minutes and note, the phone's events in `TodayUi`.
- `ui/theme/Theme.kt`: the player's colours and text styles.
- Tests: `player/SessionPlayerTest.kt`, `player/StopTextsTest.kt`, `plan/EventQueueTest.kt`,
  `plan/LocalDayTest.kt`, and
  additions to `ui/today/TodayTextsTest.kt`, `api/ContractTest.kt` and `api/GemberFitApiTest.kt`.

`backend/`: unchanged.

### Next

- Check milestone 3 on the phone: a full session in airplane mode, then a stopped one on another day.
- Slice 4: the outdoor player, the weather and the week balance (D4, D33); its mocks come first
  (D44).
- Asked for on 2026-12-07: a proper explanation per exercise on screen, maybe with a small
  animation. That is the exercise screens' work (slice 5, D44) and needs a plan and a mock first.
  Planned the same day as slice 3d, below.

## Slice 3d planned: how each exercise is done (2026-12-07)

_To understand this, read PLAN.md D47–D52 and "3d. How each exercise is done", then open
[mock/oefeningen.html](mock/oefeningen.html) in a browser: the figures move there.
[mock/oefeningen.png](mock/oefeningen.png) is a still of the same page. The figure's code is the
script at the bottom of the mock._

- **The user chose** (2026-12-07):
  - the explanation shows in all four places offered: in the player during the exercise, during
    the rest before it, from Vandaag, and in the Oefeningen tab (D49, D50);
  - a moving line figure, rather than two still pictures or text only (D48);
  - the text holds a starting position, 2 to 4 steps and "Let op", without breathing and tempo
    (D47);
  - the slice comes next, before slice 4 (D52).
- **Defaults to look at:**
  - The explanation sheet doesn't stop the clock (D49). A set with repetitions has no clock, and a
    set on time waits for "Start".
  - The library comes from the backend (`GET /api/exercises`) and is kept on the phone, rather than
    copied into the app (D51), so availability and "In je training" come from the planner itself.
  - The poses live in the app (D48), not in the backend's library, because only the app draws
    them. A test ties the two together.
- **Mock**: the eight figures of the user's current sessions (a few key poses each), the player
  with a figure, the rest with the next exercise, the explanation sheet, Vandaag with tappable
  rows, Oefeningen and one exercise. The texts in it are drafts for 3d1.
- **The picture** is rendered with headless Edge, from `GemberFit/`. `?still` draws each figure
  once at its `data-phase`, because a headless screenshot doesn't wait for the animation:

  ```powershell
  & "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless=new --hide-scrollbars --window-size=1800,2900 --screenshot="$PWD\mock\oefeningen.png" "file:///$($PWD -replace '\\','/')/mock/oefeningen.html?still"
  ```

### Gotchas

- **Front-view arms point at the viewer**, so at full length they bow out like wings. A pose can
  set `armScale` to shorten them; the ring figure uses 0.56 to 0.66.
- **An SVG draws outside its `viewBox`** when the element is wider than the box, so a figure's crop
  (`box`) can't hide parts of the drawing; the floor line runs on, which is fine.
- **Arms out of reach point at their target**: the IK clamps instead of failing, so a wrong
  coordinate shows as a straight limb rather than a crash. Check the hands still touch the wall.

### File map

- `mock/oefeningen.html` and `mock/oefeningen.png`: the mock and its picture.
- `PLAN.md`: D47–D52, the status rows and "3d. How each exercise is done"; D44 now points at D50.

### Next

- Review the plan and the mock. After the merge: **3d1**, the written explanations and
  `GET /api/exercises` in the backend.

## Slice 3d1: the written explanations and the library (2026-12-07)

_To understand this, read PLAN.md D47, D50 and D51. Then in the backend read
`GemberFit.core/Planning/exercises.json` (the texts), `ExerciseLibrary.CheckTexts` (their rules) and
`GemberFit.application/Queries/GetExercisesHandler.cs` (the list for Oefeningen). The contract is
`backend/samples/exercises.json`._

### What it does

- **Every exercise says how it is done** (D47), in Dutch:
  - `setup`: the starting position;
  - `steps`: 2 to 4 steps;
  - `watch`: "Let op", 1 or 2 common mistakes.

  The library refuses to load when one is missing, so the specs catch it first.
- **The plan's exercises carry the three texts** (D51), so the player has them from the cached
  plan. Nothing on the phone shows them yet; 3d2 does.
- **`GET /api/exercises`** lists all 32 exercises by ladder, from easy to hard. Each one has:
  - its texts and its rung;
  - what a set counts, the seconds per repetition, and what it needs;
  - `available`: the equipment is switched on;
  - `current`: "In je training" (D50).

  Nothing in the app calls it yet; 3d3 does.
- **Seven `how` texts changed.** The voice reads them, so they now match the steps:
  - `push-counter-slow` and `pull-band-row-single` no longer lean on the exercise before them;
  - `legs-sit-stand` now has the arms crossed;
  - `legs-sit-stand-slow`: touch the chair and stand up again (it used to say both "ga weer zitten"
    and "tik de stoel aan");
  - `hinge-bridge-pause` and `hinge-bridge-single` start from lying on your back;
  - `pull-row-pull-apart`: see the decisions.

### Decisions

- **"In je training" is the rung the planner starts from**: `ExerciseLibrary.StartOf` with the
  user's equipment, which `SessionBuilder` calls the current rung.
  - On a third day in a row the session takes the rung below (D38), but the mark stays put.
  - It doesn't read today's plan, so it doesn't change on a rest day or when calves are left out
    under 20 minutes.
  - The mock said "de trede die het voorstel nu kiest"; this differs only on that third day.
- **`pull-row-pull-apart` changed its movement.** A band in a door anchor can't be pulled apart,
  and the old text needed a second, loose band. Now it is one row, then the straight arms go out to
  the sides. The id and the name stay.
- **Texts for lying down name no bed**, because with a mat the exercise moves to it (D46). A spec
  checks that.
- **Every text is a sentence**: a capital first and a full stop last, so 3d2 can have them read out.
  A spec checks that too.
- **The list is an object**, `{ "exercises": [...] }`, so fields can join it later without breaking
  the app.
- **`Planner.Version` stays 1.** The texts are library data, not planner rules. A stored plan still
  gets a new version when it is made again with the texts (`Plan.SameContentAs`).
- **The app only gained the shapes**: `PlanExerciseDto` has the texts, and there are the list's
  DTOs. The contract tests read both samples. Room needs no new version, because the plan is
  cached as JSON text.

### Running it

Locally, from `GemberFit/backend`, start PostgreSQL and the API as in slice 3a:

```powershell
docker compose up -d postgres
```

```powershell
dotnet run --project GemberFit.Api
```

In a second PowerShell window, list the library:

```powershell
(Invoke-RestMethod http://localhost:8089/api/exercises -Headers @{ Authorization = "Bearer dev-token-only-for-local-runs-0123456789" }).exercises | ForEach-Object { "{0} {1} {2} available={3} current={4}" -f $_.pattern, $_.level, $_.name, $_.available, $_.current }
```

On the cluster, **no new 1Password fields or secrets**:

1. Merge the PR, then bump the image tag in gembernodes (DEPLOY.md, "Every deploy").
2. After the pod restarts, the next model run makes today's plan again, now with the texts. That is
   30 seconds after the next sync, or at 00:01. A plan that is done today keeps its old shape until
   tomorrow; 3d2 must cope with empty texts.
3. Check by hand. Put the `Auth__DeviceToken` field of the `gemberfit-secrets` item in 1Password in
   place of `<Auth__DeviceToken>`:

   ```powershell
   curl.exe -s https://gemberfit.lan.gemberkoekje.nl/api/exercises -H "Authorization: Bearer <Auth__DeviceToken>"
   ```

   With the fitness ring on, `pull-ring-apart` has `"current": true`.

The app needs no new install: nothing on screen changes until 3d2.

### Gotchas

- **The samples repeat the texts.** `samples/plan.json` holds each exercise once or more, and
  `samples/exercises.json` holds the library with only the fitness ring on. They were written with
  a script from `exercises.json`. When a text changes, change both samples too. The specs fail
  otherwise:
  - `Api_specs.the_plan_sample_has_every_field_the_api_sends_and_no_other`;
  - `Api_specs.the_exercises_sample_is_what_the_api_answers_with_the_fitness_ring`.
- **`exercises.json` is read with unknown fields refused**, so a new field needs its property on
  `Exercise` first. Otherwise the library throws at start-up and every spec that touches it fails.

### File map

`backend/`:

- `GemberFit.core/Planning/exercises.json`: `setup`, `steps` and `watch` for all 32 exercises, and
  the seven `how` texts.
- `GemberFit.core/Planning/Exercise.cs`: `Setup`, `Steps`, `Watch`, and `WhereWith(gear)`, shared by
  the plan and the list.
- `GemberFit.core/Planning/ExerciseLibrary.cs`: `CheckTexts`.
- `GemberFit.core/Planning/PlanExercise.cs`: the texts.
- `GemberFit.application/Queries/GetExercises.cs` and `GetExercisesHandler.cs`.
- `GemberFit.application/ReadModels/ExerciseList.cs` and `LibraryExercise.cs`.
- `GemberFit.Api/Endpoints/ExercisesEndpoint.cs`, and its line in `Program.cs`.
- `samples/exercises.json` (new) and `samples/plan.json`.
- Tests (265 specs, 13 new):
  - `Planning/ExerciseLibrary_specs.cs`: the text rules;
  - `Queries/GetExercises_specs.cs`: the list;
  - `Planning/SessionBuilder_specs.cs`: the plan carries the texts;
  - `Web/Api_specs.cs`: the token, and the sample against the API.

`android/`:

- `api/Dto.kt`: the texts on `PlanExerciseDto`; `ExercisePattern`, `Equipment`, `ExerciseListDto`
  and `LibraryExerciseDto`.
- `api/ContractTest.kt`: three new tests (126 in all).

### Next

- Read the 32 texts in the PR and say which read wrong.
- After the merge: the image bump in gembernodes.
- Then **3d2**: the figures and the explanations in the app.

## Slice 3d2: the moving figures and the explanations (2026-12-07)

_To understand this, read PLAN.md D48 and D49 and look at `mock/oefeningen.html`. Then in
`android/app/src/main` read `assets/figures.json` (the poses), `ui/figure/Figure.kt` (the geometry),
`ui/figure/FigureCanvas.kt` (the drawing) and `ui/exercise/Explanation.kt` (the texts, the sheet
and the screen). `mock/figuren.html` draws the same `figures.json` in a browser._

### What it does

- **Every exercise has a moving line figure** (D48). `assets/figures.json` holds a few key poses
  for each of the 32. The app eases between them in a loop and draws it with Compose's Canvas:
  - ginger for an exercise, teal for the cool-down;
  - one loop is the exercise's `secondsPerRep`, or the figure's own `cycle`. A hold breathes in 4 s,
    marching steps take 1.2 s.
- **In the player** (D49):
  - The figure (230 dp) takes the place of the `how` text in the stage for a set, the warm-up and
    the cool-down. The voice still reads `how`.
  - A tap on the figure or on "Uitleg" opens the explanation as a sheet: figure, "Uitgangshouding",
    "Zo doe je het", "Let op". The clock runs on under it. Back or "Sluiten" closes it, and pausing
    closes it too.
  - **A rest** is a narrow teal bar with its clock. Under it is a "Hierna · Op bed" card with the
    next exercise's figure (140 dp), starting position and steps; "Let op" is under its "Uitleg".
    The label names the set when the exercise has more ("Hierna · Staand · set 2 van 2"). The
    "Hierna:" line under the buttons goes while the card shows it.
- **On Vandaag** every row of the proposal and of the lighter session, warm-up and cool-down
  included, has a ›. A tap opens the explanation as a screen with "‹ Vandaag" and back. The tabs
  stay.

### Decisions

- **`figures.json` is the mock's format**, as D48 says: hip, torso angle, head tilt, hands, feet,
  optional toes and arm scale; two-bone IK for elbows and knees.
  - New since the mock: `cycle` for exercises on time, `band` (a line from an anchor to the hands)
    and the props `door`, `counter`, `counterBeside`, `table` and `mat`.
  - `jacks`, `step-touch`, the ring and the pull-apart row are drawn from the front.
- **The figure follows the words above it.** The five exercises on the bed move to the mat when the
  user has one (3d1), and their `where` then says "Op de mat". In that case the figure lies 13 units
  lower and the bed becomes a mat. `FigureTest` checks that all five have exactly that `whereOnMat`.
- **The "Hierna" card shows the planned exercise.** "Makkelijker" is chosen once the set is on
  screen, as before.
- **The sheet's dim doesn't close it**, like the pause sheet: only "Sluiten" and back do, so a
  stray tap mid-set doesn't throw the explanation away.
- **Older plans still work.** A plan cached before 3d1 has no `setup`, `steps` or `watch`: the
  explanation then shows `how` under "Zo doe je het". An exercise the app has no figure for (a newer
  backend) shows its `how` in the stage, as before 3d2.
- **`figures.json` is read strictly**: an unknown key or value fails, unlike the API's JSON, because
  the file ships with the app and `FigureTest` parses it.
- **The stage's name is 26 sp** (the 3d mock), not 28, to make room for the figure.
- **Only the drawing reads the loop's phase**, so every frame redraws the Canvas without
  recomposing the screen.

### Running it

No backend change, so **no gembernodes bump** and **no new 1Password fields or secrets**. The app
already holds the device token (the `Auth__DeviceToken` field of the `gemberfit-secrets` item).

Build and install from `android/`, with the phone on USB:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"; .\gradlew.bat test assembleDebug lintDebug
```

```powershell
.\gradlew.bat installDebug
```

To check on the phone:

1. Vandaag: tap each row of the proposal. Each opens its explanation with a moving figure; the
   cool-down's is teal. Back returns to Vandaag.
2. "Start training": the warm-up shows the marching figure. Tap it: the sheet opens and the clock
   runs on under it. Back closes the sheet; back again pauses.
3. Skip to the first rest: the teal bar and the "Hierna" card with the next exercise.
4. Ending a session from the pause sheet logs it. To only look, force-stop the app instead
   (Settings → Apps → GemberFit → Force stop); a session stopped that way logs nothing.

To look at all figures in a browser, open `mock/figuren.html` and pick `figures.json` and the
backend's `exercises.json` when it asks. Or render a still sheet, four points of each loop, with
headless Edge (from `GemberFit`):

```powershell
Start-Process -Wait -FilePath "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" -ArgumentList @("--headless=new","--hide-scrollbars","--allow-file-access-from-files","--window-size=1400,4960","--virtual-time-budget=3000","--screenshot=$PWD\figuren.png","file:///$($PWD -replace '\\','/')/mock/figuren.html?still")
```

`?id=push-wall` shows one exercise large.

### Gotchas

- **The drawing exists twice**: `FigureCanvas.kt` and `mock/figuren.html` (props, ring, draw
  order), and the pose maths in `Figure.kt` and the page. Change both, or the preview lies.
- **Headless Edge needs `Start-Process -Wait`**: started with `&` it returns before the screenshot
  is written. Without `--allow-file-access-from-files` the page can't read the two files and asks
  for them.
- **A frame's `at` must rise and stay below 1**: two frames at the same point divide by zero.
  `FigureTest` checks it.
- **Toes set in only one of two frames** stay as the first frame has them through the ease, as in
  the page. Set `toes` in `base` or in every frame.
- **A target out of reach straightens the limb** towards it. That is how the planks get straight
  arms; it also hides a typo that puts a hand too far away. Look at the sheet.
- **Back handlers**: the one composed last wins, so the sheet's comes after the player's.

### File map

`android/app/src/main/`:

- `assets/figures.json` (new): the poses of all 32 exercises.
- `kotlin/.../ui/figure/Figure.kt` (new): the file's shape, merging frames with `base`, easing, IK
  and the skeleton; `onMat()`.
- `kotlin/.../ui/figure/FigureCanvas.kt` (new): `MovingFigure`, the props and the draw order;
  `rememberFigure` swaps in the mat.
- `kotlin/.../ui/exercise/Explanation.kt` (new): `ExerciseFigure`, `FigureWithUitleg`,
  `ExplanationTexts`, `Steps`, `ExplanationSheet` and `ExplanationScreen`.
- `kotlin/.../AppGraph.kt`: `figures`, read once.
- `kotlin/.../player/SessionPlayer.kt`: `upcoming`, `upcomingLabel` and `upcomingCalm` on
  `PlayerView`.
- `kotlin/.../ui/player/PlayerScreen.kt`: the figure in the stage, the rest bar, the "Hierna" card
  and the sheet.
- `kotlin/.../ui/today/TodayScreen.kt`: the rows with › and the explanation screen.
- `kotlin/.../ui/theme/Theme.kt`: the "Let op" and chevron colours and the new text styles.

Tests (149, 23 new): `ui/figure/FigureTest.kt` (20), and three in `player/SessionPlayerTest.kt`.

Elsewhere: `mock/figuren.html` (new, the preview) and `docs/screenshots/slice-3d2-figures.png`.

### Checked on the phone (2026-12-07, after the merge)

The steps above, on the S24 FE, with the session force-stopped in the first rest so nothing was
logged. Cropped screens in `docs/screenshots/slice-3d2.png`.

- Vandaag: every row has its ›. The bridge opens on the bed and the cool-down is teal; back returns.
- The warm-up stage shows the marching figure with "Uitleg". The sheet opens over it while the clock
  runs on (10:13 → 10:10). Back closes only the sheet, and the player keeps playing.
- The push-up set shows the figure at the wall. The first rest shows the teal bar and "Hierna ·
  Stoel", and its "Uitleg" opens the sit-to-stand sheet.
- Three screenshots 0.4 s apart differ, so the figure moves on the phone.
- The texts were still the `how` fallback: the 3d1 image (gembernodes#347) wasn't deployed yet.

### Next

- After gembernodes#347 is deployed, the explanations show "Uitgangshouding", the steps and "Let
  op" once today's plan is made again.
- Then **3d3**: Oefeningen, with the library kept in Room version 3.

## Slice 3d3: Oefeningen (2026-12-07)

_To understand this, read PLAN.md D50 and D51 and look at states 6 and 7 of `mock/oefeningen.html`.
Then in `android/app/src/main/kotlin/nl/gemberkoekje/gemberfit` read `ui/exercises/ExercisesTexts.kt`
(the rules and texts), `ui/exercises/ExercisesScreen.kt` (the screen), `plan/LibraryCache.kt`, and
`refreshLibrary` and `fetchLibrary` in `AppGraph.kt`._

### What it does

- **The Oefeningen tab lists all 32 exercises** (D50), grouped by ladder (Duwen, Benen, Trekken,
  Heupen, Romp, Kuiten, Cardio, Afkoelen), each ladder from easy to hard. A row shows the rung's
  number, name and place.
  - "In je training", in teal, marks the rung the planner picks today for that ladder.
  - A rung whose equipment is off is grey, with what it needs: "Elastiek nodig", "Deuranker nodig"
    (band on, no anchor), "Mat nodig" or "Fitnessring nodig".
- **A tap opens the explanation** as a screen with "‹ Oefeningen": the figure and the texts, with
  "Trekken · trede 2 van 6" and the row's chip under the name. Grey rungs open too. Back returns to
  the same place in the list.
- **The list is kept on the phone** (D51), in Room version 3: a new `library` table with one row,
  the JSON of `GET /api/exercises`. The tab shows that copy, so it works offline. The app fetches
  the list again:
  - after every plan fetch that succeeds, since new equipment changes both;
  - each time Oefeningen opens.
- **Before the first list**, a "Nog geen oefeningen" card says why and offers "Opnieuw proberen":
  - not connected;
  - the server unreachable or the key refused;
  - a server from before 3d1, which answers 404: "Werk de server bij naar de nieuwste versie."
- Read-only. Pausing exercises stays in slice 5.

### Decisions

- **One JSON row, not a table per exercise.** The app only shows the list whole and replaces it
  whole, and the JSON is the contract `ContractTest` already reads. A row that no longer decodes
  (after a later app change) counts as no list, and the next fetch replaces it.
- **The library is fetched after the plan, under its own lock.** A failing library never fails the
  plan's fetch, and Vandaag never shows a library error.
- **"… nodig" follows the phone's equipment switches.** `available` comes from the server, but which
  part is missing (the band or only the door anchor) comes from the switches in Instellingen. The two
  agree once the profile is sent.
- **A ladder the app doesn't know is left out** (a newer backend), as with a figure it doesn't have.
- **The migration is a Room AutoMigration from 2 to 3.** It only adds the table, so the cached plan,
  today's choice and the event queue stay.
- **The scroll position is kept above the explanation.** Otherwise back from a rung far down starts at
  the top again.
- **No "maybe out of date" hint offline**: the library changes only with a new backend or new
  equipment.

### Running it

No backend change, so **no gembernodes bump** and **no new 1Password fields or secrets**.
`GET /api/exercises` came with 3d1 (gembernodes#347, merged). The app already holds the device token
(the `Auth__DeviceToken` field of the `gemberfit-secrets` item).

Build and install from `android/`, with the phone on USB:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"; .\gradlew.bat test assembleDebug lintDebug
```

```powershell
.\gradlew.bat installDebug
```

On the first start the database moves from version 2 to 3 by itself; nothing to do.

To check on the phone:

1. Oefeningen: 32 rows under eight headings. With only the fitness ring on:
   - "In je training" on one rung per ladder, the ring pull-apart in Trekken;
   - "Elastiek nodig" on the four band rows, the good morning and the Pallof press;
   - "Mat nodig" on the knee push-ups and the bird dog.
2. Tap a row: its explanation, with "Trekken · trede 2 van 6" and the chip. Back returns to the same
   place in the list.
3. Airplane mode on (check that Wi-Fi went off too), force-stop GemberFit, open Oefeningen: the same
   list.

### Gotchas

- **`ProfileDto` has no defaults for age, maximum heart rate and strength days.** The empty equipment
  is `ProfileDto(age = 0, maxHeartRateOverride = 0, strengthPerWeek = 0)`.
- **Room writes `app/schemas/.../3.json` when it builds.** Commit it, or the next version's
  AutoMigration has nothing to start from.
- **A `rememberScrollState()` in a branch that isn't composed is forgotten**: keep it above the `if`
  that shows the explanation.
- **The phone's database version without copying the database**: this prints SQLite's `user_version`
  (bytes 60–63 of the file):

  ```powershell
  adb shell "run-as nl.gemberkoekje.gemberfit od -A d -t x1 -j 60 -N 4 databases/gemberfit.db"
  ```

  The file lags behind the WAL until a checkpoint, so read it before the new build opens the database.
- **Airplane mode from adb**: `adb shell cmd connectivity airplane-mode enable` (and `disable`).
  Check `dumpsys wifi` says "Wi-Fi is disabled": a Samsung keeps Wi-Fi on in airplane mode if it was
  switched on there before. The server doesn't answer ping, so a failed ping proves nothing.

### Checked on the phone (2026-12-07)

On the S24 FE, installed over the 3d2 build (database version 2). No session was started. Cropped
screens are in `docs/screenshots/slice-3d3.png`.

- **Migration:** Vandaag still showed the cached plan. A local copy of the database (deleted right
  after) was at version 3 and held the plan, today's choice, and the library with its 32 exercises.
- **The list:** Oefeningen listed all 32 from the cluster under the eight headings, with the chips as
  in step 1.
- **The explanations:**
  - The ring pull-apart opened with "Trekken · trede 2 van 6" and "In je training".
  - The light band row opened with "Trekken · trede 3 van 6" and "Elastiek nodig".
  - The cool-down was teal, with "Afkoelen · trede 1 van 1".
  - The texts now come from the server, since 3d1 is deployed.
- **Fixed during the check:** back from a rung went to the top of the list. After the fix (the scroll
  position) it returns to the same place.
- **Offline:** with airplane mode on (Wi-Fi off, no network), GemberFit force-stopped and started
  again, Oefeningen showed the whole list down to Afkoelen. "Push-ups tegen de muur" opened with its
  figure and texts. Airplane mode went off again afterwards. Bluetooth stayed on throughout, so the
  band kept its connection.

### File map

`android/app/src/main/kotlin/nl/gemberkoekje/gemberfit/`:

- `ui/exercises/ExercisesTexts.kt` (new): `Ladder`, `ExercisesUi`, and the rules `ladders`, `rung`,
  `need`, `noLibrary` and `explained`.
- `ui/exercises/ExercisesViewModel.kt` (new): the library from Room, the equipment switches and the
  fetch state.
- `ui/exercises/ExercisesScreen.kt` (new): the list, the chips, the "Nog geen oefeningen" card and the
  explanation.
- `plan/LibraryCache.kt` (new): reads and keeps the list's JSON.
- `plan/PlanDatabase.kt`: version 3, `LibraryRow` and `LibraryDao`.
- `AppGraph.kt`: `library`, `libraryFetchState` and `refreshLibrary`; a plan fetch that succeeds
  fetches the library after it.
- `api/GemberFitApi.kt`: `exercises()`.
- `ui/exercise/Explanation.kt`: `ExplanationScreen` takes the back label and a slot under the name.
- `ui/today/TodayScreen.kt`: passes "Vandaag" as the back label.
- `ui/AppScreen.kt`: the Oefeningen tab.
- `ui/theme/Theme.kt`: the chip's border colour and the list's text styles.

`android/app/schemas/nl.gemberkoekje.gemberfit.plan.GemberFitDatabase/3.json` (new, generated).

Tests (164, 15 new):
- `ui/exercises/ExercisesTextsTest.kt` (10);
- `plan/LibraryCacheTest.kt` (4);
- one in `api/GemberFitApiTest.kt`.

Elsewhere: `docs/screenshots/slice-3d3.png`.

### Next

- With this, slice 3d is done. Next is **slice 4**: the outdoor player, the weather and the week
  balance. It starts with its plan and mocks (D44).

## Slice 4 planned: outdoors, the weather and the week balance (2026-12-07)

_To understand this, read PLAN.md D53–D60 and the slice 4 section, then look at
[mock/buiten.html](mock/buiten.html) or its picture `mock/buiten.png`. The design package's
`docs/design/mockups/OutdoorRunWalk.dc.html` is the walk player's starting point._

### What was decided

The user chose four things on 2026-12-07:

- **The walk starts easy, with brisk stretches** (D53): 3 minutes easy, then 2 brisk and 3 easy,
  repeated. Jogging comes when slice 5 moves the walk up its ladder.
- **Walks get their own length** (D54): a baseline of their own, 20 minutes until there are walks,
  scaled by readiness as indoor.
- **Dry between 08:00 and 20:00 is enough** (D55): walking in the dark is fine.
- **Wet days stay strength days** (D56): the strength target is a minimum, and dry days go
  outdoors as long as the strength sessions still fit.

The rest are defaults, marked so in PLAN.md:

- the rain thresholds (under 0.1 mm and a rain chance under 40% per hour);
- the cap per kind and the break shared;
- both kinds on every plan;
- the week on Vandaag;
- the foreground service of type `mediaPlayback`;
- the walk player's texts.

The mock has two Vandaag states and four of the walk:

1. a dry day with the walk as proposal and the week;
2. a wet day with strength and "Of naar buiten";
3. a brisk stretch;
4. the last easy stretch;
5. the lock screen with the notification;
6. done.

The readings in it are made up, because the repo is public.

### The forecast, checked

Open-Meteo's forecast for De Bilt (KNMI's site, not the user's home) on 2026-12-07, with
`models=knmi_seamless`:

- 168 hours of rain, rain chance, temperature, wind and `is_day`, none of them empty;
- daylight 08:33–16:27;
- `best_match` gave the same numbers.

The week: Monday, Tuesday and Friday dry all day, Saturday dry for 6 of the 12 hours from 08:00 to
20:00, and Wednesday, Thursday and Sunday wet. That is D56's example: the three wet days take the
three strength sessions and the four dry days are walks.

### What 4a will need from the user

Two new fields in the 1Password item `gemberfit-secrets`: `Weather__Latitude` and
`Weather__Longitude`.
- The home coordinates rounded to two decimals, such as `52.10` and `5.18`. That is about a
  kilometre, enough for a forecast.
- A new field gets the label `text`: rename it to the exact name, or the pod won't start (D9).
- Until both fields are set, the backend fetches no forecast, and the planner keeps proposing
  indoor as now.

The 4a PR will say when to add them, with the gembernodes bump.

### Gotchas

- **Python's `urllib` refused Open-Meteo's certificate** ("certificate has expired") on this
  machine; PowerShell's `Invoke-WebRequest` (Windows' certificate store) fetched it fine. Probably
  Python's own CA bundle. 4a should check that the backend's container reaches Open-Meteo before
  relying on it.
- **In December the 08:00–20:00 window is mostly dark** (sunset 16:27). The user chose that on
  purpose (D55); a walk after dark is up to them.
- **The mock's week uses emoji** (☀, 💧) for the weather. The app draws them as icons, in the style
  of the sun on the "Of naar buiten" card.

### File map

- `PLAN.md`: the status rows for 4, 4a–4c and 3d3 done; D53–D60; the slice 4 section.
- `mock/buiten.html` (new) and `mock/buiten.png` (new, rendered with headless Edge from `GemberFit/`):

  ```powershell
  Start-Process -Wait -FilePath "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" -ArgumentList @("--headless=new","--hide-scrollbars","--window-size=1800,2130","--virtual-time-budget=3000","--screenshot=$PWD\mock\buiten.png","file:///$($PWD -replace '\\','/')/mock/buiten.html")
  ```

- `CLAUDE.md`: the decisions now run to D60.

### Next

- The user reviews the decisions and the mock. Then **4a**: the backend's forecast, the week balance
  and the walk, with the gembernodes bump and the two 1Password fields.

## Slice 4a: the forecast, the week balance and the walk (2026-12-07)

_To understand this, read PLAN.md D53–D60, then in `backend/GemberFit.core/Planning` read
`Planner.cs` (`Fresh`), `PlanWeeks.cs`, `WeekLayout.cs`, `DayOutlook.cs` and `SessionSize.cs`. The
forecast's way in is `application/Commands/FetchForecastHandler.cs` and `Api/Weather/ForecastRunner.cs`.
`samples/plan.json` shows the result._

### What it does

- **The backend fetches the forecast every hour** from Open-Meteo (`models=knmi_seamless`), but
  only when `Weather:Latitude` and `Weather:Longitude` are set. It keeps only the latest forecast, as
  the Marten document `forecast` with id `latest`. A changed forecast remakes today's plan, as new
  health data does (D40).
- **The day's outlook (D55):** the hours from 08:00 to 20:00, dry when the rain is under 0.1 mm and
  the rain chance under 40%. The walk fits a day when a dry stretch is as long as the walk. Today
  counts only the part of a stretch that is still ahead.
- **The week's layout (D56):** the days from today to Sunday where the walk doesn't fit are
  strength days. If they hold fewer than the strength sessions still to do, some dry days become
  strength days too. The rest are walks. The target is the profile's "kracht per week" (3 without a
  profile).
- **The plan has both kinds (D57):**
  - `kind` is `outdoor` on a walk day;
  - `session` and `lighter` stay the indoor ones;
  - `walk` and `lighterWalk` are new: 3 minutes easy, then 2 brisk and 3 easy, repeated (D53), and
    a lighter walk of 10 minutes easy;
  - `weather` is the line for today, such as "Droog van 10:00 tot 15:00 · 6°C";
  - `week` is Monday to Sunday, with each day's kind, a tick for a logged session, its sun or rain,
    and "kracht 1 van 3" (D58).
- **The walk has its own length (D54):** the median of the last six completed walks, 20 minutes
  before there are any, then scaled by readiness like indoor. Each kind has its own week cap; the
  break after a gap counts all sessions.
- **`POST /api/events` takes walk logs:** `variant: walk` or `lighterWalk`, with `stretches` (pace,
  seconds planned, seconds done) and `easyFromSecond` (where "Verder rustig" was tapped).
- **The app reads it all already**, so its `ContractTest` passes on the new samples. Until 4c shows
  the walk, an outdoor day shows its indoor session on Vandaag (or the rest day's card when the
  indoor week cap leaves none).

### Decisions

Beyond D53–D60:

- **An hour's rain is the value labelled at its end.** Open-Meteo's `precipitation` and
  `precipitation_probability` at 10:00 cover 09:00–10:00, and `temperature_2m` is the reading at the
  time itself. So the hour 09:00–10:00 takes the rain from 10:00 and the temperature from 09:00, and
  168 labels give 167 whole hours.
- **Layout ties go to the fewest strength days in a row, then to the earliest walks**, because the
  forecast is surest early. Seven days have at most 128 layouts, so the code tries them all.
- **Strength still to do** is the target minus the days since Monday with an indoor session. A day
  with both a walk and an indoor session counts as strength.
- **Without a forecast, or with one over 6 hours old, every day is a strength day.** The plan is
  indoor as before 4a, and the week shows no weather. A failed fetch keeps the last forecast until
  then.
- **Once a session is logged today, today is what was played.** The layout then starts tomorrow,
  as it does on a rest day.
- **A rest day stays a rest day:** low readiness, or the week cap of today's kind used up. On an
  outdoor day whose indoor cap is used up, `session` is empty but the walk stays.
- **A walk under 11 minutes is all easy**, and the minutes left over go to the last easy stretch.
- **The coordinates are rounded to two decimals in the code too**, so a more precise value in
  1Password never reaches Open-Meteo. A value that isn't a number with a dot stops the API at the
  start, with the key's name in the message.
- **`Planner.Version` is 2.** The first plan after the deploy is a new version even where nothing
  else changed.
- **HttpClient logs at Warning.** At Information it wrote four lines for every fetch.

### Running it

**1Password**, item `gemberfit-secrets` in the Gembercluster vault: the fields `Weather__Latitude`
and `Weather__Longitude` were already there on 2026-12-07 (the Kubernetes secret has both keys).
Check that their values look like `52.10` and `5.18`: a dot, not a comma, and two decimals are
enough. Both fields must be labelled exactly so, not `text`. No other field is new.

**gembernodes** (the PR after this one merges): the image tag in `apps/gemberfit/deployment.yaml`,
plus two `env` entries, because the deployment passes on each key by name:

```yaml
            - name: Weather__Latitude
              valueFrom:
                secretKeyRef:
                  name: gemberfit-secrets
                  key: Weather__Latitude
                  optional: true
            - name: Weather__Longitude
              valueFrom:
                secretKeyRef:
                  name: gemberfit-secrets
                  key: Weather__Longitude
                  optional: true
```

**Install the 4a app before the backend goes live.** The 3d3 app doesn't know `kind: outdoor` and
would show "Geen plan" on a dry day. The 4a app works with the old backend too. From `android/`, with
the phone on USB and no session running:

```powershell
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio1\jbr"; .\gradlew.bat test assembleDebug lintDebug
```

```powershell
.\gradlew.bat installDebug
```

No new Room version: the plan is kept as JSON.

After the deploy, the log shows the forecast and the plan made from it:

```powershell
kubectl -n gemberfit logs deploy/gemberfit | Select-String "Forecast|after the forecast"
```

```text
Forecast hourly stored with 167 hours
Plan 12/07/2026 version 4 made after the forecast: Outdoor, 18 minutes, readiness 65, done False
```

And the plan's new parts (with the token from the `Auth__DeviceToken` field):

```powershell
curl.exe -s "https://gemberfit.lan.gemberkoekje.nl/api/plan" -H "Authorization: Bearer <Auth__DeviceToken>"
```

Locally, set De Bilt's coordinates (or leave them out for no forecast) before
`dotnet run --project GemberFit.Api`:

```powershell
$env:Weather__Latitude = "52.10"; $env:Weather__Longitude = "5.18"
```

### Checked on a copy of the real data (2026-12-07)

The cluster database was restored into a local `postgres:17`. The image was built from this branch
and run with De Bilt's coordinates (52.10, 5.18), not the home's. The dump was deleted afterwards.

- **The container reaches Open-Meteo:** a 200 in 190 ms and 167 hours stored, from Monday 00:00 to
  Sunday 22:00. So the aspnet image's certificates are fine. Python's certificate error was this
  PC's alone.
- **Today's plan was remade at once:** version 3 (indoor, from planner 1) became version 4: outdoor,
  readiness 65, a walk of 18 minutes in seven stretches, the indoor session of 10 minutes as "Of
  binnen", and "Droog de hele dag · 7°C". The reasons were the four of slice 3a's check.
- **The week:** walk today, strength on Tuesday, a walk on Wednesday, strength on Thursday (wet),
  walks on Friday and Saturday, strength on Sunday (wet). That makes three strength days and never
  two in a row, with "kracht 0 van 3".
- **Stable:** after a restart, the second fetch made no new version.

### Gotchas

- **The old app shows "Geen plan" on an outdoor day.** `coerceInputValues` turns the unknown kind
  into `None`. That is why 4a already brings the app's DTOs, and why the app goes first.
- **The 08:00–20:00 window counts from now.** A dry day at 19:45 no longer fits an 18-minute walk,
  so the next remake (the hourly fetch, or new data) turns today into strength. The walk only stays once it has
  been logged.
- **S1075 refuses a hard-coded URI**, so Open-Meteo's address lives in `Weather:BaseAddress` in
  `appsettings.json`. `OpenMeteoSettings.BaseAddress` has no default.
- **IDISP004:** `JsonElement.EnumerateArray()` returns a disposable enumerator; `using var` it.
- **QW0021 wants two-digit time literals** in specs: `new TimeOnly(10, 00, 00)`.
- **Every part of the plan counts as content** (`Plan.SameContentAs`), the weather line and the
  week included. A forecast that moves today's top temperature by a degree makes a new version.

### File map

`backend/`:

- `GemberFit.core/Weather/` (new): `Forecast`, `ForecastHour`.
- `GemberFit.core/Planning/`:
  - new: `DayOutlook` (an hour's dry or wet, the stretches, the weather line), `DayWeather`,
    `WeekLayout`, `PlanWeeks` (the outlooks and the week on Vandaag), `PlanWeek`, `WeekDay`,
    `WeekDayKind`, `WalkBuilder`, `PlannedWalk`, `WalkStretch`;
  - changed: `Planner` (both kinds, version 2), `SessionSize` (a baseline and cap per kind), `Plan`
    (walk, lighter walk, weather, week), `PlanKind` (`Outdoor`), `PlanDay` and `PlanningHistory`
    (now, forecast, strength target), `PlanSettings` (the walk and the dry hours).
- `GemberFit.core/Training/`: new `WalkPace`, `StretchLog`, `SessionVariants` (`IsWalk`); changed
  `SessionVariant` (`Walk`, `LighterWalk`) and `SessionLog` (stretches, `easyFromSecond`).
- `GemberFit.core/Model/Profile.cs`: `DefaultStrengthPerWeek`.
- `GemberFit.application/`: new `Ports/IForecastStore`, `Ports/IForecastSource`,
  `Commands/FetchForecast` and its handler; changed `MakePlan` (`AfterForecast`), `MakePlanHandler`
  (reads the forecast and the target), `SaveEventsHandler` (walk logs).
- `GemberFit.infrastructure/`: new `OpenMeteo/OpenMeteoSettings`, `OpenMeteo/OpenMeteoForecast` (the
  parser), `Adapters/OpenMeteoForecastSource`, `Adapters/MartenForecastStore`; `MartenSetup` adds the
  alias `forecast`.
- `GemberFit.Api/`: new `Weather/WeatherConfiguration`, `Weather/ForecastSchedule`,
  `Weather/ForecastRunner` (the hosted service); `Program.cs` registers them when the coordinates
  are set; `Model/PlanConfiguration` and `appsettings.json` have the new `Plan:` and `Weather:` keys.
- `samples/plan.json` (an outdoor Monday in De Bilt, made by the planner) and `samples/events.json`
  (a walk log).
- Specs (342, all green): new `Planning/DayOutlook_specs` (16), `WeekLayout_specs` (10),
  `WalkBuilder_specs` (9), `WeekBalance_specs` (19) and `Weather/OpenMeteo_specs` (10), plus
  `TestHelpers/WeatherFixtures` and `InMemoryForecastStores`; more in `Planner_specs`,
  `PlanCommands_specs`, `SessionLog_specs`, `MartenPlanStores_specs` and `Api_specs`.

`android/app/src/`: `api/Dto.kt` (the new fields and enums), `ui/today/TodayTexts.kt` (the bridge
until 4c), and in tests `ContractTest` and `TodayTextsTest` (166 app tests, lint clean).

Elsewhere: `PLAN.md` (status), `DEPLOY.md` (the weather fields are slice 4a's; the deployment lists
each key).

### Next

- Review, merge, then the gembernodes PR (image and the two `env` entries). Install the 4a app first.
- Then **4b**: the player in a foreground service (D59).
