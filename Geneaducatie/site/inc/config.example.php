<?php
/*
 * Copy this file to inc/config.php and fill it in. inc/config.php is not in Git (it holds the secret).
 * maak-zip.sh makes one for you, with a fresh secret, inside the zip for the upload.
 */
return [
    // true on the test copy (geneaducatie.nl/nieuw/): a "testversie" bar, no search engines, [TEST] before
    // every mail subject. false on the real site.
    'test' => true,

    // Where new orders go, who the mails come from, and where the buyer's "answer" goes.
    'order_to' => 'bestellen@geneaducatie.nl',
    'from' => 'bestellen@geneaducatie.nl',
    'reply_to' => 'info@geneaducatie.nl',

    // 'mail' sends with the host's mail(). 'file' writes each mail into the data folder's outbox/ instead: for
    // trying the site on your own computer.
    'mail_mode' => 'mail',

    // At least 32 random characters. Signs the order form, so bots can't fake it. Make one with:
    //   php -r "echo bin2hex(random_bytes(32));"
    'secret' => '',

    // Where the order log and counters live. Empty: next to public_html (…/geneaducatie-data), out of reach of
    // the web; on your own computer the site's data/ folder.
    'data_dir' => '',
];
