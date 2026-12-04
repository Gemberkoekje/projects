#!/bin/sh
# maak-portretten.sh <map met Kind_*.jpg> <werkmap>
# Turns the children's photos into portretten.webp (next to this script; WebP, because Flux leaves
# .jpg and .png files out of the cluster's copy of gembernodes): every photo of at least
# 260 px becomes a 200x200 tile in one sepia tint, six tiles to a row (as many rows as needed),
# in number order.
# A child can have several photos: Kind_14.jpg (the scan), Kind_14a.jpg (a restored copy),
# Kind_14b.jpg (a better restored copy), and so on. The latest letter wins; list a choice in USE to
# take another one ("32a" is Kind_32a, a bare "14" is the scan): USE="32a 14" sh maak-portretten.sh ...
# The tint is three colours (dark brown, a warm mid-brown, cream), applied with a colour lookup (-clut).
# -type TrueColor matters: without it the grey image stays one channel and -clut leaves it grey.
# After a rerun, update NUMS in bovenbalk.html if the numbers this prints as "used" changed.
set -e
src="$1"; work="$2"; here=$(dirname "$0")
mkdir -p "$work"
rm -f "$work"/*.jpg
magick -size 1x128 gradient:"#2a1606"-"#8c5e30" -size 1x128 gradient:"#8c5e30"-"#f5e0b4" -append "$work/sepia.png"

nums=$(ls "$src" | sed -n 's/^Kind_\([0-9][0-9]*\).*/\1/p' | LC_ALL=C sort -u)
for n in $nums; do
  want=""
  for u in $USE; do case "$u" in "$n"|"$n"[a-z]) want="$u" ;; esac; done
  if [ -n "$want" ]; then
    f=$(ls "$src"/Kind_"$want".* 2>/dev/null | head -1)
  else
    f=$(ls "$src"/Kind_"$n".* "$src"/Kind_"$n"[a-z].* 2>/dev/null | LC_ALL=C sort | tail -1)
  fi
  if [ -z "$f" ]; then echo "no photo for $n ${want:+($want)}"; exit 1; fi
  w=$(magick identify -format "%[fx:min(w,h)]" "$f")
  if [ "$w" -lt 260 ]; then echo "skipped $n ($w px)"; continue; fi
  magick "$f" -auto-orient -gravity center -extent "${w}x${w}" -resize 200x200 \
    -colorspace Gray -auto-level -level 1%,99% -sigmoidal-contrast 2,50% \
    -colorspace sRGB -type TrueColor "$work/sepia.png" -clut -unsharp 0x0.6 \
    -quality 85 "$work/$n.jpg"
  echo "$n <- $(basename "$f")"
done
echo "used: $(cd "$work" && ls *.jpg | sed 's/\.jpg//' | tr '\n' ' ')"
magick montage $(ls "$work"/*.jpg) -geometry 200x200+0+0 -tile 6x -background "#f5e0b4" \
  -quality 80 -define webp:method=6 -strip "$here/portretten.webp"
