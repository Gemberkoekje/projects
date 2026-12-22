#!/usr/bin/env bash
# Rebuilds every hero asset from nothing: deletes game/art/models/*.glb, then runs one Blender script per
# asset (BUILD_BRIEF §8.4). Godot's .import files beside the models stay; Godot reimports the new files the
# next time it opens the project (or run `godot --headless --path game --import`).
#
#   tools/blender/build.sh                      # Blender from PATH
#   BLENDER=/path/to/blender tools/blender/build.sh
#
# On Windows, run it from Git Bash, e.g. BLENDER="/c/Program Files/Blender Foundation/Blender 4.5/blender.exe".
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/../.." && pwd)"
models="$root/game/art/models"
blender="${BLENDER:-blender}"

if ! command -v "$blender" > /dev/null 2>&1; then
    echo "build.sh: no Blender at '$blender'; put it on PATH or set BLENDER" >&2
    exit 1
fi

"$blender" --version | head -n 1
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
mkdir -p "$models"
rm -f "$models"/*.glb

# script in tools/blender/ -> model in game/art/models/
assets=(
    "e_van.py e-van.glb"
    "roll_cage.py roll-cage.glb"
    "store_front.py store-front.glb"
    "cars.py car-city.glb"
    "cars.py car-hatchback.glb"
    "cars.py car-estate.glb"
    "cars.py car-van.glb"
)

for asset in "${assets[@]}"; do
    read -r script model <<< "$asset"
    echo "build.sh: $script -> game/art/models/$model"
    "$blender" --background --factory-startup --python-exit-code 1 \
        --python "$here/$script" -- --out "$models/$model" > "$log" 2>&1 \
        || { cat "$log" >&2; exit 1; }
    grep -E "triangles|wrote|exporter has no" "$log" || true
done

echo "build.sh: done"
