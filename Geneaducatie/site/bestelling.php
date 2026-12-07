<?php
/*
 * Ordering the guide, in three steps: 1 je gegevens (the form), 2 controleren, 3 bedankt.php.
 * Every step is a real form post, so it works without JavaScript; js/site.js only adds the checks before sending.
 * Sending: check again → spam guard → order number → log → mails → on to bedankt.php (so a reload doesn't order twice).
 */

declare(strict_types=1);
require __DIR__ . '/inc/app.php';
require __DIR__ . '/inc/order.php';

$fields = order_fields([]);
$errors = [];
$notice = '';
$step = 1;
$token = '';

if (($_SERVER['REQUEST_METHOD'] ?? 'GET') === 'POST') {
    $fields = order_fields($_POST);
    $token = is_string($_POST['token'] ?? null) ? $_POST['token'] : '';
    $action = is_string($_POST['actie'] ?? null) ? $_POST['actie'] : '';
    $honeypot = is_string($_POST['website'] ?? null) ? trim($_POST['website']) : '';
    $errors = order_errors($fields);
    $state = token_state($token);

    if ($honeypot !== '') {
        // A bot filled in the field people never see: pretend all went well, and do nothing.
        header('Location: bedankt.php', true, 303);
        exit;
    }
    if ($state === 'bad' || $state === 'old') {
        $notice = 'Het formulier stond te lang open. Kijk je gegevens even na en ga dan verder.';
        $token = form_token();
    } elseif ($action === 'wijzigen' || $errors) {
        $step = 1;
    } elseif ($action === 'controleren') {
        $step = 2;
    } elseif ($action === 'versturen') {
        if ($state === 'fast') {
            $notice = 'Dat ging wel erg snel. Kijk je gegevens even na en verstuur je bestelling opnieuw.';
            $step = 2;
            $token = form_token();
        } else {
            $gate = order_gate($token);
            if ($gate['state'] === 'again') {
                header('Location: bedankt.php?n=' . rawurlencode($gate['number']), true, 303);
                exit;
            }
            if ($gate['state'] === 'limit') {
                $notice = 'Er zijn het afgelopen uur al veel bestellingen verstuurd vanaf jouw internetverbinding. '
                    . 'Probeer het over een uur nog eens, of mail je bestelling naar info@geneaducatie.nl.';
                $step = 2;
            } else {
                $number = next_order_number();
                $gate = order_gate($token, $number);
                if ($gate['state'] === 'again') {
                    header('Location: bedankt.php?n=' . rawurlencode($gate['number']), true, 303);
                    exit;
                }
                $logged = log_order(['nummer' => $number, 'stap' => 'ontvangen'] + array_diff_key($fields, ['email2' => 1]));
                $buyer = mail_to_buyer($fields, $number);
                $mom = mail_to_mom($fields, $number, $buyer);
                log_order(['nummer' => $number, 'stap' => 'gemaild', 'mail_koper' => $buyer, 'mail_bestellen' => $mom]);
                if (!$mom) {
                    error_log("geneaducatie: bestelling $number kon niet naar " . config()['order_to'] . ' worden gemaild');
                }
                if (!$mom && !$logged) {
                    // Nothing reached Mom: say so plainly instead of thanking for an order she will never see.
                    $notice = 'Je bestelling kon helaas niet worden verstuurd. Mail je bestelling alsjeblieft naar '
                        . 'info@geneaducatie.nl, dan regel ik het zo.';
                    $step = 2;
                } else {
                    header('Location: bedankt.php?n=' . rawurlencode($number), true, 303);
                    exit;
                }
            }
        }
    }
} else {
    $token = form_token();
}

/** One field of step 1, with its error. */
function field(string $name, string $label, string $type, string $value, array $errors, string $hint = '', string $auto = ''): void
{
    $id = 'f' . ucfirst($name);
    $described = trim(($hint !== '' ? $id . 'Hint' : '') . (isset($errors[$name]) ? ' ' . $id . 'Error' : ''));
    ?>
          <div class="field">
            <label for="<?= $id ?>"><?= $label ?></label>
<?php if ($hint !== ''): ?>
            <p class="hint" id="<?= $id ?>Hint"><?= h($hint) ?></p>
<?php endif; ?>
<?php if (isset($errors[$name])): ?>
            <p class="field-error" id="<?= $id ?>Error"><?= h($errors[$name]) ?></p>
<?php endif; ?>
<?php if ($type === 'textarea'): ?>
            <textarea id="<?= $id ?>" name="<?= $name ?>" rows="3"<?= $described ? ' aria-describedby="' . $described . '"' : '' ?>><?= h($value) ?></textarea>
<?php else: ?>
            <input id="<?= $id ?>" name="<?= $name ?>" type="<?= $type ?>" value="<?= h($value) ?>"<?= $auto ? ' autocomplete="' . $auto . '"' : '' ?><?= $type === 'email' ? ' inputmode="email"' : '' ?><?= $described ? ' aria-describedby="' . $described . '"' : '' ?><?= isset($errors[$name]) ? ' aria-invalid="true"' : '' ?><?= $name === 'telefoon' ? '' : ' required' ?>>
<?php endif; ?>
          </div>
<?php
}

/** The order's details again, as hidden fields, so step 2 can send them on. */
function carried(array $fields, string $token): void
{
    foreach ($fields as $name => $value) {
        echo '          <input type="hidden" name="' . $name . '" value="' . h($value) . '">' . "\n";
    }
    echo '          <input type="hidden" name="token" value="' . h($token) . '">' . "\n";
}

