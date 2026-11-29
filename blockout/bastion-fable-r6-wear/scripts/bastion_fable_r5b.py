"""Bastion props round 5b (an unpublished step that round 6 builds on): the round 5 wear pass made bold enough to read at game size, and extended to the three
props round 5 barely touched (relay, clan standard, caltrops). No shape changes; the bake is unchanged.

- About six plates in ten now carry wear, and some are swapped whole: bare dark steel where the paint is gone,
  or a bone replacement plate.
- Worn edges bite deeper, dents and scorches are larger.
- Relay: a scorch, pocks and two more crooked patches on the armoured arc. Standard: the banner's paint has a burn
  hole, a stain and a stitched patch. Caltrops: every third spike has lost its paint to bare steel.

Runs on top of ../../bastion-fable-r5-wear/scripts/bastion_fable_r5.py:
  blender -b --factory-startup --python bastion_fable_r5b.py -- <out dir> <dir with Vanguard + Asteroid blends> [tag ...] [vignette] [quick]
"""
from pathlib import Path

_r5b = Path(__file__).resolve()
_r5_path = _r5b.parents[2] / "bastion-fable-r5-wear" / "scripts" / "bastion_fable_r5.py"
_r5_text = _r5_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r5_path)
exec(compile(_r5_text, str(_r5_path), "exec"), globals())
__file__ = str(_r5b)


def _edge(u, v, seed, sides, grow=0.0):
    """Where paint has worn off along the named sides: deeper and blockier than round 5."""
    m = np.zeros(u.shape, bool)
    for i, side in enumerate(sides):
        d, t = {"b": (v, u), "t": (1 - v, u), "l": (u, v), "r": (1 - u, v)}[side]
        width = 0.08 + 0.2 * (_hash(t * 4, seed + i) > 0.45) + 0.14 * (_hash(t * 9, seed + i + 5) > 0.7)
        m |= d < width + grow
    return m


WORN["dent"] = lambda u, v, c: (c, [(_mul(c, 1.3), _blot(u, v, 1, 0.45, 0.55, 1.7, 0.5) < 0),
                                     (_mul(c, 0.6), _blot(u, v, 1, 0.53, 0.47, 1.6, 0.5) < 0)])
WORN["wornc"] = lambda u, v, c: (c, [(_mul(c, 0.62), _edge(u, v, 3, "b", 0.03) | (u + v < 0.72)),
                                      (BARE, _edge(u, v, 3, "b") | (u + v < 0.64))])
_PICK = {0: "worna", 1: "bare", 3: "wornb", 5: "dent", 6: "bone", 8: "wornc"}


def facet(b, mat, r0, z0, r1, z1, k, n=8, phase=0.5, su=0.85, sv=0.85, proud=0.1, thick=0.15):
    """Hull plates: about six in ten red, oxblood and bone plates are worn, dented, bare steel or a bone spare."""
    _facet_count[0] += 1
    kind = _PICK.get(_facet_count[0] * 7 % 10) if mat in ("red", "oxblood", "ivory") else None
    if kind is None or abs(r0 - r1) + abs(z0 - z1) < 0.3:
        return _plain_facet(b, mat, r0, z0, r1, z1, k, n=n, phase=phase, su=su, sv=sv, proud=proud, thick=thick)
    if kind in ("bare", "bone"):
        swap = {"bare": "steel", "bone": "ivorydk"}[kind] if mat != "ivory" else "steel"
        return _plain_facet(b, swap, r0, z0, r1, z1, k, n=n, phase=phase, su=su, sv=sv, proud=proud * 0.7, thick=thick)
    if mat == "ivory":
        kind = "chip"
    facet_paint(b, f"{kind}:{mat}", r0, z0, r1, z1, k, n=n, phase=phase, su=su, sv=sv, proud=proud, thick=thick)


_r5_facet_mark, _r5_mark = facet_mark, mark


