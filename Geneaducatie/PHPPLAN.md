# Geneaducatie.nl in PHP — plan (2026-12-06)

To understand this, read `mock/NOTES.md` (the design and Mom's choices) and `mock/index.html` (the mock this turns
into a real site).

## Decisions (the user, 2026-12-06)
- Orders go to **mail + a log file** on the host.
- Payment: **Mom mails a payment link** after the order (as in the mock); the confirmation mail says so, no IBAN.
- "Lees voor" **keeps the browser voices** (Dutch woman where the device has one, else a man's voice).
- Upload by **FTP**; the user has access.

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
- **P0 – answers and a host check.** The questions below, plus one small `check.php` uploaded to /nieuw/ that shows
  the PHP version and whether `mail()` works (deleted right after).
- **P1 – pages in PHP.** Done 2026-12-06 (`site/`, see `site/NOTES.md`). The mock split into page files with shared header/footer; relative links; old hash links
  (`#/boeken` → `bestellen.php`) caught by a few lines of JS on `index.php`.
- **P2 – orders.** Done 2026-12-06. The flow above, both mails, log, spam guard, error pages.
- **P3 – test locally, then on /nieuw/.** Locally done (22 checks pass). Live on https://geneaducatie.nl/nieuw/ since 2026-12-06: all pages fine on desktop and phone, no cookies, `inc/` 403, the old 2021 files gone; the confirmation of the user's test order reached the user's inbox (not spam). 2026-12-07: Mom confirmed both test orders (the user's and hers) reached bestellen@; her mail program keeps order mail on the server for at most 14 days. Her first round of feedback is in (phone field, privacy text, eettafel); she is fine with the 90-day log. Locally with PHP 8.2 (XAMPP is on this machine) and a fake mail server that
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
- Who hosts geneaducatie.nl, and how do files get there (FTP, a control panel's file manager)? Can you see the
  current `bestel.php`? It may show which mail settings work on this host.
- Should the site link to the free PDFs at `/download/` (as now) or carry its own copies?
- Privacy: the order log holds names and e-mail addresses. How long should orders be kept (e.g. delete after a year)?
  The footer links "Privacy" and "Disclaimer" need texts.
