<?php
/*
 * The order: checking what was filled in, the spam guard, order numbers, the log and the two mails.
 * Used by bestelling.php. Nothing here sets a cookie: the form carries its own signed time stamp instead of a session.
 */

declare(strict_types=1);

const ORDER_MIN_SECONDS = 4;          // a person needs longer than this from opening the form to sending it
const ORDER_MAX_AGE = 86400;          // a form left open longer than a day must be checked again
const ORDER_PER_IP_PER_HOUR = 5;
const ORDER_ALL_PER_HOUR = 40;
const ORDER_LOG_DAYS = 90;            // the log is only a safety net for a lost mail (AVG: keep as little as needed)
const ORDER_PRICE = '€ 20,00';

/** The fields from the form, trimmed and cut to a sane length. */
function order_fields(array $in): array
{
    $line = function (string $key, int $max) use ($in): string {
        $value = is_string($in[$key] ?? null) ? $in[$key] : '';
        $value = preg_replace('/[\x00-\x1F\x7F]+/u', ' ', $value) ?? '';     // one line: no line breaks or control codes
        return mb_substr(trim($value), 0, $max);
    };
    $remark = is_string($in['opmerking'] ?? null) ? $in['opmerking'] : '';
    $remark = preg_replace('/[\x00-\x09\x0B-\x1F\x7F]+/u', ' ', str_replace("\r\n", "\n", $remark)) ?? '';
    return [
        'voornaam' => $line('voornaam', 80),
        'achternaam' => $line('achternaam', 120),
        'email' => $line('email', 254),
        'email2' => $line('email2', 254),
        'telefoon' => $line('telefoon', 30),
        'opmerking' => mb_substr(trim($remark), 0, 2000),
    ];
}

/** What is wrong, per field, in the words the page shows. Empty when all is well. */
function order_errors(array $f): array
{
    $errors = [];
    if ($f['voornaam'] === '') {
        $errors['voornaam'] = 'Vul je voornaam of voorletters in.';
    }
    if ($f['achternaam'] === '') {
        $errors['achternaam'] = 'Vul je achternaam in.';
    }
    if ($f['email'] === '') {
        $errors['email'] = 'Vul je e-mailadres in.';
    } elseif (filter_var($f['email'], FILTER_VALIDATE_EMAIL) === false) {
        $errors['email'] = 'Dit e-mailadres klopt niet. Het ziet eruit als naam@voorbeeld.nl.';
    }
    if ($f['email2'] === '') {
        $errors['email2'] = 'Vul je e-mailadres nog een keer in.';
    } elseif (mb_strtolower($f['email2']) !== mb_strtolower($f['email'])) {
        $errors['email2'] = 'De twee e-mailadressen zijn niet hetzelfde.';
    }
    if ($f['telefoon'] !== '' && !preg_match('/^\+?[0-9 ()\-.]{6,25}$/', $f['telefoon'])) {
        $errors['telefoon'] = 'Dit telefoonnummer klopt niet. Gebruik alleen cijfers, bijvoorbeeld 0318 123456.';
    }
    return $errors;
}

/* ---------- The signed time stamp (instead of a session cookie) ---------- */

function form_token(): string
{
    $time = (string)time();
    return $time . '.' . hash_hmac('sha256', 'bestelling|' . $time, config()['secret']);
}

/** 'ok', 'fast' (sent too quickly: a bot), 'old' (open too long) or 'bad' (missing or forged). */
function token_state(string $token): string
{
    if (!preg_match('/^(\d{9,11})\.([0-9a-f]{64})$/', $token, $m)) {
        return 'bad';
    }
    if (!hash_equals(hash_hmac('sha256', 'bestelling|' . $m[1], config()['secret']), $m[2])) {
        return 'bad';
    }
    $age = time() - (int)$m[1];
    if ($age < ORDER_MIN_SECONDS) {
        return 'fast';
    }
    return $age > ORDER_MAX_AGE ? 'old' : 'ok';
}

/* ---------- Where the log and counters live ---------- */

/**
 * Outside the web folder when the site is in a cPanel public_html (…/public_html/nieuw → …/geneaducatie-data),
 * so no address can reach it; else (local testing) the site's own data/ folder, closed by its .htaccess.
 */
