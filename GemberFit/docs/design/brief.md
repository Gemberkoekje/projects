# GemberFit build brief

6 December 2026 · Gemberkoekje

## Purpose and principles

GemberFit is a personal Android app with a backend on gembernodes. Every day it estimates current fitness and fatigue from Health Connect data and suggests a session sized to that, so the plan can never outgrow the user.

- **Follow the body, not a calendar.** There is no fixed plan. Skipped days lower the fitness estimate, and sessions shrink with it.
- **The goal is a buffer, not performance.** The user wants daily life to feel easier and a bigger physical reserve for mental stability. Just keeping moving counts as success.
- **All exertion counts.** A day of helping someone move house is load, even without a logged workout, and lowers the next suggestion.
- **The user knows their limits.** A one-tap stop button ends any session, and the reason feeds back into the plan. No live heart rate in v1.
- **Numbers in code, words from Claude.** Load, fitness and session size come from deterministic code. Claude only writes the daily explanation.
- **Single user, self-hosted.** Data stays on the phone and gembernodes. UI and voice are Dutch.

**Exercise constraints:** in-house, no equipment beyond resistance bands, nothing on a hard floor (lying-down moves happen on the bed). Knees are fine otherwise, so lunges and split squats are allowed. Outdoor walk/jog only when the weather is dry.

## Scope for v1

v1 delivers the daily loop: sync, model, plan, play, feedback.

**In scope**

- Background sync of Health Connect data from the phone to the backend
- Daily load, fitness ("buffer"), fatigue and readiness, with data cleaning and band-coverage tracking
- Daily plan: one suggested session (indoor or outdoor), plus "lighter" and "rest" alternatives
- Indoor session player with timers, rep targets, easier versions and the stop button
- Outdoor walk/jog interval player with Dutch voice and beeps that work with the screen off
- Low-coverage check-in (1–5) when the band was off most of the day
- Progress screen: buffer vs fatigue trend, week overview, data notes
- Daily Dutch explanation written by Claude

**Not in v1**

- Live heart rate during sessions (keep a clean interface so a Bluetooth HR sensor can be added later)
- GPS routes, maps or pace tracking outdoors
- Multiple users, accounts, or any public exposure beyond what the phone needs
- Nutrition, weight goals, social features, streaks or badges
- Writing data back into Health Connect

## Architecture

The phone collects and plays; gembernodes computes and plans. The phone keeps today's plan cached, so sessions work offline and sync catches up later.

![Architecture: phone and gembernodes](architecture.png)

Sessions never wait for the network: the phone plays from its cached plan and uploads events whenever it can.

**Android app** (Kotlin, Jetpack Compose, minSdk 34 so Health Connect is part of the system)

- Health Connect client reads new records incrementally (see ingestion)
- WorkManager job syncs roughly hourly and fetches the next plan each morning
- Foreground service runs a session, so cues continue with the screen off
- Android TextToSpeech in nl-NL for voice, SoundPool for beeps
- Room database caches the plan, the exercise library and unsent events (stops, check-ins, completed sessions)

**Backend** (ASP.NET Core on .NET 10, EF Core, PostgreSQL)

- Minimal API for ingest, plan, events and progress
- Hosted service runs the daily model, plus a recompute when a sync brings data for a past day
- Session planner as plain C# rules over the exercise library
- Anthropic API client writes the daily Dutch message
- Weather lookup for the outdoor option (assumed: Open-Meteo, no API key)

**Auth:** one long random device token sent as a bearer header. The backend reads it from a secret provided by the 1Password operator; the phone keeps it in encrypted preferences.

## Health Connect ingestion

The app reads Health Connect incrementally with the Changes API and uploads raw records; the backend upserts on Health Connect's record ID, so retries never duplicate data.

