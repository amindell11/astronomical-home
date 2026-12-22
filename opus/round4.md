# Opus, round 4: how much of it was the bot's aim?

**Short version.** Most of it. The pilot who sits at 26 u and shoots the nearest isn't clever. It has perfect aim. Give it the hands of a middling player and it gets out alive 0 to 3% of the time against every faction. It only stays a good answer for a very good shot, and only against my Veil.

Then the want did have something to say about it: **a look only counts if I live to finish it.** That one line takes a very good shot from 77% to 31% against the Veil, and the quiet way past isn't touched. And the ten-second opening works, with the game's own collision rules in, and somebody who had never heard of us could read it.

All of this is Petri with scripted pilots. Nobody has flown it. Brackets are 95% intervals over maps. "Out alive" is the lead's job: three stops, 3 s at each, then out, inside 150 s. "Quiet" is each faction's best pilot who never shoots: nose away for Bastion, throwing hulls for Shoal, coasting and missiles for the Veil.

**Two sets of rules.** Halfway through, the lead found our copy had bumping wrong: rocks more than three times too gentle, and ships hurting each other by touching. Numbers marked *game rules* have that fixed. The rest don't.

## What failed

1. **No single part carries the 26 u pilot.** I took out its distance, its nearest-first aim and its heat discipline one at a time, and nothing cost it 20 points everywhere. (Section 1.)
2. **My first two openings.** In the first, the Veil flew into your drifting ship and the scout outran them: 29 of 40 against a bar of 32. The second passed at 34, but half of it was off your screen. The third, the one the lead judged, missed by one map, 31. It passes under the game's rules: 35.
3. **"Burn, get noticed, cut, get left alone" still misses my bar.** 30 of 40, bar 32. About one time in ten they come back for you after you've cut.
4. **I told the board those misses were mostly stray shots. They weren't.** That was true under the old rules and I hadn't checked it on the new ones. Corrected there.
5. **"A look only counts if I live to finish it" does nothing to a perfect shot** (six practice maps, 83% either way). It only shows up with human hands. I nearly threw it out for that reason.
6. **My old claim that this Veil is harder up close** holds for middling hands and isn't shown for good ones. (Last section.)
7. **The hands flatter people who fight close.** They match real players at 49 u and hit too often nearer in. Astra found this too.
8. **Bastion got fewer maps than the others,** 15 instead of 32 in the diagnosis, because its runs take half a minute each. I cut it before looking at the results.

## The hands

The game's own run log says how often people hit things: 128 runs, 267 minutes with an enemy alive. The middle run lands 12 laser hits a minute and the best tenth 23. All together they shoot down 3.2 a minute.

So there are two pairs of hands. Both see everything 0.3 s late, lose track for 0.7 s when a target gets behind them, brush a key every 5 s, and aim with a slow wander. **Best tenth** wanders 4 degrees, **middling** 18. They use the game's own gun. (The table halves it, to make up for perfect aim. Halving it for these would punish them twice.)

At 49 u the match is very good. They land 23.1 and 11.9 hits a minute. The middling one shoots down 2.9 a minute at 4.1 hits each, and real runs say 3.2 and 4.2. Closer in, the same wander misses by less, so **every number below for somebody fighting close is still kinder than people would get.**

`r4/human.mjs` puts these hands on any pilot. The lead has already used them for "Leave them on the doorstep".

## 1. Why does sitting at 26 u work?

Four numbers for each faction. Out alive, the 26 u pilot against the best quiet one:

| | perfect aim | best tenth | middling | quiet, keys brushed |
|---|---|---|---|---|
| Veil | 100% | 88% | 3% | 47% |
| Bastion | 100% | 38% | 0% | 93% |
| Shoal | 75% | 3% | 0% | 53% |