function data_dir(): string
{
    static $dir = null;
    if ($dir !== null) {
        return $dir;
    }
    $dir = config()['data_dir'] ?? '';
    if ($dir === '') {
        $site = str_replace('\\', '/', dirname(__DIR__));
        $at = strpos($site . '/', '/public_html/');
        $dir = $at !== false ? substr($site, 0, $at) . '/geneaducatie-data' : $site . '/data';
    }
    if (!is_dir($dir) && !@mkdir($dir, 0700, true) && !is_dir($dir)) {
        fail("De map voor bestellingen kan niet worden gemaakt: $dir");
    }
    $guard = $dir . '/.htaccess';
    if (!is_file($guard)) {
        @file_put_contents($guard, "Require all denied\nDeny from all\n");
    }
    return $dir;
}

/**
 * Runs $change on the decoded contents of a small JSON file, under a lock, and writes the result back.
 * Returns what $change returns.
 */
function with_json_file(string $name, callable $change): mixed
{
    $handle = fopen(data_dir() . '/' . $name, 'c+');
    if ($handle === false) {
        fail("Kan $name niet openen.");
    }
    try {
        flock($handle, LOCK_EX);
        $raw = stream_get_contents($handle);
        $data = $raw ? json_decode($raw, true) : [];
        if (!is_array($data)) {
            $data = [];
        }
        $result = $change($data);
        ftruncate($handle, 0);
        rewind($handle);
        fwrite($handle, json_encode($data, JSON_UNESCAPED_UNICODE | JSON_PRETTY_PRINT));
        fflush($handle);
        return $result;
    } finally {
        flock($handle, LOCK_UN);
        fclose($handle);
    }
}

/* ---------- Limits and double clicks ---------- */

/**
 * Checks the hourly limits and whether this form was sent before. Returns ['state' => 'ok'|'limit'|'again', 'number' => …]:
 * 'again' gives the number of the order that this same form already placed (a double click, or Back + Send).
 * On 'ok' the sending is counted and the token marked as used for $number.
 */
function order_gate(string $token, string $number = ''): array
{
    $ip = hash_hmac('sha256', $_SERVER['REMOTE_ADDR'] ?? '', config()['secret']);     // never the address itself
    $tokenKey = hash('sha256', $token);
    return with_json_file('poort.json', function (array &$d) use ($ip, $tokenKey, $number): array {
        $now = time();
        $d['sent'] = array_values(array_filter($d['sent'] ?? [], fn($s) => $s['t'] > $now - 3600));
        $d['used'] = array_filter($d['used'] ?? [], fn($u) => $u['t'] > $now - ORDER_MAX_AGE);
        if (isset($d['used'][$tokenKey])) {
            return ['state' => 'again', 'number' => $d['used'][$tokenKey]['n']];
        }
        $mine = count(array_filter($d['sent'], fn($s) => $s['ip'] === $ip));
        if ($mine >= ORDER_PER_IP_PER_HOUR || count($d['sent']) >= ORDER_ALL_PER_HOUR) {
            return ['state' => 'limit', 'number' => ''];
        }
        if ($number !== '') {
            $d['sent'][] = ['t' => $now, 'ip' => $ip];
            $d['used'][$tokenKey] = ['t' => $now, 'n' => $number];
        }
        return ['state' => 'ok', 'number' => ''];
    });
}

/** The next order number: 2027-001, 2027-002, … starting again at 001 each year. */
function next_order_number(): string
{
    return with_json_file('teller.json', function (array &$d): string {
        $year = date('Y');
        $d[$year] = ($d[$year] ?? 0) + 1;
        return sprintf('%s-%03d', $year, $d[$year]);
    });
}

/** Adds one line to the log (JSON per line) and drops lines older than ORDER_LOG_DAYS. */
function log_order(array $entry): bool
{
    $file = data_dir() . '/bestellingen.log';
    $handle = @fopen($file, 'c+');
    if ($handle === false) {
        error_log("geneaducatie: kan $file niet openen");
        return false;
    }
    flock($handle, LOCK_EX);
    $keep = [];
    $cutoff = time() - ORDER_LOG_DAYS * 86400;
    foreach (explode("\n", (string)stream_get_contents($handle)) as $line) {
        $old = json_decode($line, true);
        if (is_array($old) && ($old['tijd_unix'] ?? 0) >= $cutoff) {
            $keep[] = $line;
        }
    }
    $entry = ['tijd' => date('Y-m-d H:i:s'), 'tijd_unix' => time()] + $entry;
    $keep[] = json_encode($entry, JSON_UNESCAPED_UNICODE);
    ftruncate($handle, 0);
    rewind($handle);
    $ok = fwrite($handle, implode("\n", $keep) . "\n") !== false;
    fflush($handle);
    flock($handle, LOCK_UN);
    fclose($handle);
    return $ok;
}

/* ---------- Mail ---------- */

/**
 * Sends a plain-text mail. Only addresses checked by order_errors() or taken from config come in here, and no
 * visitor text goes into a header except the (encoded) subject. mail_mode 'file' writes the mail into
 * data/outbox instead of sending it: for testing.
 */
