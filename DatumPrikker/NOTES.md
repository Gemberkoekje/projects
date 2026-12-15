# DatumPrikker: notes per slice

_To understand this, start with [PLAN.md](PLAN.md) (slices and decisions), then read
`DatumPrikker.core/Models/Poll.cs`, `Answer.cs` and `DatumPrikker.WebApp/Program.cs`._

## Slice 1: restart, the poll flow in one app (2026-11-09)

### What was done

- **The v1 code is gone** (Aspire AppHost/ApiService/Web/ServiceDefaults/Tests, EF Core, Redis).
  It is still in git history, last at `9b5372a8`. The new solution copies Kluskat's layout, build
  props, analyzer config, Dockerfile and compose file (D1, D2).
- **Domain** (`core`): `Poll` (+ `DateOption`), `Answer` (+ `OptionAnswer`), `PollResults`
  (+ `OptionTally`), `Account`, `Email`, `ShareToken`. All the rules live there as pure functions
  that return `Result`s: `Poll.Create`, `Poll.Close`, `Answer.Give` and `PollResults.Tally`.
- **Application:** `CreatePoll`, `GiveAnswer` and `ClosePoll`, plus `GetPoll` and `GetResults`,
  each with a handler. The ports are `IPollStore` and `IAnswerStore`.
- **Infrastructure:** `MartenPollStore`, `MartenAnswerStore`, and `MartenXmlRepository` (the key
  ring in Postgres, copied from Kluskat).
- **Web:** Razor Pages.
  - `/` is the landing page.
  - `/Aanmelden` shows the configured providers, plus the dev link in Development.
  - `/Dev/Aanmelden` is the dev login, and a 404 outside Development.
  - `/Afmelden` signs out.
  - `/Nieuw` makes a poll, with JS to add and remove date rows.
  - `/p/{token}` is where people answer.
  - `/p/{token}/uitslag` is for the owner: the share link with a copy button, the best dates, a
    who-said-what table, and a close button.
  - `/Fout` covers 404, 429 and exceptions.
- **CI:** `.github/workflows/datumprikker-build-and-push.yml` builds and tests PRs, and pushes the
  image to GHCR on main. It was planned for the cluster slice (now 4) but is cheap now.
- **Tests:** 51, all over in-memory stores. They cover the domain rules, last write wins (keeping
  `CreatedOn`), owner-only results and closing, malformed tokens, which providers get offered,
  account claims, parsing date rows, and a System.Text.Json round trip of the documents.

### Checked by hand (local Postgres, browser)

Every step below went as expected:

1. Signed in with the dev login (no provider configured, so the login page shows only the dev link).
2. Made a poll, after a deliberately half-filled date row was refused with "Datum 4: kies een dag."
3. Signed out and answered anonymously as Carla, then as Dirk.
4. Answered as Carla again with `CARLA@example.com`. The log says "changed", and the results show
   her second answer.
5. Signed in as someone else: the results page says owner-only, with a 403.
6. Signed in as the owner: the results show the correct tally and the best dates (a tie of two).
7. Closed the poll: the answer page says it's closed.
8. An unknown token gets the friendly 404.
9. After an app restart you stay signed in, because the key ring is in Postgres.

### Gotchas

- **A hand-written `<form action="/Afmelden">` gets no antiforgery token.** The form tag helper
  only adds one when the action comes from `asp-page`, `asp-action` and the like. Sign-out answered
  with an empty 400. Fixed with `asp-page="/Afmelden"`.
- **Status-code re-execution keeps the method.** A failed POST (an antiforgery 400, a rate-limit
  429) re-runs `/Fout` as a POST, so `/Fout` needs an `OnPost` and `[IgnoreAntiforgeryToken]`
  (suppressed S4502 with a justification). Without them the error page itself returned an empty 400.
- **NUnit shares one fixture instance across its tests.** Fields such as the in-memory stores leak
  between tests unless you set `[assembly: FixtureLifeCycle(LifeCycle.InstancePerTestCase)]` (in
  `AssemblyInfo.cs`).
- **The analyzers here are strict:**
  - StyleCop 1.1.118 rejects `new()` (SA1000) and `required` (SA1206).
  - Qowaiv wants `[Mutable("…")]` on form-binding classes (QW0011/QW0012), and leading zeros in date
    literals (QW0021).
  - Positional records trip QW0016.
- **Empty form fields bind as `null`** even on non-nullable strings. The input classes use
  `[DisplayFormat(ConvertEmptyStringToNull = false)]`.
- Marten LINQ is only ever asked about plain strings and Guids (the email is stored normalised as a
  string), so no Qowaiv value type needs a Marten registration.

### Left for later slices

- Slice 2: "Mijn afspraken" and claimed answers (D4). The answer page's nudge is a single line for
  now. Returning respondents don't see their earlier answer yet: an anonymous form starts empty.
- Slice 3: admin and access (only approved people make polls).
- Slice 4: the cluster. The image already builds, and `/healthz` exists for the probes.
- Slice 5: the look. The CSS is deliberately plain.

### File map

- `DatumPrikker.core/Models/`: `Poll`, `PollDraft`, `DateOption`, `Answer`, `AnswerDraft`,
  `OptionAnswer`, `PollResults`, `OptionTally`, `Account`, `Email`, `ShareToken`.
