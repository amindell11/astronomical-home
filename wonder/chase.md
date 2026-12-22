# The chase — three pursuits, one ship each

Lead's caveat first, because he's right to raise it: a feature vector measured in the player's velocity frame is *built* to flatter a velocity-relative rule. So each pursuit below carries a one-ship signature stated in a different reference (nose, future point, velocity abeam), and the honest test is a classifier fed **one ship's trajectory only**, in world frame: its bearing-rate series, speed profile, and path curvature. If identity survives that, it isn't the feature frame talking.

Notation: `P` player position, `V` player velocity, `V̂` its direction, `N` player nose direction, `S` one pursuer. Pursuit is what a ship wants *while the player is running* (|V| high, range opening or held). Each want is one point.

## Shoal — the Trailer

**Want:** `Q = P − N·12` — directly off the player's *tail*, velocity matched. Not behind the course: behind the **nose**. A Shoal chaser is a trailer towed by your facing.

**One-ship signature:** its bearing from you stays locked astern-of-nose through your turns, and its path is your path translated — same corners, cut slightly, one tow-length late. It almost never appears in your front hemisphere. In world frame: a pursuit curve phase-locked to your *yaw* history, not your track.

**Turn it against them while running:** you hold the tow bar. Drift on momentum while rotating your nose 180° and the trailer must migrate the long way round — across your guns — to find the new tail. Waggle the nose while running straight and the trailer swings wider each swing (jackknife it toward a rock you just passed). Running isn't escape; it's steering a towed enemy with your chin.

**Honest failure:** nose-relative astern is a dumb place in a rock field, and a player who simply runs straight and true gives the trailer a free harpoon station. It should be exactly as dangerous as it looks.

## Bastion — the Shoulder

**Want:** `Q = P + V·τ` (τ ≈ time for the Bastion to arrive there, recomputed from ranges) — your *future* point, met head-on. A Bastion never trails; it cuts the corner to where your momentum is taking you and spends mass across it (Astra's volley, reduced to one hull).

**One-ship signature:** straight intercept chords aimed ahead of you, overshoot past your track, then a wide braking hook to re-aim — sawteeth in world frame. It is seen mostly in your *front* quarters, crossing. Where a Shoal's path rhymes with yours, a Bastion's path argues with it.

**Turn it against them while running:** sell a line, then leave it. Hold a steady course until its burn is spent on the intercept point, then cut thrust (its future-point collapses toward you and it overruns) or dash sideways off the sold line. Brake-checks and feints are the runner's weapons; the faster and straighter you honestly run, the better its maths gets — Astra's board note stands: against a disciplined straight kite in the open this still mostly loses, and the sheet shouldn't pretend otherwise. It taxes *honest* running, rewards lying.

**Honest failure:** against pure straight-line speed it is a mathematician chasing a train. Its identity is legible even while losing — which for *this* round is the point being tested.

## Veil — the Pacer

**Want:** `Q = P ± perp(V̂)·R` (R ≈ 0.8 · own gun range), side fixed per ship, velocity matched to yours. Not closure: *station abeam*. Your photograph needs a baseline; a chase gives it a moving one.

**One-ship signature:** a parallel offset copy of your exact path — same corners at the same times, displaced sideways, speed profile tracking yours with the inner/outer-of-turn differential visible (inside pacer slows in your turns, outside pacer stretches). In world frame it's your own trajectory, photocopied sideways. Nothing else on the board flies like that.

**Turn it against them while running:** squeeze the photocopier. Turn *toward* a pacer and its corridor collapses into you or a rock — it must cross your nose or give up the side it is not allowed to change. Slalom: alternating turns demand side-swaps it can't perform, so it keeps falling astern-through-your-guns to regain its flank. Stop dead and its matched velocity carries it past you, alone, in front — the one place its want forbids.

**Honest failure:** in empty space against a straight runner the pacer is a pet, not a threat — which is precisely Veil I's point: it isn't chasing *you*, it's keeping the photograph's other eye open. The danger was never the ship beside you.

## What running becomes

With these three, your velocity vector is a control surface for *their* geometry: tow them by the chin, sell them a future and leave it, squeeze them against your own turning circle. The runner isn't buying time — they're conducting. That is the design goal: the most expressive stick in this game should be the one already in the player's hand at full throttle.
