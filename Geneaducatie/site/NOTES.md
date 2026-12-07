# Geneaducatie.nl – the PHP site (P1–P3, 2026-12-06)

To understand this, start by reading `inc/app.php` (the page frame every page shares), then `bestelling.php` and
`inc/order.php` (the order flow). The plan and the host's facts are in `../PHPPLAN.md`; the design's history is in
`../mock/NOTES.md`.

## What it is
The approved mock turned into a real site: plain PHP 8, no database, no framework, nothing to install. One file per
page, all links relative, so the same folder works in `geneaducatie.nl/nieuw/` and in the root.

## File map
- `index.php`, `bestellen.php`, `downloads.php`, `workshops.php`, `familysearch.php`, `contact.php`: the pages, made
  from the mock's sections by a one-off script (only the frame and the links changed). FamilySearch now has the real
  addresses from the current site (the mock had placeholders).
- `bestelling.php`: ordering, steps 1 and 2, as real form posts. `bedankt.php`: step 3.
- `privacy.php`, `disclaimer.php`: standard texts for a one-woman business, **for Mom to read and approve**.
- `inc/app.php`: settings, `h()` (escaping), `page_start()` / `page_end()` (head, header bar, menu, crumbs, footer).
- `inc/order.php`: field checks, the signed time stamp, limits and double clicks, order numbers, the log, the mails.
- `inc/config.example.php`: the settings, explained. `inc/config.php` is not in Git (it holds the secret).
- `css/site.css`, `js/site.js`: from the mock. The JS adds the header faces, text size, reading aloud and the order
  form's checks; the site works without it.
- `maak-zip.sh [test|echt|update]`: builds `dist/geneaducatie-site-<mode>.zip`; test/echt with a fresh
  `inc/config.php` inside, update without one (to upload over a copy that is already online).
  `dist/` and `data/` are not in Git.

## Decisions
- **No cookies, so no session**: the order form carries a time stamp signed with the secret (HMAC). Sending sooner
  than 4 s after opening the form is refused ("Dat ging wel erg snel"); a forged or day-old stamp sends you back to
  check your details.
- **Spam guard**: a hidden field bots fill in (they get a fake thank-you, nothing is sent), at most 5 orders per
  internet address per hour and 40 in all. Addresses are stored as a keyed hash, never as such.
- **Double clicks and Back + Send** place one order: the stamp is remembered with its order number for a day, and a
  second send goes to the same thank-you page.
- **Order first into the log, then the mails.** The log (`bestellingen.log`, one JSON line per event) keeps 90 days.
  If Mom's mail fails the buyer still gets a thank-you (the order is in the log, and the server's error log says
  so); only if both the log and Mom's mail fail does the page ask the buyer to mail.
- **Plain-text mails** (UTF-8, quoted-printable), so nothing typed can become HTML or a link in a mail. Visitor text
  never goes into a mail header except the encoded subject; the e-mail field must be one valid address (no line
  breaks, commas or semicolons). Buyer's mail: reply goes to info@. Mom's mail: reply goes to the buyer.
- **Order numbers** are year-counter: 2026-001, 2026-002 … (`teller.json`).
- **Where the data lives**: in a cPanel `public_html` the site puts it next to `public_html`
  (`~/geneaducatie-data/`), out of reach of the web; locally in `site/data/`. Both get a deny-all `.htaccess`.
- **Only the order number travels in the address** (`bedankt.php?n=2026-001`), never a name or e-mail address.
- Old links (`geneaducatie.nl/#/boeken` etc.) are sent to the new pages by `js/site.js`.
- The test copy (`'test' => true`): a "Testversie" bar, `noindex`, `[TEST]` in every mail subject.

## Mom's first round on /nieuw/ (2026-12-07)
- Optional phone number on the order form (checked loosely: digits, spaces, `+ ( ) - .`; shown in step 2 and Mom's mail).
- E-mail hint reworded; "Keukentafel" → "Eettafel" on Contact.
- Privacy "Hoe lang bewaar ik ze?" in her words (7 years on a fixed pc for the tax office, password can be asked again),
  but NOT her "nothing in the cloud or at external companies": the mailboxes and the 90-day order list are at bHosted,
  and WeTransfer gets the e-mail address, so the text names both.

## Gotchas
- `.htaccess` is ignored by PHP's own test server, so the "no access to inc/ and *.md" rules can only be checked on
  the host (checklist below).
- The zip must be built with `/` in its paths: on Windows `RecursiveDirectoryIterator` gives `\`, which some
  unzippers turn into file names with backslashes.
- `mail()` can't be tried here (no mail server on this machine): `'mail_mode' => 'file'` writes each mail into
  `data/outbox/` instead, which is how the local test reads them. The real sending is first tried on /nieuw/.
- Test orders on /nieuw/ use up order numbers and land in the log: clear `~/geneaducatie-data/` at the move.

## Tested locally (PHP 8.2, headless Edge, 23 checks, all passing)
Every page on desktop and phone (no errors, nothing wider than the screen); ordering with and without JavaScript;
errors shown by the browser and by the server; "Iets veranderen" keeps the values; both mails' contents, reply
addresses and [TEST]; the log; send twice → one order; too fast, forged stamp, trap field, a second address smuggled
into the e-mail field, `<script>` typed as a name (shown as text), a bad phone number, the hourly limit; `#/boeken` → `bestellen.php`.
The script is in the session scratchpad (`php-test.js`), not in Git.

## Putting it on /nieuw/ (the user, by FTP)
1. `sh maak-zip.sh test` → `dist/geneaducatie-site-test.zip`.
2. Empty `public_html/nieuw/` on the host first: it still holds the 2021 copy of the old site, including a copy of
   the old `bestel.php` (the spam-relay form) and `phpinfo.php`.
3. Unzip and upload the contents into `public_html/nieuw/` (`inc/` included, with its `.htaccess` and `config.php`).
4. Check on the host:
   - https://geneaducatie.nl/nieuw/ shows the site with the "Testversie" bar;
   - https://geneaducatie.nl/nieuw/inc/config.php and …/inc/app.php give "Forbidden" (403), not a page;
   - place a test order with your own address: you get "[TEST] Je bestelling …", and bestellen@ gets
     "[TEST] Bestelling …". Look in the spam folder too (no DKIM on the domain yet);
   - on the host, `~/geneaducatie-data/` (next to `public_html`) now holds `bestellingen.log` and `teller.json`.

Later rounds: `sh maak-zip.sh update` and upload over `public_html/nieuw/`; the online `inc/config.php` (its secret)
stays as it is.

## Moving to the root (P4, later)
`sh maak-zip.sh echt`, upload to `public_html/` (the new `.htaccess` puts `index.php` first; remove the old `index.html`
anyway), keep `/download/`, delete the old `bestel.php`, `verstuurContact.php`, `contact.php`, `actie.php`,
`voorinschrijving.php`, `captcha.php`, `phpinfo.php`, empty `~/geneaducatie-data/` (test orders), then turn
`short_open_tag` Off.
