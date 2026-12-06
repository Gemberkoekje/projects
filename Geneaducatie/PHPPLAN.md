# Geneaducatie.nl in PHP — plan (2026-12-06)

To understand this, read `mock/NOTES.md` (the design and Mom's choices) and `mock/index.html` (the mock this turns
into a real site).

## Decisions (the user, 2026-12-06)
- Orders go to **mail + a log file** on the host.
- Payment: **Mom mails a payment link** after the order (as in the mock); the confirmation mail says so, no IBAN.
- "Lees voor" **keeps the browser voices** (Dutch woman where the device has one, else a man's voice).
- Upload by **FTP**; the user has access. A local copy of the account lives at `F:\Websites\geneaducatie.nl`.
- Downloads: keep linking to the existing `/download/*.pdf` (steady addresses).
- Order log: AVG-minimal. It is only a safety net for a lost mail, so entries older than **3 months** are removed
  automatically (each new order prunes the file). Mom's own mails/invoices are her sales administration, not the log.
- Privacy and Disclaimer: standard texts for a one-woman business (written in P1, for Mom to read).

## The host (found 2026-12-06)
- **bHosted** (cPanel with CloudLinux, LiteSpeed). Account folders: `public_html` (the site), `logs`, `stats`,
  `public_ftp`. Files outside `public_html` are not reachable from the web: the order log goes there
  (e.g. `~/geneaducatie-data/`), with a `.htaccess`-closed folder inside `public_html` as fallback.
- **PHP 7.0.33** (2016, unsupported since 2019). **Decided: the user switches the account to PHP 8** (cPanel,
  "Select PHP Version": the newest 8.x offered, at least 8.2), before /nieuw/ goes up, so the test runs on the same
  PHP as the real site. The new code targets PHP 8.2 (what XAMPP runs here).
  - The old site keeps working on 8 if, in the same screen's Options, **`short_open_tag` stays On**: `bestel.php`,
    `contact.php` and `verstuurContact.php` use `<?` tags (On now on 7.0; a fresh 8.x may start with it Off, and then
    the old order form breaks). Nothing else in the old forms is removed in PHP 8 (checked: no `mysql_*`, `each()`,
    `create_function`, `ereg`).
  - After switching: open the old Bestellen form once and check it still answers "Volgende stap" (no need to send).
- Mail: PHP `mail()` through the host's sendmail (envelope sender `jhofland@geneaducatie.nl`), exactly what the old
  `bestel.php` uses (From `bestellen@geneaducatie.nl`). DNS: SPF includes bHosted (good), DMARC `p=none`, no DKIM
  key found under `default._domainkey`. Mail to Gmail may land in spam without DKIM; cPanel's "Email Deliverability"
  can switch DKIM on. The test orders in P3 will show it.
- `public_html/nieuw/` already exists: a 2021 copy of the old Angular site, publicly reachable. The new upload
  replaces it.

## Found in the old site (to clean up)
- The old `bestel.php` puts whatever is typed into an HTML mail without escaping, and sends it to the e-mail field as
  typed, which may hold several addresses. Anyone can make the server mail any text to any address from
  `bestellen@geneaducatie.nl`: a spam relay. `verstuurContact.php` and `voorinschrijving.php` likely work the same.
  Remove the old forms at the move (P4) at the latest; sooner is better.
- `phpinfo.php` is public in `/` and `/nieuw/` (shows the server's whole setup): delete both.
- `localhost.sql` (a database dump with personal data) is in the local copy's `public_html`, but returns 404 online.
  Keep it that way: never upload it.
- The new code escapes everything it puts into a page or mail, accepts exactly one address, and builds the mail
  headers itself (no user text in headers).

## Goal
Turn the approved mock into a real PHP site that can be uploaded as one folder to **geneaducatie.nl/nieuw/**, tested
there (above all: orders arrive), and then moved to the root of geneaducatie.nl without changes.

## What we know about the current site
- An AngularJS 1.4 page (2015) with hash links (`#/boeken`, `#/contact`). Its forms post JSON to PHP scripts on the same
  host: `bestel.php` (order, in two rounds: check, then send), `verstuurContact.php`, `actie.php`,
  `voorinschrijving.php`. So the host runs PHP and can send mail; the PHP source itself isn't visible from outside.
- The free downloads live at `/download/*.pdf` (BasisgidsGDP3.pdf, AchtergrondenGensDataPro.pdf).
- It loads Google Maps and scripts from rawgithub.com (dead service). The new site loads nothing from elsewhere: no
  cookies, no trackers (the footer promises "geen cookies").

## Shape of the new site
- **Plain PHP, no framework, no database, no Composer.** Every file is uploaded as is; nothing to install on the host.
- **One file per page**: `index.php`, `bestellen.php`, `bestelling.php`, `downloads.php`, `workshops.php`,
  `familysearch.php`, `contact.php`, sharing `inc/header.php` and `inc/footer.php`. Real addresses instead of `#...`,
  so links, bookmarks, search engines and the back button all just work, and the pages work without JavaScript.
- **Only relative links** (`bestellen.php`, `img/logo.webp`). That is what makes "upload to /nieuw/, later move to /"
  a plain copy, with no setting to change.
- The design, the header bar with the faces, text size, "Foto's stilzetten" and "Lees voor" come over from the mock
  unchanged (CSS and JS split into `css/site.css` and `js/site.js`).
- `inc/config.php` holds what differs per host (Mom's address, mail settings). It is **not** in Git; a
  `config.example.php` is. On /nieuw/ it also sets `TEST = true`.

## The order flow (the part that must be right)
1. `bestelling.php` shows the form (step 1). It posts to itself, so it works without JavaScript; the JavaScript only
   adds the friendly checks before sending.
2. The server checks the fields again (never trust the browser) and shows step 2, "Klopt alles?", with the details in
   hidden fields.
3. "Bestelling versturen" posts again. The server:
   - gives the order a number (2027-001, 2027-002, … from a counter file, locked while writing),
   - **writes the order to a log file first** (outside the web folder, or in a folder closed with `.htaccess`), so
     no order is lost when mail fails,
   - mails Mom the order (reply-to = the buyer, so she can just answer),
   - mails the buyer a confirmation with the order number and what happens next,
   - redirects to `bedankt.php` (so reloading doesn't order twice).
4. If the mail to Mom fails, the buyer still sees a thank-you, and the order is in the log; a failure line goes into
   an error log.

**Spam without cookies.** A CAPTCHA (Google) or a PHP session would put a cookie on the visitor. Instead:
- a hidden "honeypot" field that people never see and bots fill in,
- a signed time stamp (HMAC with a secret in config): sending faster than ~4 seconds after opening the form, or with an
  old/forged stamp, is refused,
- at most a few orders per IP address per hour (counted in a small file).

**On /nieuw/ (TEST = true):** a yellow "testversie" bar, `noindex` so search engines skip it, and every mail gets
"[TEST]" in the subject.

## Phases
- **P0 – answers and a host check.** Done: see "The host" above.
- **P1 – pages in PHP.** The mock split into page files with shared header/footer; relative links; old hash links
  (`#/boeken` → `bestellen.php`) caught by a few lines of JS on `index.php`.
- **P2 – orders.** The flow above, both mails, log, spam guard, error pages.
- **P3 – test locally, then on /nieuw/.** Locally with PHP 8.2 (XAMPP is on this machine) and a fake mail server that
  catches the mails, so I can see them without sending. Then one zip; you upload it to /nieuw/; you and Mom place a
  few test orders and check the mails.
- **P4 – move to the root.** Copy /nieuw/ to /, set TEST = false, keep `/download/` where it is, keep the old
  `bestel.php` etc. for a few weeks and then remove the old site.

## Read-aloud voice (decided: browser voices)
A website cannot install a voice on the visitor's computer; the browser only has the device's own voices (Firefox on
Windows: only "Frank", a man). Options:
- **Leave it** (now): a Dutch woman where the device has one, else Frank.
- **Ready-made sound files**: each page read once by a good Dutch woman's voice (a neural voice such as Microsoft's
  Fenna or Colette), saved as an MP3 next to the page; "Lees voor" plays that. Same voice in every browser, nothing to
  install. Has to be redone when a text changes (a script can do that, but it needs an account with such a service).
- **Mom reads the pages herself** into MP3s: her own voice (and accent). Same "redo when a text changes".
- (A voice model that runs in the browser exists, but downloads tens of megabytes per visitor: too heavy here.)

## Still open
- DKIM on in cPanel's Email Deliverability, if test mails land in spam.
