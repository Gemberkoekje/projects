<?php
require __DIR__ . '/inc/app.php';
page_start('downloads', 'Downloads');
?>
<section class="page" id="page-downloads">
  <article class="content">
    <h1 tabindex="-1">Gratis downloads</h1>
    <p class="lead">Deze boekjes kun je gratis downloaden.</p>
    <div class="callout">
      <p><strong>Zo werkt het:</strong> klik op de knop <em>Download</em>. Het boekje opent op je scherm, of komt in de map <em>Downloads</em> op je computer.</p>
    </div>

    <ul class="downloads wide">
      <li>
        <div>
          <h3>Basisgids GensDataPro 3 <span class="file-type">PDF</span></h3>
          <p>Hoofdstuk 1 tot en met 3 van de gids: aanschaffen, installeren en registreren, een bestand starten en de eerste personen invoeren. Onmisbaar als je net begint.</p>
        </div>
        <a class="btn" href="https://geneaducatie.nl/download/BasisgidsGDP3.pdf">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M4 17v3h16v-3"/></svg>
          Download
        </a>
      </li>
      <li>
        <div>
          <h3>Achtergronden voor cirkeldiagrammen <span class="file-type">PDF</span></h3>
          <p>20 foto's van een jonge fotograaf, om te gebruiken als achtergrond voor je waaier, cirkel of geneagram.</p>
        </div>
        <a class="btn" href="https://geneaducatie.nl/download/AchtergrondenGensDataPro.pdf">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M4 17v3h16v-3"/></svg>
          Download
        </a>
      </li>
    </ul>
  </article>

  <aside class="side">
    <div class="side-box">
      <h2>De volledige gids</h2>
      <p>Alle 40 hoofdstukken, bijna 500 pagina's.</p>
      <a class="btn secondary" href="bestellen.php">Naar bestellen</a>
    </div>
    <div class="side-box geel">
      <h2>Lukt downloaden niet?</h2>
      <p>Mail naar <a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a>. Ik help je graag.</p>
    </div>
  </aside>
</section>
<?php page_end(); ?>
