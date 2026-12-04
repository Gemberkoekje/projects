# Kluskat — design

A phone-first website on gembernodes that hands you **one micro-chore at a time**. You never see
how many chores are waiting. A pixel cat cheers you on, levels up and collects hats.

_To understand this, read this file first, then [NOTES.md](NOTES.md) for what was built and what is next._

Status: design agreed 2026-10-28; chore list approved ("I'll tell you when a chore doesn't work and we refine"). Phases 1 and 2 built. Task order changed on 2026-11-17 and again on 2026-11-26 (§3). §8 (maatjes: a second household with a rabbit, cheering, Google/Microsoft sign-in) agreed 2026-11-30; slices 1 to 4 built. §9 (the first maatjes' feedback: "Laat me kiezen", "Was al gedaan", maatjes inviting each other) agreed and built 2026-12-01. §10 (huisgenoten: one list for a shared house) agreed and built 2026-12-01.

## 1. Decisions so far

| Topic | Decision |
|---|---|
| Users | Accounts, signed in with Google or Microsoft and remembered on the device for a year; each account is a household of its own. The owner exists without an invite (since 2026-11-30, §8). |
| Language | Dutch UI. |
| Task order | Most behind relative to its own interval, once the app has seen a chore done; until then the chore counts as weekly, so nothing nobody remembers doing waits behind a weekly chore coming round again (since 2026-11-26, see §3). |
| Skips | A skipped chore goes to the back of the queue. Skips wear off 3 hours after your last tap, so this morning's skip is first again tonight. |
| Big chores | Split into micro-steps (section 7) **and** each chore gets a size: S ≈ 5 min, M ≈ 15 min, L ≈ 30+ min. |
| Editing | A small "Beheer" page in the app, behind the same password. |
| Fresh start | Staggered: each chore's first due date is spread across its interval, so chores trickle in. |
| After done | A small win: XP, achievements, this week's count, then "Nog eentje" / "Klaar voor nu". |
| Game pieces | XP & levels, achievements, forgiving weekly streak. No loot drops, no reward shop. |
| Theme | Cat companion. |

For scale: the sheet adds up to about 20 chores a week (≈ 3 a day) to stay fully on schedule.
Doing fewer is fine: "anything I do is more than the nothing I did before". The intervals are
wishes, not deadlines: every chore gets done once early on, then all of them stretch by the same
factor, and nothing piles up visibly.

## 2. Screens

**Klus (main screen).** The cat, one chore card (room, chore, size chip), and three buttons:

- **Gedaan!** (big, primary): marks it done and goes to the win screen.
- **Geen zin**: another chore, any size.
- **Geen tijd**: another chore that is *smaller* than this one. The size cap stays on until the
  skips wear off.
- **Was al gedaan** (a small text link): done without the app, so it moves on without XP (§9).

With **Laat me kiezen** on the profile, the screen shows up to three chores instead, each with its
own Gedaan! and "Was al gedaan", plus **Andere klussen** (§9).

The top bar holds the level badge (opens the profile), the streak and the maatjes button; the win
screen and "Klaar voor nu" have it too. A small "beheer" link opens Beheer. There are no counters
for what's left.

**Win screen.** The cat does a happy animation with confetti, then shows:

- `+25 XP`, the XP bar filling, and a level-up banner when you level up;
- any new achievement as a toast;
- "Deze week: 6 klusjes" and the streak flame;
- **Nog eentje** / **Klaar voor nu**, plus a small "Oeps, niet gedaan" undo against mis-taps.

The next chore is never shown automatically.

**Niks te doen.** The cat naps: "Niks dat op je wacht." A quiet "Toch iets doen?" link offers
the chore that is due next. If everything due was skipped, the text says the skipped ones come
back later, with a link to see them now.

**Klaar voor nu.** A sleeping cat and "Goed gedaan. Tot later!", the top bar and the beheer link,
so the profile and the maatjes never sit behind "Toch nog eentje".

**Profiel.** Level, XP, achievements (earned plus greyed-out ones), streak and freezes, and the
cat's wardrobe (pick an accessory). Totals count only what you did.

**Beheer.** A plain table: add, edit or retire a chore (room, name, interval, size), plus a
"mark done on date X" fix-up for when you did something without the app.

## 3. Chore picking

1. A chore is **due** when `now ≥ lastDone + interval`.
2. Remove chores skipped in the current skip window. With a "Geen tijd" cap active, also remove
   chores at or above the capped size.
3. Pick the most urgent chore:
   - a chore done at least once in the app (on the klus screen or entered on Beheer):
     `(now − lastDone) ÷ interval`, the old "most behind" rule;
   - a chore never done in the app: it counts as a **weekly** chore that came due on its staggered
     day, `1 + (now − dueDate) ÷ 7 days`. Its `lastDone` is only the staggered start, not a memory.

   Ties go to the smaller size, then the oldest `lastDone`. "Toch iets doen?" uses the same order
   over chores not due yet, so it offers the one closest to due.

   _Changed 2026-11-26._ Longest due first fixed the start-up but went too far: at ~5 chores a week
   it stretches the weekly chores to ~50 days for good. The user wanted the middle: "I cannot
   remember the last time I cleaned my bathroom, so I'd like that to show up before I vacuum my
   kitchen again. But once the bathroom has been cleaned x days ago, I don't mind the keeping
   intervals system." A never-done chore therefore competes on days waited with the weekly chores
   (exactly longest due first, among those), and every chore switches to its own interval after
   its first completion. Projected from the live state at 5 a week: the bathroom sink comes up in
   ~8 days, the shower in ~25, kitchen vacuuming waits ~45 days while the never-done backlog
   clears; after that the rhythm is the old rule's (vacuuming ~29 days, WC ~56, shower ~113).
   Counting never-done chores as fortnightly instead would bring vacuuming back in ~20 days but
   the shower only in ~41; the 7 is `KlusKiezer.NooitGedaanIntervalDagen`.

   _Changed 2026-11-17._ The first rule picked the highest `(now − lastDone) ÷ interval`. In the
   first three weeks of real use (11 chores, about 4 a week against the ~20 the list asks) that
   gave every slot to the ten weekly chores: kitchen vacuuming came round twice while the WC and
   the bathroom were never offered. Relative to its interval a weekly chore falls behind twice as
   fast as a fortnightly one, so at that pace the projection was vacuuming every ~35 days, the WC
   every ~68 and the shower every ~138. The user: "As long as I'm reminded to do things, things
   will be better than when I don't do them." Longest due first gives roughly 67 / 72 / 85 days at
   the same pace, and at a full pace both rules keep close to the intervals. (Superseded on
   2026-11-26, above.)
4. Skip window: skips and the size cap are cleared when 3 hours pass with no tap.
5. **Gedaan** sets `lastDone = now`. Completing early via "Toch iets doen?" works the same.

## 4. Gamification

- **XP:** S = 10, M = 25, L = 50.
  - **Dapperheidsbonus:** +50% for finishing a chore you skipped in the last 3 days. You beat
    the one you dodged.
  - **Eerste klus van vandaag:** +5.
- **Levels:** a gentle curve, roughly a level every few days early on, slowing down later.
  - The cat grows: kitten (level 1–4), cat (5–14), majestic cat (15+).
  - Every few levels unlocks an accessory: strikje, bril, sjaal, koksmuts, piratenhoed,
    heksenhoed, kroon…
- **Weekly streak:** a week (Mon–Sun, Europe/Amsterdam) counts with at least 3 chores.
  - Every 4 streak weeks earns a freeze (max 2 held). A missed week uses one automatically.
  - "Longest streak" is kept forever.
- **Achievements:** about 20, for example:
  - Eerste klus, then 10 / 50 / 100 / 250 / 500 klussen.
  - Elke kamer gedaan.
  - Overwinnaar: finish a chore you'd skipped 3+ times.
  - Vroege vogel (before 08:00) / Nachtbraker (after 23:00).
  - Jaarklus: finish a 365-day chore.
  - 10× S, 10× L.
  - Streak 4 / 12 / 52 weeks.
  - **Comeback**: a chore after 14+ days away. Coming back is rewarded, never shamed.
- **Nothing ever goes down** except the streak, and freezes cushion that.
- As built (phase 2): levels take `60 + 20·(n−1)` XP; accessories unlock at levels 2 (feestmuts),
  4 (strikje), 6 (bril), 8 (bloemetje), 10 (sjaal), 12 (koksmuts) and 15 (kroon, with the
  majesty form); 22 achievements, listed in `Kluskat.application/Spel/Trofee.cs`.

## 5. Tech

Follows the global C# defaults (four layers, Marten, Qowaiv `Result`, Central Package
Management, inline DI).