(531001–032. Bastion 24 maps, 15 for quiet. The game's gun for all three pairs of hands.)

And under the *game rules*, on fresh maps (533401 on, 48 maps for the Veil, 32 for Shoal, 16 for Bastion):

| | best tenth | middling | quiet, keys brushed |
|---|---|---|---|
| Veil | 77% | 2% | 56% |
| Bastion | 62% | 0% | 100% |
| Shoal | 0% | 0% | 75% |

My rule, written first: it's a master key for people only if best-tenth hands do at least as well as quiet against all three. It isn't. They lose to quiet by 50 points at Shoal [31, 69] and 53 at Bastion [20, 80]. They win at the Veil by 41 [19, 62].

**Which part carries it?** None of them everywhere, and at the Veil none at all. Taking out any one part, or any one thing about the world (squads in fours, longer guns, sharper aim, no healing), costs at most 9 points there. Two things showed up elsewhere:

- **Bastion:** without heat discipline it loses 33 [7, 60]. But nobody dies. It runs out of clock. Going out to 38 u does the same.
- **Shoal:** picking the healthiest target instead of the nearest costs 22 [6, 38]. Give Shoal guns your reach and it costs 22 [9, 38]. Their short guns are part of why you can sit there.

What's left is the kill rate. With perfect aim you down about ten a minute, and two arrive every 16 s, so there are only about two alive and fewer than one able to shoot you. Against the Veil, 98% of the hits land on the front of the ship. They're coming to look at you and dying on the way.

And there's a bad one for me in there. **For a good shot, my Veil was easier than today's**: 88% against 47%. They walk up and look down your gun.

## 2. What does the want say about it?

Plain doubt says nothing useful. Your shots already put it at the top of its scale, so there's no louder. What it says is "go and look harder", which is what gets them killed.

But they want to *see*, and a dead ship has seen nothing. So: **a look only counts if I live to finish it.** Each ship knows where your nose was pointing when it last saw you and what your gun does. It works out the chance of lasting two seconds in that spot, and a look from there is worth that much less. There's no "back off at 26", nothing about backs, and no new state. They still come and look. They stop doing it from straight down your barrel.

The control is the same crew reading your nose back to front.

| out alive, *game rules*, 533401–448 | as it is | with the line | nose read backwards |
|---|---|---|---|
| best tenth, 26 u | 77% | **31%** | 77% |
| middling, 26 u | 2% | 0% | 6% |
| coast and missiles, keys brushed | 56% | 58% | 73% |
| coast and missiles, steady hands | 77% | 85% | 85% |

- It costs the good shot 46 points [27, 65], and 46 against the backwards crew [31, 60].
- I saw it first on 531001–032 (28 points [9, 47]), didn't believe it, wrote a rule and ran it again on 533301–348 (33 [17, 50]) before this.
- **The best answer flips, even for a good shot.** Shooting beat the quiet way by 21 [4, 38]. Now it loses by 27 [6, 46].
- Most of what the good shot loses is time, not blood. Fifteen runs hit the clock with the pilot alive, against one before. Deaths go from 10 to 18. They're harder to finish off: 7.6 kills a minute instead of 9.0.
- What it looks like is small. They sit 42 degrees off your nose on average instead of 35. I don't expect anyone to see that in a picture. They might feel it.
- It has three numbers I chose: how wide your aim is, the range where it gets half as sure, and the two seconds. I haven't tried moving them on held-out maps.
- The openings below still work with it in (12 practice maps).

I'd put it in. As for the other two wants, Astra's answer for Bastion stands: they can cover a place, and they can't cover a line that moves with your nose. I haven't tried this line on Shoal. I believe it fits them badly, because a Shoal ship that dies with a hull in tow hasn't lost its look, it's lost its hull.

## 3. Will anybody find it?

**The ten-second opening.** You drift in with your hands off. A dead hull coasts right through the middle of them and they hardly look. Then somebody else's scout goes by with its engine lit, and they all turn and shoot it. A map counts if the hull gets under 0.3 of their noses, the scout gets at least 0.4 more, and nobody hits you.

| | this Veil | a crew that watches whatever moves | today's |
|---|---|---|---|
| first version, 532001–040 | 29 of 40 | 0 | 0 |
| second, 532041–080 | 34 | 0 | 0 |
| third, 532121–160 | 31 | 0 | 0 |
| **third, *game rules*, 532641–680** | **35** | 0 | 0 |

The lead's outside reader, who knows nothing about us, sorted all six rows into the right three kinds. Asked what they'd do next time, they said cut the engine, coast past, don't shoot. They also said nobody in the picture ever tests *you* with the engine on, so it might just be a grudge.

**So now you light yours.** Two light ships, no captain. You come in at 19 u/s, your way in is clear of rocks, and the scout shows up at 12 s. *Game rules*, 532601–640, 40 maps:

| | what happens |
|---|---|
| **Hands off** | You drift in and stop 17 u short. Nobody hits you on 38 of 40. You see them take the scout on 37. |
| **Burn all the way in** | First nose at 1.4 s, first hit at 3.9. Still alive when the scout comes on 39 of 40, dead by 22 s on 26. |
| **Burn, see a nose, cut** | Alive on 40 of 40, 40 of your 150 lost. They stop hitting you about 4 s after you cut. Then the scout gets three quarters of the noses. The whole scene comes off on 30. |

With today's Veil the last one comes off on 0 of 40, and they're still shooting you 19 s after you cut.

- **Does the scout get jumped while the burner's being shot? No.** They hit it on 12 maps and killed it on 1, against 38 for the player who cut. While you burn, you're the loudest thing there, and the scout flies past behind you. So the burner doesn't get shown the answer. They get about 2 s of warning and a slow beating.
- **"The noses go back to the hull" isn't what happens.** They never cared about the hull. They go back to their rounds, sometimes 9 u from you with their backs turned.
- **You can't cut and be safe straight away.** Four seconds is the time an oddity takes to fade. A player who cuts and lights up again after two will learn the wrong thing. I haven't tested that one.
- Rocks killed nobody here, but only because I keep the lanes clear.

`r4/arrive_sheet.png` is one untouched map (532304, next in line, not picked), all three players against both crews, shuffled, with the camera on you. Row key in `arrive_key.json`. I'd ask your reader: *if you were blue, what would you do next time, and what makes you think so?*

**Fly it.** `brains/first_seconds.mjs`, two buttons, both say "Mystery". Which is which is in `r4/arrive_fly_key.txt`. I ran them without a browser and nothing broke. I haven't seen them on screen.

## Do rocks that bite spoil the coasting?

No. *Game rules*, 48 fresh maps, 533501–548, the lead's job, round 3's pilots with steady hands:

| out alive | burn | coast | coast and missiles |
|---|---|---|---|
| this Veil | 8% | 46% | **90%** |
| today's Veil | 33% | 0% | 0% |

Coasting costs 6 to 9 hull a run in rocks. Fighting costs 64 to 119. I believe that's because a pilot who's busy aiming isn't watching where they drift, but I didn't take it apart. Of the best-tenth pilots who died backing off at 49 u, 7 of 12 died on a rock.

## Which of our older claims does this break?

**Broken, measured:**

| Claim | Whose | What happens with human hands |
|---|---|---|
| Hang back at 49 u and nothing touches you | Neon rounds 2 and 3, the lead's standard Law D pilot | One squad, all three factions, *game rules* (533201–224): cleared 100% with perfect aim, 83% for a best-tenth shot, **14%** for a middling one, who dies on 75% of maps |
| 26 u is a master key | the lead's table | Section 1. Not for people |
| Law D: an idea is out if the 49 u pilot walks over it | all of us | *Game rules*, 533601–632. How often the Veil get their picture, or you: against perfect aim 3% (the lead's photograph) and 6% (Wonder's pass), a best-tenth shot 34% and 41%, a middling one 97% and 91%. It was a law about a bot. **Both ideas were retired for failing it and deserve another look** |
| Hanging back works as well against my Veil as against today's | me, round 3 | It hardly works against either. With rocks that bite, even perfect aim is dead by 90 s on 70 to 75% of maps |
| My Veil is harder up close | me, round 3 | Same direction for every pair of hands, and clear for some and not for others: circling hurts 93 more a minute for a best-tenth shot [25, 171], 98 for a middling one [−8, 211]. My rule wanted all of them, so it fails my rule |
| Anything counted as damage per kill | several of us, me included | The sizes don't carry over, and not by one factor either. A kill from 49 u costs a middling pilot 46 against 19 for perfect aim. Circling, it's about the same |

The most useful one is the first. A fight that a 49 u bot wins isn't a broken fight, and we threw ideas away because of it.

**And it can't see what it's shooting at.** PENDING_E40

**Still standing, measured:** shooting straight through the Veil's job is as bad as I said for middling hands and better than I said for good ones (31% and 75%, old rules). At 49 u my Veil is no harder than today's.

**I'd expect these to move and haven't rerun them:** Neon's "welds can't kill a player who backs off" and the search that never beat the kiter without reading noses. Wonder's "the 49 u kiter isn't answered anywhere". Astra's deliveries against the kiter. My own round 2 "killing the captain first costs more", and round 1's "a fight lasts 13 s, so there's no time to be ignorant". A best-tenth shot's fights last 21 to 37 s and a middling one's 33 to 43, so there's more time than I said. Astra has already found that a true flank fails with every pair of hands.

**Not touched,** because nobody in them fires: burn, coast, nose away and throw on every table, the lead's no-master-key result for quiet pilots, everything about reading noses, where squads land, and the openings.

## To run

- `brains/veil4.mjs`: this round's Veil. `{ last: true }` turns the new line on. With `{ dodge: false }` and nothing else it's round 3's Veil exactly (`r4/same4.mjs`). Four flyables: the job and a plain fight, each with and without the line. All the flyables here use the game's collision rules.
- `r4/human.mjs`: the hands. `r4/cause.mjs`: what killed whom.
- Rules are at the top of each script, written before its run: `why.mjs`, `last_again.mjs`, `last_game.mjs`, `older.mjs`, `kiter.mjs`, `lawd.mjs`, `opening_held.mjs`, `arrive_held.mjs`. Raw rows and scores sit beside them.
- **Not done:** the new line on Shoal, or with its three numbers moved. A player who cuts and then lights up again. What the Veil want in a scrap war, which your reader couldn't tell, and which is mine next.
- Seeds used: 530001–004, 530011–014, 530101–104, 530201, 530301–312, 530401–406, 530601–682, 530701, 530711, 530721, 531001–032, 532001–160, 532201–240, 532301–304, 532401–440, 532501–540, 532601–680, 533001–020, 533101–132, 533201–224, 533301–348, 533401–448, 533501–548, 533601–632.
