# Kluskat — phase notes

_To understand this, start by reading [DESIGN.md](DESIGN.md) (what and why), then
`Kluskat.application/Kiezen/KlusKiezer.cs` + `Sessie.cs` (the whole "one klus at a time" rule set),
then `Kluskat.WebApp/Pages/Index.cshtml(.cs)`. [DEPLOY.md](DEPLOY.md) has the cluster steps._

## Phase 1 — core loop (2026-10-28)

### What shipped

- The klus screen: one klus, **Gedaan! / Geen zin / Geen tijd**. Nothing ever counts what is left.
- The win screen: happy hopping cat, square confetti, "Deze week: N klusjes", **Nog eentje** /
  **Klaar voor nu**, and an "Oeps, niet gedaan" undo.
- "Niks te doen" (sleeping cat + "Toch iets doen?" to get ahead) and "Dat was het voor nu"
  (everything due was skipped; "Laat ze nu toch zien" ends the skip window).
- Beheer: list, add, edit, "gedaan op" fix-up, schrappen. No due dates shown, on purpose.
- One-password sign-in, 365-day sliding cookie, rate-limited form, key ring in Postgres.
- The seed: 64 klussen from the sheet (DESIGN.md §7 plus the user's answers: the three Diepe
  closets are split into planken 1–3 / 4–6 / bovenkast; windows in keuken/kattenkamer/hobbykamer
  are middel, woonkamer/slaapkamer groot). Staggered on first start.
- The cat is redrawn as a 26×22 pixel sprite (the first mock-up was "a bit MS Paint"), rendered as
  inline SVG with three poses and a CSS blink. Icons are generated from the same sprite.
- 44 specs (picker, sessie, stagger, aggregate, handlers end to end, sprite, password, calendar,
  event schema guard). Verified in the browser: sign-in, skip, Geen tijd cap + hint, Gedaan, win
  screen, undo, alles-overgeslagen, vrijgeven, Klaar, Beheer, light and dark. Container
  smoke-tested on Linux.

### Decisions

- **Template = werkplaats/plotboek**, with the projects/ house style on top (warnings as errors,
  `Proj0039` silenced for that reason in `.globalconfig`).
- **Skips are server-side and device-independent**: one `Sessie` document, worn off 3 hours after
  the last *tap* (looking is not a tap). A skip also lands on the klus stream (`KlusOvergeslagen`)
  so phase 2 can give a bravery bonus.
- **Geen tijd caps to one size below** the klus on screen (klein stays klein); the cap only
  tightens and survives a Gedaan until the window wears off.
- **Deterministic order** (most behind relative to own interval, then smaller, then older). That is
  what makes "a skipped klus comes back first" free: nothing is reshuffled.
- **Completions entered on Beheer don't count as Voltooiing** (they were not "played"); phase 2
  can still read them from the stream (`KlusGedaan.ViaBeheer`).
- **Data-protection keys in Postgres** (`MartenXmlRepository`), unencrypted — accepted for a
  one-user app; the pod has no volume.
- **Razor Pages, no Blazor**: a one-button phone app should not hold a websocket circuit.

### Gotchas

- **Qowaiv.DomainModel 3 aggregates are immutable**: `klus.Gedaan(...)` returns a *new* `Klus`;
  the instance you called it on is unchanged. Always continue with `result.Value`.
- **Marten compares JSON `DateTime` as `timestamp without time zone`**; Npgsql refuses a UTC-kind
  parameter for it (500 on the win screen). Pass `DateTime.SpecifyKind(x, Unspecified)` — every
  stored value is UTC anyway. (Since phase 2 nothing queries by date any more; the log is loaded
  whole and scored in memory.)
- **Marten 9 has no sync `SaveChanges`**; `IXmlRepository` is sync by contract, so the key ring
  blocks on the async call with a justified `S4462` suppression.
- **StyleCop 1.1.118 doesn't know target-typed `new()`** (SA1000) — write the type out.
- **NUnit reuses one fixture instance** across tests; specs with in-memory state carry
  `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]`.
- **The preview tool reads `C:\git\.claude\launch.json`**, not one inside the repo; the `kluskat`
  entry lives there.
- .NET 10's generated `Program` is already public — don't add `public partial class Program`
  (it trips QW0005/S1118).

### File map

