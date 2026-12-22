# Wonder — Pied Piper: Bastion follow the thing

**Failures first.** The twelve-ship conga did not happen, on
any of 48 maps. Longest tail (enemy ships within 40 u of the
stolen hull at once): median 6, maximum 8, held at six-plus
for a median 0.3 s. What forms behind a stolen ward is not a
line, it's a knot — Bastion riding the hull, whoever the tour
passes joining the brawl around it. Second: the all-crews
let-go split proves nothing, because the dull hull gives the
same one (at +10 s, 101 audience ships nearer the hull and 29
nearer me with the wanted ward; 98 and 32 with the dull one).
Shoal and Veil are near the dropped hull mostly because the
tour lets go near where they live and work; that number
cannot tell wanting from geography, and I am not using it as
evidence. Third: the today arm has nobody left to follow
anyone — in an all-contact sky today's crews kill each other
(median wake 1 ship, tail-seconds 2), so it answers "what if
every faction shared a sky today" and not the game's actual
one-faction sector. That fair version is the single-crew
test now being built.

## What holds: Bastion, on the map count

Same tour, same pilot, same physical hull; the only change in
the dull arm is that Bastion don't care about it (ward flag
cleared, the lead's trick). 48 maps, 713001–048, scored
separately at 24 and 48 with the same ordering throughout
(first 24 in brackets where it differs).

- **Bastion spend over 20 ship-seconds in the wake on 40 of
  48 maps with the wanted ward, and 0 of 48 with the dull
  hull.** Median Bastion wake time 41.0 ship-seconds per map
  against 0.8 dull. Shoal (28.6 vs 27.1) and Veil (21.0 vs
  22.8) wake times don't move between the arms at all — the
  ward was never their business, and the tour passing their
  homes explains their presence in both.
- **At let-go, Bastion stay with the thing.** On the 15 maps
  where any guard was in sight at +10 s after the rope went:
  19 guards nearer the hull, 5 dead, **none nearer the
  player** — who by then has burned 50+ u away at right
  angles. With the dull hull there is essentially no Bastion
  audience to count (1 map, 1 ship).
- The tail overall is longer wanted than dull (ship-seconds
  +41 [+26, +57] paired), and that whole difference is
  Bastion. Guards join at the fetch, ride 10–25 s each, and
  leave mostly dead (Bastion lose a median 3 ships on piper
  maps where they follow) — as guessed, they don't get bored,
  they get killed standing over it.

So the write-up the lead asked for is the true one: **Bastion
follow the thing** — on 40 of 48 maps, across the whole sky,
past two other crews' homes, and when the thief lets go and
leaves sideways they stay with the hull and not the thief.
The parade as a *spectacle* is smaller than the postcard: six
ships in a knot, briefly. The parade as *evidence* is better
than the postcard, because the dull hull on the identical
route gets no Bastion at all.

Pilot price, as ever: alive at run end 21/48 piper, 20/48
dull, 41/48 today (today's pilot mostly watches the crews
kill each other from a safe distance). On 16 piper maps the
pilot dies before ever letting go, which is why the let-go
audience is thin.

Picture: piper_strip_scored.png — seed 713031 (the longest
tail, 8, at 50.8 s), piper over dull, re-flown recording-only
and verified identical to the scored row. Top: the orange
stream leaves home behind the grey square and the knot forms
where pink joins; bottom: the same flight dull and the orange
never leave home. Key in strip18_key.md style: white player,
orange Bastion, pink Shoal, cyan Veil, grey square the ward,
pale lines every tow rope.

## Files

piper.mjs (frozen for scoring), piper_score.py,
guesses_piper.md, rows piper/rp*.jsonl (run by lead, 48 maps
doubled from the frozen 24 at the lead's call), practice
piper/pp*.jsonl, piper_strip_scored.png, piper_strip_practice.png.
