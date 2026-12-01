# Kluskat — repo conventions

One-chore-at-a-time household app with a pixel cat. Read [DESIGN.md](DESIGN.md) first (the
agreed design and its reasons), then [NOTES.md](NOTES.md) for where the last phase stopped.
[DEPLOY.md](DEPLOY.md) covers the cluster.

## Template

`C:\git\gitlabs\werkplaats` (itself from `plotboek-generator`) is the template: layering
`Kluskat.core` ← `.application` ← `.infrastructure` ← `.WebApp` (+ `Kluskat.test`), hand-rolled
CQRS (one record + one handler per file), Marten behind Marten-free ports, inline DI in
`Program.cs`, config via the colon-path indexer, Razor Pages + vanilla JS, the analyzer stack in
`Directory.Build.props`, severities in the single `.globalconfig`.

## Deltas

- **Warnings are errors** (projects/ house style). Keep the build clean; tune a rule only in
  `.globalconfig` with a `[Justification: …]`.
- **Accounts and households** (since 2026-11-30): sign-in with Google or Microsoft (an external
  cookie, then Kluskat's own year-long cookie naming the account), fallback policy closes every
  page. No Identity, no roles. The owner is config `Auth:Eigenaar`, matched only on a Google
  sign-in with a verified address; everyone else is invite only. Everyone can make an invite link,
  but only the owner's makes a new account (`AanmeldenHandler`); anyone else's only makes maatjes.
- **Every household store opens its sessions through `HuishoudenSessies`**, never on the
  `IDocumentStore`: that is where an account becomes the Marten tenant. Two kinds (DESIGN.md §10.5):
  `Lijst…()` for the list (klus streams, `KlusOverzicht`, `Vasthouding`), in the tenant of
  `HuidigHuishouden.Lijst`, which is a housemate's when the account shares one; `Eigen…()` for the
  account's own documents (`Voltooiing`, `Sessie`, `Profiel`). Pick the right one in a new store. A
  store used before the household is chosen throws. Shared documents (`Gebruiker`, the key ring)
  use plain sessions. The web app chooses the household per request from the account
  (`HuishoudenKeuze`); start-up work creates a scope and calls `HuidigHuishouden.Kiezen` first.
- The event store keeps its single-tenant schema on purpose (`MartenOpties` says why); a new
  household document type goes in `MartenOpties.HuishoudenDocumenten` and is `.MultiTenanted()`.
- **The product rule above all**: nothing user-facing may count or list what is *left* to do. The
  klus screen shows one klus (or, with the opt-in "Laat me kiezen", at most three:
  `KlusKiezer.AantalOpties`); Beheer lists chores but never due dates or overdue markers.
- Dutch domain nouns and Dutch UI (`Klus`, `Ruimte`, `Grootte`, `Overslaan`, `Voltooiing`);
  English for technical names. Test methods are snake_case English sentences.
- Local Postgres on **5434**, web on **8082** (`docker compose up -d postgres`, then run the
  WebApp). In Development the sign-in page has an "Inloggen als" form; the owner's address is in
  `appsettings.Development.json`. Google and Microsoft only appear when their client ids are set.
- `dotnet test` needs Docker: `Postgres/Huishoudens_specs` run against a Testcontainers
  `postgres:17`.
- CI is GitHub Actions in the projects repo (`kluskat-build-and-push.yml`), image on GHCR.

## Working here

```bash
dotnet build Kluskat.slnx
```

```bash
dotnet test Kluskat.slnx
```

- Qowaiv.DomainModel aggregates are immutable: continue with `result.Value`, never with the
  instance you called the mutation on.
- Events are frozen by `KlusEvent_schema_guard_specs`: add a new event, never change one.
- The cat and the rabbit are `Kluskat.WebApp/Kat/DierSprite.cs`: one `Tekening` each (base grid
  + form/pose/accessory layers) on a shared 26×22 canvas and one renderer. Draw against
  `/Dev/Katten` (Development only) — it renders every combination of both. After changing a
  *base* sprite, regenerate its icons in `wwwroot/img` (`icon*.png`/`.svg` for the cat,
  `icon-konijn*` for the rabbit; nearest-neighbour scaling, the sprite at offset 7,9 on a 40×40
  canvas).
- Coats (`Vacht`) are full palettes per animal in `DierSprite` (`Tekening.Vachten`); which animal
  has which is `Kluskat.core/Models/Vachten.cs`. Draw your own animal with
  `DierSprite.Html(dier, …, vacht)` and a maatje's with their `Vacht`; a coat the animal cannot have
  draws its default.
- The account's animal and coat travel in the sign-in cookie (`kluskat:dier`, `kluskat:vacht`);
  pages and the layout read them with `Aanmelding.Dier(User)` and `Aanmelding.Vacht(User)`. Anything that changes the animal or name signs in again with
  `Aanmelding.Principal`, as the welcome page does. Texts that name the animal go through
  `Weergave.HetDier`.
- The game is a pure function of the completion log (`Spelregels.Bereken`): change a rule there,
  and history re-scores itself. Never store XP or levels.
- Every phase ends with a written summary appended to `NOTES.md`.