- `DatumPrikker.core/Enums/Availability.cs`.
- `DatumPrikker.application/{Commands,Queries,Ports}/`: one record and one handler per file.
- `DatumPrikker.infrastructure/Adapters/`: the three Marten adapters.
- `DatumPrikker.WebApp/Program.cs`: the composition root, auth, rate limit and Marten schema.
- `DatumPrikker.WebApp/Auth/`: `LoginProviders` (D5) and `AccountClaims` (D6).
- `DatumPrikker.WebApp/Pages/`: the pages listed above. `Weergave.cs` holds the Dutch formatting.
- `DatumPrikker.test/`: specs per layer, plus `TestHelpers/` (in-memory stores, fixtures).

## Slice 2: accounts (2026-11-09)

### What was done

- **Claimed answers (D4).** `Answer.IsClaimed` (given while logged in) and
  `Answer.ReplaceableBy(account)`. `GiveAnswerHandler` refuses an anonymous replacement of a claimed
  answer with `Answer.ClaimedMessage`.
  - Logging in and answering again claims an anonymous answer.
  - Another account with the same email may replace a claimed answer: logged in, you can only answer
    as your own address.
- **Mijn afspraken** at `/Afspraken`, and on the home page when logged in. `ListAppointmentsHandler`
  merges the polls you made (by account id) with the polls answered under your email (D6).
  - The list puts open polls first, then the latest activity (made, or your last answer).
  - Each poll shows its state and date span.
  - The owner also sees the answer count and a results link.
  - A respondent sees their own answer summarised ("1× ja, 1× misschien"), with a link to change it.
- **Your earlier answer fills the form** on the answer page, with "Je antwoordde al op …" and an
  "Antwoord bijwerken" button.
  - Logged in, it's found by the account's email.
  - Anonymous, it's found by `RespondentMemory` (D19), a protected cookie with the name and email
    this browser last answered with. "Niet jij? Begin met een leeg formulier" forgets it.
- **Nudges, never walls:**
  - the answer page says "Log in, dan vullen we je gegevens in … Hoeft niet: antwoorden kan ook zo";
  - after an anonymous answer: "Bewaar deze afspraak in je overzicht: log in, met hetzelfde
    e-mailadres";
  - after a logged-in answer: a link to Mijn afspraken.
- **The header** shows "Mijn afspraken" and "Uitloggen" when logged in. "Nieuwe prikker" moved onto
  the home and afspraken pages, which keeps the header to two buttons on a phone.
- **Ports:** `IPollStore.ListOwnedByAsync` and `LoadManyAsync`; `IAnswerStore.ListByEmailAsync` and
  `CountForPollsAsync`. Marten serves these from the existing indexes on `OwnerAccountId`, `PollId`
  and `Email`.
- **Tests:** 69 (18 new). They cover the claim rule in the domain and the handler, merging,
  ordering and counting afspraken, finding an earlier answer by any spelling of the email, the
  cookie (round trip, unreadable, forged, other key ring), and the Dutch date span, summary and
  local time.

### Checked by hand (local Postgres, browser)

Every step below went as expected:

1. Arie made a poll.
2. Carla answered anonymously. The thank-you offered "log in" to save the poll in her overview.
3. On her next visit the page said "Je antwoordde al op 9 november om 21:05", with her choices and
   comment filled in.
4. "Niet jij?" emptied the form.
5. Bea answered logged in: her name was filled in and editable (she changed it), and her email was
   locked.
6. An anonymous answer with `bea@example.com` was refused with the claimed message, and Bea's answer
   stayed.
7. Carla logged in with the same email: her home page listed both polls she had answered
   anonymously, open first.
8. Arie's Mijn afspraken showed both his polls with their answer counts.
9. The results showed Bea's edited name.

### Gotchas

- **A line in a Razor code block that starts with `<br />` ends the markup right there.** The rest
  of the line is parsed as C#, which gave confusing CS0246 errors on Dutch words. Wrap the line in
  one element (`<span class="blok">`).
- **Sonar S2092 wants `Secure` on every cookie.** It is now always on. Browsers accept Secure
  cookies on `http://localhost`, so local runs still work, as checked above.
- `Europe/Amsterdam` resolves on Windows too (.NET uses ICU for IANA ids), so `Weergave.Moment`
  needs no Windows id fallback.

### Left for later slices

- Slice 3: admin and access (D14–D18).
- Slice 4: the cluster.
- Slice 5: the look. The afspraken list and the nudges are plain.

### File map (new or changed)

- `DatumPrikker.core/Models/Answer.cs`: `IsClaimed`, `ReplaceableBy`, `ClaimedMessage`.
- `DatumPrikker.application/ReadModels/Appointment.cs`.
- `DatumPrikker.application/Queries/`: `ListAppointments(+Handler)` and `GetAnswer(+Handler)`.
- `DatumPrikker.WebApp/Auth/RespondentMemory.cs` (D19).
- `DatumPrikker.WebApp/Pages/`: `Afspraken`, `Shared/_Afspraken`, a reworked `Index` and `P/Prikken`.
- `DatumPrikker.WebApp/Weergave.cs`: `Bereik`, `Moment`, `Samenvatting`.

## Slice 3: admin and access (2026-11-09)

### What was done

- **Domain:**
  - `Access`, one per account, id = account id. `Access.Request` asks; a pre-approved request comes
    out approved at once. `Access.Decide` follows the D14 transitions: approve from any state,
    decline only a waiting request, revoke only an approval.
  - `PreApproval`, one per normalised email (D15).
  - `Admins`, parsed from `Admin:Accounts` (D16), with `Includes` and `Require`.
  - The enums `AccessState` and `AccessDecision`.
