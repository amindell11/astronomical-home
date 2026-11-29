# Lathe RCS jet, pass 2, stills (#1785)

These are stills only. The same lathe mesh as `../2026-11-29-rcs-jet-baked/`, with these changes:
- 1.6× size
- core and mid alpha now true; colour converted from sRGB, then boosted by HDR (core ×2.5, mid ×1.5)
- about a 1 px fwidth edge on the mid and core bands
- a gaussian glow, widest at the nozzle
- roll-jet nozzles moved out to the hull skin

The nozzle offsets were mesh-probed on Vanguard: 0.06–0.09 u. All of Valis's probes missed, so it used a 0.3 u fallback, which is too far out. That exaggerates its pokes.

- **Underside bleed-through:** none.
- **Level roll jet:** now reads, as a bright dot in a disc.
- **Known problems:**
  - the glow at the nozzle ends in a hard-edged disc
  - the whole jet runs hotter than the tuner
  - the rim haze is lost behind the glow