- **.NET 10, ASP.NET Core Razor Pages.** Plain HTML forms with a sprinkle of CSS/JS for the cat
  animations and confetti. No Blazor Server: a websocket circuit on a phone that keeps
  reconnecting is pointless pain for a one-button app.
- **PWA manifest + icon**, so it opens full-screen from the home screen.
- **Persistence: Marten on the shared cluster Postgres**, database `kluskat`, with the event
  store.
  - Each chore is a stream: `ChoreCreated`, `ChoreEdited`, `ChoreRetired`, `ChoreCompleted`,
    `ChoreCompletionUndone`, `ChoreSkipped`.
  - Inline projections build the current chore state and the player profile (XP, level,
    streak, achievements).
  - Because stats come from history, achievements can be added later and earned
    retroactively.
- **Auth** (replaced on 2026-11-30 by Google and Microsoft sign-in, §8.1):
  - The password comes from config `Auth:Password` (a 1Password secret) and is compared with
    `CryptographicOperations.FixedTimeEquals`.
  - The cookie lasts 365 days and is sliding.
  - `/login` is rate-limited.
  - ★ Data Protection keys are persisted in Postgres, otherwise every redeploy would log you
    out.
- **Time zone:** Europe/Amsterdam for "today", "this week" and the early-bird/night-owl
  windows.
