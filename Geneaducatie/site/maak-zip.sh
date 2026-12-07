#!/bin/sh
# maak-zip.sh [test|echt|update] — makes dist/geneaducatie-site-<mode>.zip, ready to upload with FTP.
#   test (default): for geneaducatie.nl/nieuw/   echt: for the real site.
#   update: the same files WITHOUT inc/config.php, to upload over a copy that is already online (keeps its settings).
# test and echt hold an inc/config.php with a fresh secret. It is made from the files in this folder, without data/,
# the notes and this script.
set -e
mode="${1:-test}"
here=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$here/dist"
out="$here/dist/geneaducatie-site-$mode.zip"
tmp=$(mktemp -d)
mkdir "$tmp/site"
(cd "$here" && tar --exclude=./data --exclude=./dist --exclude=inc/config.php --exclude='*.md' --exclude='*.sh' --exclude=./.gitignore -cf - .) | tar -xf - -C "$tmp/site"
rm -rf "$tmp/site/inc/config.php" "$tmp/site/data" "$tmp/site/dist"   # tar --exclude is not reliable on every tar
test_flag=true
[ "$mode" = echt ] && test_flag=false
secret=$(php -r 'echo bin2hex(random_bytes(32));')
sed -e "s/'test' => true/'test' => $test_flag/" -e "s/'secret' => ''/'secret' => '$secret'/" \
    "$here/inc/config.example.php" > "$tmp/site/inc/config.php"
rm -f "$out"
(cd "$tmp/site" && php -r '
    $zip = new ZipArchive();
    $zip->open($argv[1], ZipArchive::CREATE);
    $it = new RecursiveIteratorIterator(new RecursiveDirectoryIterator(".", FilesystemIterator::SKIP_DOTS));
    foreach ($it as $f) { $zip->addFile($f->getPathname(), substr(str_replace(chr(92), "/", $f->getPathname()), 2)); }
    $zip->close();' "$out")
rm -rf "$tmp"
echo "$out"
