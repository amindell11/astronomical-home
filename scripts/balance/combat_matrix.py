#!/usr/bin/env python3
"""Combat matrix from the live weapon, projectile, ship, and elite assets.

Usage:
    python scripts/balance/combat_matrix.py [--root <checkout>] [--markdown]

Default --root is the repo root, three parents above this file. The script reads
prefabs and settings under <root>/src/Asteroids3D/Assets and the fixed timestep in
ProjectSettings/TimeManager.asset. It does not write a state file.

Stdout is human tables only and carries no machine contract. Plain text is the
default; --markdown prints GitHub tables. Errors go to stderr.

Exit codes:
    0  tables printed
    1  missing or invalid checkout, prefab, or asset
    2  CLI usage error (argparse)

Sections, in order: Player Primaries, Min Theoretical TTK, Player Ordnance,
Ships, Enemy Weapons. Column layout is not a contract.
"""
from __future__ import annotations

import argparse
import copy
import re
import sys
from dataclasses import dataclass
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

ASSETS = Path("src/Asteroids3D/Assets")
PRIMARIES = ["Lasers", "TurboLasers", "Rippers", "Scattergun", "Cannon", "Railgun"]
ORDNANCE = ["Missiles", "Grenades", "IonMines", "Harpoons"]
PLAYER_HULLS = ["Vanguard", "Bulwark", "Valis", "Crimson", "Nightshade"]
ENEMY_HULLS = [
    "ValisMinion", "ValisRival", "ValisElite",
    "BulwarkMinion", "BulwarkRival", "BulwarkElite",
    "NightshadeMinion", "NightshadeRival", "NightshadeElite",
]
REFILL = {0: "magazine", 1: "per round", 2: "sequential"}
FIELD_LABEL = {
    0: "max hull",
    1: "max speed",
    2: "thrust",
    3: "handling",
    4: "shield capacity",
    5: "shield regen",
    6: "shield recharge",
}
# Shield recharge is authored in seconds and applied by division (ShipModField.IsRate).
RATE_FIELDS = {6}
TTK_CAP = Decimal("180")
GUID_RE = re.compile(r"guid:\s*([0-9a-f]{32})")
NUM_RE = re.compile(r"^-?\d+(?:\.\d+)?(?:[eE]-?\d+)?$")


def die(message: str) -> None:
    print(f"error: {message}", file=sys.stderr)
    raise SystemExit(1)