- **Seed:** the approved chore list (section 7) ships as a seed file and is applied, staggered,
  on first start when the database is empty.
- **Cat art:** hand-drawn SVG pixel cat with idle, cheer and sleep poses, and accessories as
  overlay layers.

Layout: `projects/Kluskat/`

- `Kluskat.core`, `.application`, `.infrastructure`, `.WebApp`, plus `Kluskat.test` (flat, as in
  werkplaats);
- `docker-compose.yml` with Postgres for local dev;
- `.env.example`.

Deploy:

- CI: `projects/.github/workflows/kluskat-build-and-push.yml` builds
  `ghcr.io/gemberkoekje/kluskat:<sha>`.
- gembernodes: namespace `kluskat`, `apps/kluskat/` (deployment, service, ghcr-login,
  OnePasswordItem holding `ConnectionStrings__Postgres` and `Auth__Password`), and
  `ingress/kluskat-ingress.yaml` for **kluskat.gemberkoekje.nl** on `nginx-public` +
  letsencrypt.
- One-time manual step: create the `kluskat` database and user on the shared Postgres, and
  the 1Password item.

## 6. Phases

1. **Core loop:** chores, picking, Gedaan / Geen zin / Geen tijd, login, seed + stagger, Beheer,
   a basic cat and win screen. Deploy, so you can start using it right away.
2. **Full gamification:** XP curve, levels, cat growth + wardrobe, achievements, weekly streak +
   freezes, profile page.

## 7. Proposed chore list (needs your OK)

Splits are marked ✂. `Opruimen` becomes a **timeboxed** "10 minuten opruimen" (set a timer,
stop when it rings), which turns an endless chore into a micro one.

| Waar | Klus | Dagen | Grootte |
|---|---|---|---|
| Keuken | Stofzuigen | 7 | S |
| Keuken | Vloer dweilen | 14 | M |
| Keuken | 10 minuten opruimen | 14 | M |
| Keuken | Oven schoonmaken | 14 | M |
| Keuken | Kastjes nat afnemen | 14 | S |
| Keuken | Afwasmachine reinigen | 28 | M |
| Keuken | ✂ Koelkast: leeghalen en over-de-datum weggooien | 84 | S |
| Keuken | ✂ Koelkast: planken en lades afnemen | 84 | M |
| Keuken | ✂ Koelkast: deur en rubbers afnemen | 84 | S |
| Keuken | Afzuigkapfilter schoonmaken | 180 | M |
| Keuken | Waterkoker ontkalken | 365 | S |
| Keuken | ✂ Bovenkastjes binnenkant schoonmaken | 365 | M |
| Keuken | ✂ Onderkastjes binnenkant schoonmaken | 365 | M |
| Keuken | ✂ Lades binnenkant schoonmaken | 365 | M |
| Planten | Water geven | 7 | S |
| Kattenkamer | Stofzuigen | 7 | S |
| Kattenkamer | 10 minuten opruimen | 14 | M |
| Gang | Stofzuigen | 7 | S |
| Gang | 10 minuten opruimen | 14 | M |
| Gang | Deurmat uitkloppen | 14 | S |
| Diepe | Kasten met water afnemen | 14 | M |
| Diepe | ✂ Kast 1–3: planken 1–3 schoonmaken (×3) | 365 | M |
| Diepe | ✂ Kast 1–3: planken 4–6 schoonmaken (×3) | 365 | M |
| Diepe | ✂ Kast 1–3: bovenkast schoonmaken (×3) | 365 | M |
| Slaapkamer | Stofzuigen | 7 | S |
| Slaapkamer | 10 minuten opruimen | 14 | M |
| Slaapkamer | Beddengoed verschonen | 28 | M |
| Slaapkamer | Matrassen omkeren | 84 | S |
| Douche/Badkamer | Wastafeltje schoonmaken | 28 | S |
| Douche/Badkamer | Deurknop schoonmaken | 28 | S |
| Douche/Badkamer | Vloer dweilen | 28 | S |
| Douche/Badkamer | Douche schoonmaken | 28 | M |
| Toiletruimte | Wastafeltje schoonmaken | 14 | S |
| Toiletruimte | Deurknop schoonmaken | 14 | S |
| Toiletruimte | Vloer dweilen | 14 | S |
| Toiletruimte | WC schoonmaken | 14 | S |
| Toiletruimte | Tegels schoonmaken | 28 | M |
| Hobbykamer | Stofzuigen | 7 | S |
| Hobbykamer | 10 minuten opruimen | 14 | M |
| Woonkamer | Stofzuigen | 7 | S |
| Woonkamer | 10 minuten opruimen | 14 | M |
| Afval | GFT afval weggooien | 7 | S |
| Afval | Restafval weggooien | 7 | S |
| Afval | Papier weggooien | 7 | S |
| Huisdieren | Kattenbak helemaal verschonen | 28 | M |
| Chemisch afval | ✂ Verzamelen in een tas | 84 | S |
| Chemisch afval | ✂ Wegbrengen | 84 | L |
| Ramen | ✂ Zemen: woonkamer | 84 | L |
| Ramen | ✂ Zemen: keuken | 84 | M |
| Ramen | ✂ Zemen: slaapkamer | 84 | L |
| Ramen | ✂ Zemen: hobbykamer | 84 | M |
| Ramen | ✂ Zemen: kattenkamer | 84 | M |
| Berging | ✂ Eén hoek opruimen (deel 1/4 … 4/4) | 365 | M |
| Gordijnen | ✂ Wassen: woonkamer | 365 | L |
| Gordijnen | ✂ Wassen: slaapkamer | 365 | L |

