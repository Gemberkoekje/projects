# Klaverjas: notes per slice

_To understand the code, start with `Klaverjas.core/Standen/StandBerekening.cs` (every scoring rule
in one pure function), then `Klaverjas.application/Commands/UitslagOpslaanHandler.cs` (what Dad types)
and `Klaverjas.WebApp/Pages/Beheer/Uitslag.cshtml` (where he types it). For who may see what, read
`Klaverjas.WebApp/Toegang.cs`. The why is in [PLAN.md](PLAN.md). (Slices 1–3 below name the admin pages
by their old root paths; since slice 4 they live under `Pages/Beheer` and `/beheer/...`.)_

## Slice 1: the core app (2026-11-23)

Dad can sign in, keep the players, enter an evening and see the standings exactly as the players
will see them. Built from the approved mock; nothing is online yet and nothing is imported yet.

**What is there**

- **Avonden**: the next evening (first club day after the latest entered one, skipping evenings
  without play) with "Uitslag invullen", the season's evenings newest first with "Wijzigen", the
  evenings without play among them, and a date box to open any other evening.
- **Uitslag invullen**: every active member as "Speelt"; status Speelt / Slaper / Afwezig as radio
  buttons drawn as the mock's segmented control (works without script), the slaper's round, card
  total and pits. Live hints ("Klopt dit?", "Precies 4200 gespeeld: wordt niet groen"), Enter moves
  to the next box, substitutes added from the list or by a new name, removable. A refused save keeps
  everything as typed and names the players concerned.
- **Stand**: "Stand na week N", the evening's winners, the points table with the month's club days
  as columns (evenings without play show their reason), the substitutes under it, the pits table
  with "Week totalen", the legend, "Uitslag wijzigen".
- **Spelers**: members and substitutes, "Wijzigen" in place (name, kind, email, phone, address,
  birthday, Doet mee / Gestopt, In de stand), "Nieuwe speler".
- **Instellingen**: club name, absence score, play day, first evening of the season, evenings without
  play (add / remove), the four colours.
- Sign-in with Dad's password, a year-long sliding cookie, `noindex` everywhere, `/healthz`.
- CI: `.github/workflows/klaverjas-build-and-push.yml` builds and tests every PR; on main it also
  pushes `ghcr.io/gemberkoekje/klaverjas` (the cluster deploy is slice 6).

**Decisions taken while building** (none changes the approved screens)

- **R17 "joins"** is a date on the player, `LidVanaf`: the day Dad adds a member. Evenings before it
  without a result count as absent. Slice 2's import must set it to `DateOnly.MinValue` for members
  who were there from the start, or they would get 4200 for every imported evening they miss.
- A **new evening lists every active member**, whatever their `LidVanaf`, so a member added the day
  after their first evening still appears on it.
- **Stopping (R18)**: a save that turns "Doet mee" into "Gestopt" also takes a member out of the
  stand, unless the stand was changed in the same save. Keeping a stopped member in is a second save
  ("Blijft in de stand"); the page's script mirrors this.
- The **absence score is the current setting for every evening**: changing it re-scores the past.
  Fine for a fixed 4200; worth knowing before anyone changes it mid-season.
- **R16**: the quarter's lowest evening is computed per member (`StandRegel.Laagste`) but not shown
  yet; the Eindstand question (Q17) decides what to do with it.
- An evening without play cannot be entered (refused) and a played evening cannot be made one.
- Not built yet, on purpose: the password change and the players' password (slice 4), "Rondes per
  avond" (only the table plans use it, slice 3), the mail settings (slice 5), "Ledenlijst printen".

**Gotchas**

- `<option>` is a tag helper in Razor. A local markup function that renders one must be `async Task`
  (MVC1006), or the build fails with errors in the generated file.
- A `<form method="post">` without `asp-page` posts to the current address, handler and all. After
  "Invaller toevoegen" the address is `?handler=Invaller`, so "Opslaan" added a second substitute
  instead of saving. Every form that can be reached through a handler now has `asp-page`.
