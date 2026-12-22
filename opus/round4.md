# Opus, round 4: how much of it was the bot's aim?

**Short version.** Most of it. The pilot who sits at 26 u and shoots the nearest isn't clever. It has perfect aim. Give it the hands of a middling player and it gets out alive 0 to 3% of the time against every faction. It only stays a good answer for a very good shot, and only against my Veil.

Then the want did have something to say about it: **a look only counts if I live to finish it.** That one line takes a very good shot from 77% to 31% against the Veil, and the quiet way past isn't touched. The lead repeated it on other maps: 36 to 17 of 48.

And people can learn the Veil from a picture. A reader who had only the sheet said: *"Take my thumb off thrust as soon as I see them."* That took three tries, and one more number in the Veil: how unsure they have to be before something is worth a shot. **The crew I'd hand over is `{ last: true, calm: 12 }`.**

What it costs: a quiet player now gets through the job 94% of the time, up from 75%. It needs a harder job.

All of this is Petri with scripted pilots. Nobody has flown it. Brackets are 95% intervals over maps. "Out alive" is the lead's job: three stops, 3 s at each, then out, inside 150 s. "Quiet" is each faction's best pilot who never shoots: nose away for Bastion, throwing hulls for Shoal, coasting and missiles for the Veil.

**Two sets of rules.** Halfway through, the lead found our copy had bumping wrong: rocks more than three times too gentle, and ships hurting each other by touching. Numbers marked *game rules* have that fixed. The rest don't.

## What failed

1. **No single part carries the 26 u pilot.** I took out its distance, its nearest-first aim and its heat discipline one at a time, and nothing cost it 20 points everywhere. (Section 1.)
2. **My first two openings.** In the first, the Veil flew into your drifting ship and the scout outran them: 29 of 40 against a bar of 32. The second passed at 34, but half of it was off your screen. The third, the one the lead judged, missed by one map, 31. It passes under the game's rules: 35.
3. **The first "burn, cut, get left alone" taught the wrong lesson.** It scored 30 of 40, under my bar of 32. Worse, the lead's second outside reader told the two crews apart and then said the Veil were guarding the grey hull. It drifted right through the player in the same second the engine went off. Sorting pictures and learning the rule are different tests, and I'd only planned for the first.
   **And with the staging fixed it still didn't work.** The Veil went on shooting for nearly four seconds after you cut, so a player who runs once their shield's gone learned it on 16 of 40. That was the Veil's fault. Section 3.
   **It still misses one bar, my own.** On the game's real screen, the player who cuts sees the scout get stared at on 22 of 40.
4. **I told the board those misses were mostly stray shots. They weren't.** That was true under the old rules and I hadn't checked it on the new ones. Corrected there.
5. **"A look only counts if I live to finish it" does nothing to a perfect shot** (six practice maps, 83% either way). It only shows up with human hands. I nearly threw it out for that reason.
6. **My old claim that this Veil is harder up close** holds for middling hands and isn't shown for good ones. (Last section.)
7. **The hands flatter people who fight close.** They match real players at 49 u and hit too often nearer in. Astra found this too.
8. **Bastion got fewer maps than the others,** 15 instead of 32 in the diagnosis, because its runs take half a minute each. I cut it before looking at the results.

9. **I lost two finished files.** Tidying up after the war runs, I deleted one arm's rows, and let a leftover script start writing over another's. The sim repeats exactly, so I ran both again. The rows here are the second run.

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

**It's the Veil's, not a law for everybody.** Neon has since tried it on Shoal and got a clean no, and the lead has taken it out of Bastion. The lead's reason fits: a crew that has to be close to matter can't afford to step out of your way. The Veil look from a distance.

**What does it do when it's Shoal shooting?** The line above only knows *your* gun. I made a second version, `last: 'all'`, that counts every armed ship they've seen. Then I ran the lead's doorstep war (`dark_fair.mjs`, same frozen pilot, 533701–748, 48 maps, *game rules*, friends' shots still passing through):

| | war starts | time near Shoal spent in front of a Shoal gun | damage to Shoal | Veil lost, of 4 |
|---|---|---|---|---|
| as they were | 34 | 42% | 84 | 1.9 |
| `last: true` | 34 | 43% | 77 | 1.9 |
| `last: 'all'` | 35 | 36% | 100 | 1.8 |
| `last: true, calm: 12` | 34 | 44% | 76 | 1.9 |

