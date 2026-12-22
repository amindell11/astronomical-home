# Round 18 strips — key (the pictures carry no labels)

## Scored strips (strip18s_*.png, strip18b.py)

From scored maps (friendly fire on), re-flown with recording
only and verified identical to the scored rows. Earliest seed
per handle with a two-way war, a completed drop and a live
pilot. Hulls are nose-triangles (white = player, orange =
Bastion, pink = Shoal, cyan = Veil, grey triangles = dead
hulls being towed or drifting); the white-outlined square is
Bastion's ward; every tow rope in the world is a pale straight
line between two hulls — it appears in both rows, since Shoal
tow their own hulls whether or not the player steals anything;
pale dots are shots in flight; X is a dead ship; faint lines
are trails. Top row handle, bottom row empty twin, six panels.

- strip18s_bs.png — blanket to Shoal, seed 705001, panels at
  10/30/45/55/75/110 s. The square travels from the orange
  cluster (right) to the pink pile (left); orange follows it
  in and dies there 3 of 4.
- strip18s_bv.png — blanket to Veil, seed 705004, panels at
  10/28/40/50/70/105 s. The square ends up inside the cyan
  tangle (top); orange climbs after it and all 4 die on the
  way in, X's under the patch.
- strip18s_dinner.png — dinner on the deck, seed 705002,
  panels at 5/12/21/32/55/95 s. Pink streams east to the
  orange deck (right) and dies there and on the road home.

## Practice strips (strip18_*.png, strip18.py)

Practice fights only, friendly-fire rule OFF (as all round-18
practice ran). Each strip is two rows of six panels: handle on
top, its empty twin (same flight, same dark, no hook) below.
White dot and trail is the player, who never fires. Orange is
Bastion, pink is Shoal, cyan is Veil, grey is a dead hull; the
larger grey dot is Bastion's ward. A dot is a live ship, an X a
dead one; faint lines are where each ship has been. North is up.
Bastion's home is lower right, Shoal's pile lower left, Veil's
patch top middle. Regenerate with strip18.py from the
frames_strip_*.json files in match18/.

- strip18_bs.png — blanketshoal, seed 700101, panels at
  10/35/48/60/85/120 s. Top: the ward is towed the length of the
  map and let go at the pile edge at 48 s; orange follows it in
  and the fight knots around the pile (Bastion lose 3, Shoal 2).
  Bottom: same flight empty; orange never leaves home.
- strip18_bv.png — blanketveil, seed 700101, panels at
  10/40/60/72/90/120 s. Top: the ward is let go inside the cyan
  patch at 60 s; orange climbs in after it and dies there
  (Bastion lose all 4, Veil none). Bottom: orange stays home.
- strip18_dinner.png — deckdinner, seed 700103, panels at
  5/12/21/35/60/100 s. Top: pink streams east along the tow and
  the fight knots on Bastion's deck, lower right (Bastion lose 1,
  Shoal 3). Bottom: same flight with no hull; nobody follows,
  and the only later fight is Shoal drifting into Veil on their
  own business.

## What you would SEE that tells you it's about to work

Honest limit first: my pilot lets go and runs 100+ u away to go
dark, so in both blanket fights the first shot lands 90–125 u
behind the player, off screen. A human who went dark at the
drop instead of fleeing would see it; my pilot would only hear
about it. The tell is earlier, and it is on screen:

- blanketshoal / blanketveil (one tell, both addresses): during
  the tow the Bastion guards are already on you — nearest guard
  14–15 u behind in both practice fights, four orange hulls
  riding the thing you're dragging — and when you let go they
  keep coming past the halfway line instead of turning for home.
  If they break off at halfway, it isn't working; if they're
  still behind the ward when it stops, it already has.
- deckdinner: you don't have to read anything subtle — Bastion
  opens fire over your shoulder before you've let go (first
  Bastion–Shoal hit at 11 s, drop at 20 s on this map), because
  the Shoal chasing your tow are pointing their noses at the
  deck you're flying into.
- flaredeck: I can't write this sentence. Nothing ever came
  into view: on every practice map the closest a Veil came to
  Bastion was 66 u, with or without the missiles. There is no
  tell because there is no approach.
- borrowguard: you would see the thrown guard land on the pile
  and every Shoal nose swing onto it — but in practice that's
  where it ends (2 hits, one way, on its best map). The tell
  promises a war the guard won't join, so it isn't a tell,
  it's a tease.
- borrowveil: the dragged watcher burns against the rope the
  whole way — a lit engine being pulled sideways — and Veil
  noses track it across the patch. On 5 of 6 practice maps
  that ended in a Bastion–Veil exchange starting a median
  17 s in, often before the drop. The tell is real but the
  fight starts around you, which is why the pilot kept dying
  in it (Veil the top killer).
