# Wonder — you're a hull too, v1: the haul works, the offer doesn't

**Failures first.** The bait result is dead, killed by the
two controls I didn't build. Out alive of 48: passive 1,
keep flying 30, throw a wanted hull 31, throw an unwanted
hull 34. Bait minus fly is +1 [−7, +9]; bait minus unwanted
is −3 [−9, +3]. My practice headline ("bait gets out 9 of
10") was flying north doing the work, with a wreck
along for the ride. The mechanism is in my own brain diff
and I should have seen it: in the tow block, candidates are
only weighed when a ship is *not* already towing. A ship
holding you never prices another hull — bait was picked up
43 of 43 times, always by a different ship, while the one on
the rope held you until the 6.5 s rope ran out (longest rope
over 6.4 s on 19 bait maps, 24 dull, 21 just flying). I built
an offer that structurally cannot reach the ship it's made
to. Second failure, bigger than the first: capture as priced
abducts *everybody*. 47–48 of 48 crossings get hooked while
the same crew with capture off never touch you on any map.
One term turned a crew busy with its own work into a crew
that interrupts it for every passer-by, and that calm was
one of the better things about them.

What survives: the haul itself, as a threat with texture.
Passive is stripped 40/48 in about 2.3 s of rope — short,
decisive, not a cutscene. Shooting the tug is the worst verb
(4 out, 17 killed): the mates settle it. Rock gets out 16,
drag mostly buys a stalemate (28 stripped eventually, 13
timeouts at median ~4 s stretches — the miserable version
exists and it's the one where the player holds one key
forever). Hook-without-wanting (today's trawl) hooks
everybody too and kills 26 of 48 passive pilots, but never
hauls anyone anywhere on purpose.

So v1's honest summary: pricing the player as a hull makes
Shoal haul the player home, fast and legibly, with real outs
(fly, rock) — and the elegant out (offer something better)
does not exist yet, because the holder never re-prices. Both
fixes belong to round 21: the holder keeps pricing while
towing, and capture prices deliverability so a healthy
passer-by is mostly left alone.

## v2 (round 21): both fixes built, both fail practice

Built as specified: the holder re-prices visible loose hulls
against the prize on its rope and lets go for a better one
(switch event logged), and capture is multiplied by a
deliverability factor from the hero's damage and speed away
from the pile. Ten practice maps (716901–910), keep-flying
baseline, judged against kill criteria written before the
runs in guesses_haul2.md. It dies on two of three:

- **Healthy pilots are still hooked 10/10.** Deliverability
  pricing stops the *chase* but not the hook: the tow block
  hooks anything in reach opportunistically, and a crossing
  that passes the pile puts the hero in reach of ships who
  are there for other reasons (intrusion hostility brings
  them close to shoot; the hook is free). Pricing governs
  where the planner flies, not whether a ship already beside
  you takes the rope. To fix that, the hook itself would
  have to be priced — a gate, which is a phase wearing a
  price tag.
- **The dull offer frees as often as the wanted one**
  (out 7/10 each; switches happen in both). The holder does
  let go for a better hull now — the mechanism works — but
  "better" includes their own wreck at the pile and the dull
  lump you threw, because any loose hull at close range
  prices above a fighting prize. So the release is real and
  the *offer* still isn't about the want: throwing mass at
  the tug buys freedom whether or not anyone wants the mass.

What did work, for the record: the switch itself (holder
released for another hull in 7/10 bait-hurt practice runs),
and hurt pilots are hooked and hauled at least as much as
fresh ones (9/10 hooked, 4 stripped of 10) — the finisher's
*shape* is there, its gate isn't. Per the brief and my own
written criteria: haul is dead here. The scored 48 were not
run. Files: shoal_kidnap2.mjs, haul2.mjs (from the lead's
copy), guesses_haul2.md, practice rows haul2/q1_*.jsonl.