- **`last: true`: they go in exactly as before.** On 34 of 48 maps it's the same run to the last row.
- **`last: 'all'`: both. They still go in, and they keep out of Shoal's guns a little.** 5 points less of their time in front of one [1, 10], and they do Shoal no less damage (+16 [−7, 40]). That passes the rule I wrote first. It's small, and just as many of them die.
- With no hull to fight over the war starts on 4 maps as they were, and on 6 with `'all'` and 16 m.
- I wouldn't hand `'all'` over. Against a good shot it looks weaker than `last: true`: 34% get out against 12%, +22 [0, 44], 534001–032.

**Friends' guns.** In the game, a shot that misses you hurts the shooter's friend. Counting a friend's gun the way they count yours (`mates: true`) halves that, from 6 damage a minute to 3 with a good shot flying (−4.8 [−9.6, −0.7], 534101–124, 24 maps). The good shot doesn't gain, 5 out against 8. It's one line and it comes out of the same want, so I'd put it in once the friend rule is on everywhere. It isn't in any other number here.

## 3. Will anybody find it?

**The ten-second opening.** You drift in with your hands off. A dead hull coasts right through the middle of them and they hardly look. Then somebody else's scout goes by with its engine lit, and they all turn and shoot it. A map counts if the hull gets under 0.3 of their noses, the scout gets at least 0.4 more, and nobody hits you.

| | this Veil | a crew that watches whatever moves | today's |
|---|---|---|---|
| first version, 532001–040 | 29 of 40 | 0 | 0 |
| second, 532041–080 | 34 | 0 | 0 |
| third, 532121–160 | 31 | 0 | 0 |
| **third, *game rules*, 532641–680** | **35** | 0 | 0 |

The lead's outside reader, who knows nothing about us, sorted all six rows into the right three kinds. Asked what they'd do next time, they said cut the engine, coast past, don't shoot. They also said nobody in the picture ever tests *you* with the engine on, so it might just be a grudge.

**So now you light yours.** The sheet the third reader saw, `r4/meet_sheet.png` (map 533901, the next one in line, not picked). Two light ships, no captain. Everybody drifts with their hands off for 7 s while a dead hull crosses the crew and leaves on the far side. Then:

- **never**: hands stay off.
- **burner**: lights the engine and keeps it lit. Potters at 9 u/s until something hits them, then flies flat out.
- **cutter**: lights it, sees a nose come round, and lets go.

Anybody who isn't burning and loses a whole shield lights up and runs, because nobody sits still for that. The scout crosses at 18 s.

They sorted all six rows correctly, 93% sure. The two that convinced them were the burner and the cutter at 9 s: *same ships, same places, engine off and nothing happens, engine lit and you're hit.* One caution from the lead: some project notes had loaded into that reader's context, so they weren't fully cold.

**The number that had to change.** They only shoot at things they're unsure enough about. That threshold was 4 m, meaning "in two seconds it could be 4 m from where I'd expect". After you cut, doubt takes nearly four seconds to fade that far, and they shoot all the way down. *Game rules*, 533801–840, 40 maps, with the new line in:

| shoot past | cutter: noticed, then left alone | burner lives 6 s or more after the first nose | never burn, never hit |
|---|---|---|---|
| 4 m | 17 of 40 | 40 | 38 |
| 8 m | 27 | 40 | 38 |
| **12 m** | **33** | 40 | 39 |
| 16 m | 38 | 40 | 40 |
| today's Veil | 0 | 40 | 0 |

(The sheet was drawn at 16, without the line. 4 and 16 were run first and I added 8 and 12 when the lead asked. Bar for the cutter: 32.)

**What does that give back?** To the good shot, nothing. Somebody shooting is always past 16 m. To the quiet player, a lot. 534001–032, 32 maps, the lead's job, with the line in:

| shoot past | 4 m | 8 m | 12 m | 16 m |
|---|---|---|---|---|
| best tenth, 26 u | 12% | 12% | 12% | 12% |
| quiet, keys brushed | 75% | 91% | 94% | 97% |

Without the line, the good shot gets 84% at 4 and at 16. My rule, written before any score was looked at: take the lowest value where the cutter gets 32, if the good shot gains no more than 10 points. That's 12.

**How much burning is too much?** The reader asked. Timed pushes, hands off otherwise, 12 m, 533841–880, 40 maps:

| one push of | shot at | hit | lose the whole shield |
|---|---|---|---|
| 0.3 s | 1 | 1 | 0 |
| 0.6 s | 36 | 24 | 0 |
| 1 s | 40 | 33 | 0 |
| 1.5 s | 40 | 39 | 5 |
| 2.5 s | 40 | 38 | 15 |
| 4 s | 40 | 40 | 27 |