| Where | What |
|---|---|
| `Kluskat.core/Models/Klus.cs` | The aggregate: Toevoegen, Aanpassen, Gedaan, Terugdraaien, Overslaan, Schrappen |
| `Kluskat.core/Events/KlusEvent.cs` | All six events (frozen by `KlusEvent_schema_guard_specs`) |
| `Kluskat.core/Models/Kalender.cs` | Europe/Amsterdam conversions: today, week start, midnight |
| `Kluskat.application/Kiezen/` | `KlusKiezer` (the picker), `Sessie` (skip window), `Keuze` |
| `Kluskat.application/Startvulling/Spreiding.cs` | The staggered fresh start |
| `Kluskat.application/Commands/`, `Queries/` | One record + one handler each |
| `Kluskat.application/ReadModels/` | `KlusOverzicht`, `Voltooiing` (completion log), `Overwinning` |
| `Kluskat.infrastructure/Adapters/` | Marten stores + the data-protection key ring |
| `Kluskat.infrastructure/Services/startvulling.json` | The seed list |
| `Kluskat.WebApp/Kat/KatSprite.cs` | The pixel cat (grid + pose overrides → SVG) |
| `Kluskat.WebApp/Pages/` | Index (klus), Gedaan (win), Klaar, Aanmelden, Fout, Beheer/* |
| `Kluskat.WebApp/wwwroot/` | `site.css` (tokens + dark mode), `feest.js` (confetti), manifest, icons |
| `../.github/workflows/kluskat-build-and-push.yml` | CI: build + test, then publish + image to GHCR |

## Phase 2 — gamification (2026-10-28)

_Start with `Kluskat.application/Spel/Spelregels.cs` (every rule), then `Pages/Gedaan.cshtml` (the
celebration) and `Pages/Profiel.cshtml`._

### What shipped

- **XP**: klein 10 / middel 25 / groot 50; **+50% "dapper"** for a klus skipped in the 3 days
  before; **+5** for the first klus of a (local) day. Itemised on the win screen.
- **Levels**: level *n* takes `60 + 20·(n−1)` XP. Badge "Lv N" with a mini XP bar top-left on the
  klus screen (links to the profile), plus the streak flame top-right once there is a streak.
- **The cat grows**: kitten (lv 1–4, 3×3 eyes, 5 px/pixel) → cat (5–14, 6 px) → majesty (15+,
  lynx ear tufts, a cream ruff, twinkling sparkles, 7 px).
- **Wardrobe**: feestmuts (lv 2), strikje (4), bril (6), bloemetje (8), sjaal (10), koksmuts
  (12), kroon (15) — pixel layers on the sprite; chosen on the profile ("De kast"), worn on every
  screen.
- **22 achievements** (`Trofeeen.Alle`), incl. **Welkom terug** for coming back after 14 days.
- **Forgiving weekly streak**: a Monday–Sunday week counts with ≥ 3 klussen; every 4 counted weeks
  earn a freeze (max 2) that a short week spends instead of breaking the streak. The running week
  never breaks it. "Deze week telt mee voor je reeks!" on the win screen when it tips over.
- **Win screen**: +XP with bonus chips, an XP bar that animates from before to after, a level-up
  card (with the cat's growth and the unlocked accessory), a card per new trophy.
- **Profile** (`/Profiel`): level + XP, klussen / deze week / reeks / bevriezingen, the wardrobe,
  the trophy shelf (earned in colour, the rest greyed).
- **Dev gallery** `/Dev/Katten` (Development only, 404 elsewhere): every form × pose × accessory.
- 79 specs (35 new). Verified in the browser: XP + bonuses, Eerste klus/Dapper/Nachtbraker
  unlocks, streak tipping at the 3rd klus, level 2 + feestmuts unlock, dressing the cat, dark mode.

### Decisions

- **Everything is computed** from the `Voltooiing` log (`Spelregels.Bereken`) on each request —
  no player aggregate, no stored XP. A rule change re-scores history; undo just removes the entry.
  Only the *choice* of accessory is stored (`Profiel` document).
- `Voltooiing` now snapshots `IntervalDagen`, `Dapper` and `KeerOvergeslagen` at completion time,
  taken from the klus **before** the Gedaan (the aggregate counts skips since the last Gedaan).
- The win screen scores the log with and without the latest completion of that klus, so a refresh
  celebrates the same thing again instead of showing nothing.
- An accessory the cat can no longer wear (an undo dropped the level) is silently taken off.
- No loot drops, no reward shop, nothing that ever goes down except the streak (as agreed).

### Deployed (2026-10-29)

Live at https://kluskat.gemberkoekje.nl, image `kluskat:440705834b7fdf544d83fd238aa69e63d64a5112`
(gembernodes PR #99). First start seeded 64 klussen; Let's Encrypt certificate issued; the Dev
gallery answers 404 in production. Next deploys: push main, wait for the image, bump the tag in
gembernodes `apps/kluskat/deployment.yaml`.

### Gotchas

- Sprite layering order matters: base → form → pose face → accessory. Glass (`~`) only tints fur
  (`a b c s k`), so closed eyes and outlines show through the bril.
- Static assets are served from the build manifest: a CSS change needs a rebuild/restart of the
  dev server to show up.
- Old local `Voltooiing` docs (from before phase 2) lack the new fields; they read as 0/false.
  Production has no data yet, so no migration was needed.
- Positional public records trip Qowaiv `QW0016`; use `required` init properties.

## Phase 3 — longest due first (2026-11-17)

_Start with `Kluskat.application/Kiezen/KlusKiezer.cs` (`Volgorde`) and DESIGN.md §3, which keeps
the reasoning and the numbers._

### Why

The user: kitchen vacuuming came round again while the toilet and the bathroom had never been
offered. The live log (11 completions in 19 days, no skips) replayed through the old rule showed
every pick was its correct first choice: the code matched the design. The design was the problem.
"Most behind relative to the interval" makes a weekly chore fall behind twice as fast as a
fortnightly one, and at ~4 chores a week against the ~20 the list asks, the ten weekly chores took
every slot. The user doesn't mind missing intervals ("anything I do is more than the nothing I did
before"), only being reminded of everything.

### What changed

- The picker orders by **earliest due date** (`VolgendeKeer`), i.e. longest due in plain days.
  Ties as before: smaller, then done longest ago, then name. "Toch iets doen?" gets the chore due
  soonest.
- `KlusOverzicht.Achterstand` is gone (nothing else used it).
- Specs: the first picker spec flipped (a yearly chore 30 days late now beats a weekly one 3 days
  late), plus the live case as its own spec. 80 specs.
- No data change: the order is computed on every request, so the deployed list re-sorts itself.

### Projection (steady state at 4 a week, from the live state)

| | old rule | longest due first |
|---|---|---|
| Keuken stofzuigen | ~35 days | ~67 days |
| WC schoonmaken | ~68 days | ~72 days |
| Douche schoonmaken | ~138 days | ~85 days |

At 14 a week both rules stay close to the intervals (10/21/41 against 12/19/33 days). The live
queue right after the change starts with waterkoker, koelkast leeghalen, **WC schoonmaken**,
afzuigkap, kattenbak; the bathroom sink is 14th.

### Gotchas

- The live database is **`KlusKat`** (capitalised) on the CloudNativePG cluster, pod `postgres-1`
  in namespace `postgresql`; `flux-system/postgresql` is an ExternalName to it. Read it without a
  password: `kubectl -n postgresql exec postgres-1 -c postgres -- env
  PGOPTIONS="-c default_transaction_read_only=on" psql -d KlusKat` (from Git Bash, prefix
  `MSYS_NO_PATHCONV=1`).
- The staggered start leaves fake `LaatstGedaan` dates (a 14-day chore due on day 0 "was done"
  14 days before). Chores due on the same day tie on the date and fall to the smaller size, then
  to the older fake date, so the yearly and 84-day chores due on day 0 sort before the WC.

### File map

| Where | What |
|---|---|
| `Kluskat.application/Kiezen/KlusKiezer.cs` | `Volgorde`: earliest due first; the remarks say why |
| `Kluskat.application/ReadModels/KlusOverzicht.cs` | `Achterstand` removed |
| `Kluskat.test/Kiezen/KlusKiezer_specs.cs` | flipped first spec + the live case |
| `DESIGN.md` §1, §3 | the new rule, the old one, and the reason |

## Phase 4 — weekly until done once (2026-11-26)

_Start with `KlusKiezer.Urgentie` and DESIGN.md §3, then `Services/LeesmodelVernieuwingService.cs`._

### Why

Nine days of longest due first (8 chores done, the WC among them; the kattenbak skipped twice)
did what was asked, but the user wanted a middle between the two rules: things nobody remembers
doing should come before a weekly chore comes round again, and once a chore has really been done,
keeping intervals is fine. Longest due first would have stretched the weekly chores to ~50 days for
good.

### What changed

- **`Klus.KeerGedaan`**: +1 per `KlusGedaan` (klus screen or Beheer), −1 per undo. Derived from
  the existing events, so no new event and the schema guard is untouched.
- **`KlusOverzicht.KeerGedaan`** + `OoitGedaan`; `Van` copies it.
- **`KlusKiezer.Urgentie`**: done at least once → `(now − lastDone) ÷ interval`; never done →
  `1 + (now − dueDate) ÷ 7 days` (`NooitGedaanIntervalDagen`). Among never-done and weekly chores
  that is exactly longest due first; after a chore's first completion it is the old rule.
- **`LeesmodelVernieuwingService`** runs at every start, after the seed: replays each klus stream,
  stores the `KlusOverzicht` documents that differ, and logs `Leesmodel vernieuwd: N van M` when
  it wrote anything. Without it the live documents (written before `KeerGedaan` existed) would read
  0 and the 18 chores already done would count as never done. On the first start of this release
  expect N = the number of chores done at least once (18 on 2026-11-26).
- Specs: the old-rule spec is back for done chores, plus never-done-counts-as-weekly, the live
  case (WC never done beats vacuuming done 19 days ago), once-done-keeps-its-interval, and
  `KeerGedaan` counting with undo. 83 specs.

### Verification

Build clean, 83 specs. The refresh ran against a throwaway `postgres:17`: first start seeded 64
and wrote nothing; after stripping `KeerGedaan` from every document and corrupting four by hand,
the next start logged `4 van 64 klussen bijgewerkt` and restored them (documents only missing the
field read as 0 and were rightly left alone); a third start wrote nothing.

### Gotchas

- `dotnet run` takes its URL from `launchSettings.json` (8082) even with `ASPNETCORE_URLS` set.
- The refresh compares records (`vers != bestaand`); `DateTime` equality ignores `Kind`, so a
  reloaded document compares equal to a fresh projection.
- With 46 of 64 chores never done on 2026-11-26, the start-up backlog keeps kitchen vacuuming away
  for ~6 weeks at 5 a week. That is the asked-for trade; `NooitGedaanIntervalDagen = 14` would halve
  it at the cost of a later bathroom.

### File map

| Where | What |
|---|---|
| `Kluskat.core/Models/Klus.cs` | `KeerGedaan` |
| `Kluskat.application/ReadModels/KlusOverzicht.cs` | `KeerGedaan`, `OoitGedaan` |
| `Kluskat.application/Kiezen/KlusKiezer.cs` | `Urgentie`, `NooitGedaanIntervalDagen`; the remarks say why |
| `Kluskat.infrastructure/Services/LeesmodelVernieuwingService.cs` | start-up re-projection |
| `Kluskat.WebApp/Program.cs` | registers and runs it after the seed |
| `Kluskat.test/Kiezen/KlusKiezer_specs.cs`, `Models/Klus_specs.cs`, `TestHelpers/Fixtures.cs` | the specs |
| `DESIGN.md` §1, §3 | the rule, the two before it, and the reasons |

## Phase 5 — accounts and households (maatjes slice 1, 2026-11-30)

_Start with DESIGN.md §8 (the maatjes design and its slices), then
`Kluskat.infrastructure/MartenDb/MartenOpties.cs` + `HuishoudenSessies.cs` (how a household becomes
a Marten tenant), then `Kluskat.WebApp/Aanmelding.cs` and `Pages/Aanmelden.cshtml.cs` (sign-in)._

### Why

A friend wants her own Kluskat with a rabbit and to cheer the user on (DESIGN.md §8; mock in
`mock/`). Slice 1 lays the ground: accounts instead of one password, every account its own
household, and everything from the one-user days moved to the owner. Nothing visible changes except
the sign-in page.

### What shipped

- **Sign-in with Google or Microsoft.** The provider's answer lands in a 10-minute external cookie;
  `/Aanmelden?handler=Terug` turns it into an `Aanmelden` command and signs in with Kluskat's own
  year-long sliding cookie, which names the account (`kluskat:gebruiker`). Google is required
  outside Development, Microsoft only shows when configured. The password page is gone.
- **Accounts** (`Gebruiker`, shared document): sign-ins as `provider:subject`, address, name, owner
  flag. `EigenaarVastleggen` makes the owner at every start from `Auth:Eigenaar`; `Aanmelden` opens
  the account of a known sign-in, links a first **Google** sign-in with a verified matching address
  to the owner, and turns everyone else away ("alleen op uitnodiging"). Invites are slice 2.
- **Households as Marten tenants.** `HuidigHuishouden` (scoped) is chosen per request from the
  cookie; `HuishoudenSessies` opens every household session for it and throws when none was chosen.
  The four household documents are conjoined multi-tenanted; the event store is not (see below).
  `MartenKlusRepository` only loads a klus whose overview is in the household.
- **The move** (`VerhuisService`): at every start, after the schema update, one transaction moves
  whatever sits in Marten's default tenant (household documents, streams, events) to the owner.
- Start-up runs per household: the owner's seed on an empty household, the read-model refresh for
  every household. Old password cookies are rejected (`Aanmelding.ControlerenAsync`), so every
  device signs in once.
- Development-only "Inloggen als" form on the sign-in page (404 elsewhere); Beheer shows who is
  signed in.
- 99 specs (16 new, the 4 password specs gone): sign-in rules and owner set-up in memory, claim
  mapping, and six on a real PostgreSQL via Testcontainers (households isolated, a cross-household
  append refused, own sessie/profiel per household, no household = throw, account look-ups, the
  move of one-user data that stays playable and runs only once).

### Verification

Build clean, 99 specs. In the browser (Development, throwaway Postgres): a stranger is turned away,
the owner signs in and plays, Beheer names the account, sign-out works, the sign-in survives a
restart. With dummy client ids both provider buttons render and the challenges go to
`accounts.google.com/…&redirect_uri=…/signin-google` and `login.microsoftonline.com/common/…`;
an unknown provider gets a 400. **Rehearsal on a copy of the live database** (pg_dump, read-only):
today's image showed level 4, 300 XP, 19 klussen, a 3-week streak, 3 trophies and the feestmuts;
the new image moved 234 rows (64 + 19 + 1 + 1 overviews/completions/sessie/profiel, 64 streams,
85 events), turned the old cookie away, showed the very same profile and klus after the dev sign-in,
and a Gedaan + undo on a moved stream wrote two events under the owner. The copy was deleted
afterwards.

### Decisions

- **The event store keeps its single-tenant schema.** A prototype showed Marten 9.14 cannot migrate
  an existing event store to conjoined tenancy: the generated migration adds
  `fkey_mt_events_stream_id_tenant_id` twice and rolls back (safely). Hand-written DDL on the
  history was not worth it: Marten stamps `tenant_id` on streams and events anyway and its append
  function refuses a session of another tenant ("The tenantid does not match the existing stream"),
  and stream ids are random Guids. The move only updates `tenant_id` values.
- **Tenant id = the account Guid as 32 hex digits** (`HuishoudenSessies.TenantVan`). Logs print the
  account as a Guid, so it matches the `id` of `mt_doc_gebruiker` and the tenant at a glance.
- **The owner is claimed by address only once, and only via Google**: Microsoft accounts can carry
  any address. After that the sign-in subject is what counts; changing `Auth:Eigenaar` lets one more
  Google account link to the owner.
- **Nothing above the stores knows about households**: handlers and pages are unchanged.
- The sign-in rate limit went from 10 to 30 per 5 minutes per address: a sign-in is now three
  requests (page, hand-off, return), sign-out shares the page, and a household shares an address.
- The Google user info is mapped for both `email_verified` (v3) and `verified_email` (v2).

### Gotchas

- `TenancyStyle` lives in `JasperFx.MultiTenancy`, `StorageConstants.DefaultTenantId` in `JasperFx`.
- With single-tenant events, a tenanted session still writes its tenant into `mt_streams` /
  `mt_events`; an untenanted (`*DEFAULT*`) session can no longer append to a moved stream. That is
  also why the previous image cannot run on a moved database (DEPLOY.md has the safety copy).
- `ApplyAllConfiguredChangesToDatabaseAsync` now runs at start-up: the move needs the `tenant_id`
  columns on the document tables before it runs.
- The rate limiter covers every handler of `/Aanmelden`, sign-out included; a burst of test clicks
  hits 429 and looks like a sign-out that did nothing.
- `extern` is a C# keyword. Headless Edge has a minimum window width (~500 px), so a 390 px
  screenshot is cropped, not overflowing.

### File map

| Where | What |
|---|---|
| `Kluskat.core/Models/Ids/GebruikerId.cs` | The account (and household) id |
| `Kluskat.application/Gebruikers/` | `Gebruiker` (account document), `HuidigHuishouden` (scoped choice) |
| `Kluskat.application/Commands/Aanmelden*.cs`, `EigenaarVastleggen*.cs` | Sign-in rules, owner set-up |
| `Kluskat.application/Ports/IGebruikerStore.cs` | Account port |
| `Kluskat.infrastructure/MartenDb/MartenOpties.cs` | The Marten set-up, shared with the specs; why events stay single-tenant |
| `Kluskat.infrastructure/MartenDb/HuishoudenSessies.cs` | Household → tenant sessions |
| `Kluskat.infrastructure/Adapters/Application/*` | Household stores on `HuishoudenSessies`; `MartenGebruikerStore` |
| `Kluskat.infrastructure/Services/VerhuisService.cs` | The move to the owner |
| `Kluskat.WebApp/Aanmelding.cs` | Schemes, claims, cookie principal, claims → command, old-cookie check |
| `Kluskat.WebApp/Pages/Aanmelden.cshtml(.cs)` | Provider buttons, the way back, dev sign-in, sign-out |
| `Kluskat.WebApp/Program.cs` | Auth wiring, scoped persistence, household middleware, per-household start-up |
| `Kluskat.test/Commands/Aanmelden_specs.cs`, `Web/Aanmelding_specs.cs`, `Postgres/Huishoudens_specs.cs` | The new specs |
| `mock/` | The maatjes mock (sprite JS port + rabbit draft), for the later slices |
| `DEPLOY.md` | Google/Microsoft set-up, 1Password fields, the first deploy with accounts |

## Phase 5a — public pages for Google's consent screen (2026-11-30)

Google's branding page asks for a home page, a privacy policy and terms of service on an
authorized domain. Three anonymous pages, each in Dutch with an English part below:
`/Over` (what Kluskat is, the way in), `/Privacy` and `/Voorwaarden`, linked from the sign-in page
and from each other. They show the owner's address (`Auth:Eigenaar`) as the contact, read at run
time so it stays out of this public repository.

- The privacy policy describes what the app really keeps (the provider's account id, address and
  first name; the chores and game state; three necessary cookies; a database on a private server in
  the Netherlands) and carries Google's Limited Use statement. **Change it together with the app**:
  slice 3 (maatjes see each other's done chores) needs a line here.
- Publishing the consent screen with only the basic scopes needs no verification; the links make it
  complete and are needed should a logo or verification ever come.
- Verified: anonymous 200 on all three, a signed-in page still redirects, screenshots in light mode.

| Where | What |
|---|---|
| `Kluskat.WebApp/Pages/Over.cshtml(.cs)`, `Privacy.cshtml(.cs)`, `Voorwaarden.cshtml(.cs)` | The pages |
| `Kluskat.WebApp/Pages/Aanmelden.cshtml` | Footer links |
| `Kluskat.WebApp/wwwroot/css/site.css` | `.tekstpagina` |
| `DEPLOY.md` step 2 | The URLs for Google's branding page |

## Phase 6 — invites, a second household, the rabbit (maatjes slice 2, 2026-11-30)

_Start with DESIGN.md §8.1 and §8.3, then `Kluskat.application/Commands/AanmeldenHandler.cs` (the
sign-in rules, now with invites), `Gebruikers/Uitnodigingen.cs`, and `Kluskat.WebApp/Kat/DierSprite.cs`._

### What shipped

- **Invites.** The owner's profile has a "Maatjes" card: "Maak een uitnodiging" makes a link (a
  128-bit token, one use, 7 days) with Kopiëren and Delen (the phone's share sheet; hidden where the
  browser has none) and Intrekken. While an invite is open, asking again hands out the same one.
  Only the owner may invite.
- **The invite page** `/Uitnodiging/{token}` (anonymous, rate limited): signed out and open, the
  approved welcome with both animals and the provider buttons; your own link, "Dit is je eigen
  uitnodiging"; signed in as someone else, "Maatjes worden"; used, withdrawn, expired or unknown,
  one "Deze link werkt niet meer" screen with the inviter's animal asleep.
- **New accounts.** The token rides through Google or Microsoft in the challenge properties;
  `AanmeldenHandler` turns an unknown sign-in with an open invite into a new account (its own
  household), spends the link and stores the pair (`Maatschap`). A known account following a link
  just becomes a maatje.
- **"Wie helpt jou?"** (`/Welkom`): a new account picks Kat or Konijn and its name; the klus screen
  sends it there until it has. Picking seeds the 27-chore starter list and renews the cookie.
- **The rabbit** in C#: `KatSprite` became `DierSprite` with a `Tekening` per animal (shared
  renderer, CSS classes and canvas); all forms, poses and the seven accessories, plus a head crop
  for lists. `/Dev/Katten` shows both animals.
- **Per animal**: sprites on every page, "Het konijn is tevreden" and friends
  (`Weergave.HetDier`), rabbit cheers ("Hop hop!"), and the layout links `manifest-konijn` and the
  rabbit icons, so her home-screen app is "Kluskonijn".
- The maatjes card lists each side's maatjes (name, animal, since when) for everyone who has one;
  the invite button only for the owner. The owner gets the cat explicitly at start-up.
- The privacy page says maatjes see each other's name and animal.
- 134 specs (35 new): invite rules and tokens, invite sign-ins (new household, spent, expired,
  unknown, own link, known account), making and withdrawing, the welcome, the maatjes card, the
  invite page query, the rabbit sprite, the starter list, and the new stores on Postgres.

### Verification

Build clean, 134 specs. End to end against a throwaway Postgres (Development sign-in): the owner
invites (link "tot maandag 7 december"), opens their own link (own-invite screen), Sanne opens it
signed out (welcome), signs in through it, lands on the welcome, is refused without an animal, picks
the rabbit, gets her own 27 chores (the owner keeps 64), sees the young rabbit, the Kluskonijn
manifest and the rabbit win screen; each profile lists the other; copy and withdraw work; the spent
and a made-up link show "werkt niet meer"; a stranger without a link is still turned away.

### Decisions

- **The animal lives on the account and in the cookie**, not in the household: maatjes see it, and
  the layout needs it for the manifest on every page without a lookup.
- **A missing animal claim reads as the cat** (cookies from before slice 2); an explicit `None`
  means "still has to choose".
- **Changing the animal later moves to slice 4** (fur colours), so the profile gets one section for
  the animal's look.
- **The pair is stored now** (`Maatschap`, shared), so slice 3 only adds the page and the cheers.
- A household's documents stay in its tenant; invites and pairs are shared documents like accounts.

### Gotchas

- StyleCop 1.1.118 does not know `required` (SA1206 wants it before `public`): the drawing record
  uses init properties with empty defaults instead.
- An empty command record trips Sonar S2094; `UitnodigingMaken` carries a justified suppression.
- `[hidden]` loses to `.knop { display: block }`: `site.css` now has `[hidden] { display: none !important; }`.
- The pane's desktop Chromium has no `navigator.share`, so "Delen" only shows on phones.

### File map

| Where | What |
|---|---|
| `Kluskat.core/Enums/Dier.cs` | Kat, Konijn |
| `Kluskat.application/Gebruikers/Uitnodiging.cs`, `Maatschap.cs`, `Uitnodigingen.cs` | Invites, pairs, using an invite |
| `Kluskat.application/Commands/Uitnodiging*`, `WelkomAfronden*`, `AanmeldenHandler.cs` | Making, withdrawing, taking invites; the welcome; sign-in with invites |
| `Kluskat.application/Queries/UitnodigingOphalen*`, `MaatjesOphalen*` | The invite page, the maatjes card |
| `Kluskat.infrastructure/Adapters/Application/MartenUitnodigingStore.cs`, `MartenMaatschapStore.cs` | Shared stores |
| `Kluskat.infrastructure/Services/starterlijst.json`, `StartvullingService.cs` | The starter list |
| `Kluskat.WebApp/Kat/DierSprite.cs` | The cat and the rabbit |
| `Kluskat.WebApp/Pages/Uitnodiging.cshtml(.cs)`, `Welkom.cshtml(.cs)`, `Shared/_AanbiederLogo.cshtml` | New pages, the provider logos |
| `Kluskat.WebApp/Pages/Profiel.cshtml(.cs)`, `wwwroot/js/uitnodiging.js` | The maatjes card, copy and share |
| `Kluskat.WebApp/wwwroot/manifest-konijn.webmanifest`, `img/*konijn*` | Kluskonijn |
| `mock/slice2.html` | The approved mock |

## Phase 7 — the maatje page and cheering (maatjes slice 3, 2026-11-30)

_Start with DESIGN.md §8.4, then `Kluskat.application/Ports/IMaatjeInzage.cs` (the one read across
households), `Gebruikers/Maatjesbeelden.cs`, and `Commands/AanmoedigenHandler.cs`._

### What shipped

- **The maatje button** on the klus screen, top right next to the streak: the maatje's head and
  name (two heads and "Maatjes" with more than one), and a red dot when a maatje did a klus since
  you last opened the maatje page (`Maatschap.AGezienTot`/`BGezienTot`).
- **The maatje page** `/Maatjes`: a card per maatje with their animal (happy, grown, dressed),
  level and this week's count, and the last 7 days of klussen done on the klus screen, per day
  (Vandaag, Gisteren, then dates), each with name, room and time. Four sticker buttons under each:
  Lief (heart), Knap! (star), Lekker bezig (flame) and one from your own animal (a carrot "Hop
  hop!" from the rabbit, a new pixel fish "Prrr!" from the cat). A given sticker becomes a chip
  "Je juichte: Knap!" with "wijzig". Opening the page clears the dot.
- **The cheer card** at the top of the klus screen: the cheerer's animal hopping, "Sanne juicht voor
  je!" (or "Je maatjes juichen voor je!"), up to three klussen with their stickers, and "Dank je",
  which marks them seen.
- A taken-back klus leaves the maatje page, and a cheer on it never shows. Cheers give no XP.
- The invite page now says "en moedig elkaar aan" and "… ziet alleen wat je gedaan hebt"; the
  privacy page spells out what a maatje sees. The owner's start-up log line now says what changed.
- 148 specs (14 new): stickers kept, replaced, maatjes only, last week only, a sticker needed; the
  page's order and stickers, a taken-back klus; the dot until the page is opened and again after
  something new; the card until "Dank je" and without taken-back klussen; the fourth sticker per
  animal; and on Postgres, the cross-household read and the cheer store.

### Verification

Build clean, 148 specs. Against a throwaway Postgres: Sanne (invited, rabbit) did two klussen; the
owner's button got the dot, the maatje page showed both under "Vandaag" with the fish as fourth
sticker, "Knap!" became the chip, the dot went away; Sanne's klus screen showed the owner's happy
cat with "juicht voor je!" and the sticker, and "Dank je" removed it; her maatje page shows the
owner's empty week. Screens checked at phone width against the mock.

### Decisions

- **One port reads across households**, `IMaatjeInzage` (adapter `MartenMaatjeInzage`): read-only,
  the completion log and the profile only, and every caller checks the pair first. All other stores
  still see the current household only.
- **The log is what a maatje sees**: it only holds klussen done on the klus screen (Beheer fix-ups
  never were in it) and loses an entry on undo, so "never what is left, never a skip" and "an undo
  takes the cheer with it" come for free.
- **One cheer per cheerer and completion** (`Aanmoediging`, shared): a second tap replaces the
  sticker. A seen cheer stays seen when the sticker changes.
- **The dot is "since you last looked"**, stored on the pair, rather than "anything uncheered":
  otherwise a klus you chose not to cheer would keep the dot on for a week.

### Gotchas

- **Never query a `DateTime.MinValue` "not set" value in Marten**: Npgsql sends `DateTime.MinValue`
  as `-infinity`, which never equals the `0001-01-01` in the JSON, so the query finds nothing. The
  in-memory store hid it; the Postgres spec caught it. Cheers carry an explicit `Gezien` flag.
- Sonar S3220 on `session.Store([.. list])`: call `Store<T>(IEnumerable<T>)` explicitly.
- A parameter that shadows a field needs `this.` (S927 wants the interface's parameter name).

### File map

| Where | What |
|---|---|
| `Kluskat.core/Enums/Sticker.cs` | Lief, Knap, LekkerBezig, Dier |
| `Kluskat.application/Gebruikers/Aanmoediging.cs`, `Maatschap.cs`, `Maatjesbeelden.cs` | Cheers, "seen until" on the pair, what you see of a maatje |
| `Kluskat.application/Ports/IMaatjeInzage.cs`, `IAanmoedigingStore.cs` | The cross-household read, the cheer store |
| `Kluskat.application/Commands/Aanmoedigen*`, `AanmoedigingenGezien*`, `MaatjesGezien*` | Cheering, "Dank je", page seen |
| `Kluskat.application/Queries/MaatjesPaginaOphalen*`, `MaatjesBalkOphalen*`, `AanmoedigingenOphalen*` | The page, the button, the card |
| `Kluskat.infrastructure/Adapters/Application/MartenMaatjeInzage.cs`, `MartenAanmoedigingStore.cs` | Adapters |
| `Kluskat.WebApp/Pages/Maatjes.cshtml(.cs)`, `Shared/_Stickers.cshtml`, `Index.cshtml(.cs)` | The page, the sticker buttons, the button and card |
| `Kluskat.WebApp/Kat/Pictogram.cs`, `Weergave.cs` | Heart, star, carrot, fish; sticker words, days, times |

## Phase 8 — coats and switching animal (maatjes slice 4, 2026-11-30)

_Start with `Kluskat.core/Models/Vachten.cs` (the rules), then `Tekening.Vachten` in
`Kluskat.WebApp/Kat/DierSprite.cs` and the "Je dier" card in `Pages/Profiel.cshtml`._

### What shipped

- **Five coats per animal**, open from the start: the cat in Rood (the old look), Grijs, Zwart,
  Wit and Lapjes; the rabbit in Grijs (the old look), Bruin, Zwart, Wit and Wild. A coat is a full
  palette over the animal's own, so every pose, form and accessory works in every coat. Dark coats
  get amber eyes; the white rabbit has pink eyes.
- **"Je dier"** on the profile, above De kast: cat or rabbit (the other animal's tile previews the
  coat it would get), then the five coats of the current animal, each drawn as your own animal.
  One tap; the cookie is renewed so every page draws the new look at once. Switching keeps level,
  trophies and outfit, and a coat both animals have (grijs, zwart, wit); otherwise the new
  animal's default.
- The coat travels everywhere an animal is drawn: your own pages, De kast, and for maatjes the
  button heads, the maatje page, the cheer card, the maatjes list on the profile and the invite page.
- `/Dev/Katten` shows every coat of both animals.
- 163 specs (15 new): the coat rules, picking and switching (kept, dropped, refused), what a maatje
  sees, every coat drawing differently, and the cookie.

### Verification

Build clean, 163 specs. The gallery renders all ten coats in every form, matching the mock. On the
profile: Zwart turned the cat, the wardrobe and the rabbit tile's preview black; switching to the
rabbit kept Zwart, and the klus screen then showed a young black rabbit with amber eyes and the
Kluskonijn manifest.

### Decisions

- **The coat lives on the account and in the cookie**, like the animal: maatjes see it, and the
  pages draw it without a lookup. `Vacht.None` means "the animal's default", so existing accounts
  look exactly as before.
- **One enum for both animals' coats**, with the per-animal list in `Vachten`; a coat the animal
  cannot have (or none) draws its default rather than failing.
- **The home-screen icon stays one per animal**; the profile says the icon changes after adding the
  app to the home screen again.

### File map

| Where | What |
|---|---|
| `Kluskat.core/Enums/Vacht.cs`, `Models/Vachten.cs` | The coats and which animal has which |
| `Kluskat.application/Commands/UiterlijkKiezen*` | Switching animal or coat |
| `Kluskat.application/ReadModels/*` | `Vacht`/`VanVacht` on maatjes, cards, cheers and the invite |
| `Kluskat.WebApp/Kat/DierSprite.cs` | The coat palettes |
| `Kluskat.WebApp/Aanmelding.cs` | The `kluskat:vacht` claim |
| `Kluskat.WebApp/Pages/Profiel.cshtml(.cs)` | The "Je dier" card and its handlers |
| `mock/slice4.html` | The approved mock |

## Phase 9 — the first maatjes' feedback (2026-12-01)

_Start with DESIGN.md §9, then `Kluskat.application/Kiezen/KlusKiezer.cs` (the choice of three),
`Commands/StarterlijstAanvullenHandler.cs` (the seed repair) and `Commands/AanmeldenHandler.cs` (who
a link lets in)._

### What shipped

- **The top bar on the win screen and on "Klaar voor nu"** (`Pages/Shared/_Bovenbalk.cshtml`, shared
  with the klus screen), and the beheer link on "Klaar voor nu". A screen with the bar keeps its
  height free (`.scherm:has(> .balk)`), so a long screen no longer slides under it.
- **Maatjes links**: everyone can make an invite link on the profile. A link not made by the owner
  only works for an account that already exists: following it makes maatjes; an unknown sign-in
  through it gets "Met deze link word je maatjes als je Kluskat al gebruikt…". The invite page and
  the profile card say so.
- **"Laat me kiezen"** (profile, "Je klussen"): the klus screen shows up to three klussen, the most
  urgent of each size, filled up with the next most urgent, smallest first; each card has Gedaan!
  and "Was al gedaan", and "Andere klussen" skips them all. With one klus available it falls back to
  the normal screen (with Geen zin / Geen tijd).
- **"Was al gedaan"** on the klus card: done now via the Beheer path (`viaBeheer: true`): no XP, no
  log entry, nothing for maatjes; it counts as a tap and clears the klus from the skipped list.
- **The starter list repair**: `StarterlijstAanvullenHandler` adds every starter klus the household
  never had (room + name, case-insensitive, retired ones included), once, then marks
  `Profiel.StarterlijstToegepast`. The welcome seeds through it with `CancellationToken.None`, and
  start-up runs it for every invited household that has picked its animal.
- 177 specs (14 new): maatjes links (made by anyone, refused for a new account, accepted by a known
  one, the invite page), the choice of three (per size, filled up, skips and cap, getting ahead), "Was
  al gedaan", the setting on the profile, and the top-up (cut-off seed, trimmed list, applied once).
  `AlleAsync` joined the Postgres tenancy spec.

### The bug

The first maatje's starter list held exactly the first 16 of the 27 klussen in `starterlijst.json` (Keuken,
Badkamer, Toilet, Woonkamer: Stofzuigen); the rest was missing, not retired. The seed saves one stream
per klus with the request's cancellation token, and a refused klus only logs and goes on, so only a
cancellation or an exception stops it halfway. A second tap on "Beginnen" (27 saves take seconds on
the cluster) aborts the first request in the browser, and the second one stores the animal again and
skips the seed because the list is no longer empty. Not confirmed from the pod log; look for an
`OperationCanceledException` around her welcome if it matters.

### Verification

Build clean, 177 specs (Postgres ones through Docker). End to end against a throwaway Postgres
(Development sign-in): the owner invites two accounts; the first makes a maatjes link; a stranger is
refused through it; the second, signed in, takes it and now sees the owner and the first. "Was al gedaan" moves
on with the message; the win screen and "Klaar voor nu" show the bar, and the maatjes button leads
on. "Laat me kiezen" shows three cards (S, M, M when no L is due); "Andere klussen" skipped all due
klussen and showed "Dat was het voor nu". The repair rehearsal: the first one's household cut back to the
first 16 (streams, events and overviews deleted, the mark cleared), her own Slaapkamer klussen added
on Beheer (Afstoffen, Beddengoed verschonen, Stofzuigen), restart: "9 klussen toegevoegd, 18 waren er
al"; her own two were not doubled, Matras keren came back; the second one's complete list was untouched.

### Decisions

- **The choice is opt-in per household** and lives on `Profiel`, next to the outfit: the owner keeps
  one at a time. `VolgendeKlusOphalenHandler` reads it, so the picker stays a pure function with a
  count.
- **A maatjes link checks the inviter at sign-in** (`IsEigenaar`) rather than storing a flag on the
  invite: one rule, no field to get wrong.
- **The top-up runs once per household** (the mark), so editing `starterlijst.json` later never
  pushes klussen into existing households. On the first deploy every invited household is checked
  once; a complete one gets "0 klussen toegevoegd" and the mark.
- **A process-wide lock** keeps two seeds from running at once (a double tap): the app is one pod
  (`replicas: 1`, `Recreate`).

### Gotchas

- `.balk` is absolutely positioned over a vertically centred `.scherm`; any screen taller than the
  phone ran under it, which the win screen and the choice of three made visible.
- Sonar S4457 on a page handler that checks its argument before awaiting; S3358 on a nested ternary
  in Razor (pulled into the code block).

### Not built

- A shared household (two accounts, one list): DESIGN.md §9.

### File map

| Where | What |
|---|---|
| `Kluskat.application/Kiezen/KlusKiezer.cs`, `Keuze.cs` | `AantalOpties`, `Opties`, `Optie` |
| `Kluskat.application/Commands/KlusAlGedaan*`, `ZelfKiezenInstellen*`, `StarterlijstAanvullen*` | Was al gedaan, the setting, the seed repair |
| `Kluskat.application/Commands/AanmeldenHandler.cs`, `UitnodigingMakenHandler.cs` | Who a link lets in, everyone may invite |
| `Kluskat.application/ReadModels/Profiel.cs`, `Maatjesoverzicht.cs`, `UitnodigingOverzicht.cs` | `ZelfKiezen`, `StarterlijstToegepast`, `KanNieuwenUitnodigen`, `AlleenVoorBestaand` |
| `Kluskat.application/Ports/IKlusOverzichtStore.cs` | `AlleAsync` (retired included) |
| `Kluskat.WebApp/Pages/Shared/_Bovenbalk.cshtml`, `Bovenbalk.cs` | The shared top bar |
| `Kluskat.WebApp/Pages/Index.cshtml(.cs)`, `Gedaan.*`, `Klaar.*`, `Profiel.*`, `Uitnodiging.cshtml`, `Welkom.cshtml.cs` | The screens |
| `Kluskat.WebApp/Program.cs` | The start-up top-up |

## Phase 10 — huisgenoten: one list for a shared house (2026-12-01)

_Start with DESIGN.md §10, then `Kluskat.infrastructure/MartenDb/HuishoudenSessies.cs` (list and
personal tenants), `Kluskat.application/Gebruikers/Huisgenoten.cs` (joining and stopping) and
`Kiezen/KlusKiezer.cs` (holds)._

### What shipped

- **Two tenants.** `HuidigHuishouden` carries the account and the list it uses
  (`Gebruiker.Huishouden`, empty for its own). `HuishoudenSessies` opens list sessions (klus streams,
  `KlusOverzicht`, `Vasthouding`) on the list's tenant and personal sessions (`Voltooiing`, `Sessie`,
  `Profiel`) on the account's. For an account on its own list both are its own id, where every row
  already was: no migration. The web app picks the list per request from the account
  (`HuishoudenKeuze`), so seeing someone off works at once.
- **Huisgenoten** on the profile: "Nodig een huisgenoot uit" makes a housemate link (one use, a
  week; only for existing accounts, not even the owner's makes an account). The invite page asks
  "… wil een lijst met je delen" with three lines and "Lijst delen" / "Nee, toch niet"; signed out,
  you sign in through it and land back on it, and nothing is shared before the choice. Joining parks
  your own list, makes you maatjes if you were not, and clears your skips. Two per household: the
  invite button goes once someone shares. "Stoppen met delen" / "… hoort er niet meer bij" lead to a
  confirmation page (`/DelenStoppen/{id}`); either way the one who shared gets their own list back
  and the two stay maatjes.
- **Different klussen.** What the klus screen shows on a shared list is held for 30 minutes for the
  one looking (`Vasthouding`, one per klus, in the list's tenant); looking again replaces the holds,
  Gedaan lets go. The picker passes over klussen held for the housemate and only offers one when
  nothing else is left, with "Noor is hier misschien al mee bezig." Someone alone on a list writes no
  holds. Stopping takes the leaver's holds with it.
- **Undo of your own Gedaan only**, and only while it is still the klus's latest: the handler checks
  your own log, and the win screen hides "Oeps, niet gedaan" otherwise.
- The starter top-up only ever runs on an account's own list. The privacy page says what housemates
  see. A pixel thumb (`Pictogram.Duim`) for the invite page.
- 207 specs (29 new): the split on Postgres (a housemate writes to the shared list and keeps their
  own log, profile and parked list; accounts found by list; holds per person on the shared list),
  housemate links, joining and its refusals (full house, already sharing, own link, unknown account,
  sign-in shares nothing), stopping from either side, the card, the picker around holds, two people
  getting different klussen, a hold wearing off, nothing held when alone, a Gedaan moving the klus
  for both, and undo of your own only.

### Verification

Build clean, 207 specs (Postgres through Docker). End to end against a throwaway Postgres
(Development sign-in, phone width): the owner invites two accounts; the second adds a klus of its
own (28); the first makes a housemate link; the second opens it signed out, signs in through it and
lands back on it with its own 28 still; "Lijst delen" shows the first one's 27; no second housemate
link is offered; they are maatjes. Looking at once, they got different klussen; after skipping the
rest, the second got the first one's held klus with the "misschien al mee bezig" line, did it, the
win screen offered the undo, and the klus moved on for the first. "Stoppen met delen" brought the
second one's own 28 back, its own klus included, and the first could invite again.

### Decisions

- **Start-up did not need to walk households.** Every list is one account's own, so the existing
  per-account pass, each on its own list, seeds, tops up and refreshes every list once (shared and
  parked ones alike).
- **The list is read from the account per request**, one primary-key load, rather than from a
  cookie claim that a seen-off housemate would keep.
- **Holds are written by the page** after the (read-only) picker query, and only for klussen not held
  by someone else, so a fallback never steals the housemate's hold.
- **Skips stay household-wide for the bonuses** (agreed): the stream does not say who skipped.

### Gotchas

- Sonar S3776 (cognitive complexity) counts the whole top-level `Program.cs`; the request middleware
  moved into `HuishoudenKeuze`.
- Sonar S4457 again on every public async method with an argument check: split.

### File map

| Where | What |
|---|---|
| `Kluskat.application/Gebruikers/HuidigHuishouden.cs`, `Gebruiker.cs` | `Lijst`, `Huishouden`, `HuishoudenSinds` |
| `Kluskat.infrastructure/MartenDb/HuishoudenSessies.cs` | `LijstLezen/Schrijven`, `EigenLezen/Schrijven` |
| `Kluskat.WebApp/HuishoudenKeuze.cs` | The household per request |
| `Kluskat.application/Gebruikers/Huisgenoten.cs`, `Commands/DelenStoppen*`, `Queries/HuisgenotenOphalen*`, `ReadModels/Huisgenotenkaart.cs` | Joining, stopping, the card |
| `Kluskat.application/Gebruikers/Uitnodiging.cs`, `Commands/UitnodigingMaken*`, `UitnodigingAannemenHandler.cs`, `AanmeldenHandler.cs` | Housemate links |
| `Kluskat.application/Kiezen/Vasthouding.cs`, `Ports/IVasthoudingStore.cs`, `Commands/KlussenVasthouden*`, `Kluskat.infrastructure/Adapters/Application/MartenVasthoudingStore.cs` | Holds |
| `Kluskat.application/Kiezen/KlusKiezer.cs`, `Keuze.cs`, `Queries/VolgendeKlusOphalenHandler.cs` | The picker around holds, `BezigDoor` |
| `Kluskat.application/Commands/GedaanTerugdraaienHandler.cs`, `Queries/OverwinningOphalenHandler.cs` | Undo of your own only |
| `Kluskat.WebApp/Pages/Profiel.*`, `DelenStoppen.*`, `Uitnodiging.*`, `Index.*`, `Privacy.cshtml` | The screens |