def facet_mark(b, key, r0, z0, r1, z1, k, su=0.5, sv=0.5, **kw):
    if key.startswith(("scorch", "pocks")):
        su, sv = min(0.95, su * 1.35), min(0.95, sv * 1.35)
    _r5_facet_mark(b, key, r0, z0, r1, z1, k, su=su, sv=sv, **kw)


def mark(b, key, centre, u, v):
    k = 1.4 if key.startswith(("scorch", "pocks", "scratch")) else 1.0
    _r5_mark(b, key, centre, Vector(u) * k, Vector(v) * k)


_r5_painters = _painters


def _painters():
    d = _r5_painters()
    old = d["banner_red"]

    def banner(u, v):
        burn = _blot(u, v, 5, 0.58, 0.3, 0.55)
        return (RED, [("#6B1B26", (v < 0.2 + 0.06 * np.sin(u * 14)) & (u > 0.15)), (BONE, old(u, v)[2]),
                      ("#B5A186", (np.abs(u - 0.36) < 0.06) & (np.abs(v - 0.74) < 0.1)),
                      ("#4F1820", burn < 0.08), (SOOT, burn < 0)])

    d["banner_red"] = banner
    return d


_spike_count = [0]


def spike4(b, d, length, r):
    """As round 4, but every third spike has lost its paint: bare steel root, dull bone tip."""
    _spike_count[0] += 1
    bare = _spike_count[0] % 3 == 0
    root, band, tip = ("steel", "steeldk", "ivorydk") if bare else ("red", "ivory", "ivory")
    d = Vector(d).normalized()
    can(b, "steeldk", d * 0.3, d * 0.58, [(r * 1.15, 0), (r * 1.15, 0.28)], sides=4, phase=0.5)
    can(b, root, d * 0.58, d * (0.58 + length * 0.42), [(r, 0), (r * 0.7, length * 0.42)], sides=4, phase=0.5)
    can(b, band, d * (0.58 + length * 0.42), d * (0.58 + length * 0.56), [(r * 0.72, 0), (r * 0.62, length * 0.14)],
        sides=4, phase=0.5)
    can(b, root, d * (0.58 + length * 0.56), d * (0.58 + length * 0.68), [(r * 0.6, 0), (r * 0.5, length * 0.12)],
        sides=4, phase=0.5)
    can(b, tip, d * (0.58 + length * 0.68), d * (0.58 + length), [(r * 0.5, 0), (0.03, length * 0.32)], sides=4,
        phase=0.5)


_r5_relay = relay


def relay(b, rocks=None):
    """Relay, worn: a scorch, pocks and three crooked patches on the armoured arc, a chipped bone block, a lantern."""
    _r5_relay(b)
    b.begin("Relay ring")
    with b.push(R("X", 14)):
        for key, a, size in (("scorch_red", 165, (0.4, 0.62)), ("pocks_red", 110, (0.36, 0.5))):
            r, t = polar(1, a), polar(1, a + 90)
            _r5_mark(b, key, polar(1.88, a, 0.445), r * size[0], t * size[1])
        for mat, a, turn in (("ivory", 140, -11), ("steel", 228, 9)):
            r, t = polar(1, a), polar(1, a + 90)
            patch(b, mat, polar(1.88, a, 0.44), r * 0.34, t * 0.42, turn=turn)
        r, t = polar(1, -3), polar(1, 87)
        _r5_mark(b, "chip:ivory", polar(1.84, -3, 0.262), r * 0.42, t * 0.7)


PIECES["relay"] = (relay, 7.0, "BASTION PROP  /  RELAY", relay.__doc__)
PIECES["clan-standard"] = (clan_standard, 9.0, "BASTION PROP  /  CLAN STANDARD",
                           "Standard, worn: the banner's paint has a burn hole, a stain and a stitched patch; patches on the spar.")
PIECES["caltrops"] = (caltrops, 10.0, "BASTION PROP  /  CHAINED CALTROPS",
                      "Caltrops, worn: every third spike has lost its paint to bare steel; patches on the cores.")

main()