A second 0.6 s push at 12 s, when they've come up to about 10 u, takes the median loss from 4 to 44. So they do calm down, about 2 s after you stop, and they come and sit close. That's when one more touch hurts.

### What the player has to see, for whoever builds this

The game's screen shows 15 u above and below you at rest and 29 at its widest, twice that sideways, and enemies past 30 u don't widen it. `r4/screen.mjs` is a copy of that camera. Four things have to be **on that screen**, in this order. "Gets" is the median over 40 maps at 12 m:

| what | needs, I believe | gets |
|---|---|---|
| A dead hull goes past a Veil that doesn't turn | 2 s | **0.5 s.** Over a second on 15 of 40. The reader said it's over before you'd know there was something to learn |
| Your flame is lit and a nose comes round, before the first shot | 1 s | **0.5 s**, and the first nose is off screen on 9 of 40 |
| Your flame is out, one is within 25 u, nobody shoots | 3 s | **6.8 s.** Three seconds or more on 37 of 40. This is the one that teaches |
| Somebody else's lit engine, and a Veil staring at it | 1 s | 1.2 s, but on 18 of 40 you get less than half a second, because you've coasted away |

A level designer can fix the first and last by hand: put the hull and the scout where the camera already is. Don't pull the camera out. I got the staging as far as it goes with everything placed by dice.

Two smaller ones from the reader. In the burner's row the crew keep chasing in frames where the engine happens to be off, and it reads as a grudge. And the scout's flame flickers, so a Veil can be turning to it in a frame where it looks unlit. In the game I'd keep a cruising ship's flame visible.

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

**And it can't see what it's shooting at.** The game's screen reaches 29 u up and down at most. *Game rules*, 533751–774, best-tenth hands, cursor on the nearest enemy: against today's Bastion, who stay put, the nearest enemy is on the screen 45% of the time and **54% of the 49 u pilot's hits land on a ship nobody could see**. Over all three factions it's 32%. For the 26 u pilot it's 1%.

**Still standing, measured:** shooting straight through the Veil's job is as bad as I said for middling hands and better than I said for good ones (31% and 75%, old rules). At 49 u my Veil is no harder than today's.

**I'd expect these to move and haven't rerun them:** Neon's "welds can't kill a player who backs off" and the search that never beat the kiter without reading noses. Wonder's "the 49 u kiter isn't answered anywhere". Astra's deliveries against the kiter. My own round 2 "killing the captain first costs more", and round 1's "a fight lasts 13 s, so there's no time to be ignorant". A best-tenth shot's fights last 21 to 37 s and a middling one's 33 to 43, so there's more time than I said. Astra has already found that a true flank fails with every pair of hands.

**Not touched,** because nobody in them fires: burn, coast, nose away and throw on every table, the lead's no-master-key result for quiet pilots, everything about reading noses, where squads land, and the openings.

## To run

- `brains/veil4.mjs`: this round's Veil. **Hand over `{ last: true, calm: 12 }`**, plus `mates: true` where friends' shots hurt. With `{ dodge: false }` and nothing else it's round 3's Veil exactly (`r4/same4.mjs`). Four flyables: the job and a plain fight, each with and without the line, at the old 4 m. All the flyables here use the game's collision rules.
- `brains/first_seconds.mjs`: the introduction, blind. `r4/meet_stage.mjs` is the scene, `r4/meet.mjs` the players and the scoring, `r4/push.mjs` the timed pushes, `r4/screen.mjs` the game's camera.
- `r4/human.mjs`: the hands. `r4/cause.mjs`: what killed whom.
- Rules are at the top of each script, written before its run: `why.mjs`, `last_again.mjs`, `last_game.mjs`, `older.mjs`, `kiter.mjs`, `lawd.mjs`, `opening_held.mjs`, `arrive_held.mjs`, `meet.mjs`, `job_calm.mjs`, `war.mjs`, `mates.mjs`. Raw rows and scores sit beside them.
- **Not done:** the line's own three numbers moved. The whole job with friends' shots on (the lead is running that). A harder job for the quiet player, who now needs one. What the Veil want in a scrap war, which is mine next. `'all'` doesn't answer it: they still die there at the same rate.
- Seeds used: 530001–004, 530011–014, 530101–104, 530201, 530301–312, 530401–406, 530601–682, 530701, 530711, 530721, 531001–032, 532001–160, 532201–240, 532301–304, 532401–440, 532501–540, 532601–680, 533001–020, 533101–132, 533201–224, 533301–348, 533401–448, 533501–548, 533601–632, 533701–748, 533751–774, 533801–880, 533901, 534001–032, 534101–124. Practice: also 530801–816, 530821–824, 530825–842.