| Record type | Used for | Notes |
| --- | --- | --- |
| HeartRateRecord | Daily load, coverage, step-lock check | Series; upload every sample with its timestamp |
| RestingHeartRateRecord | Readiness baseline | One per day from Mi Fitness |
| StepsRecord | Fallback load, cadence for the step-lock check | Read per-minute buckets with `aggregateGroupByDuration`, which applies Health Connect's app priority so band and phone steps aren't double-counted |
| SleepSessionRecord | Readiness | Duration and stages if present |
| ExerciseSessionRecord | Context for load | Workouts logged on the band |
| HeartRateVariabilityRmssdRecord | Readiness, if it ever appears | Mi Fitness probably doesn't write it; handle absence |

**Permissions:** read permission for each type above, plus `READ_HEALTH_DATA_IN_BACKGROUND` (hourly sync without opening the app) and `READ_HEALTH_DATA_HISTORY` (backfill older than 30 days).

**Flow**

1. First run: backfill as far back as Health Connect allows, in 7-day chunks, then request a changes token per record type.
2. Each sync: call `getChanges` with the stored token, upload upserts and deletions in batches, store the new token only after the backend confirms.
3. Token expired: fall back to a time-range read of the last 30 days.
4. Every record keeps its data origin (package name) and zone offset, so local days are computed correctly.

**Endpoint:** `POST /api/ingest` with a batch of `{type, hcId, origin, start, end, zoneOffset, payload}` plus a list of deleted IDs. It returns the highest accepted change position.

## Data model

Raw data is kept unchanged; everything derived can be recomputed from it. All timestamps are stored in UTC with the original zone offset, and a local date is derived per record.

| Table | Key columns | Purpose |
| --- | --- | --- |
| `hr_sample` | time, bpm, origin, hc_record_id | Raw heart rate samples |
| `steps_minute` | minute_start, steps | Deduplicated steps per minute |
| `hc_record` | hc_id, type, origin, start, end, zone_offset, payload (jsonb), deleted | Everything else from Health Connect (sleep, resting HR, exercise) |
| `daily_metrics` | date, load, fitness, fatigue, readiness, coverage_hours, resting_hr, sleep_min, step_lock_minutes, load_source, model_version | One row per local day, output of the model |
| `plan` | date, kind (indoor / outdoor / rest), target_load, session_json, message_nl, alternatives_json | The day's suggestion as sent to the phone |
| `session_log` | id, plan_date, started, ended, completed_pct, items_json | What was actually done, per exercise: target, done, easier version used |
| `stop_event` | session_id, at_seconds, reason (breath / muscle / joint / unwell), exercise_id | Every stop-button press |
| `checkin` | date, rating 1–5, source (low-coverage / manual) | Self-reported day load |
| `exercise` | id, name_nl, how_nl, position, equipment, pattern, level, metric (reps / seconds), easier_id, harder_id, paused | The exercise library |
| `exercise_state` | exercise_id, current_target, last_done, paused_until | Per-exercise progression |

`model_version` on `daily_metrics` allows recomputing history when the formulas change.

## Load, buffer and readiness model

Daily load comes from all-day heart rate; a slow average of load is the buffer (fitness), a fast average is fatigue, and readiness compares the two. All constants below are starting values in config, to be tuned once real data exists.

### 1. Clean the heart rate data

- Drop samples outside 35–220 bpm.
- Drop isolated spikes: a sample more than 35 bpm from the median of samples within ±5 minutes.
- **Step-lock check:** for each minute, if steps per minute ≥ 90 and |bpm − steps per minute| ≤ 5 for at least 3 consecutive minutes, flag those minutes. Flagged minutes count at half weight. The user can override this per day from the Progress screen.
- Fill gaps up to 10 minutes by interpolation; longer gaps count as no coverage.

### 2. Daily load (Banister TRIMP)

For each minute awake, with heart rate reserve fraction r:

```
r = clamp((HR - HR_rest) / (HR_max - HR_rest), 0, 1)
TRIMP_min = r * 0.64 * e^(1.92 * r)
```

Daily load is the sum over the day. HR rest = 14-day median of resting heart rate. HR max = configured (default 208 − 0.7 × age), raised automatically if clean data shows a higher value. The coefficients 0.64 and 1.92 are configurable.

