<?php
/*
 * Shared by every page: the settings, a few helpers, and the page frame (header, menu, crumbs, footer).
 * A page file is:
 *     <?php require __DIR__ . '/inc/app.php'; page_start('downloads', 'Downloads'); ?>
 *     ...the page's own <section class="page">...</section>...
 *     <?php page_end(); ?>
 * All links are relative (bestellen.php, img/...), so the folder works the same in /nieuw/ and in the root.
 */

declare(strict_types=1);

const SITE_PAGES = [
    // id => [file, menu label]; the order is the menu's
    'home' => ['index.php', 'Home'],
    'bestellen' => ['bestellen.php', 'Bestellen'],
    'downloads' => ['downloads.php', 'Downloads'],
    'workshops' => ['workshops.php', 'Workshops'],
    'familysearch' => ['familysearch.php', 'FamilySearch'],
    'contact' => ['contact.php', 'Contact'],
];

/** The settings from inc/config.php (not in Git; see config.example.php). Stops with a clear message without one. */
function config(): array
{
    static $config = null;
    if ($config === null) {
        $file = __DIR__ . '/config.php';
        if (!is_file($file)) {
            fail('inc/config.php ontbreekt. Kopieer inc/config.example.php naar inc/config.php en vul hem in.');
        }
        $config = require $file;
        foreach (['order_to', 'from', 'reply_to', 'secret'] as $key) {
            if (empty($config[$key])) {
                fail("inc/config.php: '$key' is niet ingevuld.");
            }
        }
        if (strlen($config['secret']) < 32) {
            fail("inc/config.php: 'secret' moet minstens 32 tekens lang zijn.");
        }
    }
    return $config;
}

/** A setup mistake: a plain error page for whoever installs the site, and a line in the server's error log. */
function fail(string $message): never
{
    error_log('geneaducatie: ' . $message);
    http_response_code(500);
    header('Content-Type: text/plain; charset=utf-8');
    echo "De website is nog niet goed ingesteld.\n\n" . $message . "\n";
    exit;
}

/** Text for in HTML: everything a visitor typed goes through here before it is shown. */
function h(string $text): string
{
    return htmlspecialchars($text, ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');
}

/** True on the test copy (/nieuw/): a "testversie" bar, no search engines, [TEST] in the mail subjects. */
function is_test(): bool
{
    return !empty(config()['test']);
}

/**
 * Starts a page: <head>, header bar, menu, crumbs and the opening of <main>.
 * $parent is the id of the page this one sits under (the order page sits under Bestellen).
 */
function page_start(string $id, string $title, string $parent = ''): void
{
    $menuId = $parent !== '' ? $parent : $id;
    header('Content-Type: text/html; charset=utf-8');
    header('X-Content-Type-Options: nosniff');
    header('Referrer-Policy: same-origin');
    $isHome = $id === 'home';
    ?>
<!DOCTYPE html>
<html lang="nl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<?php if (is_test()): ?>
<meta name="robots" content="noindex, nofollow">
<?php endif; ?>
<title><?= h($isHome ? 'Geneaducatie – Genealogie en computereducatie' : $title . ' – Geneaducatie') ?></title>
<meta name="description" content="Gidsen en Workshops voor het genealogieprogramma GensDataPro, door Jacqueline Hofland-Poot.">
<link rel="icon" href="logo.webp" type="image/webp">
<link rel="stylesheet" href="css/site.css">
</head>
<body>
<a class="skip" href="#inhoud">Direct naar de inhoud</a>
<?php if (is_test()): ?>
<div class="test-label">Testversie van de nieuwe website – bestellingen hier zijn proefbestellingen</div>
<?php endif; ?>

<header class="site-header">
  <div class="bar" id="bar">
    <a class="brand" href="index.php" aria-label="Geneaducatie.nl, naar de startpagina">
      <img class="logo" src="logo.webp" width="360" height="329" alt="">
      <span>
        <span class="brand-name">Geneaducatie.nl</span>
        <span class="brand-tag">Genealogie en computereducatie</span>
      </span>
    </a>
    <div class="art"></div>
  </div>
  <nav class="menu" aria-label="Hoofdmenu">
    <ul>
<?php foreach (SITE_PAGES as $pageId => [$file, $label]): ?>
      <li><a href="<?= $file ?>"<?= $pageId === $menuId ? ' aria-current="page"' : '' ?>><?= h($label) ?></a></li>
<?php endforeach; ?>
    </ul>
  </nav>
</header>

<div class="crumbs">
  <div class="wrap">
    <div class="trail">
      <span>Je bent hier:</span>
<?php if ($isHome): ?>
      <span>Home</span>
<?php else: ?>
      <a href="index.php">Home</a>
<?php if ($parent !== '' && isset(SITE_PAGES[$parent])): ?>
      <span class="sep" aria-hidden="true">›</span>
      <a href="<?= SITE_PAGES[$parent][0] ?>"><?= h(SITE_PAGES[$parent][1]) ?></a>
<?php endif; ?>
      <span class="sep" aria-hidden="true">›</span>
      <span><?= h($title) ?></span>
<?php endif; ?>
    </div>
    <div class="tools" role="group" aria-label="Tekstgrootte, voorlezen en foto's">
      <span class="tools-label">Tekstgrootte:</span>
      <button class="tool-btn" type="button" data-size="1" aria-pressed="true" aria-label="Normale letters">A</button>
      <button class="tool-btn" type="button" data-size="2" aria-pressed="false" aria-label="Grotere letters">A+</button>
      <button class="tool-btn" type="button" data-size="3" aria-pressed="false" aria-label="Grootste letters">A++</button>
      <button class="tool-btn icon gap" id="readAloud" type="button" hidden>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M11 5 6 9H2v6h4l5 4z"/><path d="M15.5 8.5a5 5 0 0 1 0 7"/><path d="M19 5a10 10 0 0 1 0 14"/></svg>
        <span>Lees voor</span>
      </button>
      <button class="tool-btn icon" id="photoPause" type="button" aria-pressed="false">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M9 6v12M15 6v12"/></svg>
        <span>Foto's stilzetten</span>
      </button>
    </div>
  </div>
</div>

<main id="inhoud" class="stage" tabindex="-1">
  <div class="wrap">
<?php
}

/** Ends a page: closes <main>, the footer, the script. */
function page_end(): void
{
    ?>
  </div>
</main>

<footer class="site-footer">
  <div class="wrap">
    <div class="footer-cols">
      <div>
        <h2>Geneaducatie</h2>
        <address>Binnenhof 50<br>6715 DP Ede</address>
      </div>
      <div>
        <h2>Contact</h2>
        <p><a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a></p>
      </div>
      <div>
        <h2>Op deze website</h2>
        <ul>
          <li><a href="bestellen.php">Bestellen</a></li>
          <li><a href="downloads.php">Downloads</a></li>
          <li><a href="workshops.php">Workshops</a></li>
          <li><a href="familysearch.php">FamilySearch</a></li>
          <li><a href="contact.php">Contact</a></li>
        </ul>
      </div>
    </div>
    <p class="no-cookies">Deze website heeft geen cookies, koekjes delen we uit in de workshop.</p>
    <div class="footer-bottom">© Geneaducatie · <a href="privacy.php">Privacy</a> · <a href="disclaimer.php">Disclaimer</a></div>
  </div>
</footer>

<button class="to-top" id="toTop" type="button">↑ Naar boven</button>
<script src="js/site.js"></script>
</body>
</html>
<?php
}
