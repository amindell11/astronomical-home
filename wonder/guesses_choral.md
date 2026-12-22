# Wonder — Choral guesses, written before opening lead/choral/guess.md

Mechanism as I will build it: today's planner unchanged. Each ship has a
phase (0..1 of its own period, ~1.85–2.15 s, different per ship). The gun
may fire only in the first 35% of the cycle after the peak. Thrust/strafe
scale by a raised-cosine pulse on phase with a floor (floor chosen in
practice as the lowest that doesn't add rock deaths; my guess 0.3).
Coupling is pulse-coupled, through perception only: when a ship perceives
a muzzle flash (a shot spawned within sight 70 u with a clear line,
anybody's, the hero's included), its phase is kicked by
−eps·sin(2π·phase), eps≈0.06 per flash — advance if the peak is near,
delay if it just passed. Hits and kills within earshot kick harder
(eps≈0.15, falling off with distance). Nobody reads anybody's clock.
Deaf = eps 0, everything else identical, same duty share. Metronome =
one shared phase at the mean period, immune to flashes.

## Q1 — do they lock?
- Choral: circular concentration R of shot times (modulo best-fit period
  1.5–2.5 s, 10 s windows) crosses 0.7 at a median of ~15–25 s into the
  fight and stays there; deaf stays under 0.4 all fight.
- Total enemy shots: choral within ±15% of deaf (nobody just shoots less).
- Kill criterion Q1: choral R in the last third of the fight does not beat
  deaf by ≥0.25 at the median, or total shots differ by >25%.

## Q2 — conducting (the finding)
- Hero fires at empty sky every Tc for 20 s, then stops. Enemy shot phase
  relative to Tc: concentration during conducting ≥0.6 at the median for
  Tc inside roughly 1.6–2.5 s (within ~±25% of the natural ~2.0 s);
  outside that tongue it fails — I guess 1.4 s and 2.7 s do NOT entrain.
- After the hero stops, they hold the conducted tempo (best-fit period
  within 5% of Tc) for at least 10 s in the majority of entrained fights,
  then drift back toward their own over the next ~20 s.
- Random-times control (same shot count): no entrainment (R to any Tc
  grid stays at deaf-like levels). Metronome arm: conducting does nothing,
  by construction — included so "shared metronome plays the same" can be
  falsified on Q3/Q4 numbers, not asserted.
- Kill criterion Q2 (whole idea): conducted concentration minus
  random-control concentration < 0.2 at the median for every Tc tried,
  OR they abandon the tempo within 3 s of the hero stopping. If either,
  the Choral is a volley timer and I will write that.

## Q3 — does listening pay?
- Off-beat pilot (screen flashes only, 0.3 s late, best10/typical hands)
  takes 20–35% less damage than the same pilot with its beat estimate
  shifted by a random offset each fight; kills roughly equal (±10%);
  alive more often by ≥8 points at typical.
- Kill criterion Q3: damage difference inside ±10% both ways → the clock
  is decoration for play, whatever Q1/Q2 say.

## Q4 — conducting vs listening
- Conduct-then-use beats listen-only on damage taken by a further
  10–20%, because the conductor picks a slow tempo (longer troughs) and
  knows the phase exactly instead of estimating it. If Q4 ≤ Q3, the
  honest write-up is "listen, don't conduct" — still a finding, a lesser one.

## Q5 — odd things I expect to see before measuring
- Killing one mid-chord: the death kick tears the next volley, then they
  re-lock a few cycles later at a slightly different tempo (the dead
  ship's period leaves the average).
- Two groups: I have only one crew of 4–5; if the stage splits them for
  long enough they may hold two phases and produce double-time shots
  where they overlap. I will look at per-ship shot phases for bimodality
  rather than stage a second crew this round.
- A missile/percussive burst mid-fight acts as a conductor who only hits
  once: a local phase tear that heals from the edges inward.
