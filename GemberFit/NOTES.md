# GemberFit: notes per phase

_To understand this, read [PLAN.md](PLAN.md) first (decisions and slices), then this file for where
the last phase stopped. In the backend, start with `GemberFit.Api/Program.cs`,
`GemberFit.application/Commands/IngestBatchHandler.cs` and
`GemberFit.infrastructure/MartenDb/MartenSetup.cs`. In the app (`android/app/src/main/kotlin/...`),
start with `sync/SyncEngine.kt`, `AppGraph.kt` and `ui/settings/SettingsScreen.kt`.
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