def read_text(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8-sig")
    except OSError as err:
        die(f"cannot read {path}: {err}")
    except UnicodeError as err:
        die(f"cannot read {path}: {err}")
    raise AssertionError("unreachable")


def fmt(value: Decimal) -> str:
    text = format(value, "f")
    if "." in text:
        text = text.rstrip("0").rstrip(".")
    return text or "0"


def fmt2(value: Decimal) -> str:
    return f"{value.quantize(Decimal('0.01'), rounding=ROUND_HALF_UP):.2f}"


def guid_map(assets: Path) -> dict[str, Path]:
    # Skip Visuals/Audio so the walk stays under one second.
    found: dict[str, Path] = {}
    for folder in ("Prefabs", "Settings"):
        root = assets / folder
        if not root.is_dir():
            die(f"missing {root}")
        for meta in root.rglob("*.meta"):
            asset = Path(str(meta)[:-5])
            if not asset.is_file():
                continue
            match = re.search(r"^guid: ([0-9a-f]{32})\s*$", read_text(meta), re.M)
            if not match:
                die(f"{meta}: no guid")
            guid = match.group(1)
            if guid in found:
                die(f"duplicate guid {guid} ({found[guid].name} and {asset.name})")
            found[guid] = asset.resolve()
    return found


def fixed_step(root: Path) -> Decimal:
    path = root / "src/Asteroids3D/ProjectSettings/TimeManager.asset"
    if not path.is_file():
        die(f"missing {path}")
    text = read_text(path)
    match = re.search(r"^  Fixed Timestep: (\d+(?:\.\d+)?)\s*$", text, re.M)
    ticks = re.search(r"^  Fixed Timestep:\s*\n\s+m_Count: (\d+)\s*\n\s+m_Rate:\s*\n"
                      r"\s+m_Denominator: (\d+)\s*\n\s+m_Numerator: (\d+)\s*$", text, re.M)
    if match:
        step = Decimal(match.group(1))
    elif ticks:
        count, denominator, numerator = map(Decimal, ticks.groups())
        # Unity cuts the step down to a whole tick, so 0.02 is stored a hair short.
        step = (count * denominator / numerator).quantize(Decimal("0.000001")).normalize()
    else:
        die(f"{path.name}: no Fixed Timestep")
    if step <= 0:
        die(f"{path.name}: Fixed Timestep must be positive")
    return step


@dataclass
class Mod:
    file_id: str
    prop: str
    value: str
    ref: str


def split_blocks(text: str) -> list[tuple[str, str, str]]:
    blocks = []
    for part in re.split(r"(?=^--- !u!)", text, flags=re.M):
        match = re.match(r"--- !u!(\d+) &(-?\d+)", part)
        if match:
            blocks.append((match.group(1), match.group(2), part))
    return blocks


def parse_fields(block: str) -> dict[str, str]:
    fields: dict[str, str] = {}
    lines = block.splitlines()
    index = 0
    while index < len(lines):
        match = re.match(r"^  ([A-Za-z_][\w]*):(?: (.*))?$", lines[index])
        index += 1
        if not match:
            continue
        value = match.group(2) or ""
        if value.startswith("{") and "}" not in value:
            while index < len(lines) and "}" not in value:
                value += " " + lines[index].strip()
                index += 1
        fields[match.group(1)] = value.strip()
    return fields


def _closed(lines: list[str], index: int, path: Path) -> tuple[str, int]:
    """One YAML value, including a brace that Unity wrapped onto the next line."""
    if index >= len(lines):
        die(f"{path.name}: truncated prefab modification")
    text = lines[index].strip()
    while text.count("{") > text.count("}"):
        index += 1
        if index >= len(lines):
            die(f"{path.name}: unclosed prefab modification")
        text += " " + lines[index].strip()
    return text, index


def parse_mods(block: str, path: Path) -> list[Mod]:
    lines = block.splitlines()
    mods = []
    index = 0
    while index < len(lines):
        if not re.match(r"\s*- target: \{fileID: -?\d+", lines[index]):
            index += 1
            continue
        target, index = _closed(lines, index, path)
        file_id = re.search(r"fileID: (-?\d+)", target)
        if not file_id:
            die(f"{path.name}: broken prefab modification")
        index += 1
        prop_line, index = _closed(lines, index, path)
        if "propertyPath:" not in prop_line:
            die(f"{path.name}: broken prefab modification")
        prop = prop_line.split("propertyPath:", 1)[1].strip().strip("'\"")
        index += 1
        value_line, index = _closed(lines, index, path)
        if "value:" not in value_line:
            die(f"{path.name}: broken prefab modification")
        index += 1
        while index < len(lines) and not lines[index].lstrip().startswith("objectReference:"):
            value_line += " " + lines[index].strip()
            index += 1
        value = value_line.split("value:", 1)[1].strip()
        ref, index = _closed(lines, index, path)
        if "objectReference:" not in ref:
            die(f"{path.name}: broken prefab modification")
        ref = ref.split("objectReference:", 1)[1].strip()
        mods.append(Mod(file_id.group(1), prop, value, ref))
        index += 1
    return mods


def root_variant(text: str, path: Path) -> list[tuple[str, str, list[Mod]]]:
    found = []
    for kind, file_id, block in split_blocks(text):
        if kind != "1001":
            continue
        if not re.search(r"^    m_TransformParent: \{fileID: 0\}\s*$", block, re.M):
            continue
        source = re.search(r"m_SourcePrefab: \{fileID: \d+, guid: ([0-9a-f]{32})", block)
        if not source:
            die(f"{path.name}: root PrefabInstance has no source")
        found.append((file_id, source.group(1), parse_mods(block, path)))
    return found


def _u64(file_id: str) -> int:
    return int(file_id) & ((1 << 64) - 1)


def variant_local_id(instance_id: str, source_id: str) -> str:
    # Unity's deterministic variant fileID; child variants target it even when unserialized.
    return str((_u64(instance_id) ^ _u64(source_id)) & 0x7FFFFFFFFFFFFFFF)


def stripped_aliases(text: str) -> list[tuple[str, str, str]]:
    """(local fileID, corresponding source fileID, prefab-instance fileID) per written placeholder."""
    found = []
    for _kind, file_id, block in split_blocks(text):
        if not block.startswith("--- !u!") or " stripped" not in block.splitlines()[0]:
            continue
        fields = parse_fields(block)
        source = re.search(r"fileID:\s*(-?\d+)", fields.get("m_CorrespondingSourceObject", ""))
        instance = re.search(r"fileID:\s*(-?\d+)", fields.get("m_PrefabInstance", ""))
        if source and instance and source.group(1) != "0":
            found.append((file_id, source.group(1), instance.group(1)))
    return found


def canonicalize(file_id: str, identity: dict[str, str]) -> str:
    seen: set[str] = set()
    current = file_id
    while current in identity and current not in seen:
        nxt = identity[current]
        if nxt == current:
            return current
        seen.add(current)
        current = nxt
    return current


def apply_mods(doc: dict[str, dict[str, str]], mods: list[Mod], identity: dict[str, str]) -> None:
    for mod in mods:
        # Dotted paths are transform channels and nested curves, not combat scalars.
        if "." in mod.prop or "[" in mod.prop:
            continue
        target = canonicalize(mod.file_id, identity)
        comp = doc.get(target)
        if comp is None:
            comp = {}
            doc[target] = comp
        guid = GUID_RE.search(mod.ref)
        if guid:
            file_id = re.search(r"fileID:\s*(-?\d+)", mod.ref)
            type_id = re.search(r"type:\s*(\d+)", mod.ref)
            ident = file_id.group(1) if file_id else "0"
            kind = type_id.group(1) if type_id else "3"
            comp[mod.prop] = f"{{fileID: {ident}, guid: {guid.group(1)}, type: {kind}}}"
        elif mod.value == "":
            # Empty value with fileID 0 clears the reference (e.g. shieldless minions).
            comp[mod.prop] = "{fileID: 0}"
        else:
            comp[mod.prop] = mod.value


# Exposed fileID in this asset -> canonical component fileID in the base prefab.
_CACHE: dict[Path, tuple[dict[str, dict[str, str]], dict[str, str]]] = {}


def parse_doc(text: str) -> dict[str, dict[str, str]]:
    return {file_id: parse_fields(block) for _kind, file_id, block in split_blocks(text)}


def _resolve(path: Path, guids: dict[str, Path], stack: tuple[Path, ...]) -> tuple[dict[str, dict[str, str]], dict[str, str]]:
    path = path.resolve()
    if path in stack:
        die(f"prefab cycle involving {path.name}")
    cached = _CACHE.get(path)
    if cached is not None:
        return cached
    text = read_text(path)
    roots = root_variant(text, path)
    if not roots:
        doc = parse_doc(text)
        identity = {file_id: file_id for file_id in doc}
    elif len(roots) > 1:
        die(f"{path.name}: {len(roots)} root PrefabInstances")
    else:
        instance_id, source_guid, mods = roots[0]
        source = guids.get(source_guid)
        if source is None or not source.is_file():
            die(f"{path.name}: source guid {source_guid} is not under Prefabs/ or Settings/")
        # The cache holds the shared base; a variant has to copy before it writes overrides.
        source_doc, source_identity = _resolve(source, guids, stack + (path,))
        doc = copy.deepcopy(source_doc)
        apply_mods(doc, mods, source_identity)
        identity = {variant_local_id(instance_id, exposed): canonical
                    for exposed, canonical in source_identity.items()}
        for local, corresponding, owner in stripped_aliases(text):
            if owner != instance_id:
                continue
            identity[local] = canonicalize(corresponding, source_identity)
    _CACHE[path] = (doc, identity)
    return doc, identity


def resolve(path: Path, guids: dict[str, Path], stack: tuple[Path, ...] = ()) -> dict[str, dict[str, str]]:
    return _resolve(path, guids, stack)[0]


def field(doc: dict[str, dict[str, str]], key: str) -> str | None:
    for comp in doc.values():
        if key in comp:
            return comp[key]
    return None


def component_having(doc: dict[str, dict[str, str]], key: str) -> dict[str, str] | None:
    for comp in doc.values():
        if key in comp:
            return comp
    return None


def guid_of_ref(raw: str | None) -> str | None:
    """Asset guid, '' when the reference is cleared, None when there is no reference."""
    if raw is None:
        return None
    match = GUID_RE.search(raw)
    if match:
        return match.group(1)
    if re.search(r"fileID:\s*0\b", raw):
        return ""
    return None


def asset_doc(raw: str | None, guids: dict[str, Path], what: str) -> dict[str, dict[str, str]] | None:
    guid = guid_of_ref(raw)
    if not guid:
        return None
    path = guids.get(guid)
    if path is None or not path.is_file():
        die(f"{what}: guid {guid} is not under Prefabs/ or Settings/")
    return resolve(path, guids)


def require_doc(raw: str | None, guids: dict[str, Path], what: str) -> dict[str, dict[str, str]]:
    doc = asset_doc(raw, guids, what)
    if doc is None:
        die(f"{what}: missing asset reference")
    return doc


def decimal_of(raw: str | None, what: str) -> Decimal:
    if raw is None or not NUM_RE.match(raw.strip()):
        die(f"{what}: expected a number, got {raw!r}")
    return Decimal(raw.strip())


def opt_decimal(doc: dict[str, dict[str, str]], key: str, default: Decimal | None = None) -> Decimal | None:
    raw = field(doc, key)
    if raw is None:
        return default
    return decimal_of(raw, key)


def int_of(doc: dict[str, dict[str, str]], key: str, default: int | None = None) -> int | None:
    raw = field(doc, key)
    if raw is None:
        return default
    if not re.fullmatch(r"-?\d+", raw.strip()):
        die(f"{key}: expected an int, got {raw!r}")
    return int(raw.strip())


@dataclass
class HeatSpec:
    max_heat: Decimal
    per_shot: Decimal
    cooling: Decimal
    delay: Decimal
    penalty: Decimal
    cold_scale: Decimal = Decimal(1)


@dataclass
class RoundsSpec:
    max_ammo: int
    reload: Decimal
    refill: int


@dataclass
class ChargeSpec:
    time: Decimal
    minimum: Decimal


@dataclass
class Gun:
    name: str
    kind: str
    base_damage: Decimal
    mult: int
    shot: Decimal
    fire_rate: Decimal
    cold_rate: Decimal
    spin_up: Decimal
    spin_down: Decimal
    heat: HeatSpec | None
    rounds: RoundsSpec | None
    charge: ChargeSpec | None
    speed: Decimal | None
    reach: Decimal
    arming: Decimal | None = None
    fuse: Decimal | None = None
    radius: Decimal | None = None
    splash: Decimal | None = None
    impulse: Decimal | None = None
    stall: Decimal | None = None
    hot_damage_bonus: Decimal = Decimal(0)
    harpoon_effect: str = ""


def shot_cell(gun: Gun) -> str:
    if gun.kind == "harpoon":
        return effect_text(gun)
    cell = f"{fmt(gun.base_damage)} x {gun.mult} ({fmt(gun.shot)})"
    if gun.splash and gun.splash > 0:
        cell += f" +{fmt(gun.splash)} splash"
    if gun.stall is not None:
        cell += f"; stall {fmt(gun.stall)}s"
    if gun.hot_damage_bonus:
        cell += f"; up to +{fmt(gun.hot_damage_bonus * 100)}% hot"
    return cell


def _list_count(path: Path, key: str) -> int:
    count = 0
    in_list = False
    for line in read_text(path).splitlines():
        if re.match(rf"^  {re.escape(key)}:\s*$", line):
            in_list = True
            continue
        if in_list:
            if line.startswith("  - "):
                count += 1
            else:
                break
    return count


def _load_broadside(path: Path, doc: dict[str, dict[str, str]], guids: dict[str, Path]) -> Gun:
    cooldown = decimal_of(field(doc, "cooldownSeconds"), f"{path.name} cooldownSeconds")
    telegraph = decimal_of(field(doc, "telegraphSeconds"), f"{path.name} telegraphSeconds")
    projectile = require_doc(field(doc, "projectilePrefab"), guids, f"{path.name} projectile")
    barrels = _list_count(path, "portMuzzles")
    if barrels <= 0:
        die(f"{path.name}: no portMuzzles")
    damage = decimal_of(field(projectile, "damage"), f"{path.name} damage")
    speed = decimal_of(field(projectile, "laserSpeed"), f"{path.name} speed")
    reach = decimal_of(field(projectile, "maxDistance"), f"{path.name} range")
    return Gun(
        path.stem, "broadside", damage, barrels, damage * barrels, cooldown, cooldown, Decimal(0), Decimal(0),
        None, None, ChargeSpec(telegraph, Decimal(1)), speed, reach, None, None, None, None, None, None, Decimal(0), "",
    )


def load_gun(path: Path, guids: dict[str, Path]) -> Gun:
    doc = resolve(path, guids)
    fire_rate = opt_decimal(doc, "fireRate")
    if fire_rate is None and field(doc, "cooldownSeconds") is not None and field(doc, "telegraphSeconds") is not None:
        return _load_broadside(path, doc, guids)
    if fire_rate is None or fire_rate < 0:
        die(f"{path.name}: no fire rate")
    spin_up = opt_decimal(doc, "spinUpTime")
    cold = opt_decimal(doc, "coldFireRate")
    spin_down = opt_decimal(doc, "spinDownTime")
    if spin_up is None:
        spin_up = Decimal(0)
    if cold is None:
        cold = fire_rate
    if spin_down is None:
        spin_down = Decimal(0)
    heat = None
    if field(doc, "maxHeat") is not None:
        heat = HeatSpec(
            decimal_of(field(doc, "maxHeat"), f"{path.name} maxHeat"),
            decimal_of(field(doc, "heatPerShot"), f"{path.name} heatPerShot"),
            decimal_of(field(doc, "coolingRate"), f"{path.name} coolingRate"),
            decimal_of(field(doc, "coolDownDelay"), f"{path.name} coolDownDelay"),
            decimal_of(field(doc, "overheatPenaltyTime"), f"{path.name} overheatPenaltyTime"),
            opt_decimal(doc, "coldHeatScale", Decimal(1)),
        )
    rounds = None
    if field(doc, "maxAmmo") is not None:
        ammo = int_of(doc, "maxAmmo")
        refill = int_of(doc, "refill", 0)
        if ammo is None or ammo < 0 or refill not in REFILL:
            die(f"{path.name}: bad magazine")
        rounds = RoundsSpec(ammo, decimal_of(field(doc, "reloadTime"), f"{path.name} reloadTime"), refill)
    charge = None
    if field(doc, "chargeTime") is not None:
        charge = ChargeSpec(
            decimal_of(field(doc, "chargeTime"), f"{path.name} chargeTime"),
            decimal_of(field(doc, "minChargeToFire"), f"{path.name} minChargeToFire"),
        )
    projectile = asset_doc(field(doc, "projectilePrefab"), guids, f"{path.name} projectile")
    dual = int_of(doc, "dualFire", 0) or 0
    pellets = int_of(doc, "pellets")
    mult = (2 if dual == 1 else 1) * (pellets if pellets else 1)
    kind, base, speed, reach, splash, arming, fuse, radius, impulse, stall = _payload(
        path, doc, projectile, guids, charge is not None)
    hot_damage_bonus = opt_decimal(doc, "hotDamageBonus", Decimal(0))
    harpoon_effect = harpoon_text(doc, path.name) if kind == "harpoon" else ""
    return Gun(
        path.stem, kind, base, mult, base * mult, fire_rate, cold, spin_up, spin_down,
        heat, rounds, charge, speed, reach, arming, fuse, radius, splash, impulse, stall, hot_damage_bonus, harpoon_effect,
    )


def missile_reach(projectile: dict[str, dict[str, str]], name: str) -> Decimal:
    max_distance = decimal_of(field(projectile, "maxDistance"), f"{name} range")
    homing_speed = decimal_of(field(projectile, "homingSpeed"), f"{name} speed")
    initial_speed = decimal_of(field(projectile, "initialSpeed"), f"{name} initial speed")
    acceleration = decimal_of(field(projectile, "acceleration"), f"{name} acceleration")
    max_lifetime = decimal_of(field(projectile, "maxLifetime"), f"{name} lifetime")
    if acceleration <= 0:
        return min(max_distance, initial_speed * max_lifetime)
    ramp_time = min(max_lifetime, max(Decimal(0), (homing_speed - initial_speed) / acceleration))
    flight = (
        initial_speed * ramp_time
        + Decimal("0.5") * acceleration * ramp_time * ramp_time
        + homing_speed * (max_lifetime - ramp_time)
    )
    return min(max_distance, flight)


def _payload(path, doc, projectile, guids, charging):
    name = path.name
    if charging and projectile is None and field(doc, "damage") is not None:
        return ("rail", decimal_of(field(doc, "damage"), f"{name} damage"), Decimal(0),
                decimal_of(field(doc, "range"), f"{name} range"),
                None, None, None, None, None, None)
    if projectile is None:
        die(f"{name}: no projectile")
    if field(doc, "yankImpulse") is not None:
        return ("harpoon", Decimal(0),
                decimal_of(field(projectile, "launchSpeed"), f"{name} speed"),
                decimal_of(field(projectile, "maxDistance"), f"{name} range"),
                None, None, None, None, None, None)
    splash = opt_decimal(projectile, "splashDamage")
    if field(projectile, "wavePrefab") is not None:
        wave = require_doc(field(projectile, "wavePrefab"), guids, f"{name} wave")
        return ("grenade", decimal_of(field(wave, "maxDamage"), f"{name} blast damage"),
                opt_decimal(projectile, "launchSpeed"),
                decimal_of(field(projectile, "maxDistance"), f"{name} range"),
                None, opt_decimal(projectile, "armingTime"), None,
                decimal_of(field(wave, "maxRadius"), f"{name} blast radius"),
                opt_decimal(wave, "impulse"), None)
    if field(projectile, "blastPrefab") is not None:
        blast = require_doc(field(projectile, "blastPrefab"), guids, f"{name} blast")
        return ("ion", Decimal(0), None,
                decimal_of(field(projectile, "maxDistance"), f"{name} range"),
                None, opt_decimal(projectile, "armingTime"), opt_decimal(projectile, "fuseTime"),
                decimal_of(field(blast, "maxRadius"), f"{name} blast radius"),
                None, opt_decimal(blast, "stallSeconds"))
    if splash is not None or field(projectile, "homingSpeed") is not None:
        return ("missile", decimal_of(field(projectile, "damage"), f"{name} damage"),
                opt_decimal(projectile, "homingSpeed"),
                missile_reach(projectile, name),
                splash, None, opt_decimal(projectile, "maxLifetime"),
                opt_decimal(projectile, "explosionRadius"), None, None)
    damage = decimal_of(field(projectile, "damage"), f"{name} damage")
    speed = decimal_of(field(projectile, "laserSpeed"), f"{name} speed")
    reach = decimal_of(field(projectile, "maxDistance"), f"{name} range")
    kind = "scatter" if field(doc, "pellets") is not None else "laser" if field(doc, "dualFire") is not None else "bolt"
    return (kind, damage, speed, reach, None, None, None, None, None, None)


class Cooldown:
    def __init__(self, gun: Gun):
        self.gun = gun
        self.clock = Decimal(0)
        self.next_fire = Decimal(0)
        self.has_fired = False
        self.spin = Decimal(0) if gun.spin_up > 0 else Decimal(1)

    def seconds_between(self) -> Decimal:
        gun = self.gun
        if gun.spin_up > 0:
            return gun.cold_rate + (gun.fire_rate - gun.cold_rate) * self.spin
        return gun.fire_rate

    def tick(self, dt: Decimal) -> None:
        self.clock += dt
        gun = self.gun
        if gun.spin_up <= 0:
            self.spin = Decimal(1)
            return
        if self.has_fired and self.clock <= self.next_fire + dt:
            self.spin = min(Decimal(1), self.spin + dt / gun.spin_up)
        elif gun.spin_down > 0:
            self.spin = max(Decimal(0), self.spin - dt / gun.spin_down)
        else:
            self.spin = Decimal(0)

    def can_fire(self, half: Decimal) -> bool:
        return self.clock >= self.next_fire - half

    def process(self, dt: Decimal) -> None:
        fresh = (not self.has_fired) or self.clock > self.next_fire + dt
        base = self.clock if fresh else self.next_fire
        self.next_fire = base + self.seconds_between()
        self.has_fired = True


class Heat:
    def __init__(self, spec: HeatSpec):
        self.spec = spec
        self.clock = Decimal(0)
        self.last_shot = Decimal(-100)
        self.heat = Decimal(0)
        self.overheated = False

    def tick(self, dt: Decimal, half: Decimal) -> None:
        self.clock += dt
        if self.heat <= 0:
            self.overheated = False
            return
        delay = self.spec.penalty if self.overheated else self.spec.delay
        if self.clock < self.last_shot + delay + half:
            return
        self.heat -= self.spec.cooling * dt
        if self.heat <= self.spec.cooling * half:
            self.heat = Decimal(0)
        if self.overheated and self.heat <= 0:
            self.overheated = False

    def can_fire(self) -> bool:
        return not self.overheated

    def process(self, spin: Decimal) -> None:
        scale = self.spec.cold_scale + (1 - self.spec.cold_scale) * spin
        self.heat = min(self.heat + self.spec.per_shot * scale, self.spec.max_heat)
        self.last_shot = self.clock
        if self.heat >= self.spec.max_heat:
            self.overheated = True


class Magazine:
    def __init__(self, spec: RoundsSpec):
        self.spec = spec
        self.ammo = spec.max_ammo
        self.reloading = False
        self.elapsed = Decimal(0)
        self.due: list[Decimal] = []
        self.regen = Decimal(0)

    def tick(self, dt: Decimal, half: Decimal) -> None:
        if not self.reloading:
            return
        spec = self.spec
        if spec.refill == 1:
            self.regen += dt
            restored = 0
            while self.due and self.due[0] <= self.regen + half:
                self.due.pop(0)
                restored += 1
            if restored == 0:
                return
            self.ammo += restored
            if not self.due:
                self.reloading = False
                self.regen = Decimal(0)
            return
        if spec.refill == 2:
            self.elapsed += dt
            restored = 0
            while self.ammo < spec.max_ammo and self.elapsed >= spec.reload - half:
                self.elapsed -= spec.reload
                self.ammo += 1
                restored += 1
            if restored == 0:
                return
            if self.ammo == spec.max_ammo:
                self.elapsed = Decimal(0)
                self.reloading = False
            return
        self.elapsed += dt
        if self.elapsed < spec.reload - half:
            return
        self.reloading = False
        self.ammo = spec.max_ammo

    def can_fire(self) -> bool:
        return self.ammo > 0

    def process(self) -> None:
        self.ammo -= 1
        spec = self.spec
        if spec.reload <= 0:
            return
        if spec.refill == 1:
            self.due.append(self.regen + spec.reload)
            self.reloading = True
        elif spec.refill == 2:
            if not self.reloading:
                self.reloading = True
        elif self.ammo <= 0:
            self.elapsed = Decimal(0)
            self.reloading = True


class Charge:
    def __init__(self, spec: ChargeSpec):
        self.spec = spec
        self.pct = Decimal(0)
        self.was_held = False

    def at_minimum(self, half: Decimal) -> bool:
        return self.pct >= self.spec.minimum - half / self.spec.time

    def handle(self, held: bool, dt: Decimal, half: Decimal) -> bool:
        release = self.was_held and not held
        self.was_held = held
        if held:
            if self.pct + dt / self.spec.time >= 1 - half / self.spec.time:
                self.pct = Decimal(1)
            else:
                self.pct += dt / self.spec.time
            return self.pct >= 1
        if release and self.at_minimum(half):
            return True
        if self.pct > 0:
            self.pct = Decimal(0)
        return False

    def process(self) -> None:
        self.pct = Decimal(0)


def simulate(gun: Gun, seconds: Decimal, dt: Decimal) -> list[tuple[Decimal, Decimal]]:
    # Conditions advance, then the trigger is read: one rendered frame per fixed step.
    # Half a step short of a threshold counts as reached.
    half = dt / 2
    cooldown = Cooldown(gun)
    heat = Heat(gun.heat) if gun.heat else None
    magazine = Magazine(gun.rounds) if gun.rounds else None
    charge = Charge(gun.charge) if gun.charge else None
    log: list[tuple[Decimal, Decimal]] = []
    total = Decimal(0)
    steps = int(seconds / dt)
    for _ in range(steps):
        if heat:
            heat.tick(dt, half)
        if magazine:
            magazine.tick(dt, half)
        cooldown.tick(dt)
        fired = False
        damage = gun.shot
        if charge:
            if charge.handle(cooldown.can_fire(half), dt, half) and charge.at_minimum(half) and cooldown.can_fire(half):
                charge.process()
                cooldown.process(dt)
                fired = True
        else:
            ready = cooldown.can_fire(half) and (heat is None or heat.can_fire()) and (magazine is None or magazine.can_fire())
            if ready:
                if heat:
                    if heat.spec.max_heat > 0:
                        pct = min(Decimal(1), heat.heat / heat.spec.max_heat)
                        damage *= 1 + gun.hot_damage_bonus * pct
                    heat.process(cooldown.spin)
                if magazine:
                    magazine.process()
                cooldown.process(dt)
                fired = True
        if fired:
            total += damage
            log.append((cooldown.clock, total))
    return log


def damage_at(log: list[tuple[Decimal, Decimal]], window: Decimal) -> Decimal:
    dealt = Decimal(0)
    for when, total in log:
        if when <= window:
            dealt = total
        else:
            break
    return dealt


def time_to_kill(log: list[tuple[Decimal, Decimal]], ehp: Decimal) -> Decimal | None:
    for when, total in log:
        if total >= ehp:
            return when
    return None


def cycle_text(gun: Gun) -> str:
    parts = []
    if gun.charge:
        parts.append(f"charge {fmt(gun.charge.time)}s then recover {fmt(gun.fire_rate)}s")
    elif gun.spin_up > 0:
        parts.append(f"{fmt(gun.cold_rate)}s cold -> {fmt(gun.fire_rate)}s over {fmt(gun.spin_up)}s")
    else:
        parts.append(f"{fmt(gun.fire_rate)}s")
    if gun.heat:
        lock = f", lockout {fmt(gun.heat.penalty)}s" if gun.heat.penalty > 0 else ""
        parts.append(
            f"heat {fmt(gun.heat.per_shot)}/{fmt(gun.heat.max_heat)}, "
            f"cool {fmt(gun.heat.cooling)}/s after {fmt(gun.heat.delay)}s{lock}")
        if gun.heat.cold_scale != 1:
            parts.append(f"cold heat x{fmt(gun.heat.cold_scale)}")
    if gun.rounds:
        reload = "never" if gun.rounds.reload <= 0 else f"{fmt(gun.rounds.reload)}s {REFILL[gun.rounds.refill]}"
        parts.append(f"mag {gun.rounds.max_ammo}, reload {reload}")
    return "; ".join(parts)


def harpoon_text(doc, name):
    modes = {0: "Yank", 1: "Whip", 2: "Pin", 3: "Trawl"}
    mode = int_of(doc, "mode")
    if mode not in modes:
        die(f"{name}: bad harpoon mode")

    def value(key):
        return fmt(decimal_of(field(doc, key), f"{name} {key}"))

    if mode == 3:
        throw_speed = decimal_of(field(doc, "trawlThrowSpeed"), f"{name} trawlThrowSpeed")
        throw_part = (
            f", throw {fmt(throw_speed)}u/s (engines out {value('trawlThrowEnginesOutSeconds')}s)"
            if throw_speed > 0 else ", no throw")
        return (f"Trawl, 0 direct; drag thrust x{value('trawlThrustScale')} up to {value('trawlMaxSeconds')}s, "
                f"force {value('trawlMaxForce')}, reel {value('trawlReelRate')}/s{throw_part}")

    return (f"{modes[mode]}, 0 direct; yank {value('yankDelaySeconds')}s, "
            f"impulse {value('yankImpulse')}, engines out {value('yankEnginesOutSeconds')}s; "
            f"whip force {value('whipMaxForce')}, pin reel {value('pinReelRate')}/s; "
            f"Whip/Pin slam x{value('slamDamageMultiplier')} for {value('slamWindowSeconds')}s")


def effect_text(gun: Gun) -> str:
    if gun.kind == "harpoon":
        return f"{gun.harpoon_effect}; range {fmt(gun.reach)}"
    if gun.kind == "missile":
        splash = f" + {fmt(gun.splash)} splash" if gun.splash else ""
        return f"{fmt(gun.base_damage)} direct{splash}"
    if gun.kind == "grenade":
        impulse = f", impulse {fmt(gun.impulse)}" if gun.impulse is not None else ""
        return f"{fmt(gun.base_damage)} splash{impulse}"
    if gun.kind == "ion":
        stall = fmt(gun.stall) if gun.stall is not None else "0"
        return f"stall {stall}s"
    die(f"{gun.name}: not an ordnance weapon")
    return ""


@dataclass
class Hull:
    name: str
    hp: Decimal
    shield: Decimal
    delay: Decimal
    regen: Decimal
    ehp: Decimal
    speed: Decimal
    yaw: Decimal
    mass: Decimal
    keystone: str
    mods: str


def ship_mod(path: Path) -> tuple[int, Decimal] | None:
    text = read_text(path)
    field_m = re.search(r"^  field: (\d+)\s*$", text, re.M)
    amount_m = re.search(r"^  amount: (-?\d+(?:\.\d+)?)\s*$", text, re.M)
    if not field_m or not amount_m:
        return None
    return int(field_m.group(1)), Decimal(amount_m.group(1))


def profile_bonus(path: Path, guids: dict[str, Path]) -> list[Decimal]:
    text = read_text(path)
    match = re.search(r"^  mods:\r?\n((?:  - .*(?:\r?\n|$))*)", text, re.M)
    block = match.group(1) if match else ""
    bonus = [Decimal(0)] * 7
    for guid in GUID_RE.findall(block):
        asset = guids.get(guid)
        if asset is None or not asset.is_file():
            die(f"{path.stem}: mod guid {guid} is not under Prefabs/ or Settings/")
        if asset.parent.name != "Mods" or asset.parent.parent.name != "Ships":
            continue
        parsed = ship_mod(asset)
        if parsed is None:
            die(f"{asset.name}: ship mod has no field and amount")
        index, amount = parsed
        if not 0 <= index < len(bonus):
            die(f"{asset.name}: ship mod field {index} is outside the hull groups")
        bonus[index] += amount
    return bonus


def elite_bonuses(assets: Path, guids: dict[str, Path]) -> dict[str, list[Decimal]]:
    profiles = list((assets / "Settings/Ships/Elites").glob("*.asset"))
    if not profiles:
        die(f"missing elite profiles in {assets / 'Settings/Ships/Elites'}")
    by_hull: dict[str, list[Decimal]] = {}
    for faction in sorted((assets / "Settings/Factions").glob("*.asset")):
        text = read_text(faction)
        ship = re.search(r"^  elite:\r?\n    ship: \{fileID: \d+, guid: ([0-9a-f]{32})", text, re.M)
        if not ship:
            continue
        name_m = re.search(r"^  m_Name: (\S+)\s*$", text, re.M)
        if not name_m:
            die(f"{faction.name}: no name")
        name = name_m.group(1)
        matched = [item for item in profiles if item.stem.startswith(name)]
        if len(matched) != 1:
            found = ", ".join(item.stem for item in matched) or "none"
            die(f"faction {name}: expected one elite profile, found {found}")
        hull_path = guids.get(ship.group(1))
        if hull_path is None or not hull_path.is_file():
            die(f"faction {name}: elite hull guid {ship.group(1)} is not under Prefabs/ or Settings/")
        stem = hull_path.stem
        if stem in by_hull:
            die(f"{stem} is the elite hull of more than one faction")
        by_hull[stem] = profile_bonus(matched[0], guids)
    return by_hull


def scale(value: Decimal, amount: Decimal, rate: bool, what: str) -> Decimal:
    factor = Decimal(1) + amount
    if factor <= 0:
        die(f"{what}: mod factor {fmt(factor)} is not positive")
    return value / factor if rate else value * factor


def bonus_text(bonus: list[Decimal]) -> str:
    parts = []
    for index, amount in enumerate(bonus):
        if amount == 0:
            continue
        pct = (amount * 100).quantize(Decimal(1), rounding=ROUND_HALF_UP)
        parts.append(f"+{pct}% {FIELD_LABEL[index]}")
    return ", ".join(parts) if parts else "-"


def load_hull(path: Path, guids: dict[str, Path], bonus: list[Decimal]) -> Hull:
    doc = resolve(path, guids)
    ship = component_having(doc, "engine")
    if ship is None:
        die(f"{path.name}: no ship component")
    hp = decimal_of(ship.get("maxHealth"), f"{path.name} maxHealth")
    mass = decimal_of(ship.get("mass"), f"{path.name} mass")
    engine = require_doc(ship.get("engine"), guids, f"{path.name} engine")
    speed = decimal_of(field(engine, "maxSpeed"), f"{path.name} maxSpeed")
    yaw = decimal_of(field(engine, "maxYawRate"), f"{path.name} maxYawRate")
    shield_doc = asset_doc(ship.get("shield"), guids, f"{path.name} shield")
    if shield_doc is None:
        shield = delay = regen = Decimal(0)
    else:
        shield = decimal_of(field(shield_doc, "maxShield"), f"{path.name} maxShield")
        delay = decimal_of(field(shield_doc, "shieldRegenDelay"), f"{path.name} shieldRegenDelay")
        regen = decimal_of(field(shield_doc, "shieldRegenRate"), f"{path.name} shieldRegenRate")
    key_guid = guid_of_ref(ship.get("keystone"))
    if key_guid:
        key_path = guids.get(key_guid)
        if key_path is None:
            die(f"{path.name}: keystone guid {key_guid} is not under Prefabs/ or Settings/")
        keystone = key_path.stem
    else:
        keystone = "-"
    hp = scale(hp, bonus[0], False, path.name)
    speed = scale(speed, bonus[1], False, path.name)
    yaw = scale(yaw, bonus[3], False, path.name)
    shield = scale(shield, bonus[4], False, path.name)
    regen = scale(regen, bonus[5], False, path.name)
    delay = scale(delay, bonus[6], True, path.name)
    return Hull(path.stem, hp, shield, delay, regen, hp + shield, speed, yaw, mass, keystone, bonus_text(bonus))


def prefab(assets: Path, *parts: str) -> Path:
    path = assets.joinpath(*parts)
    if not path.is_file():
        die(f"missing {path}")
    return path


def enemy_weapons(assets: Path) -> list[Path]:
    folder = assets / "Prefabs/Weapons/Enemies"
    if not folder.is_dir():
        die(f"missing {folder}")
    paths = set(folder.rglob("*.prefab"))
    for name in ("VeilRippers.prefab", "EliteMissiles.prefab"):
        paths.add(prefab(assets, "Prefabs/Weapons", name))
    return sorted(paths, key=lambda item: item.stem)


def render(title: str, headers: list[str], rows: list[list[str]], markdown: bool) -> str:
    lines = [f"## {title}", ""]
    if markdown:
        lines.append("| " + " | ".join(headers) + " |")
        lines.append("| " + " | ".join("---" for _ in headers) + " |")
        for row in rows:
            lines.append("| " + " | ".join(row) + " |")
    else:
        widths = [len(header) for header in headers]
        for row in rows:
            for index, cell in enumerate(row):
                widths[index] = max(widths[index], len(cell))

        def paint(row: list[str]) -> str:
            return "  ".join(cell.ljust(widths[index]) for index, cell in enumerate(row))

        lines.append(paint(headers))
        lines.append(paint(["-" * width for width in widths]))
        for row in rows:
            lines.append(paint(row))
    lines.append("")
    return "\n".join(lines)


def dash(value: Decimal | None, suffix: str = "") -> str:
    if value is None:
        return "-"
    return fmt(value) + suffix


def collect(root: Path, markdown: bool) -> str:
    assets = root / ASSETS
    if not assets.is_dir():
        die(f"{root} has no Unity assets at {ASSETS.as_posix()}")
    guids = guid_map(assets)
    step = fixed_step(root)
    bonuses = elite_bonuses(assets, guids)
    zeros = [Decimal(0)] * 7
    primaries = [load_gun(prefab(assets, "Prefabs/Weapons", f"{name}.prefab"), guids) for name in PRIMARIES]
    ordnance = [load_gun(prefab(assets, "Prefabs/Weapons", f"{name}.prefab"), guids) for name in ORDNANCE]
    for gun in ordnance:
        if gun.kind not in ("missile", "grenade", "ion", "harpoon"):
            die(f"{gun.name}: expected ordnance, found {gun.kind}")
    hulls = [load_hull(prefab(assets, "Prefabs/Ships", f"{name}.prefab"), guids, bonuses.get(name, zeros))
             for name in PLAYER_HULLS + ENEMY_HULLS]
    for name in ("ValisElite", "BulwarkElite", "NightshadeElite"):
        if name not in bonuses:
            die(f"{name}: no elite profile mods")
    enemies = [load_gun(path, guids) for path in enemy_weapons(assets)]
    logs = {gun.name: simulate(gun, TTK_CAP, step) for gun in primaries}
    windows = [Decimal(2), Decimal(5), Decimal(20)]
    enemy_hulls = [hull for hull in hulls if hull.name in ENEMY_HULLS]

    primary_rows = []
    for gun in primaries:
        log = logs[gun.name]
        primary_rows.append([
            gun.name, shot_cell(gun), cycle_text(gun),
            *[fmt2(damage_at(log, window) / window) for window in windows],
            dash(gun.speed), fmt(gun.reach),
        ])
    ttk_rows = []
    for gun in primaries:
        log = logs[gun.name]
        ttk_rows.append([
            gun.name,
            *["never" if (kill := time_to_kill(log, hull.ehp)) is None else fmt2(kill) for hull in enemy_hulls],
        ])
    ordnance_rows = []
    for gun in ordnance:
        if gun.rounds:
            ammo = str(gun.rounds.max_ammo)
            reload = "never" if gun.rounds.reload <= 0 else f"{fmt(gun.rounds.reload)}s {REFILL[gun.rounds.refill]}"
        else:
            ammo, reload = "-", "-"
        ordnance_rows.append([
            gun.name, ammo, reload, f"{fmt(gun.fire_rate)}s", dash(gun.speed),
            dash(gun.arming), dash(gun.fuse), dash(gun.radius), effect_text(gun),
        ])
    ship_rows = [[
        hull.name, fmt(hull.hp), f"{fmt(hull.shield)} / {fmt(hull.delay)} / {fmt(hull.regen)}",
        fmt(hull.ehp), fmt(hull.speed), fmt(hull.yaw), fmt(hull.mass), hull.keystone, hull.mods,
    ] for hull in hulls]
    enemy_rows = []
    for gun in enemies:
        if gun.rounds:
            reload = "never" if gun.rounds.reload <= 0 else f"{fmt(gun.rounds.reload)}s {REFILL[gun.rounds.refill]}"
            ammo = f"{gun.rounds.max_ammo} / {reload}"
        else:
            ammo = "-"
        enemy_rows.append([
            gun.name, shot_cell(gun), f"{fmt(gun.fire_rate)}s",
            "-" if gun.charge is None else f"{fmt(gun.charge.time)}s",
            ammo, dash(gun.speed), fmt(gun.reach),
        ])
    blocks = [
        f"fixed step {fmt(step)}s. Burst DPS is damage landed with the trigger held. "
        f"TTK is the clock of the shot that reaches hull + shield; shots hit, the shield does not regen, travel time is ignored.",
        "",
        render("Player Primaries",
               ["Weapon", "Shot", "Cycle", "2s DPS", "5s DPS", "20s DPS", "Speed", "Range"],
               primary_rows, markdown),
        render("Min Theoretical TTK",
               ["Weapon", *[hull.name for hull in enemy_hulls]],
               ttk_rows, markdown),
        render("Player Ordnance",
               ["Weapon", "Ammo", "Reload", "Cooldown", "Speed", "Arming", "Fuse", "Radius", "Effect"],
               ordnance_rows, markdown),
        render("Ships",
               ["Ship", "HP", "Shield max/delay/rate", "EHP", "MaxSpeed", "MaxYawRate", "Mass", "Keystone", "Mods"],
               ship_rows, markdown),
        render("Enemy Weapons",
               ["Weapon", "Shot", "Fire rate", "Charge", "Ammo / reload", "Speed", "Range"],
               enemy_rows, markdown),
    ]
    return "\n".join(blocks)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Print the live combat matrix.")
    parser.add_argument("--root", type=Path, default=None, help="repo checkout (default: this file's repo root)")
    parser.add_argument("--markdown", action="store_true", help="GitHub tables instead of aligned text")
    args = parser.parse_args(argv)
    root = (args.root if args.root is not None else Path(__file__).resolve().parents[2]).resolve()
    if not root.is_dir():
        die(f"{root} is not a directory")
    sys.stdout.write(collect(root, args.markdown))
    return 0


if __name__ == "__main__":
    sys.exit(main())
