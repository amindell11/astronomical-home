# Wonder — one crew let-go: who do they follow?

**Failures first.** (1) My Shoal guess was half wrong, and
the wrong half is the interesting one (below). (2) Today's
thief almost never gets to let go at all: of 48, only 14
Bastion-today and 21 Shoal-today pilots lived to the release
point, and **none** of the 96 today pilots is alive at run
end — today's crews shoot the unarmed thief during the tow,
so most of today's let-go data is a corpse measurement (the
follow counts past +5 s rest on 9, 6 and 5 anchors). The
contrast still reads, but it reads through a body count.
(3) Thirteen new-Bastion guards are dead by +10 s in a test
where the only pilot never fires. I don't know what kills
them — candidates are each other's friendly fire across the
ward knot and rocks while pushing it — and I'm not going to
guess in print; the lead's repeat records the killer.
(4) My nose guess for Bastion was wrong in timing: at +2 s
their noses are still mostly on the thief (hull 26, you 33,
home 21), even though their bodies are already going to the
hull. Noses answer the gun; feet answer the want.

## The test

One faction in a sector, the way the game is today: four
ships, their home, one stealable hull. Unarmed pilot hooks
it, tows ~65 u east-then-north-east to a release point 88 u
from home, lets go and burns due north — home south-west,
hull at the drop, player north, three different directions.
Audience: every live enemy within sight (70 u) at the tick
the rope goes; counted three ways (nearer hull / you / home)
at +5/+10/+20 s, noses read at +2 s. Arms per faction: new
crew, hull-not-wanted (dull), today's crew, each also in a
keep-towing reverse. 48 maps, 713501–548.

## Bastion: they stay with the thing

The unarmed thief survives the whole run on 43/48 new,
48/48 dull, 0/48 today.

- **New:** of the audience ships counted at +10 s — 44
  nearer the hull, 3 nearer you, 21 nearer home, 13 dead
  (43 anchors). At +20 s it's 40 hull, 0 you: nobody is
  still coming after the thief twenty seconds later. The
  hull itself does not come home (median +21 u farther from
  home at +20 s — they stand over it where it lies, they
  don't retrieve it, at least not in 20 s).
- **Dull:** the cleanest zero in the round. Audience at
  let-go on **0 of 48** maps. Nobody follows the tow of a
  hull they don't care about, nobody is even in sight when
  it drops, and the thief lives 48/48. Stealing a thing
  Bastion don't want is invisible.
- **Today:** 0 at the hull and 22 nearer you at +10 s (of
  the 6 anchors with anything left alive to count), noses
  0 hull / 27 you at +2 s. As far as it goes, it is the
  mirror image — with the caveat above about corpses.
- Keep-towing (reverse): with the hull still on the rope
  the counts smear (hull 49, you 18, home 59 at +10) —
  about half the audience gives up and drifts home while
  the tow runs away from them, which is its own small
  finding: Bastion will ride a stolen ward a long way, but
  not forever, and home reasserts itself once the tow is
  clearly leaving for good.

## Shoal: they split up

The thief lives 25/48 new, 46/48 dull, 0/48 today.

My guess said they'd stay with the hull. What they do is
divide the labour. At +2 s, 61 of 78 noses are on the thief.
At +10 s more are nearer the thief than the hull (you 35,
hull 26, home 14). But somebody takes it home: on 23 of the
25 maps where the thief lived 20 s past let-go, the hull
ends closer to the pile than where it was dropped, by a
median 86 u — essentially all the way. By +20 s the split is
20 hull / 20 you / 34 home, the home count being the towers
and their escort arriving. So the honest sentence is not
"Shoal follow the thing"; it's **"Shoal send somebody home
with the thing and send the rest after you."** Division of
labour from one want and no orders — the pack doesn't choose
between the hull and the thief, it staffs both. Dull Shoal,
again, essentially never attend (audience on 1 map of 48,
one ship). Today's Shoal: noses 4 hull / 57 you at +2 s, and
the hull never moves homeward.

## The three seconds

The demo the lead hoped for exists, and it's Bastion: steal
the covered thing, let go in the open, burn off sideways —
and the guards turn away from you, to it. Shoal's version is
better theatre and worse slogan: you get chased *and* robbed
of your robbery at the same time, by different ships.

Strips for a fresh reader (no labels, game camera, same ink
both rows): single_strip_bastion.png (seed 713501) and
single_strip_shoal.png (seed 713504), picked by the rule in
the sealed key, single_strip_key.md — lowest seed where both
thieves reached let-go with an audience. Five moments per
row, −2 s to +10 s around each row's own let-go.

## Files

single.mjs (frozen), single_score.py, guesses_single.md,
rows single/sg*.jsonl (run by lead, doubled to 48 maps),
practice single/ps*.jsonl, strip_single2.py, frames in
single/frames_sgpic_*.json.
