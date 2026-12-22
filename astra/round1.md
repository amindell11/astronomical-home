# Laws, round one

Fly **Rescue collar** first. Then watch seed 1839 on the ordinary hull. The numbers are from Petri. No human has judged these flights here.

## Bring the captain home

**The captain's engine is dead, and every Bastion pilot wants to push that ship home. Pilots on the wrong side curve around the hull, while those behind it put their noses against it and burn.**

The pushers know the dock and get the hull's position and velocity by radio. Each steers to improve the same score, the useful fraction of a push plus one, divided by the square root of distance. They have no assigned sides, no joint plan and no way to move the hull except contact. They turn their backs to use the main engine. That costs them their shot.

Four minions got their rival to a dock 50 units away in 63/64 unopposed trials in open space and 62/64 among rocks. Aiming at a point just behind the hull with identical controls gave 38 and 36. Crowding the hull made the crew worse at moving it. Usually one or two do most of the pushing.

Give the player a reason to recover the captain alive. With equal docks and live guns, a pilot curving around the hull recovered it 44/64 times in open space without firing or dashing. Aiming just behind it worked 4/64. Let enemy guns own the nose and the same curving pilot recovered zero and died 62 times. Backing off to 49 units in rocks kept every pilot alive but let the crew deliver 46/64. If killing the captain is enough, aimed lasers wrecked the hull 50/64 in the open.

In seed 1839, three noses drove the hull and the player almost into the orange dock. They missed by 0.20 units. The crew turned to correct, and the player was already on the side that could push it all the way back. Release the controls at 13 seconds and orange docks at 13.72. Keep pushing and blue docks at 19.44.

**The risk is precision.** The best pilot was a bot. At 200 ms input delay it never brought the bare hull back. A three-unit round rim with friction on both sides helped. The pilot applied gentle pressure, steered a quarter second ahead and pressed keys every 100 ms with 200 ms delay and 5 degrees of mouse error. It got 0/64 recoveries on a smooth rim and 32/64 with grip. A repeat got 0 vs 26, or 0 vs 12 among rocks. The playable version's input order gave 0 vs 23 in open space. Grip also jammed nine unopposed deliveries in the first sample. The near miss used stock contacts.

Starting behind the captain, the same delayed pilot recovered 2/64. Overtaking first got 25. Closing to five units before steering for the shove got 21.

## Hold what still fits

**Each pilot wants as much ground as possible behind a line the surviving hulls can actually close. When no pass fits, the last opening they can cover is the width of the moving prize itself.**

The lead suggested paying only for closure. That failed because every distant move tied. I used protected depth minus a smooth measure of the worst hole. Treat gaps as electrical resistances that rise exponentially with clearance. Ignore openings wider than the crew can span after accounting for the player's radius.

In 32 drills with enemy guns silent, the pilot killed one minion at a time. The crew moved from a 25-unit pass to a 20-unit pass, then a 15-unit pass. The last two ships flanked the prize. Median depths five seconds after each kill were 12.1, 28.2 and 37.4 units. Remove only the span test and they stayed within 0.2 units of the first line by the same measure.

The real surprise was a feint. Dash back behind a rock before crossing. Each pilot extrapolates its own last sighting and they disagree as their views return. With live guns, an opening over two units beyond a clean fit appeared 28/32 times, versus zero using the last observed side. Remove even teammate plans and it works 31/32, then 32/32 on fresh starts. Seeing the live pilot through rock defeats the trick.

Keep this for a fortress. Flying around won 32/32 either way. Only six of 1,000 ordinary fields offered two successive moves over eight units between rock pairs.

## What I would cut

Shoal closing different possible escapes and Veil gathering independent views changed the angles. The same kiter still won 15/16 and 16/16. These laws do not learn habits. Circling costs the player time while the prize moves away.

Nine enemies cost about 0.03 ms per physics tick for the rescue and 0.58 for the wall in Node. The wall used 20 samples per solve at 6.25 Hz per ship. At 128 samples and 25 Hz it took 14.26 ms. I did not time Unity.

**The outrageous version.** The pilot who can order the clan to stand down is drifting. Keep that one person alive while four terrified enemies try to save them from you. Both sides can help deliver the same ship right up to the turn that decides where it goes.

