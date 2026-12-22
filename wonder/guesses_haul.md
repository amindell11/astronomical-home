# Wonder — you're a hull too: guesses (before any haul run)

Worked out from the brain's own arithmetic (lead/shoal_blame,
the shared copy of Neon's H). The hero is already priced as a
future hull: `eHero = host × heroHullVal × pKillHero`, where
heroHullVal decays once the hero is >45 u from the pile. So a
hero killed far from the pile is worth *less* than the same
hull delivered intact, and killing is only priced when
hostility makes the shooting likely to land. That gives the
kidnap its niche without any new want and without a phase:

**One added term, same currency.** In my copy
(shoal_kidnap.mjs), capture adds eCap beside eHero: the same
2.8 corpse value, *undiscounted* by distance-to-pile,
discounted instead by pDeliver for hauling the live ship
(reach time + haul time, decayed by the same being-shot
lambda the brain already computes for itself). The existing
tether machinery does the rest: the hero becomes a tow
candidate at the same <11.5 u hook range as any hull, on the
game's own 6.5 s trawl rope, re-hooked like any tow. A ship
hauling the hero is just a ship whose tow fights back, and
the planner picks capture over shooting exactly when the
arithmetic says a delivered hull beats a probable corpse:
close, screened, far from the pile. "Worth more alive" =
worth more *delivered*: alive is the only state that can be
hauled. If he dies on the rope the value mostly survives as
a corpse near the pile — I am not suppressing their guns,
so that conflict stays in and gets measured.

Controls: shootonly (same brain, capture off — today's
Shoal behaviour in this sky), hooknowant (today's brain plus
harness trawl hooks with no want behind them — what the game
does today). Stripped = roped hero reaches the pile radius;
that's the end of the run and of you.

Pilot policies, same crossing (south to north through their
workplace) until roped: passive (hands off), shoot (armed,
both hands' human wrapper at typical), rock (steer for the
nearest rock), drag (full thrust away from the pile), bait
(tow a wanted wreck from the start; when hooked, throw it at
the tug and run). Practice 7159xx; scored 715001+ if it
survives practice.

## Guesses

1. Kidnap hooks happen without hostility: on most crossings
   the first hook lands before the first shot at the pilot,
   because capture isn't gated by `host` and shooting is.
2. Time on rope: passive pilots are hauled in on most maps
   (stripped ≥30/48 eventually scored); median continuous
   rope time 8–15 s with re-hooks. If passive mostly walks
   out after one 6.5 s rope, the whole thing is a nuisance,
   not a threat — kill criterion.
3. Steer on the rope: with thrust halved (the game's own
   roped-ship rule), drag and rock policies still change
   where you end up (velocity-goal alignment clearly above
   passive), but neither escapes outright more than ~1/4 of
   hauls; the rope wins slow arguments.
4. Shoot-the-tug is the reliable out (escape ≥60% of hauls)
   but converts kidnappers into shooters (harm → hostility):
   total damage taken ends higher than bait's.
5. **Bait is the one that matters:** throwing a wanted hull
   at the tug buys release on ≥50% of hauls — the tug (or a
   mate) goes for the easier hull because the planner prices
   a loose hull already here above a fighting one on a rope.
   If bait does nothing, "offer them something they want
   more" is false in this arithmetic and the kidnap has no
   elegant out, only violent ones.
6. Infuriation check: if median *unsteerable* time per haul
   (rope on, alignment near zero despite input) exceeds ~6 s
   with nothing the player does changing the outcome share,
   I'll call it miserable and recommend killing it, per the
   brief — a ten-second cutscene where the controls lie to
   you is worse than dying honestly.