- **Application:**
  - **Commands:** `RequestAccess`, `DecideAccess`, and `PreApprove`/`RemovePreApproval`, both handled
    by `PreApprovalHandler`.
    - Asking twice keeps one request. After a decline or a revoke, asking again is refused.
    - Every admin-only handler checks `Admins` itself, whatever the page shows.
  - **Queries:** `GetAccess`, `ListAccess`, `ListAllPolls` and `CountPendingRequests` (which answers
    0 for non-admins without asking the store).
  - **The gate** is in `CreatePollHandler`: a signed-in account that's neither admin nor approved
    gets `NoAccess`. An anonymous maker still gets Poll.Create's own "Log in…" message.
  - `GetResultsHandler` lets admins in (D18).
- **Infrastructure:** `MartenAccessStore` (index on `State`) and `MartenPreApprovalStore`;
  `MartenPollStore.ListAllAsync`.
- **Web:**
  - **Nieuwe prikker** shows the form only when you're allowed to make polls. Otherwise it shows a
    "Toegang vragen" form with the "Wie ben je?" note, "Je aanvraag is verstuurd" while you wait,
    or "Je kunt (nu) geen prikkers maken" after a decline or revoke. Each of those also shows
    "Je account-id: …".
  - **`/Beheer`** sits behind the `Beheerder` policy. It has requests (Toestaan/Afwijzen), access
    (Intrekken, and "Toch toestaan" for refused accounts), pre-approved addresses (add/remove), and
    every poll with a link to its results.
  - **The header** shows "Beheer (n)" to admins.
  - **The results page,** for an admin looking at someone else's poll, says "Je bekijkt deze
    prikker van … als beheerder" and has no close button.
  - **A denied page** (403) now shows "Geen toegang".
- **Config:** `Admin:Accounts` is empty in `appsettings.json` and `dev:arie@example.com` in
  `appsettings.Development.json`. Compose and `.env.example` gained `ADMIN_ACCOUNTS`.
- **Tests:** 98 (29 new):
  - `Access_specs`: the D14 transitions, both allowed and refused, plus parsing the admin list;
  - `AccessFlow_specs`: asking twice, pre-approval, no asking after a decline, admin-only commands
    and lists, the gate through every state, revoking keeping existing polls, the badge count and
    the status;
  - admins opening results.

### Checked by hand (local Postgres, browser)

Every step below went as expected:

1. Bea (not an admin) opened Nieuwe prikker: the request form and her account id, with no poll
   form.
2. A crafted POST of the poll form, sent straight to `/Nieuw` with a valid antiforgery token, was
   refused with "geen toestemming".
3. She asked, with a note: "Je aanvraag is verstuurd".
4. She opened `/Beheer`: "Geen toegang".
5. Arie (admin in Development) saw "Beheer (1)" and Bea's request with its note. He approved her,
   and the badge went away. He pre-approved `Dirk@Example.com`, which was stored as
   `dirk@example.com`.
6. Dirk asked and got the poll form straight away.
7. Bea made a poll. Arie revoked her; she shows under "Afgewezen of ingetrokken".
8. Bea's poll still took an anonymous answer.
9. Bea's Nieuwe prikker said "Je kunt (nu) geen prikkers maken", with no ask button.
10. Arie opened Bea's results from the poll list: the admin note, and no close button.
11. 404 pages still work.

### Gotchas

- **`CookieAuthenticationOptions.AccessDeniedPath` is a `PathString`.** `"/Fout?code=403"` became
  `/Fout%3Fcode=403` and a 404. Fixed with a route value: `@page "{code:int?}"` on Fout, and
  `AccessDeniedPath = "/Fout/403"`. Status-code re-execution still passes `?code=`.
- **A Razor local function that contains a tag helper** (`<form asp-page-handler>`) must be
  `async Task` and called with `await` (MVC1006).
- The layout injects `Admins` and `CountPendingRequestsHandler`. Only admins cost a query per page.

### Left for later slices

- Slice 4: the cluster. The 1Password item needs `Admin__Accounts` with your real account id. Log
  in once on the live site, open Nieuwe prikker, and copy the id shown there.
- Slice 5: the look. The admin page is plain.

### File map (new or changed)

- `DatumPrikker.core/Models/`: `Access`, `PreApproval`, `Admins`. `Enums/`: `AccessState`, `AccessDecision`.
- `DatumPrikker.application/Ports/`: `IAccessStore`, `IPreApprovalStore`, and `IPollStore.ListAllAsync`.
- `DatumPrikker.application/Commands/`: `RequestAccess`, `DecideAccess`, `PreApprove`, `RemovePreApproval`,
  their handlers, and the gate in `CreatePollHandler`.
- `DatumPrikker.application/Queries/`: `GetAccess`, `ListAccess`, `ListAllPolls`, `CountPendingRequests`.
- `DatumPrikker.application/ReadModels/`: `AccessStatus`, `AccessOverview`, `PollOverview`.
- `DatumPrikker.infrastructure/Adapters/`: `MartenAccessStore`, `MartenPreApprovalStore`.
- `DatumPrikker.WebApp/`: `Pages/Beheer`, a reworked `Pages/Nieuw`, `Auth/Policies.cs`, the layout badge,
  the Uitslag admin note, and `Fout` with 403.