Answered on 2026-10-28:

- "Diepe" are three deep wall closets, each a high closet with six shelves and a separate cupboard
  on top: split per closet into shelves 1–3, shelves 4–6 and the top cupboard.
- Small windows in the keuken, kattenkamer and hobbykamer (M); big ones in the woonkamer and
  slaapkamer (L). Curtains stay a guess (woonkamer, slaapkamer) until a chore says otherwise.
- The name **Kluskat** / `kluskat.gemberkoekje.nl` is fine.
- The first cat mock-up felt "a bit MS Paint"; phase 1 redrew it as proper pixel art.

## 8. Maatjes: a second household and cheering (proposed 2026-11-30)

The ask: a friend wants her own Kluskat with a **klus konijn**, and she wants to cheer you on when
you do a chore. Sign-in moves to OAuth, and everything that is in the app now moves to your Google
account. The mock is [mock/maatjes.html](mock/maatjes.html) (serve `Kluskat/` with
`python -m http.server` and open `/mock/maatjes.html`; it uses the real `site.css`).

Answered on 2026-11-30: Google **and** Microsoft sign-in, a short starter list for her, cheering
both ways, in the app first and push notifications as a later slice; fur colours to choose from as
a slice of their own. Slices 1 to 4 are built (NOTES.md, phases 5 to 8); where they differ from
the first draft below, the text says so.

### 8.1 Accounts and sign-in

- **Sign in with Google or Microsoft** (as DatumPrikker does). The one-password sign-in goes away.
- An account is a `Gebruiker` document keyed by the provider's subject (`google:<sub>` or
  `microsoft:<id>`), which never changes, with the e-mail address, a display name (the provider's
  first name, editable) and the chosen animal.
- **Invite only.** The owner is the one e-mail address in config `Auth:Eigenaar` (a 1Password
  field, never in git), and it is matched only on a **Google** sign-in, whose address Google has
  verified: nobody can claim the owner account by putting that address on a Microsoft account.
  Anyone else needs an invite link; an account that has neither gets "Dit account kent Kluskat nog
  niet. Kluskat is alleen op uitnodiging." The site is on the public ingress, so it must not become
  an open sign-up.
- **Invites**: on your profile, "Nodig iemand uit" makes a link (random token, one use, valid for
  7 days) that you send yourself. Opening it and signing in creates her account *and* makes you
  maatjes. Only the owner's link makes an account: since §9 everyone can make a link, but anyone
  else's only makes maatjes of an account Kluskat already knows (the friend cannot let a third
  person in).
- **Your data moves to you**: the first start of the release gives every existing chore,
  completion, the session and the profile to the owner account. Your first Google sign-in with that
  address picks it up: XP, level, the cat's wardrobe, the streak and the trophies all stay, since
  they are computed from the completion log, which moves along.
- Every device signs in once more (the old cookie carries no account); then 365 days sliding, as
  now.
- A Development-only "Inloggen als …" page for local runs and the end-to-end specs (404 in
  production, like `/Dev/Katten`).

### 8.2 One database, separate households

- **Marten tenants**: the tenant is the account. `KlusOverzicht`, `Voltooiing`, `Sessie` and
  `Profiel` are conjoined multi-tenanted, and every store opens its Marten session for the signed-in
  account through `HuishoudenSessies`. Nobody can read or touch another household by a forgotten
  `Where`: the scoping lives in the store adapters, not in each query.
