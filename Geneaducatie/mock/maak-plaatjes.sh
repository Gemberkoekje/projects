#!/bin/sh
# maak-plaatjes.sh <map uit Website_tekstEnFotos.zip> <de nieuwe uil, .jpg>
# Turns the photos and cartoons Mom sent with her new texts (2026-12-06) into the WebP files in img/
# next to this script, at the size the page shows them (twice over, for sharp screens).
# - The owl came in a second mail the same evening: the NGV made a new one (a "GensDataPro Workshops 2027"
#   banner) to replace NGV_Uil.jpg from the zip, which they found old-fashioned.
# - The photos (Jacqueline, the owl banner) are scaled down only.
# - The cartoons and the 3D logo come on white. Their white surroundings become see-through, so they sit
#   on the page colour: a white 1 px border joins all four edges, a flood fill from the corner clears
#   the white connected to it (white inside a drawing stays), then the border goes again.
set -e
src="$1"; uil="$2"; here=$(dirname "$0"); out="$here/img"
mkdir -p "$out"

photo() { # photo <file in the zip folder, or a path> <width> <name>
  case "$1" in */*) f="$1" ;; *) f="$src/$1" ;; esac
  magick "$f" -auto-orient -resize "$2x>" -strip -quality 82 -define webp:method=6 "$out/$3.webp"
  echo "$3.webp <- $1"
}
cutout() { # cutout <file> <max size> <name>
  magick "$src/$1" -auto-orient -bordercolor white -border 1 -alpha set -fuzz 14% -fill none \
    -floodfill +0+0 white -shave 1x1 -trim +repage -resize "$2x$2>" \
    -strip -quality 85 -define webp:alpha-quality=90 -define webp:method=6 "$out/$3.webp"
  echo "$3.webp <- $1"
}

photo JacPas2.jpg 480 jacqueline
photo "$uil" 1376 uil-2027
cutout LogoGeneaducatie3D.jpg 400 logo-3d
cutout CartoonJuf2.png 320 niveau-1
cutout CartoonHelp3x3.png 320 niveau-2
cutout CartoonDossierhandelingen3.png 320 niveau-3
cutout CartoonBron.png 320 niveau-4
cutout CartoonActiviteiten.png 320 niveau-5
cutout CartoonAdressen.png 320 niveau-6
cutout CartoonUitvoer.png 320 thema