### 3. Coverage and missing data

- Coverage = hours with heart rate data during waking hours (sleep sessions excluded).
- Coverage under 11 hours = low. Missing hours are estimated from steps, with a steps-to-load factor fitted on fully covered days. `load_source` becomes `hr+steps`.
- Low coverage also triggers the check-in. A rating replaces the estimate with the user's median daily load times 0.6 / 1.0 / 1.4 / 2.0 / 2.8 for ratings 1–5 (`load_source = checkin`).
- A missing day is never treated as zero load.

### 4. Buffer, fatigue and readiness

```
B_t = B_(t-1) + (L_t - B_(t-1)) * (1 - e^(-1/42))
F_t = F_(t-1) + (L_t - F_(t-1)) * (1 - e^(-1/7))
```

B is the buffer (6-week average), F is fatigue (1-week average), L is daily load. Form = B − F.

Readiness (0–100) starts at 60 + 80 × form / B, clamped, then:

- Resting HR at least 5 bpm above its 14-day baseline: −10; at least 8 bpm: −20
- Sleep under 6 hours: −10
- An "unwell" stop in the last 48 hours: capped at 25 until the user confirms they feel fine

### 5. From readiness to a session

| Readiness | Session | Target session load |
| --- | --- | --- |
| 70–100 | Normal, may progress | 1.15 × baseline |
| 40–69 | Normal | 0.9 × baseline |
| 25–39 | Light | 0.6 × baseline |
| 0–24 | Rest, or an easy walk | none |

Baseline = the median load of the user's last 6 completed sessions, so it shrinks after a break. Ramp guard: the week's planned session load stays within 110% of the previous week's actual plus a small floor, so restarting from zero is possible. A 10-minute easy option is always offered.

## Session planner and exercise library

The planner builds each session from progression ladders: every movement pattern has a ladder of exercises from easy to hard, and each exercise keeps its own current target, so progress is per exercise, not per plan.

### Library rules

- Positions allowed: `standing`, `chair`, `bed`, `outdoor`. Never the floor.
- Equipment allowed: `none`, `chair`, `counter`, `wall`, `band`, `band+door-anchor`.
- Every exercise has Dutch name and instructions, a metric (reps or seconds), a rep or time range, and links to its easier and harder version.
- The library is seed data (JSON in the repo), loaded into the `exercise` table at startup.

### Starting ladders

| Pattern | Easy → hard |
| --- | --- |
| Push | Push-ups against the wall → against the counter → against a sturdy table → counter push-ups with a slow 3-second lowering |
| Legs | Sit-to-stand with hands → without hands → slow sit-to-stand → split squat holding the counter → reverse lunge |
| Hinge | Bridge on the bed → bridge with a pause → single-leg bridge on the bed → band good morning |
| Pull | Band row, light tension → band row, more tension → single-arm band row → band pull-apart added |
| Core | Wall plank on hands → counter plank → dead bug on the bed → standing band press-out (Pallof) |
| Calves | Calf raises holding the counter → slow calf raises → single-leg calf raises |
| Cardio | March in place → step-touch → running in place / jumping jacks (low-impact version by default) |

### Building today's session

1. **Kind:** suggest outdoor walk/jog when the forecast has a dry window of at least 30 minutes between 08:00 and 20:00 and readiness is 25 or higher; otherwise indoor. The other kind is always offered as an alternative.
2. **Indoor:** pick 4–6 exercises covering push, legs, pull, hinge and core, avoiding the same exercise three days running. Cardio is the warm-up and cool-down.
3. **Size:** each exercise starts at its current target; add or remove rounds and rest until the estimated load matches the target from the model. Estimated load = minutes × an intensity factor per ladder level, later recalibrated from synced heart rate during sessions.
4. **Outdoor:** walk/jog intervals. Progression runs from walking only, to 30 s jog / 2:30 walk, to 1:00 / 2:00, and onward. Total time follows the target load.

### Progression and feedback

