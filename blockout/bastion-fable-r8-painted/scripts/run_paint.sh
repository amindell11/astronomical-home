#!/usr/bin/env bash
# Bastion props, round 8: build the sources, unwrap and bake them with the station tools.
#   run_paint.sh <work dir> <dir with Vanguard + Asteroid blends> <repo checkout> [tag ...]
set -u
WORK=$1; SRC=$2; REPO=$3; shift 3
HERE="$(cd "$(dirname "$0")" && pwd)"
B="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"
TOOLS="$REPO/art/tools/station"
TAGS="${*:-buoy-a buoy-b clan-standard caltrops conduit-run generator half-slab relay}"
"$B" -b --factory-startup --python "$HERE/painted_build.py" -- "$WORK" "$SRC" $TAGS 2>&1 | grep -E "BUILT|Error|Traceback|line [0-9]+|rror:"
for tag in $TAGS; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$TOOLS/station_uv.py" -- --station "$WORK/$tag/$tag.blend" 2>&1 | grep -E "STATION_TEXELS|STATION_FILL|rror|efus" | tr '\n' ' '; echo "<- $tag"
done
"$B" -b --factory-startup --python "$HERE/painted_variants.py" -- "$WORK" $TAGS 2>&1 | grep -E "^SET|rror" > "$WORK/sets.txt"; cat "$WORK/sets.txt" | tr '\n' ';'; echo
while read -r _ tag group; do
  hatch=0; [ "$group" = ink ] && hatch=0.14
  "$B" -b --factory-startup --python-exit-code 1 -P "$TOOLS/station_paint.py" -- --station "$WORK/$tag/$group/$tag.blend" --out "$WORK/$tag/$group/out" --hatch $hatch 2>&1 | grep -E "baked [0-9]+ hull|rror|efus" | sed "s/^/$tag $group: /"
done < "$WORK/sets.txt"
