# Trial plan for one disabled hull

One hero, four identical tugs, the same prize and the same two docks. In the primary test require the blue pilot to deliver the ship intact within 60 seconds. Also count the orange crew getting home, pilot death and unresolved flights. An enemy with no surviving escorts has not automatically won a timeout. In a separate 90-second check allow a kiter to target only active escorts from 49 units and then return for the prize.

Use 411001–411032 for selection, with all three crews on each map and the same menu of pilot policies. Pick the highest recovery count per opponent and one highest total for an uninformed pilot. Break ties by fewer deaths, then shorter mean elapsed time. Compare these frozen choices on 412001–412128. Bootstrap paired map differences, resampling whole maps, to estimate the payoff to choosing a policy after seeing the faction. If one policy ties everything on fresh maps, the different-answer hypothesis has failed. Check if the ordering survives a different approach and hardware.

The application of forces is fixed before selection. The common configuration in game.mjs sets the same starting annulus, armor, grip and kinetic shots. The push and projection use the bounded curve. The rope minimizes vector error to a tow at useful extension. Shoal's line breaks when extension exceeds 1.5 units or a rock rubs through. Veil's visible compression force acts between ships only at ranges below 16 units through a clear line. No one has a role or a phase.

Exploration prior to the recoil fix is excluded. Later diagnostic blocks 410201–216, 410221–232, 410301–364, 410401–448 and blind samples 410501–512, 410521–532, 410541–552, 410561–572 are separate. All comparisons using common seeds within a block are paired.

## Wreck extension

Retain the 25 named pilot entries, including the equivalent shove/drive controls, and add three. Thread holds fire if a crew hull would lie along the 13-unit shot. FarFirst aims at escorts more than twelve units from the prize. Scrap tries to shoot a connected remnant before applying its own shove. The original entries use the same parameter values as before.

The four arms are vanish, drift, stick and links. All share the same maps within the new block. Drift keeps every inert body moving. Stick also catches every dead hull at first rim contact. Links keeps the catch for Bastion, an existing line for Shoal and passive repulsion for Veil. No force bonus or extra gun appears on death. The selection block is 413001 through 413032. Each arm gets its own three specialists and its own fixed policy selected independently. Replay their union, the previous fixed policy, the previous three specialists and the 49-unit clear-and-recover pilot on the same fresh seeds 414001 through 414128. Include an arm-specific fixed comparator even if it differs from the old one.

Primary estimate for each arm is mean intact recovery rate with those three choices minus mean recovery with that arm's own fixed choice. Resample whole maps. Also compare the improvement for links against the improvement for stick, with both using their own frozen choices, and with both using the same links choices. Report the old fixed policy on each faction and compare absolute specialist performance to test for a uniform difficulty change. Identical rules can produce different outcomes with different ship trajectories. None of these tests allow choosing the winner again on validation maps.


## A final, narrower comparison

The extended menu exposed a confound. The new pilot steers toward the hull instead of the targeted escort and asks for 9 instead of 8 units per second on each axis. Cross four switches on 415001–032, freeze each best policy and one global best before testing 415101–228. Compare eligibility outside 12 units, aiming nearest the pilot or nearest the prize, changing targets freely or holding one, and chasing the target or the prize.

For an independent check use 415301–556. Hold aim on the visible escort nearest the prize until it dies. At the same requested pace (8 per axis in both conditions), compare flying at that escort to flying at the prize. Before seeing this block predict fly to the prize for Bastion and Veil, fly toward the escort for Shoal. The fixed comparison flies at the prize. Repeat with the same pace of 9 for both as sensitivity. Use the same tests with wrecks removed and with the three attachments. This is deliberately only one change to one pilot. Its results do not supersede the broader policy-set test.

## Removing the wipe

Thirty entries add two matched-pace pilots that fly toward the prize while shooting the closest escort to it. One holds a target and the other retargets. No wrecks in these tests. Compare standard tugs to (i) the same tugs with enough test health not to die and (ii) ordinary heavier-duty Bulwark rival hardware in all four places. The latter changes dynamics as well as health. Freeze on 417101–132, score on 417301–428. These are stress tests, not recommendations to grant health in the game.

The gameplay alternative uses the council's shared more.mjs. The same two newcomers arrive on a 55-unit ring two seconds after the live escorts fall to two or fewer. Every third arrival has a rival. Use the same Bastion hardware for all three crews and give all newcomers the same flight objective as their faction. A distant Shoal craft must reach the hull to hook on. No shot or win reweighting. Compare to no arrivals on matched maps. New selection maps 418001–032, scoring 418101–228. Report recoveries, deliveries, deaths, unfinished trials, entrants, time without escorts and rates per minute. Do not stop when a group has no surviving escorts.