| Signal | Effect |
| --- | --- |
| Exercise done as prescribed 3 sessions in a row | +1 rep or +5 s; at the top of its range, move to the harder version at the bottom of its range |
| "Makkelijker" tapped twice in a row | Step back one level |
| Stop: out of breath | Next 3 sessions: 15% lower target, longer rests, outdoor jog blocks 20% shorter |
| Stop: muscles done | That exercise: 20% fewer reps, or one level easier |
| Stop: something hurts | That exercise is paused until the user re-enables it; the planner swaps in another exercise from the same pattern |
| Stop: dizzy, chest pain or unwell | Only rest or an easy walk is offered until the user confirms they feel fine; the stop screen shows the safety message |
| Session completed | Logged with the actual items done; its load comes from synced heart rate once available, otherwise from the estimate |

## Session player

Sessions run in a foreground service with a persistent notification, so timers, voice and beeps keep going with the screen off and the phone in a pocket. Everything needed is cached on the phone; no network is required during a session.

**Indoor**

- One exercise at a time: name, position, short instruction, target (reps or a countdown), set counter, progress bar, "Hierna" preview.
- Buttons: "Makkelijker" (swap to the easier version for this set), "Klaar, volgende", and the stop button.
- Timed exercises count down with voice: start, halfway, last 5 seconds.

**Outdoor walk/jog**

- Big phase word (JOGGEN / WANDELEN), countdown, round counter and an interval bar.
- Cue modes: Stem, Piepjes, Beide (default). Three short beeps before each switch; one long beep = jog, two long = walk.
- Voice lines in Dutch, for example "Joggen, één minuut." / "Wandelen. Twee minuten, rustig aan." / "Je bent halverwege."
- Buttons: Pauze, "Rest wandelen" (turns all remaining jog blocks into walking) and the stop button.
- Audio ducks other playback (music, podcasts) instead of pausing it.

**Stop button (both players)**

- Always visible, large, red: "Te veel, ik kan niet meer". One tap stops the session immediately, with no confirmation dialog.
- The stop screen asks for one reason (out of breath / muscles done / something hurts / dizzy, chest pain or unwell) and says how the next sessions will change.
- "Dizzy, chest pain or unwell" shows: stop and sit down; call 112 for chest pain or dizziness that doesn't pass within a few minutes; check with the GP before training again.
- Then: a 2-minute slow walk to cool down, or end the session. The stop event is stored locally and synced later.

## Daily message

Once a day, after the model has run, the backend asks Claude for a short Dutch explanation of today's suggestion. Claude explains the numbers; it never changes them.

- **Input:** today's readiness and its reasons (load yesterday vs usual, resting HR vs baseline, sleep, coverage), the chosen session and its alternatives, recent stop reasons, and the buffer trend. Structured JSON only; no raw samples.
- **Output:** a headline (max 5 words, e.g. "Rustig aan vandaag") and at most 3 short reason lines, as JSON.
- **Tone:** plain, friendly, never guilt-tripping about skipped days, framed around building a buffer for daily life.
- **Guardrails:** no medical claims or diagnoses; anything about chest pain or dizziness only repeats the fixed safety text. If the API call fails or returns invalid JSON, a template message built from the same reasons is used.
- **Model and key:** model name and API key in config/secret; one call per day, so cost stays negligible.

## Screens