## Slice 4: on gembernodes (2026-11-09)

### What was done

- **gembernodes PR** (branch `claude/datumprikker-deploy`), a copy of Kluskat's and
  CharacterCreator's setup:
  - `namespaces/datumprikker-namespace.yaml` (pod security `baseline`);
  - `ingress/datumprikker-ingress.yaml` (`nginx-public`, letsencrypt-prod,
    `datumprikker.gemberkoekje.nl`);
  - `apps/datumprikker/`: `deployment.yaml`, `service.yaml`, `datumprikker-secrets.yaml`
    (OnePasswordItem), `kustomization.yaml`, `create-database.sql` and `README.md` (the runbook);
  - the three kustomization entries.
- **The deployment** runs one pod (`Recreate`), non-root with all capabilities dropped, probed on
  `/healthz`, at 25m/128Mi requests and 500m/384Mi limits. The image is
  `ghcr.io/gemberkoekje/datumprikker:a14f0cac…` (the merge of #242).
  - Only `ConnectionStrings__Postgres` is a required secret key.
  - `Admin__Accounts` and the four OAuth keys are `optional: true`. The pod starts without them,
    which the admin bootstrap needs: your account id only exists after a first login.
- **This repo:** `DEPLOY.md` (your steps, the production configuration, updating), and the plan's
  status row. No code changed: forwarded headers, the key ring in Postgres and `/healthz` were
  already there from slice 1.

### Checked

- `kubectl kustomize` renders `apps/datumprikker`, `apps`, `ingress` and `namespaces`.
- `scripts/validate.py` needs `kubeconform`, which isn't installed here, so gembernodes CI runs it
  on the PR.
- `datumprikker.gemberkoekje.nl` already resolves to the public ingress's address (the same as
  kluskat's), so no DNS record is needed.
- Kluskat calls `FindSystemTimeZoneById("Europe/Amsterdam")` on the same aspnet base image in
  production, so `Weergave.Moment` will find the zone in the container.
- **Not checked:** the app on the cluster itself, because that waits on your steps (database,
  1Password item, OAuth apps).

### Gotchas

- **The 1Password operator syncs every 10 minutes and doesn't restart pods.** After changing a
  field (adding `Admin__Accounts`, a provider, a renewed Microsoft secret), wait for
  `Updating kubernetes secret 'datumprikker-secrets'` in its log, then run
  `kubectl -n datumprikker rollout restart deployment datumprikker`.
- **The first push makes a new GHCR package,** private and linked to this repo. gembernodes'
  "Images exist" check then only warns that it can't see the image. The cluster pulls with the
  `ghcr-login` secret, which can.
- **A Microsoft client secret expires** (24 months at most); Microsoft sign-in stops when it does.
- **A new text field in 1Password gets the label `text`.** On the first deploy the connection string
  synced as key `text`, and the pod sat in `CreateContainerConfigError`
  (`couldn't find key ConnectionStrings__Postgres`) until the field was renamed. Check the label
  with
  `kubectl -n datumprikker get secret datumprikker-secrets -o go-template='{{range $k, $v := .data}}{{$k}}{{"\n"}}{{end}}'`,
  which lists the key names only.
- **PowerShell has no `$(date +%s)`.** For the refresh annotation use
  `"datumprikker/refresh=$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())"`.

### Live (2026-11-09)

Live since about 20:50Z. All of these checked out:
- `/healthz` answers;
- http redirects to https;
- the certificate is Ready;
- both providers are offered, and the dev login is a 404;
- the OAuth `redirect_uri`s are https (forwarded headers work);
- the pod sees one Google admin id.

### Left for later slices

- Slice 5: the look.

## Slice 5: the look (2026-11-09)

### What was done

- **The design** (`wwwroot/css/site.css`, rewritten):
  - **Base:** cream calendar paper with a dot grid, chunky ink outlines with hard offset shadows,
    and rounded cards.
  - **Colours:** violet as the main colour, with coral and sun as accents. Green, amber and coral
    stand for Ja, Misschien and Nee.
  - **Type:** a rounded system font stack, with no web font, so no third-party requests.
  - **Themes:** light and deep indigo, following the system setting.
  - **Mobile first:** wide-screen rules sit at the bottom.
- **The header:** a calendar-and-pin logo (inline SVG, also `wwwroot/favicon.svg`), theme-colour
  meta tags, and the admin badge as a coral counter bubble.
- **Answer page:** one row per date (D20).
  - Each row has a mini calendar (month/day) with the weekday and time, and Ja/Misschien/Nee beside
    it.
  - The row turns the colour of the choice (`:has()`).
  - On a phone the buttons drop below the date and share the full width.
  - The owner shows as a tilted sun sticker.
- **Results:**
  - a "De winnaar" card in sun yellow with a tilted date ticket;
  - "Zo staat het ervoor", a ranking with one row per date, best on top and least favourite at the
    bottom (as the user asked). Each row has its rank (★ for a shared first place), the date, a
    horizontal ja/misschien/nee bar and the counts. The winners' rows are sun yellow, and on a
    phone the bar drops below the date;
  - the table cells as tinted chips.
- **Home:** three tilted calendar tiles (ja/misschien/nee), "Prik samen een datum." with a marker
  underline, and three numbered steps.
- **Lists:** each afspraak gets a mini calendar of its first date. The admin lists and the
  new-poll date rows use the same building blocks.
- **Confetti** (`site.js`, about 50 lines, the Web Animations API) after an answer is stored and
  after a poll is made. It never runs with `prefers-reduced-motion`.
- **`Weergave`:** `Maand`, `DagNummer`, `Weekdag`, `WeekdagKort` and `Procent` (the CSS
  percentages, always with a dot as decimal separator). 5 new tests, 103 in all.

### Checked by hand (local, browser)

- The home page in light and dark.
- The answer page at desktop and phone width, light and dark.
- The thank-you plus confetti (the user saw it; screenshots don't catch animations).
- The results page's winner card, ranking (desktop, and phone in dark) and table.
- The new-poll rows.

### Gotchas

- **The first answer-page design was a grid of calendar tiles with tap-to-cycle.** It was turned
  down as harder to fill in than rows (D20). That's what led to the mock-first rule.
- **White text on the bright choice colours fails contrast.** The tokens `--op-ja`, `--op-misschien`
  and `--op-nee` give white text in light mode (on a deeper green and coral) and dark text in dark
  mode.
- **Razor reads `Beheer@if (…)` as an email address** and prints it literally, so text glued to an
  `@` needs a line break or a tag in between. The user spotted it in the admin header; it was
  fixed before merging.
- **`MapStaticAssets` fingerprints `site.js`/`site.css` at build time.** After changing them,
  rebuild before checking the page.

### Left for later

- Deploying this look needs a gembernodes PR that bumps the image to the merge commit of this PR.
- The open questions in PLAN.md (respondents seeing each other's answers; a deadline and a final
  pick).

## After slice 5: the maker's name (2026-11-09)

The user's Google name showed on their polls as `Gember "Gemberkoekje" Koekje wil een datum prikken`.
Now the maker chooses the name respondents see.

- **Nieuwe prikker has a "Jouw naam" field** (`PollDraft.OwnerName`, at most 80 characters). Left
  empty, the account's name stands in.
- **The field suggests the name on your latest poll** (`GetMakerNameHandler`), so a name changed
  once sticks. With no polls yet, it suggests the sign-in provider's name.
- Polls made before this keep the name they were made with; nothing edits an existing poll's name.
- Tests: 108 (5 new: the typed name, the fallback, the limit, and the suggestion).
- Checked by hand: logged in as `Gember "Gemberkoekje" Koekje`, made a poll as "Gember".
  Respondents see "Gember wil een datum prikken", and the next new poll suggests "Gember".
- PLAN.md isn't touched here, because projects#245 (the later slices) changes it too. This is a
  small addition, not a numbered slice.

## Loose ends, and the mocks for slices 6 and 7 (2026-11-11)

No app code changed.

- **Everything built is live.** gembernodes#156 deployed the look and gembernodes#157 the maker's
  name (image `70cd550e`, the merge of projects#246). The PLAN.md status rows now say so, and the
  maker's name has a row of its own.
- **projects#245** (the plan for slices 6 and 7) is merged into this branch rather than merged on
  its own, so it closes when this one merges.
- **Your answers to its open questions are in D21 and D22:**
  - respondents see the likely date only after answering;
  - the final pick shows on the site only (mail perhaps later);
  - the owner can change or undo the pick. (Reopening was proposed here too, then dropped: see
    below.)
- **Mocks** (D20's mock-first rule) are in `mocks/`: three for slice 6 and seven for slice 7.
  - They are static HTML that load the real `../DatumPrikker.WebApp/wwwroot/css/site.css`, plus
    `mocks/mock.css` for the new rules, grouped per slice so they can move into `site.css` as they
    are.
  - Open them from a local web server, or straight from disk; the striped strip on top marks them
    as mocks.
  - PLAN.md's slice 6 and 7 sections describe what they show. Its open questions list what to
    settle when approving.
- Gotcha: Chromium shows `<input type="time">` in 12-hour format unless the browser's language is
  Dutch. For screenshots, launch Playwright with `args: ['--lang=nl-NL']`; a context `locale`
  alone doesn't change it.

### Settled the same day

Your answers on the mocks, now in D21 and D22 and the slice sections:
- the card shows the counts;
- the deadline is fixed once the poll is made;
- there's no reopening (make a new poll instead), so `slice7-6` is now "vanzelf gesloten, nog geen
  keuze" without a reopen button;
- "Jij zei: …" stays;
- the pick card gets "📅 In je agenda zetten" (an .ics download).

Both slices are ready to build: 6 first, then 7.

## Slice 6: the most likely date, for respondents (2026-11-11)

### What was done

- **Application:**
  - `GetLikelyDate` + `GetLikelyDateHandler`, from a share token and the address the respondent
    answered with.
  - It refuses with `AnswerFirst` unless an answer with that address exists for the poll. So the
    "only after answering" rule (D21) lives in the handler, not only on the page.
  - It returns the read model `LikelyDate`: the leading `OptionTally`s (`PollResults.Best()`: most
    Ja, then most Misschien), the answer count and `IsTie`. There are no answers in it, so no
    names, addresses or comments.
- **Answer page:**
  - `PrikkenModel` asks for it only when it found your earlier answer (`HasEarlier`). That covers
    the thank-you too: the redirect after answering finds the answer you just gave, through your
    account or the D19 cookie.
  - So `?bedankt=true` without an answer shows no card, and neither does "Niet jij?".
  - The card, "Zo te zien wordt het…", sits under the thank-you, under "Je antwoordde al", or on a
    closed poll under "Deze prikker is gesloten". It's a Razor local function rendered in those
    three places.
  - It shows the leading dates as white tickets with "3× ja, 1× misschien", then "Meeste ja, dan
    meeste misschien, uit 7 antwoorden. Nog niet definitief: dat beslist Arie." A tie says
    "Deze 2 staan gelijk: evenveel ja en misschien, …". With no Ja anywhere: "Nog niemand zei ja op
    een datum. Alles kan nog."
- **`Weergave`:** `Telling` ("3× ja, 1× misschien", which the owner's winner card now uses as well)
  and `Vermoedelijk` (the line under the tickets).
- **CSS:** the slice 6 rules moved from `mocks/mock.css` into `site.css` ("The most likely date, for
  respondents"). One rule is new: `.vermoedelijk .beste-datum { color: #1d1a39; }` (see Gotchas).
- **Tests:** 120 (12 new):
  - `GetLikelyDate_specs`:
    - only after your own answer, with any spelling of your address;
    - the leader by Ja, then Misschien;
    - a tie in date order;
    - nobody said Ja;
    - still shown after closing;
    - the serialised result contains no names, addresses or comments;
    - an unknown token.
  - `AnswerPage_specs`: no type reachable from `PrikkenModel`'s properties is `Answer` or
    `PollResults`, apart from `Earlier`, which is your own answer. A planted
    `IReadOnlyList<Answer>` on `LikelyDate` made it fail, as it should.
  - `Weergave_specs`: the counts, and the line for one leader, a tie, and a single answer.

### Checked by hand (local Postgres 16 on 5436, Chromium)

Every step below went as expected:

1. Arie made two polls. Dirk and Eva answered the first anonymously; each got the card on the
   thank-you.
2. Carla's first visit showed no card. After answering, she saw the thank-you, then the card
   (12 dec, 3× ja, uit 3 antwoorden), then "Ingevuld voor Carla", as in `slice6-1`.
3. Carla came back: "Je antwoordde al", then the card. After "Niet jij?", no card.
4. A fresh browser opening `?bedankt=true`: no card.
5. Bea, logged in, answered and made a tie (12 and 19 dec, 3× ja each). On her return: "Je
   antwoordde al", then both tickets and "Deze 2 staan gelijk", as in `slice6-2`.
6. Frank answered the second poll with only Misschien and Nee: "Nog niemand zei ja…", as in
   `slice6-3`. Arie closed it; Frank's page showed the closed note and the card, without the form.
7. Arie's own winner card still read "3× ja" (now through `Weergave.Telling`).
8. Dark mode and phone width (390px) looked right.

### Gotchas

- **The tickets inherit the card's text colour.** On the owner's sun-yellow card that's dark, but
  `.vermoedelijk` uses `var(--tekst)`, which is near-white in dark mode, on white tickets. The mock
  had it too. Fixed with a dark ink colour on `.vermoedelijk .beste-datum`.
- **No Docker daemon in a cloud session:** use the machine's PostgreSQL 16 instead (`initdb` as
  the `postgres` user, `pg_ctl -o '-p 5436'`, then create the `datumprikker` user and database
  from `appsettings.Development.json`).
- **The .NET SDK isn't installed there either:** `dotnet-install.sh --channel 10.0` works.

### Left for later

- The open question in PLAN.md: should the card stay on a closed poll?
- Slice 7: deadline and final pick. Its pick card takes the likely-date card's place once a date
  is picked.

### File map (new or changed)

- `DatumPrikker.application/Queries/GetLikelyDate.cs`, `GetLikelyDateHandler.cs`;
  `ReadModels/LikelyDate.cs`.
- `DatumPrikker.WebApp/Pages/P/Prikken.cshtml(.cs)`: the card; `Uitslag.cshtml`: `Weergave.Telling`.
- `DatumPrikker.WebApp/Weergave.cs`: `Telling`, `Vermoedelijk`.
- `DatumPrikker.WebApp/Program.cs`: registers `GetLikelyDateHandler`.
- `DatumPrikker.WebApp/wwwroot/css/site.css`, and `mocks/mock.css` (slice 6 block moved out).
- `DatumPrikker.test/Queries/GetLikelyDate_specs.cs`, `Web/AnswerPage_specs.cs`,
  `Web/Weergave_specs.cs`, and `GlobalUsings.cs` (ReadModels).

## Slice 7: deadline and final pick (2026-11-11)

### What was done

- **Domain** (`core`):
  - `Poll` has `Deadline` (the UTC moment it closes by itself) and `DeadlineHasTime`. Without a
    time it closes at the end of that day, Amsterdam time. It's set only by `Poll.Create`, which
    refuses a moment already past, or a time without a day. Nothing changes it afterwards (D22).
  - `IsOpen` became `IsOpenAt(now)`: not closed, and the deadline not yet passed. `Answer.Give`
    asks it, so answering past the deadline is refused by the same rule as a closed poll.
    `ClosedByDeadlineAt(now)` tells "Vanzelf gesloten" apart from closing by hand.
  - `Poll.Pick(optionId, by, now)` is for the owner only, and only for one of this poll's dates. It
    sets `PickedOptionId` and `PickedOn`, and closes an open poll. On a poll its deadline already
    closed, it leaves `ClosedOn` empty. Picking another date changes the pick. `Poll.UndoPick`
    clears the pick, and the poll stays closed: there's no reopening.
  - `DutchTime`: Amsterdam's time zone, used by both the deadline and the .ics. `Weergave` now uses it
    too. A time skipped by summer time counts as an hour later. The end of a day is that day's last
    tick plus one, so `DateOnly.MaxValue` can't overflow.
  - `AgendaFile.For(poll, link)` writes the .ics (RFC 5545):
    - one `VEVENT`, with `UID` = the poll's id and `SEQUENCE` = the seconds between making the poll
      and the latest pick, so a changed pick replaces the earlier event;
    - a whole day as `VALUE=DATE` (the end is the next day), and a time range converted to UTC;
    - TEXT escaping (`\`, `;`, `,`, line breaks), and lines folded at 75 octets without splitting
      a UTF-8 character.
- **Application:**
  - `PickDate` and `UndoPick`, both handled by `PickDateHandler` (as `PreApprovalHandler` does
    for its two commands).
  - `GetAgenda` + `GetAgendaHandler` returns the read model `Agenda` (title + text). It refuses
    with `NothingPicked` until a date is picked.
  - `Appointment` and `PollOverview` carry `IsOpen`, worked out by their handlers from
    `Clock.UtcNow()`. Mijn afspraken still puts open polls first, now counting the deadline.
- **Web:**
  - **Nieuwe prikker:** "Wanneer sluit hij? (optioneel)" with a day (no earlier than today) and a
    time, as in `slice7-1`. `PollInput.TryParseDeadline` reads them.
  - **Answer page:**
    - while open, "⏳ Antwoorden kan tot vrijdag 4 december om 18:00" in the header (`slice7-2`);
    - once a date is picked, the pick card instead of the form and instead of the likely-date
      card, with "Jij zei: ja" for whoever answered (`slice7-5`).
  - **The pick card** (`Shared/_Gekozen.cshtml` + `PickCard`):
    - solid violet, with a big calendar tile, the date, time and place, and "📅 In je agenda
      zetten";
    - for the owner, also "Keuze ongedaan maken" and "Een andere datum? Kies hem hieronder in de
      lijst.".
  - **Results:**
    - the label reads open / gesloten / gekozen;
    - under the title: "Sluit vanzelf op …", "Vanzelf gesloten op …" or "Gesloten op …";
    - the ranking always shows, even without answers, and for the owner each row has "Dit wordt
      het", or "Kies deze" once a date is picked. The picked row says "✓ gekozen";
    - picking asks first ("Dit wordt het: zaterdag 12 december, 19:00–22:00? Dan sluit de prikker
      en …"), then shows "Gekozen! …" (`slice7-3`, `slice7-4`);
    - closed without a pick: "Toch opnieuw vragen? Maak een nieuwe prikker." under the ranking
      (`slice7-6`);
    - an admin looking on gets the pick card and the agenda link, but no buttons. The note now says
      "Sluiten en kiezen kan alleen de maker."
  - **Mijn afspraken** (`slice7-7`):
    - a picked poll shows the picked date in its mini calendar, a "gekozen" label and "Dit wordt
      het: zaterdag 12 dec, 19:00–22:00";
    - an open poll with a deadline adds "· sluit 18 december om 12:00".
  - **Beheer:** the poll list's state column says gekozen too.
  - **`/p/{token}/agenda.ics`:** a minimal endpoint (`AgendaEndpoint`, mapped in `Program.cs`), open
    to anyone. It's a 404 (through the error page) until a date is picked, and named after the
    title (`etentje-met-de-buren.ics`).
- **CSS:** the slice 7 rules moved from `mocks/mock.css` into `site.css` ("Deadline and final
  pick"). New: `.jij-zei-misschien` and `.jij-zei-nee`, `.gekozen-hint` (the mock's inline style),
  and `.gekozen-knoppen form`.
- **Tests:** 180 (60 new):
  - `Deadline_specs`:
    - open until the deadline, closed at it;
    - a time-less deadline closes at the end of the day, in winter and summer;
    - `Answer.Give` and `GiveAnswerHandler` refuse past it;
    - closing by hand before it still works;
    - refusing a past deadline or a time without a day;
    - the summer-time gap, and the last day.
  - `Pick_specs`:
    - only the owner picks (not a stranger, an admin, or somebody anonymous), and only a date of
      this poll;
    - picking closes an open poll, and on a poll its deadline closed, keeps it closed by the
      deadline;
    - changing, re-picking the same date, undoing (stays closed), and who may undo;
    - the JSON round trip.
  - `PickDate_specs`: the handler, by owner, stranger and admin, plus a date of another poll and an
    unknown token.
  - `AgendaFile_specs`:
    - a whole day;
    - time ranges in winter, in summer, and across the switch to summer time (01:00–04:00 on 28
      March 2027 is 00:00Z–02:00Z);
    - escaping of commas, semicolons, backslashes and newlines;
    - no `LOCATION` without a place;
    - folding at 75 octets with multi-byte characters;
    - CRLF endings and a single event;
    - the same `UID` with a rising `SEQUENCE` after a changed pick.
  - `GetAgenda_specs`: refused without a pick, the event with the poll's link, an unknown token,
    and the endpoint: a 404 until a pick, then the file with its type and name.
  - `PickedAnswerPage_specs` (the `PrikkenModel` over in-memory stores):
    - before the pick: the likely date;
    - after the pick: the card with "Jij zei" and no likely date, and for a stranger the card
      without it;
    - closed past the deadline.
  - `DeadlineInput_specs`, `Weergave_specs` (the deadline phrases, state labels, the confirm
    question, the file name) and `ListAppointments_specs` (a passed deadline or a pick counts as
    closed).

### Checked by hand (local Postgres 16 on 5436, Chromium)

Every step below went as expected:

1. Arie made "Etentje met de buren" with four dates and a deadline of 4 December 18:00. The
   results said "Sluit vanzelf op vrijdag 4 december om 18:00." and showed the ranking with four
   "Dit wordt het" buttons before anyone answered.
2. A stranger's answer page showed "⏳ Antwoorden kan tot vrijdag 4 december om 18:00".
3. Five anonymous respondents and Bea (logged in) answered. Arie picked 12 December, confirmed,
   and got "Gekozen! …", the "gekozen" label, "Gesloten op 11 november om 15:30.", the violet card,
   "✓ gekozen" on its row and "Kies deze" on the others (as `slice7-4`).
4. Bea's answer page: the pick card with "Jij zei: ja", no form, no likely-date card (as
   `slice7-5`). A stranger saw the card without "Jij zei". The .ics downloaded as
   `etentje-met-de-buren.ics` (`text/calendar`), 19:00–22:00 as 18:00Z–21:00Z, the comma in the
   place escaped.
5. Bea's Mijn afspraken: 12 dec in the mini calendar, "gekozen", "Dit wordt het: zaterdag 12 dec,
   19:00–22:00" (as `slice7-7`).
6. Arie changed the pick to 19 December (the confirm left out "sluit de prikker"), then undid it.
   The poll stayed "gesloten", with "Dit wordt het" back on every row and "Toch opnieuw vragen?".
   There was no close button, the .ics became a 404, and a stranger saw only "Deze prikker is
   gesloten".
7. "Klusdag schuur", with a deadline without a time, read "Antwoorden kan tot en met vrijdag 20
   november". After its deadline was moved into the past in the database, the results said
   "Vanzelf gesloten na dinsdag 10 november." with the winner card, the buttons and "Toch opnieuw
   vragen?" (as `slice7-6`). The answer page showed the closed note, and Mijn afspraken said
   "gesloten".
8. "Nieuwjaarsborrel" (deadline 18 December 12:00) read "· sluit 18 december om 12:00" in Arie's
   Mijn afspraken. Beheer listed open / gesloten / gekozen.
9. A past deadline and a time without a day were refused with their messages.
10. Bea, once approved, made and picked a poll. Arie, as admin, saw the card and the agenda link
    without pick or undo buttons, and a posted undo was refused (logged, pick unchanged).
11. The results and answer page at phone width (390px) in dark mode, and the new-poll form in dark
    mode, looked right.

### Gotchas

- **Analyzer QW0004 flags emoji in C#**, comments included ("Trojan Horse character"). Razor
  markup is fine. In tests, write them as escapes (`"\U0001F370"`).
- **`IsOpen` used to be serialised into every stored poll** (System.Text.Json writes get-only
  properties). As a method `IsOpenAt(now)` it no longer is: a stored "open" would go stale at the
  deadline. Old documents still hold an `IsOpen` field, which deserialisation ignores; nothing
  reads it. `HasPick` and `HasDeadline` are stored the same way, which is harmless: they don't
  depend on the time.
- Polls made before this slice have no deadline and no pick, and the defaults mean exactly that. No
  migration is needed.

### Left for later

- Deploying needs a gembernodes PR that bumps the image to this PR's merge commit. Nothing else
  changes there: no new configuration.
- The open question in PLAN.md (the likely-date card on a closed poll) still stands. It now also
  covers polls closed by their deadline.
- Mail for the final pick stays a possible later addition (D17, D22).

### File map (new or changed)

- `DatumPrikker.core/Models/Poll.cs`, `PollDraft.cs`, `Answer.cs`; new `DutchTime.cs`,
  `AgendaFile.cs`.
- `DatumPrikker.application/Commands/PickDate.cs`, `UndoPick.cs`, `PickDateHandler.cs`;
  `Queries/GetAgenda.cs`, `GetAgendaHandler.cs`; `ReadModels/Agenda.cs`; `IsOpen` on
  `Appointment` and `PollOverview` (and their handlers).
- `DatumPrikker.WebApp/AgendaEndpoint.cs`, `Program.cs`, `Weergave.cs`; `Pages/Nieuw.cshtml(.cs)`,
  `P/Prikken.cshtml(.cs)`, `P/Uitslag.cshtml(.cs)`, `Shared/_Gekozen.cshtml`, `Shared/PickCard.cs`,
  `Shared/_Afspraken.cshtml`, `Beheer.cshtml`; `wwwroot/css/site.css`; `mocks/mock.css`.
- `DatumPrikker.test`: `Models/Deadline_specs.cs`, `Pick_specs.cs`, `AgendaFile_specs.cs`;
  `Commands/PickDate_specs.cs`; `Queries/GetAgenda_specs.cs`; `Web/PickedAnswerPage_specs.cs`,
  `DeadlineInput_specs.cs`; additions to `Weergave_specs`, `ListAppointments_specs`; `IsOpenAt` in
  the older specs.
