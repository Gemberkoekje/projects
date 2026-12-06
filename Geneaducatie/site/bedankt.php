<?php
/* Step 3 of ordering. Only the order number travels in the address; name and e-mail address never do. */

declare(strict_types=1);
require __DIR__ . '/inc/app.php';

$number = is_string($_GET['n'] ?? null) && preg_match('/^\d{4}-\d{3,5}$/', $_GET['n']) ? $_GET['n'] : '';

page_start('bestelling', 'Bedankt', 'bestellen');
?>
<section class="page" id="page-bestelling">
  <article class="content order">
    <h1 tabindex="-1">Gids bestellen</h1>
    <ol class="order-steps" aria-label="Stappen">
      <li class="done"><span class="num">1</span> Je gegevens</li>
      <li class="done"><span class="num">2</span> Controleren</li>
      <li aria-current="step"><span class="num">3</span> Klaar</li>
    </ol>

    <h2>Bedankt voor je bestelling!</h2>
<?php if ($number !== ''): ?>
    <p class="lead">Je bestelling is bij mij binnen. Je bestelnummer is <strong><?= h($number) ?></strong>.</p>
<?php else: ?>
    <p class="lead">Je bestelling is bij mij binnen.</p>
<?php endif; ?>
    <h3>Hoe gaat het nu verder?</h3>
    <ol class="next-steps">
      <li>Je krijgt nu meteen een e-mail met je bestelling. Daarna krijg je van mij een e-mail met hoe je de €&nbsp;20 betaalt.</li>
      <li>Na je betaling stuur ik de Gids met WeTransfer. Je krijgt dan een e-mail met een link om de Gids te downloaden.</li>
      <li>Download de Gids meteen, want de link werkt maar een paar dagen. Je wachtwoord staat in de e-mail.</li>
    </ol>
    <div class="callout">
      <p>Geen e-mail gekregen? Kijk ook even bij de ongewenste e-mail (spam), of mail naar <a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a><?= $number !== '' ? ' en noem je bestelnummer' : '' ?>.</p>
    </div>
    <div class="btn-row"><a class="btn" href="index.php">Naar de startpagina</a></div>
  </article>

  <aside class="side">
    <div class="side-box">
      <h2>Vragen?</h2>
      <p>Mail naar <a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a></p>
    </div>
  </aside>
</section>
<?php page_end(); ?>
