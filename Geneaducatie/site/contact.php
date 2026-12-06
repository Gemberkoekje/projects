<?php
require __DIR__ . '/inc/app.php';
page_start('contact', 'Contact');
?>
<section class="page" id="page-contact">
  <article class="content">
    <h1 tabindex="-1">Contact</h1>
    <p class="lead">Als je vragen hebt mag je een mailtje sturen. Doe dit naar <a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a></p>
    <div class="btn-row">
      <a class="btn big" href="mailto:info@geneaducatie.nl">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="2"/><path d="m3 7 9 6 9-6"/></svg>
        Mail naar info@geneaducatie.nl
      </a>
    </div>

    <h2 id="contact-problemen">Problemen met GensDataPro</h2>
    <p>Voor technische problemen neem je contact op met de helpdesk van GensDataPro. Dat kan met de knop in het menu Help of via de mail: <a href="mailto:helpdesk@gensdatapro.nl">helpdesk@gensdatapro.nl</a>.</p>
    <p>Heb je vragen over de Gids of de werking stuur mij dan een e-mail.</p>

    <h2 id="contact-ede">Aan de keukentafel</h2>
    <p>Lukt het niet via e-mail, en je bent in staat om naar Ede te komen, dan help ik je aan mijn keukentafel.</p>
    <address class="address">Geneaducatie<br>Binnenhof 50<br>6715 DP Ede</address>
  </article>

  <aside class="side">
    <nav class="side-nav" aria-label="Snel naar">
      <h2>Snel naar</h2>
      <ul>
        <li><a href="bestellen.php">Gids bestellen</a></li>
        <li><a href="workshops.php">Workshops</a></li>
        <li><a href="downloads.php">Gratis downloads</a></li>
      </ul>
    </nav>
  </aside>
</section>
<?php page_end(); ?>