The mockups in `docs/mockups/` are the visual reference: dark theme, ginger accent `#F08A3C`, teal `#4FC3B0` for readiness and done states, red `#C9353A` for the stop button, Space Grotesk headings and Inter body text. Each file is design-canvas source: HTML with template placeholders, so it does not render on its own. Read the markup for exact Dutch copy, colours, sizes and spacing; exercise texts sit in the script arrays. The online canvas is [GemberFit app mockups](https://claude.ai/artifact/AVYu4GXXt5MocvCZNQfoVs).

| Screen | File | What it shows |
| --- | --- | --- |
| Vandaag | `Main.dc.html` | Readiness and reasons, today's session, lighter / rest buttons, outdoor alternative, bottom navigation |
| Check-in | `CheckIn.dc.html` | 1–5 day rating when the band was off most of the day |
| Training binnen | `IndoorSession.dc.html` | Indoor player with easier version and stop button |
| Te veel | `TooMuch.dc.html` | Stop reasons, adjustment message, safety message |
| Wandelen/joggen | `OutdoorRunWalk.dc.html` | Interval player, cue modes, stop button |
| Voortgang | `Progress.dc.html` | Buffer vs fatigue chart, week overview, step-lock data note |
| System overview | `System.dc.html` | How phone and backend fit together (design reference, not an app screen) |

Not mocked yet: the exercise library screen (browse, pause and re-enable exercises) and settings (cue mode, voice on/off, HR max, age, backend URL and token).

## Deployment on gembernodes

The backend ships like the other cluster apps: a container image, manifests in the Flux GitOps repo, secrets from the 1Password operator.

- **Workload:** one Deployment (1 replica), a Service, and an Ingress on ingress-nginx. Health endpoint at `/healthz` for probes.
- **Database:** PostgreSQL with EF Core migrations applied at startup. Use an existing cluster Postgres if there is one, otherwise a single-instance StatefulSet.
- **Backups:** a nightly `pg_dump` CronJob writing to the QNAP-backed storage that already goes to Backblaze B2. Raw Health Connect data cannot be re-fetched beyond Health Connect's own retention, so backups matter.
- **Secrets (OnePasswordItem):** device token, Anthropic API key, database connection string.
- **Jobs:** the daily model and planner run as a hosted service inside the app at 04:00 Europe/Amsterdam, plus on demand after a sync that touches past days.
- **Android app:** a signed release APK, installed by sideloading. No Play Store. Backend URL and token are entered once in settings.

## Milestones and acceptance criteria

Build in this order; each milestone is usable on its own and ends with a check against real data.

1. **Data pipeline.** Android app with permissions, backfill and hourly sync; backend ingest; records visible in Postgres.
   - Done when: a week of real heart rate, steps and sleep arrives with no duplicates after forcing several retries, and a record deleted in Health Connect disappears from the backend.
2. **Model.** Cleaning, step-lock check, daily load, coverage, buffer, fatigue and readiness, with unit tests on fixed sample days.
   - Done when: recomputing all history twice gives identical `daily_metrics`, and Saturday 5 December 2026 shows step-lock minutes.
3. **Plan and indoor player.** Exercise seed data, planner, Vandaag screen, indoor player, stop button and stop screen, offline event queue.
   - Done when: a full indoor session runs in airplane mode and its log and any stop event sync afterwards.
4. **Outdoor player.** Interval player with Dutch voice and beeps in a foreground service, weather-based suggestion.
   - Done when: a 20-minute walk/jog runs with the screen off and music playing, with every cue on time.
5. **Feedback and progression.** Stop reasons, "Makkelijker" and completions change future sessions as specified; check-in on low-coverage days.
   - Done when: three test scenarios behave as specified — a skipped week shrinks the next session, a "something hurts" stop pauses that exercise, a heavy day lowers the next suggestion.
6. **Progress and daily message.** Voortgang screen and the Claude-written message with template fallback.
   - Done when: the message never contradicts the numbers on screen, and the app still works with the API key removed.

## Open questions and later ideas

**To decide before building**

- [ ] Exposure: is the backend reachable from outside home (a gemberkoekje.nl subdomain with TLS), or LAN only, with syncs catching up when home?
- [ ] Weather source: Open-Meteo assumed; KNMI or Buienradar instead?
- [ ] Container registry and CI for the backend image.
- [ ] Age and HR max for the load formula (entered in settings).
- [ ] Set the band's all-day heart rate measurement to every minute in Mi Fitness.

**Later**

- Optional live heart rate from a Bluetooth sensor (standard Heart Rate Service), for example a chest strap or a band that broadcasts.
- Home Assistant sensors for readiness and today's plan.
- Mocks for the exercise library and settings screens.