- _As built:_ the **event store keeps its single-tenant schema**. Marten 9.14 cannot migrate an
  existing event store to conjoined tenancy (its migration adds the new stream foreign key twice
  and rolls back, found by a prototype). Marten still stamps each stream and event with the writing
  session's tenant and refuses an append from another tenant, so writes stay in the household;
  reads are guarded by `MartenKlusRepository`, which only loads a klus whose overview is in the
  household.
- **No event changes**: the owner lives in the tenant column, not in the events, so
  `KlusEvent_schema_guard_specs` stays as it is.
- Not tenanted (shared): `Gebruiker`, `Uitnodiging`, `Maatjes` (a pair), `Aanmoediging` (a cheer)
  and the data-protection keys.
- **Migration** (`VerhuisService`): after the schema update every household row sits in Marten's
  default tenant; one transaction at start-up moves the four household document tables, the streams
  and the events to the owner (only `tenant_id` values change). It runs at every start and moves
  nothing once the default tenant is empty. Rehearsed on a copy of the live database on 2026-11-30:
  234 rows moved, and the profile read the same before and after (level 4, 300 XP, 19 klussen, a
  3-week streak, 3 trophies, the feestmuts).
- Start-up then works per household: the owner's chore list is seeded when the owner's household is
  empty (a fresh database, as before), and `LeesmodelVernieuwingService` runs once per household.
  An invited household gets its starter list when the account is made (slice 2).

### 8.3 The klus konijn

- At the first sign-in through an invite: "Wie helpt jou?" **Kat** or **Konijn**, plus the name.
  _As built:_ changing it later on the profile moves to slice 4, next to the fur colours, so the
  profile gets one "how my animal looks" section rather than two.
- The rabbit is a new sprite on the cat's canvas (26 × 22 plus 6 rows of headroom), drawn as a
  grey **Hollander** (Dutch rabbit) with a white blaze and collar. Same three poses and blink, same
  growth: **konijntje** (lv 1–4: big eyes, short ears), **konijn** (5–14), **majesteit** (15+: ear
  tufts, cheek fluff, sparkles). The seven accessories are redrawn for the long ears (hats sit
  between them, the flower on an ear). Fur colours to choose from come in their own slice (§8.6).
- Same game, same rules, same picker, her own Beheer. Every "de kat" text follows the animal.
- Home screen: the layout links a per-animal manifest, so her installed app is called
  **Kluskonijn** with a rabbit icon (same address, kluskat.gemberkoekje.nl).
- **Her starting list** (approved 2026-11-30): 27 generic chores, about 15 a week, staggered like
  yours, seeded when she picks her animal; she trims it on Beheer. The file is
  `Kluskat.infrastructure/Services/starterlijst.json`.

  | Waar | Klus | Dagen | Grootte |
  |---|---|---|---|
  | Keuken | Stofzuigen of vegen | 7 | S |
  | Keuken | Aanrecht en kastjes nat afnemen | 7 | S |
  | Keuken | Koelkast: over-de-datum weggooien | 14 | S |
  | Keuken | Magnetron schoonmaken | 14 | S |
  | Keuken | Vloer dweilen | 14 | M |
  | Keuken | Oven schoonmaken | 28 | M |
  | Keuken | Koelkast: planken en lades afnemen | 84 | M |
  | Keuken | Waterkoker ontkalken | 84 | S |
  | Keuken | Afzuigkapfilter schoonmaken | 180 | M |
  | Badkamer | Handdoeken verschonen | 7 | S |
  | Badkamer | Wastafel en kraan schoonmaken | 7 | S |
  | Badkamer | Spiegel poetsen | 14 | S |
  | Badkamer | Douche schoonmaken | 14 | M |
  | Badkamer | Vloer dweilen | 14 | S |
  | Toilet | WC schoonmaken | 7 | S |
  | Woonkamer | Stofzuigen | 7 | S |
  | Woonkamer | 10 minuten opruimen | 7 | M |
  | Woonkamer | Stof afnemen | 14 | S |
  | Slaapkamer | Beddengoed verschonen | 14 | M |
  | Slaapkamer | Stofzuigen | 14 | S |
  | Slaapkamer | Matras keren | 84 | S |
  | Gang | Stofzuigen | 14 | S |
  | Afval | Vuilnis buiten zetten | 7 | S |
  | Afval | Papier en glas wegbrengen | 14 | S |
  | Planten | Water geven | 7 | S |
  | Overal | Deurklinken en lichtknopjes afnemen | 28 | S |
  | Ramen | Ramen zemen (binnen) | 84 | L |

### 8.4 Maatjes and cheering

- **What a maatje sees**: only what was done, never what is left and never a skip. The product
  rule ("nothing counts what is left") extends to maatjes. A done chore shows as name, room and
  time; the maatje page also shows the animal, its level and "deze week N klusjes".
