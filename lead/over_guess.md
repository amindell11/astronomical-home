# Over the fence: throw the hull into the Veil's yard from outside, then cut your engine
Frozen before scoring: TX=-20 TY=45 BACK=75 (picked on 28301-28316 out of three aims, then the dark version added). Game bump rules, soft wrecks, all kills heal. The pilot never fires in part 1.

## Part 1. dark.mjs, maps 29401-29448, arms burn, toss, tossdark, emptytossdark
- tossdark: war on 34 or more of 48. War AND alive 26 or more. burn: war and alive about 6.
- emptytossdark (same flight, same dark, no hull): war under 8.
- Going dark after the throw helps you live, by about 15 points over toss. That one could be zero.
Pass: (tossdark - burn) on "war and alive" has its low end over +15, AND (tossdark - emptytossdark) on "war" has its low end over +40.

## Part 2. clear2.mjs, maps 29101-29148: clear out both crews and live
Arms: fight (just fight), over (throw, go dark, then clean up), overwait (the same trip and dark, no hull). Best-tenth and middling hands, gun at full damage.
- Best tenth: fight 30, over 28, overwait 20. A tie.
- Middling: fight 9, over 16, overwait 8. This is the one I care about, since the older run hinted that a war helps when you can't shoot.
Worth it if over - fight on "cleared and alive" has its low end above 0 for middling hands. If only best tenth passes, that's a surprise and needs a repeat.

# Part 3, written after parts 1 and 2 passed and before running: everybody sees everybody
Astra's shared sky (petri/sky.mjs through astra/r6/crews.mjs). Same frozen pilot. Maps 29201-29248 for clear2_all.mjs, 29301-29348 for dark_all.mjs (tossdark, emptytossdark).
- War with the hull on 34 or more of 48, without it under 12. More eyes means more chance fights too.
- Middling hands: over - fight still above zero, about +15. It can fail. The Veil will see you AND the Shoal, and nothing says they pick the Shoal.
- Best tenth: a tie again.
Holds if over - fight for middling hands has its low end above 0. If it's positive but the interval crosses 0, I say "smaller, not certain" and pool nothing.

Part 3 result, 29201-248: middling 11 against 6, +10 [-6, 27]. Best tenth 23 against 30, -15 [-33, 4]. Fails my rule. "Smaller, not certain."

# Part 4, written before running: the same with Shoal's grudge kept per attacker
Found after part 3 failed, so it gets new maps and one shot. Shoal added up everybody's harm and aimed it at whoever was nearest, so Veil shots made them angry at the drifter. Now each attacker has their own tally, only hits on Shoal count, and a Shoal picks whoever hurt them most, then the nearest. All arms use the same Shoal.
Maps 30001-30096, middling hands only, arms fight, over, overwait.
- fight 14 of 96, over 31, overwait 14.
Holds if over - fight has its low end above 0 AND over - overwait has its low end above 0. If either misses, the doorstep trick is a good way to start a war and not a proven way to win one, and that's what the page says.

Part 4 result, 30001-096: 42 against 15 and 15. Both bars passed.

# Part 5, written before running: two loose ends on the doorstep trick
Same code as part 4 (clear3.mjs is clear2_fair.mjs with the wreck rule as a switch).
a. Dead hulls hurt like rocks when you bump them, middling hands, maps 30701-30796. Guess: fight 14 of 96, over 33, overwait 14. Holds if over - fight has its low end above 0. If it fails, the trick depends on what the owner decides about dead hulls.
b. Good hands (best tenth) with the grudge fixed, soft hulls, maps 30801-30896. Guess: fight 52, over 54, overwait 40. A tie. If over beats fight here the page has to stop saying it's only for average players.

Part 5 result. a. 36 against 11 and 9 of 96, +26 [15, 38] over fighting. Holds. b. 68 against 59 and 50, +9 [-4, 22] over fighting. A tie by my rule, leaning the right way.