function send_mail(string $to, string $subject, string $body, string $replyTo): bool
{
    $c = config();
    foreach ([$to, $replyTo] as $address) {
        if (filter_var($address, FILTER_VALIDATE_EMAIL) === false || preg_match('/[\r\n,;]/', $address)) {
            error_log('geneaducatie: geweigerd adres ' . $address);
            return false;
        }
    }
    if (is_test()) {
        $subject = '[TEST] ' . $subject;
    }
    $headers = [
        'From' => 'Geneaducatie <' . $c['from'] . '>',
        'Reply-To' => $replyTo,
        'MIME-Version' => '1.0',
        'Content-Type' => 'text/plain; charset=UTF-8',
        'Content-Transfer-Encoding' => 'quoted-printable',
        'X-Mailer' => 'geneaducatie.nl',
    ];
    if (($c['mail_mode'] ?? 'mail') === 'file') {
        $dir = data_dir() . '/outbox';
        if (!is_dir($dir)) {
            mkdir($dir, 0700, true);
        }
        $text = "To: $to\nSubject: $subject\n";
        foreach ($headers as $k => $v) {
            $text .= "$k: $v\n";
        }
        $name = sprintf('%s/%s-%s.txt', $dir, date('Ymd-His'), substr(md5($to . $subject . microtime()), 0, 6));
        return file_put_contents($name, $text . "\n" . $body) !== false;
    }
    $encoded = mb_encode_mimeheader($subject, 'UTF-8', 'B', "\r\n");
    $body = quoted_printable_encode(str_replace("\n", "\r\n", $body));
    return mail($to, $encoded, $body, $headers);
}

/** The order's details, as lines for both mails. */
function order_summary(array $f, string $number): string
{
    $lines = [
        'Bestelnummer:  ' . $number,
        'Naam:          ' . $f['voornaam'] . ' ' . $f['achternaam'],
        'E-mailadres:   ' . $f['email'],
    ];
    if ($f['telefoon'] !== '') {
        $lines[] = 'Telefoon:      ' . $f['telefoon'];
    }
    if ($f['opmerking'] !== '') {
        $lines[] = 'Opmerking:     ' . str_replace("\n", "\n               ", $f['opmerking']);
    }
    $lines[] = '';
    $lines[] = 'Gids GensDataPro 3, als PDF via WeTransfer   ' . ORDER_PRICE;
    $lines[] = 'Verzendkosten                                geen';
    $lines[] = 'Totaal                                       ' . ORDER_PRICE;
    return implode("\n", $lines);
}

function mail_to_buyer(array $f, string $number): bool
{
    $body = 'Beste ' . $f['voornaam'] . ' ' . $f['achternaam'] . ",\n\n"
        . "Dank je wel voor je bestelling van de Gids GensDataPro 3. Deze gegevens zijn bij mij binnengekomen:\n\n"
        . order_summary($f, $number) . "\n\n"
        . "Hoe gaat het nu verder?\n"
        . "1. Je krijgt van mij een e-mail met hoe je de € 20 betaalt.\n"
        . "2. Na je betaling stuur ik de Gids met WeTransfer. Je krijgt dan een e-mail met een link om de Gids\n"
        . "   te downloaden.\n"
        . "3. Download de Gids meteen, want de link werkt maar een paar dagen. Je wachtwoord staat in de e-mail.\n\n"
        . "Zodra versie 3.2 af is, krijg je die er gratis bij.\n\n"
        . "Klopt er iets niet? Antwoord dan gewoon op deze e-mail.\n\n"
        . "Met vriendelijke groet,\n\n"
        . "Jacqueline Hofland-Poot\n"
        . "Geneaducatie – www.geneaducatie.nl\n";
    return send_mail($f['email'], "Je bestelling $number bij Geneaducatie", $body, config()['reply_to']);
}

function mail_to_mom(array $f, string $number, bool $buyerMailed): bool
{
    $body = "Er is een nieuwe bestelling binnengekomen via de website.\n\n"
        . order_summary($f, $number) . "\n\n"
        . ($buyerMailed
            ? "De koper heeft een bevestiging gekregen met dit bestelnummer.\n"
            : "LET OP: de bevestiging aan de koper kon niet worden verstuurd. Mail de koper zelf even.\n")
        . "Als je op deze e-mail antwoordt, gaat je antwoord naar de koper.\n";
    return send_mail(config()['order_to'], "Bestelling $number: " . $f['voornaam'] . ' ' . $f['achternaam'], $body, $f['email']);
}