- **Both ways**: you see what she did and can cheer her too.
- **Where**: a pill top right on the klus screen with the maatje's animal head and name, and a dot
  when there is something new to cheer. It opens the maatje page: the last 7 days, grouped per day.
- **A cheer is one tap on a sticker**: Lief (hart), Knap! (ster), Lekker bezig (vlam), and a fourth
  from the cheerer's animal (konijn: wortel "Hop hop!", kat: visje). One sticker per completion; a
  tap on another one replaces it. No free text in these slices.
- **Receiving**: the next time you open the app, a card at the top of the klus screen: her rabbit
  hopping, "Sanne juicht voor je!", the chore and the sticker. "Dank je" clears it. Several cheers
  share one card (at most three rows).
- An undone completion ("Oeps, niet gedaan") disappears from the maatje page with its cheers.
  Completions entered on Beheer are not shown (they were not "played", as with XP).
- Cheers give no XP and no trophies for now. (Trophies are computed, so "Aangemoedigd" or
  "Supporter" could be added later and be earned retroactively.)
- **Notifications**: in the app first (slice 3). Web Push follows in slice 4: she hears it when you
  do a chore, you hear it when she cheers. It works on Android, and on iOS 16.4+ once the app is on
  the home screen; it needs a service worker, two VAPID keys and a stored subscription per
  device.

### 8.5 What you have to do

- A Google OAuth client: a Google Cloud project named Kluskat (its consent screen shows that name to
  her), redirect URI `https://kluskat.gemberkoekje.nl/signin-google`, and published (in "Testing"
  only listed test users can sign in). Reusing DatumPrikker's client would show her a DatumPrikker
  consent screen.
- A Microsoft app registration (Entra admin center, "personal Microsoft accounts" allowed),
  redirect URI `https://kluskat.gemberkoekje.nl/signin-microsoft`.
- New fields on the `kluskat-secrets` 1Password item: `Authentication__Google__ClientId`,
  `Authentication__Google__ClientSecret`, `Authentication__Microsoft__ClientId`,
  `Authentication__Microsoft__ClientSecret`, `Auth__Eigenaar`; `Auth__Password` can go after the
  switch. The deployment in gembernodes gets the new env vars.

### 8.6 Slices (one PR each, a stop after each)

1. **Google and Microsoft sign-in, accounts, your data moved to you.** Tenancy plus the migration, verified on a
   copy of the live database first. Visible change: only the sign-in.
2. **Invites, the second household and the rabbit.** Invite link, "Wie helpt jou?", the rabbit
   sprite with all poses, forms and accessories (on `/Dev/Katten`), per-animal texts and manifest,
   her starting list. _Built 2026-11-30 (mock: `mock/slice2.html`); joining also stores the maatje
   pair, so slice 3 starts from it._
3. **Maatjes and cheering in the app.** The maatje pill and page, stickers, the cheer card.
   _Built 2026-11-30 as in the first mock (screens 4–6). With more than one maatje the button shows
   two heads and "Maatjes", and the page has a card per maatje. A given sticker shows as a chip
   with "wijzig" to pick another. The dot means: a maatje did a klus since you last opened the
   page._
4. **Fur colours** (asked for on 2026-11-30). A handful of colours per animal to choose from, for
   choice only: open from the start, not unlocked by level. Picked on the profile next to the
   wardrobe ("Vacht"), stored in the household's `Profiel`, and drawn by swapping the sprite's fur
   palette, so every pose, form and accessory works in every colour. This also answers the open
   question in §8.3: she can pick the colour closest to a real rabbit. _Built 2026-11-30 as in
   `mock/slice4.html`: the cat in Rood (the old look), Grijs, Zwart, Wit and Lapjes; the rabbit in
   Grijs (the old look), Bruin, Zwart, Wit and Wild. Dark coats get amber eyes, the white rabbit
   pink ones. A "Je dier" card on the profile, above De kast, switches between cat and rabbit and
   picks the coat; switching keeps a coat both animals have (grijs, zwart, wit) and otherwise takes
   the new animal's default. The home-screen icon stays one per animal._
5. **Push notifications**, both directions.

## 9. The first maatjes' feedback (2026-12-01)

Two invited friends started on 2026-12-01 and reported straight away. Answered the same day:

- **"Klaar voor nu" was a dead end.** After Gedaan and "Klaar voor nu" the only way on was "Toch
  nog eentje", which felt like being sent to the next chore. The win screen and "Klaar voor nu" now
  have the klus screen's top bar (level → profile, streak, maatjes) and "Klaar voor nu" the beheer
  link.
