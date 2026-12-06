#!/usr/bin/env bash
set -euo pipefail
# covers: scripts/balance/combat_matrix.py

# The live matrix against this checkout: every section and the named rows, markdown
# tables, a missing checkout refused with no table, and an unknown flag refused.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
MATRIX="$SCRIPT_DIR/../balance/combat_matrix.py"

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

fail() { echo "FAIL: $1" >&2; exit 1; }

PY="python"
command -v "$PY" >/dev/null 2>&1 || PY="python3"
command -v "$PY" >/dev/null 2>&1 || fail "no python on PATH"

rc=0
out="$("$PY" "$MATRIX" 2>"$TMP/stderr")" || rc=$?
[[ "$rc" -eq 0 ]] || fail "default mode must exit 0 (got $rc: $(cat "$TMP/stderr"))"
[[ -z "$(cat "$TMP/stderr")" ]] || fail "default mode must keep errors off stdout's channel: $(cat "$TMP/stderr")"
[[ "$out" != *"| ---"* ]] || fail "default mode must be plain text"$'\n'"$out"

has() { [[ "$out" == *"$1"* ]] || fail "$2 — missing: $1"$'\n'"$out"; }

has "## Player Primaries" "primaries section"
has "## Min Theoretical TTK" "ttk section"
has "## Player Ordnance" "ordnance section"
has "## Ships" "ships section"
has "## Enemy Weapons" "enemy weapons section"
for row in Rippers TurboLasers Cannon Scattergun Lasers Railgun Missiles Grenades IonMines \
           Vanguard Valis Crimson ValisElite BulwarkElite NightshadeElite ShoalAceRippers; do
  has "$row" "row $row"
done

# BastionTurboLasers is a variant of TurboLasers, itself a variant of Lasers. Its overrides
# (5 damage, 0.12s) must win over the middle prefab (7 damage, 0.075s).
bastion=$(grep -F 'BastionTurboLasers' <<< "$out" | head -n 1)
[[ "$bastion" == *"5 × 2 (10)"* ]] || fail "2-level variant shot — got: $bastion"
[[ "$bastion" == *"0.12s"* ]] || fail "2-level variant fire rate — got: $bastion"
[[ "$bastion" != *"7 × 2 (14)"* && "$bastion" != *"0.075s"* ]] || fail "2-level variant kept the middle prefab — got: $bastion"

rc=0
md="$("$PY" "$MATRIX" --markdown 2>"$TMP/stderr")" || rc=$?
[[ "$rc" -eq 0 ]] || fail "markdown mode must exit 0 (got $rc: $(cat "$TMP/stderr"))"
[[ "$md" == *"| ---"* ]] || fail "markdown mode must emit a table separator"$'\n'"$md"
[[ "$(grep -c '| ---' <<< "$md")" -ge 5 ]] || fail "markdown mode needs a table for each section"$'\n'"$md"

mkdir -p "$TMP/empty"
rc=0
empty="$("$PY" "$MATRIX" --root "$TMP/empty" 2>"$TMP/stderr")" || rc=$?
err="$(cat "$TMP/stderr")"
[[ "$rc" -eq 1 ]] || fail "a checkout with no assets must exit 1 (got $rc: $err)"
[[ -z "$empty" ]] || fail "a refusal must print no table (got: $empty)"
[[ -n "$err" ]] || fail "a refusal must explain itself on stderr"

rc=0
bad="$("$PY" "$MATRIX" --not-a-flag 2>"$TMP/stderr")" || rc=$?
[[ "$rc" -eq 2 ]] || fail "an unknown flag must exit 2 (got $rc: $(cat "$TMP/stderr"))"
[[ -z "$bad" ]] || fail "an unknown flag must print no table (got: $bad)"

echo "PASS: balance/combat_matrix.py — sections, markdown tables, missing root, unknown flag"
