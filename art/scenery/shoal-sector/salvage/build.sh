#!/usr/bin/env bash
# Rebuild the reworked salvage and yard steel into Assets. Usage: build.sh <empty work folder>
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; root="$(git -C "$here" rev-parse --show-toplevel)"
blender="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.1/blender.exe}"
shoal="src/Asteroids3D/Assets/Visuals/Environment/Scenery/Shoal"
originals=f3678ee33 # last main commit holding the first salvage models
mkdir -p "$1/orig" "$1/raw" "$1/mesh"; cd "$1"; rm -f ./*.npz
git -C "$root" ls-tree --name-only -z "$originals" "$shoal/Salvage/" "$shoal/Solid/" | while IFS= read -r -d '' f; do
  case "$f" in
    *" Collision.fbx") ;;
    *.fbx) git -C "$root" cat-file --filters "$originals:$f" > "orig/$(basename "$(dirname "$f")")-$(basename "$f")" ;;
    *"Shoal Salvage Paint.png") git -C "$root" cat-file --filters "$originals:$f" > "orig/$(basename "$f")" ;;
  esac
done
"$blender" -b --factory-startup --python-exit-code 1 -P "$here/extract.py"
python "$here/refit.py" shell; python "$here/gbuf.py"; python "$here/classify.py"; python "$here/refit.py" edit
python "$here/yard.py"; python "$here/gbuf.py"; python "$here/paint.py"; python "$here/pack.py" "$root/$shoal/Salvage"
"$blender" -b --factory-startup --python-exit-code 1 -P "$here/export.py"
python "$here/mats.py"