- **The two friends could not see each other.** Both were invited by the owner, so each was a
  maatje of the owner only. Now **everyone can make a link** on the profile ("Maak een
  maatjes-link"), but a link not made by the owner only works for an account that already exists:
  following it makes maatjes, signing in with an unknown account through it is refused. The site
  stays invite only, and only the owner lets new people in.
- **"Let me pick from a few chores that suit my mood and energy."** That bends the product rule
  ("the klus screen shows one klus"), so it is **opt-in per account**: "Laat me kiezen" on the
  profile (stored on the household's `Profiel`). The screen then shows up to three: the most urgent
  chore of each size, filled up with the next most urgent when a size is missing, smallest first, so
  the choice reads as "how much energy do I have". Skips and the "Geen tijd" cap still apply.
  "Andere klussen" skips all three (as Geen zin). Still never a count of what is left: three is the
  most it ever shows, and fewer when fewer are due. Accounts without it keep one at a time.
- **"Nog niet nodig"**: the chore had been done on Sunday, without the app. **"Was al gedaan"** on
  the klus card marks it done now, like Beheer's "Gedaan op": the chore moves on, but there is no XP
  and maatjes do not see it. It counts as a tap in the skip window.
- **A bug: the starter list stopped after 16 of 27 chores.** Each chore is its own stream, saved one
  by one with the request's cancellation token, so a dropped or repeated welcome request cut the seed
  off, and "the list is not empty" kept it that way. The seed now ignores the request's token, runs
  one at a time, and fills in what is missing: every starter chore the household never had (same
  room and name, retired ones included) is added. It runs at the welcome and at every start until it
  has gone through in full once (`Profiel.StarterlijstToegepast`); after that the list is left alone,
  so a later change to `starterlijst.json` does not reach existing households and a trimmed list
  stays trimmed. Known edge: a starter chore that was renamed before the top-up comes back under its
  old name.

Not built, noted: a **shared household** (two accounts on one list, so two people in the same house
do not both vacuum on the same day). Designed in §10.

## 10. Huisgenoten: one list for a shared house (agreed and built 2026-12-01)

The ask (a maatje, 2026-12-01): a friend who lives with her partner would like Kluskat, but then
"the app has to know those chores are in the same house, so they don't both vacuum on the same day".
Two accounts, one chore list. The mock is [mock/huishouden.html](mock/huishouden.html) (serve
`Kluskat/` with `python -m http.server` and open `/mock/huishouden.html`; it uses the real
`site.css`).

Answered on 2026-12-01:

- **Only the list is shared.** Each keeps their own animal, XP, level, trophies, streak, outfit and
  skips; a klus counts for whoever tapped Gedaan.
- **Two people get different klussen.** A klus on one person's screen is held for them for a while;
  the other gets the next one, unless it is the only one left.
- **Joining parks your own list.** It stays as it was and comes back if you stop sharing. Your XP,
  level and trophies come along: they are yours.
- **Only existing accounts can join.** A household link works like a maatjes link; a brand-new
  housemate first needs the owner's invite. The owner stays the only door in.

### 10.1 What is shared, what stays yours

| Shared by the household | Yours |
|---|---|
| The klussen: list, intervals, sizes, "last done" | Your animal, coat and outfit |
| Beheer: anyone can add, edit, retire or fix a date | Your completion log, so your XP, level, trophies and streak |
| Which klus is held for whom (§10.3) | Your skips and "Geen tijd" cap; "Laat me kiezen" |
| | Your maatjes and cheers |

- A klus done by either of you moves on for both: that is the point.
- The product rule holds: nobody sees what is left. A housemate sees the list on Beheer (as now)
  and what the other *did*, never what the other skipped.
- Housemates are maatjes automatically, so the maatje button, the maatje page and cheering work
  between them as they do now. "Wat Daan deed" is the maatje page, not a new screen.
- Trophies keep counting your own completions; "Elke kamer gedaan" counts the rooms of the shared
  list.

### 10.2 Joining and leaving

- **Inviting**: a "Huisgenoten" card on the profile, below Maatjes: "Nodig een huisgenoot uit" makes
  a link (one use, 7 days, like the other invites). Anyone may make one; it only works for an
  account Kluskat already knows. **Two per household for now**: once someone shares your list, the
  button goes away. The model has no limit, so it can come back.
- **Following it**: "Noor wil haar lijst met je delen", with both animals and three lines: you do
  your klussen from one list, so what Noor does you don't have to; your XP, level and trophies stay
  yours; your own list is kept and comes back if you stop sharing. "Lijst delen" or "Nee, toch
  niet". Signed out, you sign in first; an unknown account is refused as with a maatjes link.
- **What joining does**: your account points at Noor's household. Your own list is parked: nothing
  is moved or changed, it just is not the one you see. Your skips start fresh. You become maatjes if
  you were not already.
- **Stopping**: "Stoppen met delen" on the card, with a confirmation ("Je krijgt je eigen lijst terug,
  zoals je hem achterliet. Wat je op de gedeelde lijst deed, blijft van jou."). The one whose list
  it is can also say "Daan hoort er niet meer bij"; it has the same effect for Daan. Either way you
  stay maatjes.
- **One household at a time**: someone who shares a household (either side) must stop before joining
  another. A link to your own household says so.
- **The household's list is its first member's.** That person cannot leave it (they can only see the
  others off); moving the list to the one who stays would mean moving data, and is left for when it
  happens.
- A new account that joins a household right after its welcome has an untouched starter list
  parked. Harmless; it is there if they ever stop sharing.

### 10.3 Two people, different klussen

- When the klus screen shows a klus in a household of more than one, it is **held** for that person:
  a small shared record (klus, who, until when). The hold lasts **30 minutes** and ends early on
  Gedaan, Geen zin, Geen tijd or Was al gedaan.
- The picker leaves out klussen held for someone else, before it picks. If that leaves nothing, it
  shows a held klus anyway, with a line under the card: "Noor is hier misschien al mee bezig."
- "Laat me kiezen" holds the three on screen; a housemate gets the next three.
- One person alone in their household never writes a hold: the klus screen keeps writing nothing
  when you only look.
- Pressing Gedaan on a klus your housemate did in the meantime still counts: both of you did it.
  Holds make that rare.
- "Oeps, niet gedaan" only takes back your own completion, and only while nobody did the klus since.

### 10.4 Screens

1. Profile, "Huisgenoten" card: no one yet, with the invite button.
2. The link made: "Stuur deze link aan wie bij je woont en Kluskat al gebruikt."
3. The invite page for a household link.
4. Two phones side by side: Noor and Daan each get a different klus at the same moment.
5. The last klus left, held for the other: the line under the card.
6. Profile after joining: the housemate, "Stoppen met delen", and its confirmation.

Everything else (win screen, Klaar voor nu, Beheer, the maatje page) looks as it does now. The
privacy page gets a line: housemates see the whole shared list and what the other did.

### 10.5 Under the hood

- **Two tenants instead of one.** Today the tenant is the account, for everything. The list
  (klus streams, `KlusOverzicht`, the new hold document) moves to a **household** tenant; the
  personal documents (`Voltooiing`, `Sessie`, `Profiel`) stay on the account. `HuidigHuishouden`
  carries both, and `HuishoudenSessies` opens a list session or a personal session; each store
  adapter picks one.
- **Nothing moves.** An account's household id is its own account id until it joins another
  (`Gebruiker.Huishouden`, empty meaning its own). Every existing row is already in the right place,
  so slice 1 changes no behaviour and needs no migration.
- **Invites**: `Uitnodiging` gets a kind (maatje or huisgenoot); existing ones read as maatje.
  Joining also stores a `Maatschap` when the two are not maatjes yet.
- **Events stay frozen.** Nothing new on the klus stream: who did a klus is in the personal log,
  where the game already reads it.
- **Start-up** stays one pass per account, each on its own list: every list is some account's own
  (a shared one its first member's, a parked one its owner's), so the owner's seed, the starter
  top-up and the overview refresh each meet every list once. _As built:_ simpler than first drawn.
  The starter top-up also refuses to run on a list that is not the account's own, so finishing the
  welcome after joining never tops up the shared list.
- **The request** reads the account on every request to learn its list (`HuishoudenKeuze`), not the
  cookie: a housemate who is seen off loses the shared list at once.
- **Undo**: `GedaanTerugdraaien` checks that the klus's latest completion is in your own log.
- The event store stays single-tenant (§8.2); streams are stamped with the household's tenant, so a
  housemate's append goes through the same household session.

### 10.6 Answered after the mock (2026-12-01)

- **Skips count household-wide for the bonuses.** The klus stream records a skip but not whose, so
  the Dapperheidsbonus and "Overwinnaar" also count your housemate's skips ("you beat what Daan
  dodged"). Accepted for now; counting only your own would need a personal record of skips.
- **A hold lasts 30 minutes**: long enough to do an M klus, short enough that a phone left open does
  not block anything for long.
- **Two people per household** is all that is expected for now (§10.2).

### 10.7 Slices

1. **Two tenants**: list and personal sessions, `Gebruiker.Huishouden`, the start-up split. No
   visible change; the Postgres specs prove each document lands in the right tenant.
2. **Huisgenoten**: the household link, the invite page, joining (parking the own list, automatic
   maatjes), stopping and seeing someone off, the profile card, the privacy line.
3. **Different klussen**: holds, the "misschien al mee bezig" line, undo of your own completion only.

All three were built on 2026-12-01 (NOTES.md, phase 10). The invite page says "… wil een lijst met
je delen" rather than "haar lijst", and a housemate link makes no account, not even the owner's.
