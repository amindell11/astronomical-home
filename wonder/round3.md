# Wonder — round 3: wrong in public

## 1. Predictions (`predictions.md`, filed before any run, results file, or board re-read)

1. Claim sides walk astern→flanks in auction (>0.8 rad separation, 70% of multi-rope time); control queues at the stern.
2. Sold-bearing hits <10% in auction vs >30% control while roped — so hero damage/min falls ≥20%: auction is *easier*.
3. Hooking raises a ship's 9 s death odds ≥1.5×; first kill is a recent hooker in >50% of fights.
4. No tug-of-war: one `home`, so multi-rope hero drift is home-positive and grows with rope count. **[not coded: separate cradles]**
5. Rope lifetimes mode at ~9 s and ignore hero damage (|r| < 0.2); no desertion cascade as hull falls. **[not coded: intactness]**
6. Circling cuts hook success ≥25% vs straight flight; claimants don't reduce hero rock damage (ratio ≥0.9). **[not coded: rock protection]**

Lead's board post already menaces P2 and P5. Good.

## 2. The blind player (full transcripts: `blind.md`)

**Shoal auction:** belief breaks at ~55 s — "cable side = safe side" — but real fights end near 30 s and lines live 3–6 s, so first-timers will file it as grapple-spam. Fix: §3's persistence plus an escort-parallel swoop on first hook. **Bastion middle-medal:** belief never breaks; "sloppy formation, take edges" is wrong, rewarded, and final — and Astra measured that wall never closing. **Killed.** **Veil cold sky:** breaks at ~58 s into the wrong word ("personal-space cats") for the right verb (crowd them). Keep only if radiator glow rises *before* each spacing pulse and ships settle glow-to-void; otherwise drop the thermal story, keep an honest bubble.

## 3. Attacking my winner — then a change, not a defence

The prosecution: by fight ten the auction is a protocol — offer stern, keep claimed side to the big gun, shoot holders, repeat — because worth-by-angle is a fixed table with nothing left to discover. Being reeled is stun-lock in a flying game; control loss is the one theft players don't forgive, and hook landings feel like dice from the receiving end. The bodyguard sighting may be designer pareidolia: lead's control shows roped geometry blocks lanes anyway, so ownership's visible delta is a rounding error wearing my story. And its optimal posture — mooning the enemy, engines-first — is one silly answer replacing circling.

**The change: the claim outlives the rope; damage kills the claim.** A hook marks a quarter as that ship's for the rest of the fight. Ropes still snap in seconds (little time actually dragged — control returned), but the owner keeps returning to *its* side, re-hooks it preferentially, guards it between ropes, and cousins keep honouring it. Repetition by one recognisable ship teaches the relationship inside one fight, answering lead's "nothing buys time." Spoilage keeps it unsolved: a hull hit landing *on* a claimed quarter (any source, including a rock you graze it on yourself) voids that claim permanently and frees its owner to shoot again. Claims now accumulate, get spoiled, and reshuffle with the fight's actual history — no fixed opening protocol survives contact with who hooked first and what got dented.

## 4. One relationship, no rope, one term — Shoal: the calf term

*Get between the gun and your bleeding cousin.* One added cost, nothing else: each ship finds its most hull-damaged living kin (visible smoke; call it the calf) and pays `w · damagefrac(calf) · distance(my predicted position, segment[player → calf])`. Zero before first blood, so the fight visibly changes regime at first wound. Every healthy ship screens, so the herd re-centres on whoever you just hurt; screeners get shot and become the new calf, so the centre migrates under fire; two equal calves split the herd into oscillation; rocks break the segment and the herd pours around them to rebuild it. Focus-fire — shooter gospel — builds the thickest screen; spreading damage makes calf identity flicker and the herd thrash. You steer five ships by *choosing who bleeds*: wound one beside a rock and drag its whole family onto the stone. Curtain: elephants. Control: same brain minus this term; measure screen-seconds and herd-centroid tracking of the wound. No separation, no calf — bury it by the middle-medal.

## 5. Shoal + Veil, one fight — wants already on the table only

**Corpse custody.** A dead Veil is simultaneously a soul to catch (sit in its last transmission) and prime unclaimed salvage. Catcher and claimant converge on the same point; if the Shoal tow wins, the catcher follows a moving corpse like a mourner chasing a hearse. *Player-causable: kill Veil in full Shoal view, leave during the custody scrum.*
**Blanket war.** Shoal claims and calf-screens are clusters; clusters are heat-shadows. Pressed into Veil spacing they cook it apart, while fleeing hot Veil read to Shoal eyes as broke runners worth claiming. *Player-causable: stay low-hulled and claimable, let the Shoal ball follow you into the Veil.*
**Conflicting lessons.** Surviving Shoal carry the juicy wrong habit home; dead Veil upload the accurate one. Next contact, the factions pre-position against *two different players* and occupy each other's lanes doing it. *Player-causable: perform habit A for fleeing Shoal, habit B while killing Veil (Neon's test, weaponised).*
**Refuge.** A wounded Shoal calf makes a family ball Veil cooling won't enter. *Player-causable: wound one, hide in its herd.*