- `docker compose up -d postgres` still checks `KLAVERJAS_PASSWORD` (the web app's variable): put
  both variables in `.env`.
- Port 5436 is taken on the dev machine (kasboek); Klaverjas uses 5437.

**Checked**

- 53 specs: R1–R7 and R16–R19 on the standings (ties, gap, absence by status, slaper totals as
  typed, substitutes in the podium only, pits ties, week totals without substitutes, joining,
  stopping, quarter's lowest marked not subtracted, calendar-year seasons), the calendar, the entry
  checks, the player rules, the queries, the password compare.
- In the browser against a local Postgres, with the mock's invented names and week 45–47 numbers:
  the totals match the mock, the week totals come out as 28 and 36 (the sheet showed 27 and 35, its
  formula error), a re-saved evening left one `AvondVersie`, an evening without play shows in the
  month column and is skipped as the next evening, "Gestopt" took the member out of the stand.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Models` | `Speler`, `Uitslag`, `Avond`, `Instellingen` (+ `GeenSpeelavond`, `Kleuren`), `Kalender` |
| `Klaverjas.core/Standen` | `StandBerekening` (the rules) and the `Stand` it returns |
| `Klaverjas.application/Commands` | add/change a player, save an evening, settings, evenings without play |
| `Klaverjas.application/Queries` | Avonden, the entry screen, the standings, players, settings |
| `Klaverjas.application/Ports` | `ISpelerStore`, `IAvondStore`, `IInstellingenStore` |
| `Klaverjas.infrastructure/Adapters` | the Marten stores (`AvondVersie` lives with the evening store), the key ring |
| `Klaverjas.WebApp/Pages` | Index (Avonden), Uitslag, Stand, Spelers, Instellingen, Aanmelden, Fout |
| `Klaverjas.WebApp/wwwroot` | `site.css` (from the mock), `js/uitslag.js` |
| `Klaverjas.test` | specs per layer, in-memory stores, invented fixtures |

**Next: slice 2**, importing 2026 from "Standen" plus an export of all scores. Set `LidVanaf` to
"since always" for imported members, turn the holiday texts into evenings without play, and list
every difference with the workbook's totals.

## Slice 2: Excel inlezen and alle scores downloaden (2026-11-23)

Dad (or you) can read his "Standen week NN.xlsx" into the app and download every score again. Reading
writes nothing: a check screen first shows what comes in and every place where the app's sums differ
from Excel's; only "Inlezen" writes. Built from the approved mock `mock/inlezen.html`.

**What is there**

- **Instellingen → Excel**: "Bestand lezen" (upload) and "Downloaden (Excel)".
- **Excel inlezen** (`/Inlezen?id=…`): what comes in (evenings, members, evenings without play,
  substitute scores), the names the two sheets spell differently with a choice to re-couple, "Klopt
  het met de Excel?" (points, pits, pits on an evening without play, week totals), "Inlezen" /
  "Annuleren". After "Inlezen", Avonden says what was written.
- **Download**: one .xlsx with "Punten {jaar}" and "Pitten {jaar}" laid out like Dad's sheet (with his
  colours), "Alle uitslagen" (one row per result, every season) and "Spelers".

**How the import reads the workbook** (`ClosedXmlStandenLezer`, `ImportPlanner`)

- It finds its way by labels, not addresses: the "Naam" header, the row with the most dates, the
  totals right of "Naam", the "invallers" row (points sheet) and "Week totalen" row (pits sheet).
  Totals are read as Excel last saved them, never recalculated.
- A date column with text instead of scores ("Pasen") is an evening without play. Next January's
  column on the sheet is left out.
- Names are coupled across the two sheets: the same name first (capitals, accents and spacing don't
  count), then one at least 85% alike and clearly the best ("Lijkt op: klopt dit?"). Dad can re-couple.
- Exactly 4200 is Afwezig, **unless that player has pits that evening**: then it was a played 4200.
- The unnamed "invallers" row becomes one substitute, "Invaller (uit Excel)".
- Members get `LidVanaf = since always`; players already in the app are reused by name.
- An evening already in the app is replaced (the old one kept as an `AvondVersie`); the season's first
  evening and the evenings without play go into Instellingen.
- The differences are computed with the same `StandBerekening` as the live standings, over the
  workbook's evenings only.

**What the real workbook gave** (checked locally on "Standen week 45"; the data was wiped afterwards)

- 42 evenings, 20 members, 3 evenings without play, 4 substitute scores; 18 names equal, 2 a letter off.
- **All 20 points totals equal the workbook's**, also on the Stand page after "Inlezen".
- Pits: 699 against Excel's 708. The 9 are pits typed on 4 May, which the points sheet marks "vier
  mei" (no play): not imported, and said so on the check screen (Q19 for Dad).
- One 4200 with 2 pits (7 September) was a played 4200: that rule came from it.
- 14 "Week totalen" cells differ: the sheet's formula skips members (always lower in Excel).

**Gotchas**

- ClosedXML: read `CachedValue` for formula cells; `Value` would recalculate.
- curl on Windows (Git Bash): `-F "file=@path;type=…"` fails with error 26 when the path has spaces;
  copy the file first.
- The in-app browser can't pick a local file for an upload; test uploads with curl and the auth cookie.
- Sonar S5693 caps upload limits at 8 MB; the page allows 5 MB (the workbook is about 200 kB).
- Never commit the workbook, a real name, or a screenshot of the check screen: it shows real names.

**Also on this branch**: slaper cards print 1600 under Punten and a red "Slaper n" under Pitten in
the round sat out, as on Dad's own card sheet (mock and card proof print updated; the live mock on
gembernodes still shows the old card).

**Files**

| Where | What |
|---|---|
| `Klaverjas.application/Import` | `StandenBestand` (as read), `ImportPlanner` (pure), `ImportVoorstel`, `NaamVergelijker` |
| `Klaverjas.application/Commands` | `ImportVoorbereiden`, `ImportKoppelingWijzigen`, `ImportUitvoeren`, `ImportAnnuleren` |
| `Klaverjas.application/Queries` | `ImportVoorstelOphalen`, `ExportMaken` |
| `Klaverjas.application/Ports` | `IStandenLezer`, `IImportVoorstelStore`, `IExportSchrijver` |
| `Klaverjas.infrastructure/Adapters/Excel` | `ClosedXmlStandenLezer`, `ClosedXmlExportSchrijver` |
| `Klaverjas.WebApp/Pages/Inlezen.*` | the check screen, upload and download handlers |
| `Klaverjas.test/Import` | reader (on an invented workbook built in code), planner, export specs |

**Next: slice 3**, "Kaartjes en tafelindeling" (D12, D13, D15, D18).

## Slice 3: kaartjes en tafelindeling (2026-11-23)

Dad can prepare an evening: tick who gets a card, pick the slapers (with a fair proposal), print the
score cards, and print the table plan with its score sheets. Built from the approved mock; the app
never draws numbers (R12).

**What is there**

- **Avonden**: "Kaartjes en tafels printen" is the big button before the evening; once the evening is
  prepared, "Uitslag invullen" becomes the big one.
- **Kaartjes en tafelindeling** (`/Voorbereiden?datum=…`): who gets a card (all active members
  ticked), blank cards, "Wie slaapt er?" (the expected number of players, one row per slaper number
  with its round and each member's "N× geslapen", "Eerlijk voorstel"), "Kaartjes printen", and the
  plan by seat number for any number of players with "Deze tafelindeling printen" / "Alle aantallen".
- **Kaartjes printen** (`/Afdrukken/Kaartjes`): 12 per A4 in Dad's own layout. First name (full name
  when two active members share it); a slaper's card has the number top right, and 1600 plus a red
  "Slaper n" in the round sat out.
- **Deze tafelindeling printen** (`/Afdrukken/Tafels?aantal=…`): the overview for the wall (A4
  portrait), then one score sheet per table per round, two A5 per A4 landscape, cut down the middle.
  **Alle aantallen**: an overview for every number of players, 24 A4.
- **Uitslag invullen** starts the picked slapers as Slaper in their round.

**Decisions taken while building**

- **The table plans are computed, not imported (D13 changed).** Dad's evening workbook has no clean
  scheme: its score sheets mix seat numbers with names pulled in from the last draw, the formulas behind
  those names point at different columns from sheet to sheet, some blocks are empty or `#REF!`, and
  there are no sheets for 19, 23 or the small odd numbers. The plans use the approved mock's seeded
  search (ported exactly; specs pin a few rounds to the mock's values), so Dad gets the plans he saw.
  Properties, checked for every number by the specs: everyone plays once a round; the slapers are
  the lowest numbers (round 1 sits out 1…s, round 2 the next s, round 3 the next s, so slaper n's
  round follows from n); nobody gets the same partner twice; with 16+ players nobody sits with the
  same people twice. **Seven players has no plan** (nine sit-outs, seven players).
- The **expected number of players follows the ticked cards** until Dad picks one himself (stored as
  `VerwachtZelfGekozen`); a moment after the last tick the page saves itself and shows the slaper rows.
- **Eerlijk voorstel** keeps every pick and fills the empty places with who sat out least, then
  longest ago, then by name. A slaper must have a card.
- The **"N× geslapen" count starts from the evenings entered in the app**: neither the Excel import
  nor the app knows the old `slapers` sheet's history.
- **Printing is HTML** with named pages (`@page staand` / `@page liggend`), so one print job holds
  the portrait overview and the landscape sheets. The designs are in rem with the proof prints' root
  sizes (3.3 mm for cards, 4.95 mm for sheets). QuestPDF (D6) is not needed for this.

**Checked**

- 187 specs, including the plan properties for all 24 numbers of players, the fair proposal, the
  expected-number rule, the cards and the pre-set slapers.
- In the browser with invented players: unticking three gave 17 expected and three slaper places;
  "Eerlijk voorstel" skipped the three who sat out before; 19 cards on 2 A4; the entry screen started the
  slapers in rounds 1–3; Avonden switched its big button.
- Printed to PDF through Chrome: the cards on 2 portrait A4; the 17-player plan as 1 portrait overview
  plus 6 landscape pages of score sheets, matching the proof print; every overview keeps at least
  33 mm to the paper edge (25–28 players got tighter rows).

**Gotchas**

- Chrome's `printToPDF` honours named pages only with `preferCSSPageSize: true`.
- A Razor `RedirectToPage(null, null, values, "slapers")` keeps the scroll place with a fragment.
- The table plan must stay stable: printed overviews and score sheets of one evening must agree. The
  pinned specs guard the seeded search; never "improve" it without accepting that plans change.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Tafels` | `Tafelschema` (+ `Tafel`, `Ronde`), `Tafelschemas` (the seeded search), `SlaperKeuze` |
| `Klaverjas.core/Models/Voorbereiding.cs` | an evening's preparation |
| `Klaverjas.application` | `VoorbereidingOpslaan`, `VoorbereidingOphalen`, `KaartjesOphalen`, `IVoorbereidingStore`; `UitslagOphalen` pre-sets slapers |
| `Klaverjas.WebApp/Pages` | `Voorbereiden`, `Afdrukken/Kaartjes`, `Afdrukken/Tafels`, `Shared/_Afdruk`, `Shared/_Tafelindeling` |
| `Klaverjas.WebApp/wwwroot/css/afdruk.css` | the print pages |

**Next: slice 4**, the players' page at klaverjas.gemberkoekje.nl with the players' password, the
handout slips, "Zet de stand online" and the /beheer split.

## Slice 4: the players' page, online and two passwords (2026-11-23)

The standings are online for the players, behind the club's password, the moment Dad presses "Zet de
stand online". His own screens moved to /beheer. Built from the approved mock.

**What is there**

- **The players' page** (`/`): "Stand na week N", the date, Dad's note, "Winnaars van de avond", then
  on a phone the points and pits rankings with only the latest week (`#`, Naam, Totaal, wk N), and
  on a computer (60rem and wider) the whole month as on Dad's sheet. "Online gezet op …" and a small
  "Beheer" link at the bottom. Before anything is online it says so.
- **The players' sign-in** (`/aanmelden`): the mock's "De stand bekijken" screen. While no players'
  password is set it says the page is not open yet.
- **Dad's screens under /beheer** (`/beheer`, `/beheer/stand`, …) with his own sign-in at
  `/beheer/aanmelden`. A player who follows the "Beheer" link is sent there too.
- **Stand → "Online zetten"**: the note ("Bericht erbij"), and one button that reads "Zet de stand
  online", then "Staat online ✓" (resting), or "Verbeterde stand online zetten" with a warning banner
  once anything the players would see has changed. Editing the note wakes the resting button.
  "Bekijk de spelerspagina" opens `/` in a new tab.
- **Avonden** has the mock's Online column: "✓ Online" (with the time on the latest), "Gewijzigd, nog
  niet opnieuw online", or "Nog niet online".
- **Instellingen**: "Spelerspagina" with the players' password and "Briefjes printen", and "Uw
  wachtwoord" (new, twice). **Briefjes** (`/beheer/afdrukken/briefjes`): 10 per A4 portrait, cut lines,
  club, address, password and "Eén keer intypen, daarna onthoudt uw telefoon of computer het."

**Decisions taken while building**

- **What goes online is a frozen copy** (`OnlineStand` holding a `StandWeergave`): names and numbers
  only, never email, phone or address (a spec checks it). Dad's own Stand screen draws the same
  `StandWeergave` live, through the same partial (`_StandTabellen`), so "Zo zien de spelers de stand"
  is literally what goes online. Whether it changed is a SHA-256 of the copy's JSON against the live
  one, so new colours do not count as a change and a new name or score does.
- **One cookie, two roles.** Dad's role opens everything, the players' page included. The cookie's key
  is derived from the password it was opened with, checked on every request, so a password change
  signs the other phones or computers out; Dad's own computer is signed in again on the spot when he
  changes his password.
- **The players' password ignores capitals and spaces at the ends**: phones capitalise the first
  letter and older players do not notice. It is kept readable (Dad prints it on the slips); Dad's
  own password is a salted PBKDF2-SHA256 hash (600,000 rounds).
- **The players' password never opens /beheer**, even if someone once made them equal; saving
  refuses to make them equal in the first place (both ways).
- **`Auth:Password` stays valid** after Dad chooses his own: it is the site keeper's way back in
  ("Wachtwoord vergeten? Bel de beheerder van de site").
- **No confirm dialog** before going online (the mock had one): Dad has just checked the standings
  above the button, and a mistake is fixed by correcting and pressing again. Fewer clicks for him.
- **Sign-in posts are rate limited per address**, opening the form is not: Dad's form 10 posts per
  5 minutes, the players' 40, since a whole club evening may sign in over one wifi.
- **Addresses are lower case** (`LowercaseUrls`), so links read `/beheer/stand` like what Dad types.
- The slips and the online texts take the address from the request, so they follow whatever web
  address the site gets (Q2).
- The month columns now also include an evening entered on another weekday, so the latest evening
  always has its column (the phone's "wk N").

**Checked**

- 229 specs (42 new): password hashing; the players' password rules; the cookie keys changing with
  each password and only that door's; the copy online (refused before the first evening, the note,
  the time, too long a note); "Verbeterde stand" after a correction and not after new colours; the
  players seeing the copy, not the correction; the Avonden column; `StandWeergave` columns, cells,
  substitutes, winners and that no personal details go online.
- Against the running app with invented players: every redirect (`/` → `/aanmelden`, `/beheer/…` →
  `/beheer/aanmelden` with the way back); a player's password with a capital and spaces signs in; a
  player gets nowhere in /beheer; the players' password at /beheer is refused with its own message;
  an outside return address is ignored; changing the players' password signed the player out and
  kept Dad in; Dad choosing his own password kept his computer in and signed a second computer out,
  and both his own and the configured password sign in afterwards; the rate limit answered 429.
- In the browser: Dad's Stand with the note and "Zet de stand online" → banner and "Staat online ✓";
  a correction → warning banner and "Verbeterde stand online zetten" while the players still saw the
  old total; after pressing, the new total. The players' page at phone width (375px, no sideways
  scroll; matches the mock) and computer width (the month tables); the sign-in on a phone; the
  Instellingen cards; the slips (10 on one A4, the real address `klaverjas.gemberkoekje.nl` on one
  line); every admin page and print page answering 200 with no link left to an old path.

**Gotchas**

- In a Razor *page* the request is `HttpContext`, not `Context` (that is the MVC view property).
- `dotnet run --environment Development` does not set the environment: `dotnet run` takes
  `--environment` for itself. Use the launch profile.
- NUnit shares one fixture instance across its tests: stores built in field initialisers leak.
- Bash heredocs choked on some of the C# in this slice; scripts went into files instead.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Standen/StandWeergave.cs` | the standings as the players see them (+ `Kolom`, `WeergaveRegel`, `WeergaveCel`, `WeergaveWinnaar`) |
| `Klaverjas.core/Models/OnlineStand.cs`, `Wachtwoord.cs` | the copy online; Dad's password hash and the players' comparison form |
| `Klaverjas.core/Models/Instellingen.cs` | `Spelerswachtwoord`, `BeheerWachtwoord` |
| `Klaverjas.application` | `StandOnlineZetten`, `OnlineStandOphalen`, `IOnlineStandStore`, `Online/HuidigeStand` (live copy + fingerprint); `StandOphalen` and `AvondenOphalen` compare with what is online; `InstellingenOpslaan` takes the passwords |
| `Klaverjas.infrastructure/Adapters/Application/MartenOnlineStandStore.cs` | the copy online |
| `Klaverjas.WebApp/Toegang.cs` | roles, keys, sign-in, the cookie check, the right sign-in page |
| `Klaverjas.WebApp/Pages` | `Index` + `Aanmelden` (players), `Shared/_Spelers` (their layout), `Shared/_StandTabellen`; `Beheer/*` (all of Dad's pages, moved), `Beheer/Aanmelden`, `Beheer/Afdrukken/Briefjes` |
| `Klaverjas.WebApp/wwwroot` | players' page and online styles in `site.css`, slips in `afdruk.css`, `js/stand.js` |

**Next: slice 5**, email and the PDF as an optional extra (D2), then slice 6 (gembernodes: the
players' page replaces the static mock at klaverjas.gemberkoekje.nl).

## Slice 5: email and the PDF, an optional extra (2026-11-24)

Below "Online zetten", Dad can now mail the standings that are online to every member with an
address, with the PDF attached, after a test mail to himself if he likes. Built from the approved
mock; sent from your Gmail through the cluster's mail secret (Q1).

**What is there**

- **Stand → "Ook e-mailen"**: how many members get it (each their own mail), who has no address ("Print
  de PDF voor hen"), what went out this week, and the buttons "E-mailen…", "Proefmail naar mij",
  "Zo ziet de e-mail eruit" and "PDF bekijken". "E-mailen…" asks first ("Stand van week 47 mailen naar
  18 leden, met de PDF erbij?"); if exactly this stand was mailed already it warns that everyone gets
  it twice and the button reads "Toch nog een keer versturen". Afterwards: "✓ De e-mail is verstuurd
  aan 17 leden", or which members failed and why to check their address.
- **The mail** (as in the mock): "Beste {first name}," Dad's note, "Je staat 3e met … punten en …
  pitten.", the evening's winners, the month's points and pits tables in the sheet's colours, the
  link to the players' page, "Groeten, {sender}". Subject "Standen week 47", "(verbeterd)" when that
  week went out before with other numbers; the PDF is "Standen week 47.pdf". Replies go to Dad.
- **The test mail** shows Dad the number 1's mail, sent to his own address, subject "Proef: …".
- **"Zo ziet de e-mail eruit"** (`/beheer/mailvoorbeeld`): the mock's mail view with the real mail in a frame.
- **The PDF** (`?handler=Pdf`, opened in the browser): one A4 landscape like Dad's month sheet: club,
  "Stand na week N" and the date, the note, the winners, the points and pits tables side by side,
  the legend. Scaled to fit one page (26 members with long names still fit).
- **Instellingen → "De e-mail"**: sender name, "Antwoorden gaan naar" (Dad's own address; required
  before mailing, the test mail goes there too) and the subject. Members' addresses are now checked.
- **Avonden** marks a mailed evening "✉ Gemaild"; every mailing is logged (`Verzending`) per member.

**Decisions taken while building**

- **The mail carries the standings that are online, never newer ones**, so the mail and the
  players' page always agree. While a correction waits to go online, mailing is refused with "Zet
  eerst de verbeterde stand online".
- **The confirm step is a page state** (`?stap=mailen`), not a script dialog: it works without
  JavaScript and reads like the mock's dialog. The buttons then show "Bezig met versturen…".
- **One connection, one mail per member, failures recorded per member**: one bad address never
  stops the rest. The mails go out in the request (20 members take a few seconds).
- **An address needs a dot in its domain**: Qowaiv accepts `naam@voorbeeld`, which for club members
  is a typo.
- Mailing is **switched off** while the server has no sender address (or a user without its
  password); the screens say "Mailen staat nog niet aan op de server".
- The online copy's rows now carry the member's id (no personal detail), so each mail finds that
  member's place even with two similar names.
- The mail's tables are the full month, as in the mock; on a phone the mail program scrolls them.
  The PDF is the printable copy.

**Checked**

- 257 specs (28 new): the mail text (first name, place line, note encoded with its line breaks,
  names encoded, winners, tables, link, subject and "(verbeterd)", attachment names); mailing (one
  per playing member with an address, not to stopped members or substitutes, PDF attached, reply-to
  Dad, logged per member with failures; the test mail to Dad only; refused when nothing is online,
  after an unpublished correction, without Dad's address or without a mail account); the mail card
  (counts, members without address, already mailed, verbeterd); Avonden's "✉ Gemaild" (not for a
  test); the PDF fitting one page; the address checks.
- Locally with invented members and a small SMTP catcher on port 2525 (scratch script): the test
  mail and a real mailing went out (17 of 18; the one address the catcher refused was reported by
  name); every caught mail had the right From, To, Reply-To, subject, HTML, text and PDF; the
  confirm step warned before a second identical mailing; the preview and the PDF looked like the
  mock and Dad's month sheet.
- QuestPDF's Linux libraries resolve inside `mcr.microsoft.com/dotnet/aspnet:10.0` with only libc,
  libstdc++ and zlib (checked with `ldd` in the image).
- **Not checked: a real Gmail delivery.** That needs the cluster's mail secret, so it is part of
  slice 6's live check (first a test mail to Dad's address).

**Gotchas**

- A Razor `srcdoc="@html"` encodes the mail correctly for the attribute; a sandboxed frame with
  `allow-same-origin` lets the page size it to the mail.
- The browser pane treats a PDF as a download: check PDFs by fetching and rendering them (`pdftoppm`).
- Gmail rewrites From to the signed-in account anyway: `Mail:From` must be the account's own address.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Models` | `Verzending` (+ `Ontvanger`), `Emailadres`; `Instellingen` sender, reply address, subject |
| `Klaverjas.application/Mail` | `StandMail` (subject, HTML, text, attachment name), `Ontvangers` (who gets it, what went out), `MailBericht` |
| `Klaverjas.application` | `StandMailen` (+ handler), `MailOphalenHandler` (mail card, preview, PDF), ports `IMailVerzender`, `IStandPdfMaker`, `IVerzendingStore` |
| `Klaverjas.infrastructure/Adapters` | `Mail/MailKitMailVerzender` (+ `SmtpInstellingen`), `Pdf/QuestPdfStandMaker`, `Application/MartenVerzendingStore` |
| `Klaverjas.WebApp` | `Pages/Beheer/Stand` (mail card), `Pages/Beheer/MailVoorbeeld`, Instellingen "De e-mail", `js/mailvoorbeeld.js`; `Mail:*` in appsettings, compose and `.env.example` |

**Next: slice 6**, gembernodes: the app replaces the static mock at klaverjas.gemberkoekje.nl, with
the mail secret, and a live check that starts with a test mail.

## Slice 6: live on gembernodes (2026-11-24)

The app takes over klaverjas.gemberkoekje.nl from the static mock. This slice is two pull requests:
the gembernodes manifests and [DEPLOY.md](DEPLOY.md) here. It goes live after your two steps
(database, 1Password item) and the merge.

**What is there**

- **gembernodes `apps/klaverjas`**, set up like datumprikker: one pod on the image of projects#281's merge
  (RollingUpdate with `maxSurge: 0`, so the old pod stops first; `Recreate` can't be switched to on the
  mock's existing Deployment under Flux's server-side apply), `/healthz` probes, 160Mi requested and 512Mi limit (the Excel import and the PDF
  take more than a page), `runAsNonRoot`, the `ghcr-login` pull secret Reflector already copies in.
  The Caddyfile and the mock page are gone; the Service keeps its name, so the routes still fit.
- **Two `OnePasswordItem`s**: `klaverjas-secrets` (`ConnectionStrings__Postgres`, `Auth__Password`,
  optional `Mail__User`) and the existing shared `mail-secret` (`SMTP_PASSWORD`, optional).
- **`gemberkoekje.nl/klaverjas`** now redirects to the hostname (it showed the mock): the app has
  no path base, like plotboek's short link.
- `create-database.sql` and a README with the steps, the deploy commands and the live check.

**Decisions**

- **Your Gmail address stays out of the public gembernodes repository**: it is the `Mail__User`
  field of `klaverjas-secrets` (cov-website writes it in its manifest; this app doesn't need to).
- **`Auth__Password` is Dad's first password, then yours:** once Dad has chosen his own, change it
  to one only you keep, since it keeps opening `/beheer` as the way back in.

**Live check (2026-11-24, after gembernodes#275)**

- Flux applied the merge (`flux reconcile` of `infrastructure`, `ingress` and `apps`, which were
  waiting on each other): the pod runs the slice 5 image, the Caddy mock is gone, both items came
  through with their fields, and the app started in Production without errors and with mail on.
- Public: `/healthz` ok; `/` and `/beheer` go to their own sign-in pages over https; `http` goes to
  `https`; `gemberkoekje.nl/klaverjas` (and `/klaverjas/beheer`) lands on the app; `noindex` and HSTS set.
- You, signed in: read Dad's workbook in, set the players' password and the reply address, put the
  stand after week 47 online, and sent the test mail. The log: "gemaild (proef): 1 van 1 verstuurd",
  so Gmail took it. Then you handed it to Dad: his device signed in as a player and then into
  `/beheer` (his first try there with the players' password was refused, as meant). No errors, no restarts; 141 MiB after the
  import and the PDF, well inside the 512 MiB limit.
- The data-protection warning "No XML encryptor configured" is expected: the key ring sits in the
  app's own database, as for the other apps.

**Still open**

- Change `Auth__Password` to one only you keep once Dad has chosen his own (DEPLOY.md, step 5).
- Q2 (a web address with the club's name); the slips and links follow the hostname by themselves.
- Slice 7, the hand-over. Dad has it (2026-11-24): he tries it out on December's last evenings,
  next to his workbooks, and uses it fully from the 2027 season in January. Before January he sets
  the season's first evening and the evenings without play in Instellingen; the standings start at
  0 by themselves with the first January evening (R1). His one-page guide still to write.

## Stand printen: a button of its own (2026-11-24)

Dad asked, with his week-48 sheet, whether "dit blad" can be printed with a button. The PDF already
is that sheet (slice 5), but its only button, "PDF bekijken", sat in the "Ook e-mailen" card, between
the mail buttons. Your call: give him an obvious button outside the mail.

**What changed**

- The Stand page has a **"Stand printen"** card between "Online zetten" and "Ook e-mailen", with one
  big button, "🖨 Stand printen". It opens the same PDF (`?handler=Pdf`) in a new tab, and one line
  says to click the printer at the top right or press Ctrl+P. It doesn't depend on mail being on.
- It prints **the standings online**, like the mail and the PDF always have. Before anything is
  online the card says to put it online first; after a correction, to put the corrected standings
  online first. In both cases there's no button, so the sheet never shows old figures.
- After "Zet de stand online" the green banner adds "Ook printen? Dat kan onderaan, bij Stand
  printen" with a link down to the card. Once online, the online button is greyed out ("Staat online
  ✓"), so "Stand printen" is the one obvious next button.
- In the mail card, "Print de PDF voor hen" (members without an address, failed mails) now reads
  "Print de stand voor hen (bij Stand printen)". "PDF bekijken" stays there, next to "Zo ziet de
  e-mail eruit".

**Not changed**

- The PDF itself. Next to Dad's sheet it differs only in small things: the line on top (club, week,
  note, winners), no orange bar between the two tables, the legend in a row instead of stacked,
  "Oscar (invaller)" instead of "Invaller 1 / Oscar", and "2 nov" instead of "2-11-2026". Match those
  only if he asks for it.
- The mock still shows "PDF bekijken" in the online card. The page now has its own print card.

**Checked**

- 257 specs still pass (the PDF handler is unchanged; the card is markup only).
- Locally, with the invented workbook (`StandenWerkboek`) imported through Instellingen: the card
  before going online (text only), after going online (the button and the banner link, which jumps to
  the card), after a correction (the warning, no button) and after putting it online again; the
  button's address returns `application/pdf` inline, named "Standen week 46.pdf".

**Files**

| Where | What |
|---|---|
| `Klaverjas.WebApp/Pages/Beheer/Stand.cshtml` | the "Stand printen" card, the banner link, the mail card's wording |
| `Klaverjas.WebApp/Pages/Beheer/Stand.cshtml.cs` | doc comments; the failed-mail summary points at "Stand printen" |

## Dad's first feedback, and samenspelers.gemberkoekje.nl (2026-11-25)

Dad tried it and sent eight points (with his club rules), and you moved the site to the club's name.
To understand this round, read `Klaverjas.core/Tafels/Tafelschemas.cs` (the plans as data) and
`Klaverjas.core/Tafels/Tafelschema.cs` (`Gever`, `Speler`).

**What changed, by Dad's point**

1. **Players get "Stand printen"** under the date on their page: it opens the PDF of the standings
   online (the sheet Dad mails), to print. Dad's own Stand page has had one since projects#284.
2. **No "Invaller (uit Excel)"**: the import no longer reads the workbook's nameless "invallers" row,
   and the check screen says so. Substitutes on the Spelers page get **"Weghalen"** (with a
   confirmation): the person and their results go from every evening. Dad removes the existing
   "Invaller (uit Excel)" that way. Members are still never removed (D16).
3. **A substitute shows only on evenings played**: an absence never counts for a substitute, so a
   member changed to substitute ("Wijzigen" → Invaller) leaves the ranking and drops their 4200s; the
   entry screen leaves the absence out too.
4. **The first on the score sheet writes, the second deals, the third plays**: the dealer and player
   numbers move one seat on (hand 1: dealer Zij 1, player Wij 2).
5. **The dealer and player numbers are plain**, not bold.
6. **No "Je staat …e met … punten en … pitten"** in the mail.
7. **A legend of the colours** under the points table in the mail, and right under the points table
   in the PDF (it was a small row at the bottom).
8. **The table plans are Dad's own** (D13 changed back): read from the score-sheet tabs of his
   evening workbook, repaired where the workbook slips, the missing counts made by his own rule.

Also: **samenspelers.gemberkoekje.nl** (Q2, your call): the gembernodes PR adds a Gateway listener and
redirects `klaverjas.gemberkoekje.nl` (308, path kept) and `gemberkoekje.nl/klaverjas` there. The slips
take the address from the request; its size on the slip is 15pt now, so the longer name keeps one line.

**How the plans were read** (scratch scripts, the workbook stays private)

- Each tab has one block per table per round; its two name rows are formulas `=Invulblad!H{r}`, and
  `Invulblad` row r holds seat r−1. Read row by row, a block is the order around the table, the
  writer first: [Wij 1, Zij 1, Wij 2, Zij 2].
- Clean: 4, 12, 16, 17, 20 (seat 1 typed as a name), 21, 24, 25, 26. Repaired: 8 (its tab is a copy
  of 16's; the `Tafelindeling` sheet has the plan, with seat 1 twice in round 2), 18 (round 1 points at
  the wrong column; his rule and the seats left fill it), 22 (15 twice, 9 missing), 27 (26 twice,
  `#REF!`), 28 (`#REF!` for 27 and 28).
- His extended plans all follow one rule: with s extra players, round r's slapers are (r−1)s+1..rs and
  the extras take their places; in 17, 18, 21 and 22 he also moved a player so nobody meets twice. The
  same rule makes 5, 6, 9–11, 13–15, 19 and 23, with the fewest swaps (a small beam search) so nobody
  gets the same partner twice, and from 16 up nobody sits with the same people twice. 19 is his
  16-player plan with two swaps, 23 his 20-player plan with two.
- `Tafelindeling` (the sheet) disagrees with the tabs on who partners whom (its 20-player plan), so the
  tabs win: they are what Dad prints.

**Checked**

- 267 specs: the plans for every count (everyone once a round, the slapers by his rule, no partner
  twice, from 16 up no table-mates twice), pins to his tabs (16, 17, 20, 24, 12) and to the repairs
  (8, 22, 27) and to the rule (19); writer/dealer/player; substitutes (absence never counts, the entry
  screen, removing one and their evenings, a member never removed); the import without the nameless
  row; the mail without the place line and with the legend.
- Locally with invented members: the 16-player sheet reads Wij 1/3 against Zij 2/4, hand 1 dealt by 2
  and played by 3, plain numbers, round 2 "1 & 5 tegen 9 & 13" as in his tab; a member changed to
  substitute left the ranking and kept only the evening he played; "Weghalen" asked first and removed
  the substitute; the players' "Stand printen" returned the PDF; the mail preview has the legend and no
  place line. Proofs printed through Chrome: the 16-player plan with its sheets, and the standings PDF.

**Gotchas**

- The plans are data now: never "improve" them in code. A change to a count's line changes what Dad
  prints; the pins in `Tafelschemas_specs` guard his own plans.
- In Dad's sheets the writer is the first name, not the first dealer: a sheet read row by row is the
  order around the table.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Tafels/Tafelschemas.cs` | the plans as data, read into `Tafelschema`; no search any more |
| `Klaverjas.core/Tafels/Tafelschema.cs` | `Gever`/`Speler` one seat on; who writes |
| `Klaverjas.core/Standen/StandBerekening.cs` | a substitute's absence is no cell |
| `Klaverjas.application` | `SpelerWeghalen` (+ handler), `ISpelerStore.WeghalenAsync`; `ImportPlanner` without the nameless row; `UitslagOphalen` leaves a substitute's absence out; `StandMail` without the place line, with the legend |
| `Klaverjas.infrastructure` | `MartenSpelerStore.WeghalenAsync`; the PDF's legend under the points table |
| `Klaverjas.WebApp` | the players' "Stand printen" (`/?handler=Pdf`); Spelers "Weghalen"; Inlezen's text; plain dealer numbers and the slip's address size in `afdruk.css` |

**Live check of the new address (2026-11-25, after gembernodes#278)**

- Flux applied the merge; the pod runs `32684dcf` (this round), no errors. `samenspelers.gemberkoekje.nl`: `/healthz`
  ok, a Let's Encrypt certificate (`samenspelers-tls`), the players' sign-in, `noindex` and HSTS.
  `klaverjas.gemberkoekje.nl` redirects 308 on http and https with the path and `ReturnUrl` kept;
  `gemberkoekje.nl/klaverjas` 301, `/klaverjas/beheer` to `/beheer`.

## Dad's second feedback: the card list and the slips (2026-11-26)

To understand this, read `Klaverjas.core/Models/Voorbereiding.cs` (`HeeftKaartje`) and
`Klaverjas.application/Queries/VoorbereidingOphalenHandler.cs`.

**What Dad found, and why**

- **The slips broke the address**: "samenspelers.gemberkoekje" with ".nl" on the next line, confusing
  for older players. The longer name no longer fitted at 15pt and the line was allowed to break
  anywhere. Now it never breaks (`white-space: nowrap`), at 14pt with a little less side padding;
  measured in the printed PDF it ends some 40pt before the slip's edge.
- **"Wie krijgt een kaartje?" showed 19 of the 20 members.** The live data (read with ids and counts
  only) had all 20 members active, but the saved preparation of 30 November (saved 25 November
  13:08) held 19 of today's members plus one player who has been a substitute since (the players
  were changed at 22:16). The screen started from the saved ticks, which listed only who got a
  card: so one current member showed unticked, and the card of the new substitute was invisible but
  still counted ("20 kaartjes met naam"). Not a browser or server cache: the saved choice did not
  follow later changes to who is a member.
- **Substitutes were not in the list**: only blank cards for them.

**What changed**

- A preparation also keeps the members Dad **unticked** (`ZonderKaartje`). Who has a card is worked out
  from the players as they are now: ticked, or a member Dad never unticked (so a new member, or one
  who became a member after saving, gets a card); a substitute only when ticked. For the saved 30
  November preparation that means the missing member gets a card again, and the player who became a
  substitute keeps the card Dad gave him (now shown, ticked, among the substitutes).
- The list has the members, then **"Invallers"**, unticked: a ticked substitute gets **the same card**
  as a member (first name, nothing that says invaller), counts towards the expected players, and is
  already on that evening's entry screen among the substitutes. "Lege kaartjes voor andere invallers"
  stays for the ones he doesn't know beforehand.
- **Slapers stay members**: a substitute with a card is never a slaper, and "Eerlijk voorstel" only
  proposes members (it works from this season's sit-outs, which substitutes don't have).

**Checked**

- 274 specs (7 new): substitutes listed but unticked; a member since saving gets a card; an unticked
  member stays unticked; someone who became a substitute keeps the card; a substitute's card equals a
  member's; a ticked substitute is on the entry screen; a substitute is never a slaper.
- Locally with invented players: 30 November's list showed the 20 members ticked and the two
  substitutes unticked under "Invallers" (counter 20); with Bert ticked, 21 cards, his reading
  "Bert"; Bert on that evening's entry screen. The slips printed through Chrome with the real
  address: one line, ten on one A4.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Models/Voorbereiding.cs` | `ZonderKaartje`, `HeeftKaartje` |
| `Klaverjas.application` | `VoorbereidingOphalen` (cards as the players are now; `Invallers`), `VoorbereidingOpslaan` (substitutes may have a card; stores who was unticked; slapers members only), `KaartjesOphalen` (substitutes' cards), `UitslagOphalen` (ticked substitutes on a new evening) |
| `Klaverjas.WebApp` | `Beheer/Voorbereiden` (the "Invallers" part of the list), `afdruk.css` (the slip's address) |

**Live check (2026-11-26, after gembernodes#279)**

- Flux applied the merge; the pod runs `de0a3120`, no errors since the rollout. `/healthz` ok, `/` and every `/beheer` page
  send to their sign-in, `klaverjas.gemberkoekje.nl` still 308s, and the served `afdruk.css` has the slip's `nowrap` rule.

## Phone numbers in Dad's player list (2026-11-26)

To understand this, read `Klaverjas.WebApp/Pages/Beheer/Spelers.cshtml` and `SpelersModel.BelLink`.

- Dad wants to call substitutes from the list. The player already had a `Telefoon` field (typed under **Wijzigen**, also in
  the export), it just wasn't shown. The list now has a **Telefoon** column right after the name, as a `tel:` link: tapping it
  on a phone calls. Any number is fine (no "06 only" check, at the user's word: "just the phone number").
- `BelLink` keeps the digits and a leading `+` ("06-12345678" calls `0612345678`, "+31 6 ..." calls `+316...`). Text that is
  not just a number ("via zijn dochter", "06-... (na 18 uur)") shows as typed, without a link.
- Next to the name because the list was already wider than a phone (627 px at 375 px before this column): there the name and
  number fit on screen, the rest scrolls sideways.
- Only on `/beheer`: the players' page and the online stand stay names only.
- 283 specs (9 new, `Klaverjas.test/Web/Spelerslijst_specs.cs`). Checked locally with invented players, at computer and phone
  width; local DB wiped after.

## The table sheet's totals as on Dad's own sheet (2026-12-01)

To understand this, read the `table.totalen` part of `Klaverjas.WebApp/Pages/Beheer/Afdrukken/Tafels.cshtml` and the
"totals under hand 16" block in `wwwroot/css/afdruk.css`.

**Why:** the players had trouble filling in the bottom of the table sheet. It had four rows (Punten, Roem, Eindtotaal,
Pitten), each box across both the Punten and Roem columns, with the labels far off on the right. The user sent a photo of
Dad's own printed sheet; this round copies its bottom block. It took four mocks, each corrected against that photo.

**How it fills in** (per pair, Wij and Zij alike):

- The 2592 subtotal row is the points total; there is no separate points row.
- **Roem Totaal:** the roem total goes in the Punten column, in a box that runs on into the Roem column with no line
  between, where a red arrow and "Roem" point at it.
- **Eindtotaal:** points plus roem go in the Punten column below that.
- **Pitten:** a box in the Roem column from under "← Roem" to the bottom, with a blue "↓ Pitten" and a big X.
- The two total rows are equal and only a little taller than a hand row (the user: the first try was "too high").
- The labels "Roem Totaal" (red) and "Eindtotaal" sit in one box from under the distribution up to the Wij column.
- The heart on the right copies Dad's sheet; the user said it isn't the important part, so it can go.

**Layout**

- `.ts-body` now has two grid rows. In the first, the distribution and the hand table stretch to the same height, so the
  distribution ends at the 2592 row like Dad's (its line height went 1.22 → 1.1, and the hand rows grew a little).
- The second row holds `table.totalen`, with the same column widths as the hand table. Its label cells hold an
  absolutely placed box that reaches left under the distribution.

**Gotchas**

- Row heights of a table with `rowspan`s go on the `tr`, not the `td`. A `td` height on a spanning cell only sets the
  span's total, so the middle row ("Pitten" starts there) got no height and the label rows came out unequal.
- Two stacked tables double the line between them. The totals table has no top line; the 2592 row's line serves.
- The label box is outside the table's borders, so it was placed by measuring a 600 dpi print. Lines are whole pixels
  (2px). The 2592 line hangs 1px into the hand table's own box, hence `top: -2px` while the bottom is `-1px`. All three
  of its lines now meet the boxes' lines exactly.
- The stylesheet is fingerprinted at build: restart `dotnet run` after a CSS change before printing a proof.

**Checked:** 283 specs pass (layout only, no new specs). The 16-player sheets were printed through Chrome to A5 and
measured at 600 dpi. It fits with about 15 mm to spare; the vertical lines of the totals meet those above.


## Dad's third feedback: a substitute who didn't come, and surnames first (2026-12-01)

_To understand this, start by reading `Klaverjas.application/Commands/UitslagOpslaanHandler.cs`,
`Klaverjas.WebApp/Pages/Beheer/Uitslag.cshtml` and `Klaverjas.core/Standen/Achternaamvolgorde.cs`._

Dad tried to save the evening of 30 November four times and it never saved; the evening before went fine.

**What happened.** Found from the logs alone, without opening the live screen:
- Loki has the old pod's log and Traefik's access log. They showed four `POST /beheer/uitslag` answered
  **200**, not 302: the save was refused and the screen came back with a message. No error was logged.
  A refused save logs nothing, and the app has no request log of its own.
- The live preparation for 30 November held 19 members with a card, 1 member without one, and **1
  substitute with a card**. Since feedback 2 (2026-11-26), such a substitute is already on the entry screen.
- I rebuilt the evening locally, with invented names of the same lengths. Then I compared the size of the
  page that came back. Only one message fits the live sizes, to within a few bytes: "Nog geen punten bij:
  [the substitute]. Vul ze in, of zet de status op Afwezig".
- That substitute didn't play. A substitute's row had only Speelt and Slaper, so Dad couldn't do what the
  message asked. The way out was "Weghalen", which the message never mentioned.

**Changes**
- A substitute's row now has **Afwezig** too. An absent substitute is left off the evening when it's saved,
  instead of being refused. A substitute's absence never counts anyway (feedback 1).
  - In the browser, the points box stays empty, not 4200, and the hint reads "Niet gekomen: staat niet op deze avond".
  - The Invallers card explains it in one line.
  - The savebar's "afwezig" count now includes substitutes, as the script already did.
- **Surname order**, Dad's wish: by surname without the tussenvoegsel, then first name.
  - Dad's member list "Leden Samenspelers" is in exactly this order: all 19 neighbouring pairs agree, against
    14 when the tussenvoegsel counts.
  - `StandBerekening.NaamVolgorde` is now `Achternaamvolgorde`. So every list follows: players, preparation,
    cards, entry screen, substitute picker, export, import check, and the order within a tie.
  - A name is still one field. The last word is the surname, the lower-case words before it are the
    tussenvoegsel, and the rest is the first name. All live names fit that shape.
  - "Jan Willem Bakker" sorts under B. A double surname without a hyphen would sort by its last part, but
    none exist.

**Gotchas**
- Razor drops a `false` boolean only for real attributes such as `checked` and `hidden`. A `data-*` attribute
  is written out as `data-x="False"`. My first `data-invaller="@(!lid)"` marked every row; it is now
  `data-soort="lid|invaller"`.
- Six specs had first-name order baked in (ties, winners, cards, export rows); they now expect surname order.

**Checked:** 296 specs pass (283 before). In the browser on the rebuilt evening:
- The old path still shows the message.
- With the substitute set to Afwezig, the evening saves: 20 rows, 1 of them absent, no substitute. The
  screen goes on to "De uitslag van maandag 30 november 2026 is opgeslagen".
- The players' list reads Bakker, van der Berg, van Dijk, de Graaf, Moéls, Vermeulen.

## The table sheets: all A4 portrait, and no "Verdeling" (2026-12-02)

_To understand this, start by reading `Klaverjas.WebApp/Pages/Beheer/Afdrukken/Tafels.cshtml` and the "Table score
sheets" block in `Klaverjas.WebApp/wwwroot/css/afdruk.css`._

Dad's print came out portrait: only one and a half A5 sheets fit on a page. Also, the split numbers ran down into the
totals.

**Why:** one print job mixed a portrait page (the overview, `page: staand`) with landscape pages (the sheets,
`page: liggend`). Chrome lays out each named page at its own size. But many browsers and printer drivers give the
whole job the orientation of the first page. Firefox, for one, prints every page at the first page's size. The
297 mm-wide sheet page then lands on 210 mm of paper and is cut off on the right. Dad's browser is unknown: Traefik's
access log drops the User-Agent.

**Changes**
- **Portrait only:** every printed page is now A4 portrait, so there is nothing left to get wrong.
  - On screen the A4 with two sheets still lies, as before.
  - In print, `.vel.gedraaid` is 210 × 297 mm and the lying `.a4` inside it is turned a quarter with a transform.
  - After cutting, out come the same A5 sheets. The cut line now runs across the page.
  - `@page liggend` is gone.
- **The split strip:** it lost its "Verdeling" heading, and after the user's second look ("still squished on the
  bottom with the total row") it no longer stretches.
  - Its 41 rows start at the top and take their own height, which ends about 1rem (5 mm) above the 2592 row.
  - The real cause was the strip's height. At line height 1.1 its rows (0.67rem each, the 1px border counts) came to
    27.52rem, taller than the hands' 27.37rem. So the strip set the height and its last row sat on the 2592 line.
  - At line height 1.05 it comes to 26.35rem. The text size stays .56rem.
- **The toolbar text:** it says "Alles op A4, staand".

**Gotchas**
- **`contain: strict`:** without it on the turned page, Chrome shrinks the whole print, the overview too, to about
  0.8. It counts the unturned 297 mm of the absolute `.a4` as page width, although the `.vel` clips it with
  `overflow: hidden`. `overflow: clip` doesn't help.
- **Measuring a proof:** turn the 600 dpi render back (PIL `rotate(90, expand=True)`) before running
  `meet_lijnen.py`.

**Checked:** proof prints through Chrome at 16, 20 and 28 players: 7, 9 and 12 pages, every one A4 portrait.
- The sheets are full size, like the old landscape print.
- At 600 dpi the label box's three lines sit on the same pixel rows as the boxes beside it (3960, 4141, 4316).
- There is one line under the 2592 row.
- The last split row ends 119 px (5.0 mm) above the 2592 line, level with hand 16.
- Not tried in Firefox or on a real printer.

## The table sheets without the overview (2026-12-02)

_To understand this, start by reading `Klaverjas.WebApp/Pages/Beheer/Afdrukken/Tafels.cshtml`._

Dad doesn't use the table plan overview printed above the sheets, so the print now holds only the sheets.
- The overview is drawn only for "Alle aantallen printen", which prints the overviews and nothing else. That
  button is unchanged.
- "Deze tafelindeling printen" printed no table plan any more, so it is now **"Tafelbriefjes printen"**. The help
  text above it, the page title and the toolbar text follow.
- PLAN.md (the preparation screen, D18, Screens) says so.

**Checked:** proof prints through Chrome at 16, 20 and 28 players: 6, 8 and 11 pages, sheets only, all A4 portrait.
"Alle aantallen printen" still gives its 24 overviews.

## Alle uitslagen: every evening for the players (2026-12-08)

_To understand this, start by reading `Klaverjas.core/Standen/SeizoenWeergave.cs`,
`Klaverjas.application/Online/HuidigeStand.cs` and `Klaverjas.WebApp/Pages/Uitslagen.cshtml`._

Dad wants a page for all players with every score, "so the players know he didn't secretly alter any old scores". It
is decision D19 in PLAN.md.

**The user's calls:**
- The mock `mock/alle-uitslagen.html` is approved.
- No list of corrections.
- The page shows what's online, not the database.
- A phone picks a name.
- The sheet's title must stay put while the evenings scroll (said about the mock).

**How it works**
- **`SeizoenWeergave`** is new in core: the club days from the season's first entered evening to its latest. Free
  evenings are included. Every member (by surname) and every substitute who played gets a cell per evening with
  points, pits, the evening's place and absence.
- **Its own record:** it is not a wider `StandWeergave`. The fingerprint of standings already online is the
  serialized `StandWeergave`, so a new property there would make every page put online before the update look
  changed.
- **Frozen with the standings:** `OnlineStand.Seizoen` is filled by "Zet de stand online", next to `Stand`.
- **`HuidigeStand.Bereken`** now returns both (`Huidig`). The fingerprint covers both, so a correction to an old
  evening (say an old substitute score, which is in no month view) asks for the improved standings.
- **Old online copies:** a copy put online before this update has no season. `IsGewijzigd` then compares the old
  month-only fingerprint, so nothing looks changed after the deploy.
- **After the deploy:** the page says the scores come with the next "Zet de stand online". Dad can do that at once
  by changing the note: the button then reads "Opnieuw online zetten, met dit bericht". Otherwise it happens with
  the next evening.
- **`/uitslagen`:** behind the players' password like `/`, with a button "Alle uitslagen van 2026" next to "Stand
  printen".
  - **Computer:** Punten/Pitten buttons. The title sits above the scroll box, Naam and Totaal are sticky inside
    it, and it opens scrolled to the newest evening.
  - **Phone:** "Kies een naam" is a GET form, `?speler=<id>`, sent on change.
  - **Without script:** both sheets show and a "Tonen" button sends the form.
- **`_Spelers`** now renders a Scripts section.

**Gotchas**
- **Sticky columns:** name and total stay put with `position: sticky`. The total's `left` must equal the name
  column's full width: `box-sizing: border-box` with a fixed 11.5rem, total at `calc(11.5rem - 1px)` for the
  collapsed border. Without that, the scrolled cells peek out between the two.
- **Analyzers in the view:** `Select` in a header loop (S3267) and no nested ternary (S3358) apply inside
  `.cshtml` too.

**Checked**
- 304 specs pass (296 before). New: the season's columns, the order, cells and substitutes; the season going
  online; a correction to an old evening; and an old online copy not looking changed.
- Locally, with 23 invented players and 14 evenings put online:
  - the standings show the new button;
  - `/uitslagen` shows both sheets on a computer;
  - "Kies een naam" works at phone width.

## Alle uitslagen by total (2026-12-14)

_To understand this, start by reading `Klaverjas.core/Standen/SeizoenWeergave.cs` (`LedenOpPunten`,
`LedenOpPitten`) and `Klaverjas.WebApp/Pages/Uitslagen.cshtml` (`Blad`)._

Dad prefers the full list by total score rather than by name (D19 updated).

**What changed**
- **Each sheet by its own total:** the Punten sheet most points first, the Pitten sheet most pits first, as the
  standings rank them. Equal totals go by surname.
- **Unchanged:** the substitutes stay below the members, by surname, because they are never ranked (R4). The
  phone's "Kies een naam" stays by surname, so a name is easy to find.

**Sorted when shown, not when put online:** `Leden` is still stored by surname. `LedenOpPunten()` and
`LedenOpPitten()` sort it when the page is drawn. They are methods, not properties, because the fingerprint is the
serialized `SeizoenWeergave`; a new property would make the standings online look changed. So the new order shows on
the standings already online, without Dad putting them online again. A spec guards that the serialized season
stays the same.

**Checked**
- 307 specs pass (3 new: points order, pits order, nothing new serialized).
- Locally, with invented players and 14 evenings: both sheets run from the highest total down, equal pits by
  surname, substitutes below.

## Christmas cards for the members (2026-12-15)

_To understand this, start by reading `Klaverjas.WebApp/Kerstontwerp.cs`,
`Klaverjas.WebApp/Pages/Beheer/Afdrukken/Kerstkaarten.cshtml` and
`Klaverjas.application/Queries/KerstkaartenOphalenHandler.cs`._

Dad wants his congratulation cards printed from the app for the whole club: two per A4, every card a slightly
different design with the same texts. It is decision D20 in PLAN.md; the approved mock is `mock/kerstkaarten.html`.

**The user's calls**
- Members only, in order of place.
- The pits place on every card: "15e bij de Pitten met : 12".
- The next card evening is filled in and Dad can change it.
- One light green for every card, front and back.
- The plain front was too bland: it got a rosette, a frame and a bottom drawing.

**How it works**
- **`KerstkaartenOphalenHandler`:** the standings of the latest entered evening's season, as on Dad's Stand page
  (online or not). One `Kerstkaart` per row of `stand.Punten`: place and points, place and pits. The next card
  evening is `Kalender.EersteSpeelavond(jaar + 1)`: the year's first club day not marked free (4-1-2027).
- **`/beheer/afdrukken/kerstkaarten`:** the `_Afdruk` layout with its Printen button, plus a bar (not printed) with
  the date field. Changing the date sends `?volgende=yyyy-MM-dd`; every back then shows it as "11-1-2027"
  (`Weergave.Streepjes`).
- **Reached from:** a "Kerstkaarten" card at the bottom of Beheer → Stand, opening in a new window like "Stand
  printen".
- **The sheet:** A4 portrait with 6 mm white round the edge. Each card is 198 × 142.5 mm: front left, back right,
  a line between them to fold on and one between the cards to cut on.
- **`Kerstontwerp`:** which colours and drawings card *i* gets. The back's arrangement turns per 6, the front's
  bottom per 5, its suit corners per 4 and its text colours per 8. So no two of the first 24 cards are the same,
  and neighbours never share a back or a bottom. The top 3 get a gold, silver or bronze frame and rosette; the
  rest cycle through five other colours.
- **The drawings** are our own SVGs in `wwwroot/img/kerst` (holly, tree, star, snowflake, three baubles, candle,
  stars, card fan, laurel, bells). They were written from the mock by a one-off script; edit the files
  themselves now. The rosette is drawn inline, because its colour and number differ per card.

**Gotchas**
- **No positional records:** Qowaiv's QW0016 refuses them, so `Kerstontwerp`'s small records have init
  properties, and the tables use private factory helpers to stay readable.
- **Razor:** `@kaart.Plaats` followed straight by `e plaats` reads as one name; write `@(kaart.Plaats)e plaats`.
  The view's local helpers are `Plaatje` and `Kleurteken`, so they don't share a name with the records.
- **Backgrounds print** because of `print-color-adjust: exact` (already on `*` in `afdruk.css`). Without it,
  Chrome drops the green unless "Achtergrondafbeeldingen" is ticked.

**Checked**
- 321 specs pass (307 before). New:
  - the year's first club evening (skipping a free one, another play day);
  - cards in order of place with shared places and the pits place;
  - no card for a substitute;
  - the next card evening;
  - designs unique for 24 cards, neighbours differ, medal colours only for the top 3;
  - every drawing file exists;
  - the rosette's petals;
  - the date as "4-1-2027".
- Locally, with 20 invented members and 14 evenings:
  - the page shows 20 cards on 10 sheets, and all 102 images load;
  - Chrome's print to PDF gives 10 A4 portrait pages with the green and the drawings;
  - a changed date reaches every back;
  - the Stand page shows the new button.

## The table sheet fills its A5 (2026-12-16)

_To understand this, start by reading the "Table score sheets" and "totals under hand 16" blocks in
`Klaverjas.WebApp/wwwroot/css/afdruk.css`._

Dad wants the table sheet ("the big one" of his score cards) a bit higher, with less blank space at the bottom and more room to
write. Under "Eindtotaal" 3.8rem (19 mm) of every A5 was blank.

**Changes** (CSS only):
- **Hand and subtotal rows:** 1.25rem → 1.4rem (6.2 → 6.9 mm). The hands table grows from 27.37rem to 30.37rem.
- **Totals:** taller by the same ratio, so they stay a little taller than a hand row (the user's "too high" of
  2026-12-01). The Roem Totaal pair goes from 1.5rem to 1.7rem (t1 1.05, t2 .65) and Eindtotaal from 1.5rem to 1.7rem.
- **What's left:** 0.42rem (2.1 mm) under the totals, plus the sheet's own padding.
- **The distribution strip:** unchanged (26.35rem). It now ends 4rem above the 2592 row instead of 1rem.

**Checked:**
- 321 specs pass.
- Proof prints through Chrome at 16 and 28 players: 6 and 11 pages, all A4 portrait, and the totals fit in every sheet.
- At 600 dpi the label box's lines sit on the same pixel rows as the boxes beside it (252, 458, 658 in the crop).
- Not tried on a real printer.

## The control list like Dad's old form (2026-12-21)

_To understand this, start by reading the control list block in `Klaverjas.WebApp/wwwroot/css/afdruk.css`, the
`table.split` loop in `Klaverjas.WebApp/Pages/Beheer/Afdrukken/Tafels.cshtml`, and the approved mock
`mock/controlelijst.html`._

The user asked for the table sheet's control list (the "puntenverdeling" strip, 0 - 162 down to 40 - 122) to look
roughly like the one on Dad's old form, sheet `16p4ta` of "invul blad totaal.xlsm". The old form's strip was read
from the git-ignored explainer (`explainer/index.html`, built from his workbook).

**On the old form:** one Excel cell per line, "0 - 162 | 41 - 121", centred, Calibri bold; every other line light
yellow (`#fff2cc`); black lines between the lines; the strip runs the full height, from beside the hands' header
down to the 2592 row. After 10, 20 and 30 there is a thin blank row (Excel rows of the hand grid).

**The user's calls, on the mock:**
- One line per split with a bar between the halves, bold, light-yellow stripes, black lines, full height.
- No blank rows after 10, 20 and 30 ("an entire white area"): a slightly thicker line above 11, 21 and 31 instead.
- The "Roem Totaal" and "Eindtotaal" label box starts at the list's left edge ("more aesthetically pleasing"). It
  used to be 6.6rem wide and started 1.74rem further right.

**Changes**
- **Markup:** each line is three cells, the left half right-aligned, the bar, the right half left-aligned, so the bars
  line up. Odd lines get `geel`, lines 11, 21 and 31 get `blok`. Razor leaves out a null part of `class`, and the
  whole attribute when both parts are null.
- **The list:** Calibri bold .68rem (Carlito, then Arial as fallbacks; Dad prints on Windows, which has Calibri),
  line height .9, 1px lines, 2px above the blocks, a 2px frame like the totals. Same 6.4rem column: the writing
  columns keep their width. Verdana bold would not fit in 6.4rem at a readable size; Calibri is narrower.
- **Full height:** the list stretches to the grid row (`height: 100%`, `align-self: stretch`). Its own rows need
  about 27rem, less than the hands' 30.37rem, so the hands still set the height. On 2026-12-02 the list's rows were
  taller than the hands and pushed the totals down; that can't happen while the rows stay this small.
- **Label box:** `left: calc(-1 * (var(--lijst) + var(--tussen)))` instead of a fixed width. `--lijst` (6.4rem)
  and `--tussen` (.35rem) are set on `.ts-body` and also make its grid column and gap.

**Gotchas**
- **Local mocks need no script.** The desktop app's browser pane runs no scripts for local files, so a mock that
  builds its markup in a script shows an empty page there. The mock is plain HTML, written once from Chrome's
  `--dump-dom` of a version that had the script.
- **White rows that stretch:** a first try with real blank rows made the list taller than the hands and pushed the
  totals down to the sheet's frame; a stretched table also stretches its blank rows. Moot now that they're lines.

**Checked**
- 321 specs pass (layout only, no new specs).
- Locally, signed in with the development password: "Tafelbriefjes printen" for 16 players printed through Chrome
  DevTools (`Page.printToPDF` with the page's own size) gives 6 A4 portrait pages. Turned back, each A5 has the new
  list, and about 4 mm stays free under Eindtotaal, as before.
- At 600 dpi: the list's left line and the label box's left line are in the same pixel column (x 47 in the crop)
  above and below the 2592 line; the list's bottom line, the box's top line and the 2592 line are one line.
- Not tried in Firefox or on a real printer.

## Gever and Speler as arrows (2026-12-23)

_To understand this, start by reading `Klaverjas.core/Tafels/Geefbeurt.cs`, `NaarPlek` and `uitleg` at the top of
`Klaverjas.WebApp/Pages/Beheer/Afdrukken/Tafels.cshtml`, and the approved mock `mock/gever-speler.html` (B)._

Dad: the numbers under Gever and Speler on the table sheet are not always right, because the two opponents don't always
sit where the numbers say (2 in 4's place and the other way round). On his own form he used arrows.

**Decisions**
- **A place, not a number.** The first Wij writes and the partner sits across, so those two places are fixed; only the
  opponents can swap. "The one to the writer's left deals hand 1" is right either way.
- **Dad's own directions and colours**, read from the arrow shapes in his workbook (sheet `16p4ta`): Gever blue
  ← ↑ → ↓, Speler green ↑ → ↓ ←, again every four hands. It is the same turn as the numbers were.
- **Variant B** (the user's pick from three): the arrows, and a small table from above in the bottom right corner that
  says how to read them, with the writer at the bottom. It takes the heart's place. The others: arrows only (A), and
  smaller arrows with a word under each (C). A small table per hand was tried and dropped: too small to read.

**Changes**
- `Plek` (enum: Links, Overkant, Rechts, Schrijver) and `Geefbeurt` (`Gever(spel)`, `Speler(spel)`) in core. They no
  longer depend on the table, so `Tafel.Gever`, `Tafel.Speler` and `Tafel.Klokrond` are gone.
- The sheet's two columns draw an arrow (SVG, one shape turned) with its place as the label for a screen reader.
- The pairs at the top keep their seat numbers: they say who sits at this table.

**Gotchas**
- The arrows are right only while the sheet lies straight in front of the writer.
- The arrow (1.12rem) must stay lower than the row (1.4rem), or the hands grow and push the totals off the A5.
- `.tsheet table.totalen svg` was a rule for the two small arrows beside "Roem" and "Pitten"; it names those cells now,
  so it leaves the small table alone.

**Checked**
- 326 specs pass; new: the four directions against Dad's form, the repeat every four hands, and that the player of a
  hand deals the next one.
- Locally, "Tafelbriefjes printen" through Chrome DevTools: 16 players give 6 A4 (12 sheets) and 28 give 11 A4 (21
  sheets), all with the 2592 line in the same place as before. At 200 dpi the first sheet matches the mock's B from
  the pairs down, with no visible difference.
- Not tried on a real printer.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Enums/Plek.cs` | a place at the table, seen from the writer |
| `Klaverjas.core/Tafels/Geefbeurt.cs` | who deals and who must play, per hand |
| `Klaverjas.core/Tafels/Tafelschema.cs` | the dealer and player by number removed |
| `Klaverjas.WebApp/Pages/Beheer/Afdrukken/Tafels.cshtml` | the arrows, and the small table in the heart's place |
| `Klaverjas.WebApp/wwwroot/css/afdruk.css` | `td.wie`, `svg.plek`, `td.uitleg` |
| `Klaverjas.test/Tafels/Geefbeurt_specs.cs` | the specs |
| `mock/gever-speler.html` | the mock: as it was, A, B and C |

## The heart back on the table sheet (2026-12-23)

_To understand this, start by reading the section above, then `NaarPlek` in
`Klaverjas.WebApp/Pages/Beheer/Afdrukken/Tafels.cshtml` and variant A in `mock/gever-speler.html`._

The user, once the arrows were live: the drawing in the bottom right corner can stay a heart. So the sheet is variant A
now: the arrows as above, and the heart where it was.

- **Gone:** the small table that explained the arrows (`uitleg`, `Uitlegpijl`, `td.uitleg`). `td.hart` and the rule for
  the small arrows beside "Roem" and "Pitten" are as they were before the arrows.
- **Nothing on the sheet explains the arrows** any more: the players have to know that they are seen from the writer,
  with the sheet straight in front.

**Checked**
- 326 specs pass (layout only, no new specs).
- Locally, "Tafelbriefjes printen" through Chrome DevTools for 16 and 28 players: 6 and 11 A4 as before. At 200 dpi the
  first sheet matches the mock's A from the pairs down, with no visible difference.

## Taking an evening out, and not too early (2026-12-24)

_To understand this, start by reading D21 in [PLAN.md](PLAN.md), then `AvondWeghalenHandler` and
`AvondTerugzettenHandler` in `Klaverjas.application/Commands`, and `AvondenOphalenHandler` for what Avonden shows._

Dad: "we now start in the 3rd week of 2027 and I can't turn it back". On 22 December he had saved the first evening of
2027 with 0 points for everybody. A saved evening counts as played, so the next one became 18 January, the season on
every screen became 2027, and the players saw a table of zeros. There was no way to take an evening out.

**Decisions**
- **He does it himself** (the user's call, instead of a one-off fix in the database).
- **Moved, not deleted.** `WeggehaaldeAvond` holds the results as they were, one per date. Taking the same date out a
  second time keeps the older one as an `AvondVersie`.
- **Putting back never overwrites**: refused when the date has been entered again (it is off the list then) or is
  marked as an evening without play. A substitute removed in the meantime stays out.
- **An evening can be saved from the day itself**, on Amsterdam's clock. The handler refuses, so an old open screen
  can't get round it. An evening already saved ahead still opens, because that is where the button is.
- **The yellow notice on Avonden** compares the standings online with the evenings in the program, so it lasts until
  "Zet de stand online" and also covers an evening from the middle of the season.

**Gotchas**
- `AvondenOverzicht.IsOnline` compared dates only: with a 2027 stand online, every evening of 2026 said "Online". It
  looks at the season too now.
- Marten makes the new table (`mt_doc_weggehaaldeavond`) by itself on first use.
- The import writes evenings through the store, so it is not held to "from the day itself".

**Checked**
- 344 specs pass; 18 are new.
- Locally, on an empty database with invented names: Dad's exact case (zeros on 11 January, that stand online), then
  the question, taking it out, putting it back (the same document again), taking it out once more, the stand online,
  and the players' page back on 14 December. By script and by clicking through it.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Models/WeggehaaldeAvond.cs` | an evening taken out, with its results |
| `Klaverjas.application/Commands/AvondWeghalen*.cs`, `AvondTerugzetten*.cs` | taking out and putting back |
| `Klaverjas.application/Queries/AvondWeghalenOphalen*.cs` | what would change, for the question |
| `Klaverjas.application/Queries/AvondenOphalenHandler.cs` | the removed evenings, the notice, whether the next evening has been |
| `Klaverjas.application/Commands/UitslagOpslaanHandler.cs` | no results before the day itself |
| `Klaverjas.infrastructure/Adapters/Application/MartenAvondStore.cs` | both moves, each in one transaction |
| `Klaverjas.WebApp/Pages/Beheer/AvondWeghalen.cshtml` | the question |
| `Klaverjas.WebApp/Pages/Beheer/Index.cshtml`, `Uitslag.cshtml` | the notice, the list and the button |
| `Klaverjas.test/Commands/AvondWeghalen_specs.cs`, `NietTeVroeg_specs.cs` | the specs |
| `mock/avond-weghalen.html` | the mock |

## The member list and the rules for the players (2026-12-31)

_To understand this, start by reading D22 and D23 in [PLAN.md](PLAN.md), then `LedenlijstOphalenHandler` (who gets what)
and `SpelregelsTekst` (how plain text becomes the rules page)._

Dad wants a member list that every member can see, with one switch that takes the whole list away, and the club's
rules for the players to read.

**Decisions**
- **The switch sits in the query, not in the page.** While the list is off, `LedenlijstOphalenHandler` returns no member
  unless Dad asks (`VoorBeheer`), so a players' page can't show one by mistake. `/ledenlijst` never asks as Dad, not even
  when Dad opens it; his preview is a page of its own under `/beheer`.
- **Live, not part of `OnlineStand`**: switching off must work at once. The pages with the list send `no-store`, so no
  browser keeps a copy. A page that is already open on someone's phone stays there until it is loaded again.
- **"Bijgewerkt op"** is the latest `Speler.Bijgewerkt`: the day a line on the list changed, or someone came on it or went
  off it. A substitute's new number doesn't count. The date is left out until the first change.
- **The rules are one text** in `Instellingen`, with the text before the last change next to it. Bringing that back swaps
  the two, so it can be undone as well. An empty box is refused.
- **What the reader of the rules doesn't recognise becomes a paragraph**, so nothing Dad types disappears.

**Gotchas**
- Until now there was one box for the phone, and it can hold a mobile number. `Speler.MetMobielApart` moves an 06 number
  to "Mobiel" when a player is read; the document itself changes the next time Dad saves that player.
- Settings stored before this have none of the new fields: the list is off and the rules are the club's text from the code.
- `_Afzeggen.cshtml` builds its HTML in code: as Razor markup there was a space before the comma after a phone number.
- The printed list has its margins on the page (`@page leden`), not on the sheet, so a list longer than one A4 runs on
  with its header row repeated.
- The table needs 72rem; narrower screens, tablets too, get the names to tap.
- The export's sheet "Spelers" has two new columns, Mobiel and Functie.

**Checked**
- 382 specs pass; 38 are new.
- Locally on PostgreSQL 16 with 20 invented members, by script in Chromium: every form; the list off, on and off again as a
  player and as Dad; a player and a stranger refused on every Beheer page of this; no sideways scrolling from 320 to
  1920 px; one A4 for 20 members and two for 34; documents without the new fields.
- Not tried: a real phone, a real printer, and Dad's own data.

**Files**

| Where | What |
|---|---|
| `Klaverjas.core/Models/Speler.cs`, `Instellingen.cs` | the new fields |
| `Klaverjas.core/Models/SpelregelsTekst.cs`, `Spelregel.cs` | the club's rules and how the text is read |
| `Klaverjas.application/Queries/LedenlijstOphalen*.cs`, `ReadModels/Ledenlijst.cs` | the list, and what is missing on it |
| `Klaverjas.application/Commands/LedenlijstZetten*.cs` | the switch |
| `Klaverjas.application/Commands/SpelregelsOpslaan*.cs`, `SpelregelsTerughalen*.cs` | changing the rules and bringing the text back |
| `Klaverjas.WebApp/Contactgegevens.cs` | numbers and addresses to tap, an address in two lines |
| `Klaverjas.WebApp/Pages/Ledenlijst.cshtml`, `Spelregels.cshtml`, `Shared/_Ledenlijst.cshtml`, `_Spelregels.cshtml` | the players' pages |
| `Klaverjas.WebApp/Pages/Shared/_Spelers.cshtml` | the tabs |
| `Klaverjas.WebApp/Pages/Beheer/Spelers.cshtml`, `Ledenlijst.cshtml`, `Spelregels.cshtml`, `Afdrukken/Ledenlijst.cshtml` | the switch, the preview, the rules editor, the print |
| `Klaverjas.test/Queries/Ledenlijst_specs.cs`, `Commands/LedenlijstDatum_specs.cs`, `Commands/Spelregels_specs.cs` | the specs |
| `mock/ledenlijst-en-spelregels.html` | the mock |
