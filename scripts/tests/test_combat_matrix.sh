#!/usr/bin/env bash
set -euo pipefail
# covers: scripts/balance/combat_matrix.py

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

# Verify 2-level PrefabVariant inheritance using a self-contained temp fixture so
# balance tuning of live prefabs never breaks the regression check.
"$PY" - "$SCRIPT_DIR/../balance" "$TMP" <<'PYEOF'
import pathlib, sys
sys.path.insert(0, sys.argv[1])
import combat_matrix as cm

root = pathlib.Path(sys.argv[2]) / "variant_fixture"
prefabs = root / "Prefabs"
prefabs.mkdir(parents=True)

base_guid = "11111111111111111111111111111111"
mid_guid  = "22222222222222222222222222222222"
leaf_guid = "33333333333333333333333333333333"

(prefabs / "Base.prefab").write_text(
    "%YAML 1.1\n--- !u!114 &100\nMonoBehaviour:\n  fireRate: 0.4\n  damage: 20\n",
    encoding="utf-8",
)
(prefabs / "Base.prefab.meta").write_text(f"guid: {base_guid}\n", encoding="utf-8")

mid_inst = 5000
mid_local = cm.variant_local_id(str(mid_inst), "100")
(prefabs / "Mid.prefab").write_text(
    f"%YAML 1.1\n--- !u!1001 &{mid_inst}\nPrefabInstance:\n  m_Modification:\n"
    f"    m_TransformParent: {{fileID: 0}}\n    m_Modifications:\n"
    f"    - target: {{fileID: 100, guid: {base_guid}, type: 3}}\n"
    f"      propertyPath: fireRate\n      value: 0.075\n      objectReference: {{fileID: 0}}\n"
    f"    - target: {{fileID: 100, guid: {base_guid}, type: 3}}\n"
    f"      propertyPath: damage\n      value: 7\n      objectReference: {{fileID: 0}}\n"
    f"  m_SourcePrefab: {{fileID: 100100000, guid: {base_guid}, type: 3}}\n",
    encoding="utf-8",
)
(prefabs / "Mid.prefab.meta").write_text(f"guid: {mid_guid}\n", encoding="utf-8")

(prefabs / "Leaf.prefab").write_text(
    f"%YAML 1.1\n--- !u!1001 &9000\nPrefabInstance:\n  m_Modification:\n"
    f"    m_TransformParent: {{fileID: 0}}\n    m_Modifications:\n"
    f"    - target: {{fileID: {mid_local}, guid: {mid_guid}, type: 3}}\n"
    f"      propertyPath: fireRate\n      value: 0.12\n      objectReference: {{fileID: 0}}\n"
    f"    - target: {{fileID: {mid_local}, guid: {mid_guid}, type: 3}}\n"
    f"      propertyPath: damage\n      value: 5\n      objectReference: {{fileID: 0}}\n"
    f"  m_SourcePrefab: {{fileID: 100100000, guid: {mid_guid}, type: 3}}\n",
    encoding="utf-8",
)
(prefabs / "Leaf.prefab.meta").write_text(f"guid: {leaf_guid}\n", encoding="utf-8")

guids = {
    base_guid: (prefabs / "Base.prefab").resolve(),
    mid_guid: (prefabs / "Mid.prefab").resolve(),
    leaf_guid: (prefabs / "Leaf.prefab").resolve(),
}
cm._CACHE.clear()
doc = cm.resolve(prefabs / "Leaf.prefab", guids)
assert cm.field(doc, "fireRate") == "0.12", f"expected 0.12, got {cm.field(doc, 'fireRate')}"
assert cm.field(doc, "damage") == "5", f"expected 5, got {cm.field(doc, 'damage')}"

# Verify missile reach matches Missile.Reach (lifetime-limited flight capped by maxDistance).
missile_doc = {"1": {"maxDistance": "1000", "homingSpeed": "25", "initialSpeed": "1", "acceleration": "20", "maxLifetime": "3.5"}}
assert cm.missile_reach(missile_doc, "fixture") == cm.Decimal("73.1")
missile_capped = {"1": {"maxDistance": "50", "homingSpeed": "25", "initialSpeed": "1", "acceleration": "20", "maxLifetime": "3.5"}}
assert cm.missile_reach(missile_capped, "fixture") == cm.Decimal("50")
PYEOF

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