page_start('bestelling', 'Je bestelling', 'bestellen');
?>
<section class="page" id="page-bestelling">
  <article class="content order">
    <h1 tabindex="-1">Gids bestellen</h1>
    <ol class="order-steps" aria-label="Stappen">
      <li<?= $step === 1 ? ' aria-current="step"' : ' class="done"' ?>><span class="num">1</span> Je gegevens</li>
      <li<?= $step === 2 ? ' aria-current="step"' : '' ?>><span class="num">2</span> Controleren</li>
      <li><span class="num">3</span> Klaar</li>
    </ol>

<?php if ($notice !== ''): ?>
    <div class="error-summary" role="alert" tabindex="-1">
      <p><?= h($notice) ?></p>
    </div>
<?php endif; ?>

<?php if ($step === 1): ?>
    <form class="step" id="orderForm" method="post" action="bestelling.php" novalidate>
      <h2 tabindex="-1">Stap 1: je gegevens</h2>
      <div class="error-summary" id="orderErrors" role="alert" tabindex="-1"<?= $errors ? '' : ' hidden' ?>>
        <h3>Er gaat nog iets mis</h3>
        <ul>
<?php foreach ($errors as $name => $message): ?>
          <li><a href="#f<?= ucfirst($name) ?>"><?= h($message) ?></a></li>
<?php endforeach; ?>
        </ul>
      </div>

<?php
field('voornaam', 'Voornaam of voorletters', 'text', $fields['voornaam'], $errors, '', 'given-name');
field('achternaam', 'Achternaam', 'text', $fields['achternaam'], $errors, '', 'family-name');
field('email', 'E-mailadres', 'email', $fields['email'], $errors, 'Op dit adres krijg je van mij de betaalgegevens, en daarna de link om de Gids te downloaden.', 'email');
field('email2', 'E-mailadres nog een keer', 'email', $fields['email2'], $errors, 'Zo weten we zeker dat er geen tikfout in zit.', 'email');
field('telefoon', 'Telefoonnummer <span class="optional">(hoeft niet)</span>', 'tel', $fields['telefoon'], $errors, 'Handig als ik je even wil bellen over je bestelling.', 'tel');
field('opmerking', 'Wil je nog iets kwijt? <span class="optional">(hoeft niet)</span>', 'textarea', $fields['opmerking'], $errors);
?>
      <div class="hp" aria-hidden="true">
        <label for="fWebsite">Laat dit veld leeg</label>
        <input id="fWebsite" name="website" type="text" tabindex="-1" autocomplete="off">
      </div>
      <input type="hidden" name="token" value="<?= h($token) ?>">

      <div class="order-sum">
        <h3>Je bestelt</h3>
        <table>
          <tr><td>Gids GensDataPro 3, als PDF via WeTransfer</td><td class="amount">€&nbsp;20,00</td></tr>
          <tr><td>Verzendkosten</td><td class="amount">geen</td></tr>
          <tr class="total"><td>Totaal</td><td class="amount">€&nbsp;20,00</td></tr>
        </table>
        <p>Zodra versie 3.2 af is, krijg je die er gratis bij.</p>
      </div>

      <div class="btn-row">
        <button class="btn big" type="submit" name="actie" value="controleren">Volgende stap&nbsp;→</button>
        <a class="btn secondary" href="bestellen.php">Terug</a>
      </div>
      <p class="small-note">Liever een usb-stick of een papieren versie? Mail naar <a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a>.</p>
    </form>
<?php else: ?>
    <form class="step" method="post" action="bestelling.php">
      <h2 tabindex="-1">Stap 2: klopt alles?</h2>
      <dl class="check">
        <div><dt>Naam</dt><dd><?= h($fields['voornaam'] . ' ' . $fields['achternaam']) ?></dd></div>
        <div><dt>E-mailadres</dt><dd><?= h($fields['email']) ?></dd></div>
<?php if ($fields['telefoon'] !== ''): ?>
        <div><dt>Telefoonnummer</dt><dd><?= h($fields['telefoon']) ?></dd></div>
<?php endif; ?>
<?php if ($fields['opmerking'] !== ''): ?>
        <div><dt>Je opmerking</dt><dd><?= h($fields['opmerking']) ?></dd></div>
<?php endif; ?>
        <div><dt>Je bestelt</dt><dd>Gids GensDataPro 3 als PDF, €&nbsp;20,00</dd></div>
      </dl>
<?php carried($fields, $token); ?>
      <p><button class="link-btn" type="submit" name="actie" value="wijzigen">Iets veranderen</button></p>
      <div class="btn-row">
        <button class="btn big" type="submit" name="actie" value="versturen">Bestelling versturen&nbsp;→</button>
      </div>
    </form>
<?php endif; ?>
  </article>

  <aside class="side">
    <div class="side-box geel">
      <h2>Zo werkt bestellen</h2>
      <ol class="side-steps">
        <li>Je vult je naam en e-mailadres in.</li>
        <li>Je krijgt een e-mail met hoe je betaalt.</li>
        <li>Na betaling krijg je de Gids via WeTransfer.</li>
      </ol>
    </div>
    <div class="side-box">
      <h2>Vragen?</h2>
      <p>Mail naar <a href="mailto:info@geneaducatie.nl">info@geneaducatie.nl</a></p>
    </div>
  </aside>
</section>
<?php page_end(); ?>
