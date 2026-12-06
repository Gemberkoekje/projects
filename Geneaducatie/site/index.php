<?php
require __DIR__ . '/inc/app.php';
page_start('home', 'Home');
?>
<section class="page" id="page-home">
  <article class="content">
    <h1 tabindex="-1">Even voorstellen</h1>
    <div class="media">
      <img class="photo" src="img/jacqueline.webp" width="480" height="617" alt="Jacqueline Hofland-Poot">
      <div>
        <p>Mijn naam is Jacqueline Hofland-Poot en ik help mensen al 30 jaar met het gebruik van hun computer. Eerst was dat Windows, Word en Excel maar de afgelopen 20 jaar is dat het genealogieprogramma GensDataPro. Het begon met lezingen en korte cursussen, in 2009 kwam er een Gids over Uitvoer die heel snel werd opgevolgd door nog drie gidsen. Die waren gericht op versie 2.7 tot 2.9 maar in 2020 kwam versie 3.0. Eind 2021 had ik hiervoor een digitale handleiding klaar met de naam: Gids GensDataPro 3. Op veler verzoek is hier ook een papieren versie van gemaakt.</p>
        <p>Inmiddels ben ik begonnen met het herschrijven van de gehele gids en wie nu bestelt, krijgt de garantie dat je de nieuwe gids gratis verkrijgt.</p>
        <div class="btn-row"><a class="btn" href="bestellen.php">Klik hier voor meer informatie en bestellen van de gids&nbsp;→</a></div>
      </div>
    </div>

    <h2>Workshops bij de NGV</h2>
    <div class="media wide-pic">
      <img class="photo" src="img/uil-2027.webp" width="1376" height="768" alt="GensDataPro Workshops 2027: een uil met een bril op een stapel boeken, tussen koffie, limonade en een tablet met GensDataPro">
      <div>
        <p>Vanaf 2025 ben ik betrokken bij de NGV academie. In 2025 en 2026 zijn er Workshops voor GensDataPro ontwikkeld. Op dit moment zijn er 6 niveaus die je kunt volgen op zaterdagen in Bunnik. Het zijn intensieve lessen waarbij je zelf met het onderwerp aan de slag gaat.</p>
        <div class="btn-row"><a class="btn" href="workshops.php">Klik hier voor meer informatie over de Workshops&nbsp;→</a></div>
      </div>
    </div>

    <h2>De naam en het logo</h2>
    <div class="media">
      <img class="cutout" src="img/logo-3d.webp" width="399" height="366" alt="Het logo van Geneaducatie: gele puzzelstukjes op een groene cirkel">
      <div>
        <p>De naam Geneaducatie is opgebouwd uit twee woorden: genealogie en computereducatie. Wanneer je werkt met GensDataPro dan heb je een computer nodig. Wil je iets kopiëren of opzoeken dan heb je Windows nodig. Bij een uitvoer van een genealogie of parenteel krijg je te maken met Word. En sommige lijstjes zijn uit te voeren naar Excel.</p>
        <p>De puzzelstukjes in het logo staan voor de eindeloze puzzel die een stamboom is. Je hebt geen randstukjes en de puzzel is nooit af. Elk stukje begint met een naam en een paar gegevens maar het stukje krijgt pas kleur als je foto’s en aktes gaat toevoegen. Met het vastleggen van verhalen en opmerkelijke feiten gaat het stukje glanzen.</p>
        <p>De website Family Search kan je mogelijk helpen aan aktes. Om je een beetje te helpen heb ik een pagina met linken naar de diverse provincies in Nederland en België gemaakt.</p>
        <div class="btn-row"><a class="btn" href="familysearch.php">Klik hier voor Family Search&nbsp;→</a></div>
      </div>
    </div>

    <div class="sign-off">
      <p>Heb je hulp of informatie nodig mail dan naar: <a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a></p>
      <p class="signature">Jacqueline Hofland-Poot</p>
    </div>
  </article>

  <aside class="side" aria-label="Snel naar">
    <nav class="side-nav" aria-label="Snel naar">
      <h2>Snel naar</h2>
      <ul>
        <li><a href="bestellen.php">Gids bestellen</a></li>
        <li><a href="workshops.php">Workshops</a></li>
        <li><a href="downloads.php">Gratis basisgids</a></li>
        <li><a href="familysearch.php">Links naar FamilySearch</a></li>
        <li><a href="contact.php">Contact</a></li>
      </ul>
    </nav>
    <div class="side-box geel">
      <h2>De nieuwe gids gratis</h2>
      <p>Wie nu bestelt, krijgt de nieuwe gids gratis zodra die af is.</p>
      <a class="btn secondary" href="bestellen.php">Naar bestellen</a>
    </div>
    <div class="side-box">
      <h2>Eerst proberen?</h2>
      <p>De eerste drie hoofdstukken van de gids zijn gratis.</p>
      <a class="btn secondary" href="https://geneaducatie.nl/download/BasisgidsGDP3.pdf">Download (PDF)</a>
    </div>
  </aside>
</section>
<?php page_end(); ?>
