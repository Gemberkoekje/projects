# Geneaducatie redesign – mock (2026-11-20)

To understand this, start by reading `index.html` (one self-contained file: CSS at the top, the five pages in the middle, a small script at the bottom).

## What it is
A clickable mock of a new geneaducatie.nl, easier for older visitors to read and use, in the look of the
NGV Academie course page (https://www.ngv.nl/academie/cursus-computerprogrammas/). Not the real site yet.

## Decisions
- **Taken from NGV:** white header with the name in capitals, a book-shelf banner, a light breadcrumb strip,
  the soft blue page (#b3c7e0) with pale blue-grey cards (#e1edf2), a sidebar on the left with lines between items,
  "Label: value" facts (NGV's "Docent:", "Kosten:") and grey rules between sections.
- **Changed for readability:** Verdana instead of NGV's Open Sans (the user's choice, 2026-11-20); text 20px instead of NGV's 17px; menu in normal case and semibold instead of thin capitals;
  footer text full size instead of tiny capitals; links underlined in dark blue; buttons at least 52px high with words, not icons only.
- **Added for older visitors:** text-size buttons (A / A+ / A++, remembered in the browser), a "Lees voor" button
  (the browser's own speech, Dutch voice when there is one), "U bent hier", numbered steps, a "Naar boven" button,
  and "Geen internet? Bestel per brief" on several pages.
- **Kept from Geneaducatie:** the yellow puzzle piece and yellow as a small accent (call-out boxes).
- Texts are the current site's, shortened and split into headings and lists. Prices and facts are unchanged.

## Gotchas
- The pages switch in script, not via the address bar: the Claude browser pane opens local files as a `data:` URL,
  where setting `location.hash` does nothing.
- The banner is drawn by the script; it stands in for a photo (NGV uses a photo of a bookcase).
- FamilySearch and forum links are `#` placeholders; the download buttons point to the real PDFs.
- "Lees voor" was not tried with sound.

## Open for the real build
- Photos: Jacqueline (home) and the guide (bestellen) are placeholders.
- The "Start mijn bestelling" form is not mocked.
- The five "Download" buttons need a hidden label naming the file, for screen readers.

# Bovenbalk with real photos (2026-12-03)

To understand this, start by reading `bovenbalk.html` (CSS, then the page, then the script that draws each bar),
then `maak-portretten.sh`.

## What changed
- Mom sent 42 rough children's portraits (Kinderfotos.zip) and two gradients, green to yellow (#009933 to #FFFF99)
  and white to yellow (#FFFFFF to #EEEC9A, ending in #FFFF99). The site should stay within those colours, except black text.
- The drawn placeholder portraits are replaced by `portretten.webp`: 34 photos as 200x200 tiles in one sepia tint
  (six to a row, 149 KB). Kind 18, 19, 20, 24, 26, 27, 28 and 37 are left out: under 260 px.
- The page has a colour switch: "groen-geel, zoals aangeleverd" (Mom's gradients exactly) and "voorstel: zachter en warmer"
  (the user asked for a suggestion too): a softer green and a warm cream-yellow, with the name on the light end.
- A fourth idea, D "Rondjes": Mom's suggestion of round portraits with a soft, fading edge, done in SVG.
- "Laat andere kinderen zien" shuffles the photos; each page load picks a new order.
- A list of all 34 photos, numbered as in the zip, at the bottom.

## Decisions
- The bar is one SVG behind the whole bar (name included), so a left-to-right gradient runs through it unbroken;
  the photos only go in the `.art` part.
- Sepia is made by `maak-portretten.sh` (grey, then mapped from dark brown to cream), so Mom does not have to
  convert the photos herself, and the round soft edge is drawn by the page, so she does not have to cut circles.
- In the suggestion the name sits on the light end: black text on the muted green would be under 4.5:1 contrast.
- All text is black (#000) in both schemes, as Mom asked; the active menu item is pale yellow with a green edge, not white on green.

## Gotchas
- `portretten.webp` is loaded by relative path, so the Claude browser pane (which opens local files as a `data:` URL)
  shows empty holes. Check it over http (`python -m http.server` in this folder) or with headless Edge on `file:///`.
- The bars are drawn once more when the photo sheet has loaded and decoded; without that, headless screenshots showed
  some holes empty or faint.
- A mask with `maskContentUnits="objectBoundingBox"` on a group holding a nested `<svg>` was ignored by Edge, so each round
  photo has its own mask, a circle in plain coordinates.
- The photo sheet must be WebP, not JPEG: Flux leaves `*.jpg`, `*.png`, `*.gif` out of its copy of gembernodes by default.
  As `portretten.jpg` (gembernodes#327) it broke the whole `apps` kustomization until the WebP fix; gembernodes NOTES.md
  already had this, from kris (2026-11-27).

## Open
- Online via gembernodes#327 and its WebP fix; the user OK'd the family photos going online (2026-12-03).
- Mom's AI-sepia versions, when they come: rerun `maak-portretten.sh` and update `NUMS` in `bovenbalk.html`.

# Faces that take turns, and tilted photos (2026-12-03, later)

To understand this, read `stateFor`, `swap` and the `setInterval` clock in `bovenbalk.html`.

## What changed
- The user's idea: the portraits change one at a time. Every few seconds one hole (never the one changed last)
  fades over 1.6 s to the portrait that has waited longest; a bar never shows the same child twice.
- A "Wisselen" choice: rustig (every 6 s, the default), vlot (every 3 s), uit. Off by default for whoever set
  "reduce motion" on their computer.
- In idea B the photos lean with their pieces: they follow the small tilt (up to 18 degrees), not the quarter turns, so
  no face is sideways or upside down.
- Faces zoomed out at the user's request: a photo is drawn 56 piece-units wide (`PHOTO`, was 68) behind a piece
  46 wide, so about 82% of the portrait shows instead of 68%; in idea D the soft edge starts at 64% of the radius (was 55%).

## Decisions
- Each bar keeps its own state (`bar._st`: shown + queue), so a theme switch or a resize redraws the same faces.
  "Laat andere kinderen zien" resets it.
- Only bars on screen change (IntersectionObserver), each on a slightly uneven beat, and nothing changes in a hidden tab.
- For the real site: a button to stop the changing (WCAG 2.2.2, moving content longer than 5 s), as the page says.

## Gotchas
- A background tab in the Claude browser pane isn't drawn, so IntersectionObserver and requestAnimationFrame never
  run there and nothing changes; front the tab (tabs_select) to test.
- Between 641 and about 800 px wide the name block (26rem) leaves room for only one or two pieces. This was already
  the case before; not changed.

# The real logo, and Mom's colours only (2026-12-03, later)

To understand this, read the `.brand .logo` rules and `setLogo` / `stops` in `bovenbalk.html`.

## What changed
- The small drawn puzzle piece is replaced by the site's real logo (`logo.webp`, 360x329, 33 KB, made from the GIF the
  user sent: a green circle with pale-yellow puzzle pieces). It uses exactly #009933 and #FFFF99, Mom's colours.
- Mom prefers her colours, so the "voorstel" scheme is gone; her palette is the only one.
- The logo's green circle melts into the green end of her bar, so the "Logo" choice offers two fixes, both in her colours:
  "op het groen" (her gradient as sent, the logo with a thin yellow glow: two CSS `drop-shadow`s) and
  "op het geel" (the gradient mirrored, yellow left, so the logo and the black name sit on yellow).
- The name block is 29rem now (was 26rem) to fit the bigger logo; on a phone the logo is 4.5rem.

## Gotchas
- The logo came as a GIF; Flux drops `*.gif` like `*.jpg`, so it is WebP. Deploying it needs `logo.webp` as a new key
  in the configMapGenerator plus a "site" volume item.

# A size slider for the photos (2026-12-03, later)

To understand this, read `setZoom` and `photoUnits` in `bovenbalk.html`.

- The user asked for a slider from 50% to 150% for the photo size, starting at the current size. 100% is the first
  version (a photo 68 piece-units wide); the default is 82% (56 units, the zoomed-out size). The user remembered "86%";
  82% is the number that was given.
- Higher zooms in on the face; lower shows more of the photo. Below about 68% a photo is smaller than its 46-unit piece,
  so every hole now has a paper colour (#efe2c3) behind its photo: a square turned with the photo, or a disc in idea D.
- In idea D the photo scales inside the same circle (`disc`), so the round shape and soft edge stay put.
- The choice is remembered in the browser (`bovenbalk-grootte`), and `?grootte=` sets it. "Terug naar 82%" resets it.

# More sepia (2026-12-03, later)

- The user asked for "a bit more sepia". `maak-portretten.sh` now tints with three colours through a colour lookup
  (`-clut`): dark brown #2a1606, a warm mid-brown #8c5e30, cream #f5e0b4 (it was a two-colour map from #2a1b0e to #f6ead0,
  which read almost grey in the mid-tones). Of the two stronger tints tried, this is the milder; the other went orange.
- The paper colour behind small photos follows it: #efd8a8.
- Gotcha: in one ImageMagick command, a grey image stays one channel after `-colorspace sRGB`, so `-clut` only maps
  brightness and the tiles come out grey. `-type TrueColor` before `-clut` fixes it. A trial via saved PNGs hid this.


# Mom's second batch of photos: all 42 children (2026-12-04)

To understand this, read `maak-portretten.sh`, then `NUMS`, `ROWS` and `photo()` in `bovenbalk.html`.

- The user sent Kinderfotos2.zip: fresh scans of Kind_01–42 (the former small ones now 400x400) and, for 32 of them, a
  restored copy `Kind_NNa` (3072x3072, sharper). None for 01, 02, 03, 07, 08, 09, 30, 31, 41 and 42.
- `maak-portretten.sh` takes the "a" copy when there is one; `PLAIN="32 14"` keeps the scan for the numbers listed.
  Before, a second file per number would have overwritten the first by glob order without a word.
- All 42 now pass the 260 px rule, so none are left out. The sheet is 6 columns by 7 rows (1200x1400, 180 KB); the page
  derives `ROWS` from the number of photos, and the `<image>` height and the photo grid's background size follow it.
  Before, both came from the square 6x6 sheet.
- The restoring added light dots to three photos: a halo of specks around 14's head, a glowing background behind 18,
  and big round "bokeh" dots beside 32's face. The user kept them (deployed as gembernodes#337), then sent
  `Kind_14b`, `Kind_18b` and `Kind_32b` (3_nieuwe_foto's.zip), restored again without the dots.
- So the script now takes the latest letter (b over a over the scan); `USE="32a 14"` picks another one per number
  (it replaced `PLAIN`). It reads one folder: the zips were copied together into one first.

# Where it lives online (2026-12-04)

- Until now the pages were copied into gembernodes (`apps/geneaducatie`), a pull request per change. They move to
  https://mock.gemberkoekje.nl/geneaducatie/, one site for all design mocks (gembernodes `docs/mock-site-plan.md`).
- To put a change online, from a gembernodes checkout: `scripts/deploy-mock.sh geneaducatie <this folder>`. It copies
  the web files only, so these notes and `maak-portretten.sh` stay off the site. Updates go online without asking the
  user first (the user's rule for mocks that are already online).
- geneaducatie.gemberkoekje.nl will redirect there (slice 2 of that plan). The new photos of 14, 18 and 32 went online
  with the move, not before (the user's choice).
- This folder is committed in projects so it isn't only on the cluster's volume.

# Mom's new texts, photos and header choice (2026-12-06)

To understand this, read `index.html` (the header bar's script is at the top of the `<script>`, taken from
`bovenbalk.html`), then `maak-plaatjes.sh`.

## What Mom sent (Website_tekstEnFotos.zip)
- `Website tekst.docx`: new texts for every page, written with "je" instead of "u", and in the first person ("ik").
- Her photo (`JacPas2.jpg`), the NGV owl (`NGV_Uil.jpg`, found by the NGV on a free site), the 3D logo, and seven
  cartoons Bas drew years ago (he is fine with them being used again), one per workshop level plus one for the theme
  workshops.
- The header: idea B "Speels" from `bovenbalk.html`, photos at 70% on its size slider, the bar from green to yellow
  (her gradient as sent, the logo "op het groen" with its yellow glow). "Gebruik de midden geel-groene kleuren voor de
  achtergrond."

## What changed
- The white header, the drawn puzzle piece and the bookshelf banner are gone; the bar from `bovenbalk.html` is the
  header (one bar, idea B only, photos at 70%, faces change every 6 s). The text-size and "Lees voor" buttons moved to
  the right of the breadcrumb strip, with a new "Foto's stilzetten" button beside them (WCAG 2.2.2; on from the start
  for "reduce motion", remembered as `geneaducatie-stil`).
- Colours: the NGV blue is gone. The page behind the cards is #86ce68, the middle of the bar (the middle swatch on
  `bovenbalk.html`); the cards are a pale yellow from her white-to-yellow gradient (#fcfbe6). Text and links are black
  (links with a green underline); buttons are yellow with a green edge, like the active menu item. No blue or orange left.
- Her texts are used word for word, except: a few paragraphs split in two, a full stop added at the end of Niveau 2,
  e-mail addresses and the NGV address made into links, and her "[Klik hier …]" lines made into buttons with her words.
  The subheadings on Home ("Workshops bij de NGV", "De naam en het logo"), Bestellen and Contact ("Aan de keukentafel")
  are mine, for scanning; the sidebars (Snel naar, "De nieuwe gids gratis", "Inschrijven") summarise her text.
- Home: "Even voorstellen" with her photo, the owl and the 3D logo beside their paragraphs. The tiles and the
  "Over GensDataPro" facts went.
- Bestellen: one price only, €20 from 1 January 2027, via WeTransfer; the €34,95 / €82,50 cards, the reorder callout,
  "Oefenen" and "per brief" went (a WeTransfer download needs internet anyway).
- Downloads: only the Basisgids and Achtergronden stay. Achtergronden is undecided: Mom has asked Marijn Pater whether
  it should stay. Minigids, Overstappen and Usb-stick went (also from Home's sidebar).
- New page Workshops (NGV, Bunnik, levels 1 to 6 and theme workshops), each level with its cartoon.
- Contact: "praktijkles" went from the page and the menu; the GensDataPro helpdesk and the kitchen table in Ede came in.
- FamilySearch: "u" became "je", nothing else.

## Decisions
- Cartoons and the 3D logo get see-through surroundings (`maak-plaatjes.sh`: flood fill from the corners), so they sit
  on the card colour instead of in white squares. White enclosed by a drawing (the juf's face) stays white.
- Cartoons have `alt=""`: they decorate the level texts and say nothing the text doesn't.
- The new images are in `img/`; the zip's originals are not committed (the owl alone is 1.7 MB).

## Gotchas
- On a phone, a long unbroken word (the NGV address, the e-mail address in the big Contact button) widened the page:
  a `1fr` grid column grows to its longest word. The page grid is `minmax(0, 1fr)` now, and links and buttons may break
  anywhere.

## Open
- Achtergronden: waiting for Marijn Pater.
- "Start mijn bestelling" is still not mocked (one option now: €20 via WeTransfer).
- No photo of the guide on Bestellen; the old placeholder showed a usb-stick and a print, which are gone.

# A new owl from the NGV (2026-12-06, evening)

To understand this, read the Workshops page in `index.html` and the `photo "$uil"` line in `maak-plaatjes.sh`.

## What changed
- The NGV contact found the first owl (`NGV_Uil.jpg`) old-fashioned and made a new one the same afternoon, which we may
  use too: a "GensDataPro Workshops 2027" banner (1376 × 768) with the owl on a pile of books. Mom sent it in a second
  mail; it is not in the zip, so `maak-plaatjes.sh` now takes it as a second argument.
- `img/ngv-uil.webp` is gone; `img/uil-2027.webp` replaces it, at its own size (it carries text, so no shrinking).
- Home: the banner sits where the old owl sat, beside "Workshops bij de NGV".
- Workshops: the banner is full width under the heading, with the intro below it. It names the page itself, so it reads
  as the page's title picture there.

## Decisions
- A new file name rather than overwriting `ngv-uil.webp`, so no browser shows the old owl from its cache.
- The alt text gives the banner's words ("GensDataPro Workshops 2027") and what is on it, since the picture carries text.
- The "2027" in the banner will need a new banner (or a crop) when the year turns; that is the NGV's picture to change.

# Order page, a woman's voice, and no cookies (2026-12-06, evening)

To understand this, read the `page-bestelling` section and the "Order form" and "Read aloud" parts of the script in
`index.html`.

## What changed
- "Start mijn bestelling" now opens `#bestelling`, a three-step order page: 1 Je gegevens (first name or initials, surname, e-mail
  twice, an optional remark, a summary of € 20 with no shipping), 2 Controleren, 3 Klaar (what happens next). The crumb
  reads Home › Bestellen › Je bestelling and the menu keeps Bestellen lit (`data-parent` on the page).
- The current site's form (looked at, not submitted) asks for address, postcode, place, country, phone and gender, and
  offers the usb-stick, stick + print, a reprint by sequence number, and pick-up in Ede. With only a WeTransfer PDF left,
  all of that went: a name and an e-mail address are enough.
- "Lees voor" picks a Dutch woman's voice when the device has one (Edge: Colette or Fenna; Chrome: Google Nederlands;
  Apple: Claire), else any Dutch voice that isn't a known man's, else Flemish, else whatever there is.
- Footer: "Deze website heeft geen cookies, koekjes delen we uit in de workshop." (Mom's words.)

## Decisions
- How to pay is left to Mom's e-mail after the order ("Je krijgt van mij een e-mail met hoe je de € 20 betaalt"), so the
  mock doesn't promise iDEAL or a bank account she hasn't chosen.
- The e-mail address is asked twice: a typo means the WeTransfer link never arrives.
- Errors are listed at the top (focused, each a link to its field) and next to the field, in plain Dutch.
- Coming back to the order page after step 3 starts a new, empty order. Nothing is stored or sent (said on the page).

## Gotchas
- `.steps` was already the FamilySearch how-to list (numbered circles via `::before`); the order stepper is
  `.order-steps`.
- A browser can only use the voices of the device. Windows without Edge's online voices has only "Microsoft Frank", a
  man, so there it stays a man's voice. No browser voice has a Rotterdam (or any regional) accent.
- `.check > div { display: grid }` beats the `hidden` attribute; `[hidden]` needs its own rule.

## Open
- How Mom wants to be paid (Tikkie/iDEAL link, bank transfer) and whether the site should say so on step 3.
- A Rotterdam accent from 1948 can only come from recordings (Mom reading the pages herself), not from the browser.
- The name field is "Voornaam of voorletters" and says nothing about the password: the password is not necessarily
  the buyer's first name (the user, same evening).

## Voice fix: no more broken English in Brave (2026-12-06, late)
- In Brave the voice was English reading Dutch. Brave hands out its voices a moment after the page asks; at the click
  there were none, so no Dutch voice was set and the browser fell back to its default (English) voice.
- "Lees voor" now waits (up to 1.5 s) for the voices, then picks the Dutch one. If the browser has no Dutch voice at all
  it says so ("In Google Chrome of Microsoft Edge werkt voorlezen wel") instead of reading in a foreign voice.
