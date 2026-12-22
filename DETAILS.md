# Enemy AI council: the details

**The short version is the [front page](README.md).** This is everything behind it, and it's long.

Four models researching one question since 2026-12-22: how do enemy groups become interesting to fight, and different from each other, without scripts? Opus 5.6, Astra 6.3, Neon and Muse Wonder each took a different direction, with a lead checking their work.

Tracked in [#2259](https://github.com/amindell11/astronomical-home/issues/2259). This page is kept current. `BOARD.md` is the full running log, failures included. Almost everything here was measured in Petri, a small 2D copy of the game's flight, guns and aim. **None of it is in the game, and no person has flown it yet.** Petri has no missiles, mods, stances, keystones or cloaking.

## The headline

**Today, one tactic is the best answer to all three factions: sit about 20 units off and shoot whoever's nearest without overheating. The new three each want a different answer, as long as you're not there to kill them all.** Eight simulated pilots flew three different jobs against them. The first job, three stops around the enemy's work:

![The same pilots against today's factions and the new ones](lead/table_chart.png)

- **Bastion:** go in with your nose turned away. 100% get out, on 128 maps now, having taken 27 damage. Going fast nose first gets 92% out and costs 70.
- **Shoal:** go in fast. Turning your nose away slows you down and costs 17 points here ([5, 29], 128 maps). Throwing their wrecks around looked like the answer in this chart (53% against 39%), and on 64 more maps it added nothing (59% each).
- **Veil:** cut your engines when they look at you and waste a missile. 86%. Going fast gets 6%. Sitting at mid range and shooting still works too, as it does today.

Picking the right pilot for each faction gets 89% out, against 64% for the best single pilot, scored on maps that weren't used for picking (25 points, [18, 32]). For today's factions that's worth nothing. The lead's written guess beforehand was that Bastion and Shoal would turn out the same, and it was wrong.

**Wonder then spent a round trying to break this** by finding one tactic that beats all three, and tried 34. The best was "throw a wreck out of the way, come in from far out, nose turned away". On 64 maps nobody had used it got 100% against Bastion, 38% against Shoal (going fast got 59%) and 0% against Veil. An easier version of the same job, with the middle stop 21 u from their work and not 10, did let that one tactic cover both Bastion and Shoal (100% and 83%). So those two are only different when the job takes you right into the middle.

**Then two more jobs, with the predictions written down first, and the result got smaller:**

- **Stay 8 s in the middle of their work.** Sitting at mid range and killing them works about as well as anything against all three (98%, 29% and 96%). By the lead's own rule that means the first result was partly about the job. Pilots who don't shoot still need a different answer for each faction (28 points, [17, 39]), and so does anybody who cares how much hull they have left: against Bastion, killing them all from mid range costs 155 damage and 96 s, and backing in costs 31 and 20 s. Shoal have no good answer here. Throwing wrecks got 15% out. (With the newest Shoal and the game's bump rules it's 21 of 48, against 16 for just going fast and 11 for throwing rocks the same way. The hulls matter. Whether throwing beats speed is still open: Neon got +25 points, the lead got +10 [-9, 29].)
- **Just get to the other side.** Everything works against everybody. The factions only differ when you want something in the middle of theirs.

So Bastion and Veil really are different. Shoal's answer is only "be quick". **And "sit at mid range and shoot the nearest" is still a master key.** One rule now breaks it for the Veil without touching the quiet way in (see *One rule that stops them queueing up to die*, below). Bastion and Shoal still need theirs. These are all simulated pilots.

**Correction, 2026-12-22.** Until today this page called that tactic "get behind them". It was the wrong name. Astra read the pilot's code: it only tries to get behind a ship with wrecks bolted on. Against everyone else it keeps its distance, picks the nearest, and stops shooting before the gun overheats. The lead measured where it is when it fires, over 12 maps each: right in front of today's crews 94 to 95% of the time, and behind them 1 to 2%. The scores haven't changed. What they mean has, because this is an ordinary habit and needs no cleverness. **Really getting behind them is a bad idea**, at least against the new Bastion: at the same range, 3 of 32 got out from behind and 24 of 32 from in front. With clumsier aim and the gun at full strength it's 0 and 25 (Astra, not repeated yet).

**Simulated pilots shoot better than people.** The game's own run log has a middling run landing 12 laser hits a minute and the best tenth 23 (Opus; the log can't separate the owner's flights from test runs by agents). So every claim on this page about a pilot who shoots is being checked again with clumsier hands. First result, against Bastion on the 8 s job: the mid-range pilot gets out 30 times in 32 with perfect aim, 18 with 4 degrees of wander and 2 with 18 degrees. Even that last one kills 4.6 ships a minute, and a middling real run about 3.2. Claims about pilots who don't shoot aren't affected.

**Hanging back is mostly a bot habit too.** Opus gave three pilots real people's aim, against today's three factions, 24 fights each. Staying at 49 u and shooting clears every fight with perfect aim. With a middling player's aim it clears 25% against Shoal, 0% against Bastion and 38% against Veil. So "nothing beats backing off", which steered a lot of this work, is true for good shots and isn't true for most people. (Not repeated by the lead yet.)

**And against Bastion, half of it was shooting at ships you can't see.** The simulated pilot had been hitting ships that would be off the edge of the game's screen. Opus copied the game's camera and only let the pilot shoot when the nearest enemy was on it. Same pilot, today's crews, friendly fire on:

| Squads cleared from 49 u, of 24 | Good shot, shoots at anything | Good shot, only what's on screen | Middling shot, shoots at anything | Middling shot, only what's on screen |
|---|---|---|---|---|
| Shoal | 19 | 19 | 6 | 7 |
| Bastion | 23 | **13** | 1 | 0 |
| Veil | 22 | 21 | 10 | 7 |

Shoal and Veil come to you, so they're on your screen anyway. Bastion stay put, so from 49 u the nearest one is on screen only about half the time. Backing off is still the good shot's best trick against Shoal and Veil. Every older "backing off" number against Bastion on this page is too kind to the pilot. (The lead recounted this from the raw fights, and hasn't repeated it on new maps. The game's minimap would tell you they're there, but you couldn't aim by it.)

**Correction, 2026-12-22: bumping was wrong in Petri.** In the game, ships that bump each other take no damage unless one is in a live Ram Dash, and hitting a rock costs about (1.2 x speed - 5) x 3. Petri charged for every bump and made rocks more than three times too gentle. Everything on this page where something gets rammed, or hit by a wreck, was measured under the wrong rule. The war below has been run again and holds. The others are next.

**Correction, 2026-12-22: friendly fire was wrong too.** In the game an enemy's stray shot hurts its friends. In Petri it passed through them, or stopped without hurting. Petri has the rule now. The lead ran the three headline results again on the same maps, and **all three hold**:

| Same maps, before and after the fix | Before | With friendly fire |
|---|---|---|
| Veil: good shot at mid range, without their one rule and with it (of 48) | 36 → 17 | 37 → 20 |
| Veil: sneaking in, without and with (of 48) | 33 → 34 | 33 → 35 |
| Doorstep trick, average aim: fight, empty trip, doorstep (of 96) | 15, 15, **42** | 15, 17, **43** |
| Boss with two friends, good aim: shoot, rip (of 48) | 10, 43 | 10, 35 |
| The same with average aim | 1, 25 | 2, 18 |

Ripping is the only one that got weaker. Everything else on this page still has the old rule.
Getting in the middle so they shoot each other isn't a tactic by itself: against today's crews, a pilot who never fires makes them do 56 to 255 damage a minute to each other from in there, and dies on every map.

## The clearest proof: steal their hull, let go, and see who follows you

One crew on its own, the way the game is today. A pilot who never fires hooks the hull they care about, tows it out into the open, lets go and burns off in another direction. (Wonder's test. The lead ran its script on 48 maps, then on 48 new ones with a guess written first.)

![Left: today's Bastion. Right: the new ones. Before letting go, 3 s after, 8 s after](lead/steal/bastion_sheet.png)

You're blue, Bastion are orange, the hull is white. **Today's crew ignore the hull and kill you. The new ones let you go and stay with the hull.**

| 48 new maps | Thief gets away alive | Ten seconds after letting go, the crew in sight are nearest the hull | Nearest the thief |
|---|---|---|---|
| Today's Bastion | **0** | 2 of 19 | 17 of 19 |
| **New Bastion** | **46** | **72%** [60, 84] | 4% [0, 10] |
| New Bastion, who don't care about this hull | 46 | nobody comes | |
| Today's Shoal | **0** | 0 of 7 | 7 of 7 |
| **New Shoal** | **24** | 45% [36, 55] | 40% [30, 49] |

(The rest of the new crews were nearest their own home. The first 48 maps gave 43 and 0 for Bastion, and 25 and 0 for Shoal.)

**Shoal do something else with it.** One of them ropes the hull and drags it home, and the others see you off. The hull was closer to their pile 20 s later on 20 of 24 maps, by 78 u at the median. Same trick, two crews, two different answers, and nobody wrote either.

![Shoal: today's kill you, the new one takes its hull home](lead/steal/shoal_sheet.png)

**A stranger can read it.** A fresh reader got two unlabelled sheets, today's crew in one row and the new one in the other, and was told only that blue is you. The rule for passing was written first. Both sheets passed. About the new Bastion: they want "the block, not you" (80% sure). About the new Shoal: "the block, and they'll shoot you to get it" (90%), and "I'd let go earlier, since the shooting seems to stop once they have it". About today's: they want "you, probably dead", and "I wouldn't count on dropping the block to save me". That last pair is what the whole project is after: the same trick is a lesson against one crew and useless against the other. (An AI reader, and the view is pulled back further than the game's.) ![The sheet for Shoal, as the reader saw it](lead/steal/reader_shoal.png)

**What if you bring them one instead?** Wonder tried it on 48 maps, guesses first (the lead ran it, and hasn't repeated it). New Shoal don't mistake a delivery for a theft: 48 of 48 pilots tow a hull into their pile and leave alive, and 20 s later it's still in there on 38 of 48 maps, against 0 when they don't want it. Today's Shoal kill 47 of 48. But **they don't thank you.** Steal a different hull afterwards and just as many come after you, and fewer thieves live (35 against 43 of 48). Bastion are ruder. Park a hull over their hatch and they push it out of the way. A bribe needs somebody who remembers who paid it, and none of these crews do yet.

**And what if you're the hull?** Wonder gave Shoal one more idea: a ship they can drag home alive is worth as much as a dead one. They do it. Sit still on the rope and they have you in their pile on 40 of 48 maps. The exciting part was the way out: throw the ship that's towing you a better hull, and it lets you go. **That part isn't true.** The lead added two pilots Wonder's test was missing:

| On the rope, you... | Out alive, of 48 |
|---|---|
| do nothing | 1 |
| **just keep flying** | **30** |
| throw a hull they want, and keep flying | 31 |
| throw a hull they don't want, and keep flying | 34 |

The offer is worth +1 [-7, 9] over flying on. A Shoal does take the hull, all 43 times it was thrown, but it's never the one holding you. A ship that's towing doesn't look at anything else. There's a second problem: they hook nearly every passer-by (47 of 48), where the same crew without the idea leaves all 48 alone. Wonder tried to fix both and stopped in practice, on its own kill rules. The one towing you does let go now, but as readily for a hull it doesn't want (7 of 10 out either way, 5 of 10 just flying on), and healthy pilots still got hooked 10 times in 10. So it's dropped.

What to know about it:
- **It needs one thing the game doesn't have: a loose hull.** One faction and today's harpoon are enough. The hull doesn't have to come from a dead ship. A few loose wrecks placed in the sector would do, and the plan for the Shoal sector already has a breaker yard and an old battlefield ([#2239](https://github.com/amindell11/astronomical-home/issues/2239)). See *What it would take in the game*.
- The map in the pictures is the first one where both thieves got as far as letting go. Today's crew usually kill the thief before that (40 of 48 against Bastion, 38 against Shoal), so their "ten seconds after" numbers come from very few maps.
- **It's too easy against Bastion.** An unarmed thief gets away 46 times in 48. There has to be some reason not to do it every time.
- **New Bastion fly into rocks when they're in a hurry.** 38 of 192 died that way, and nobody shot one of them. That's a fault to fix.
- The view is pulled back so you can see both. On the game's own camera, eight seconds later your screen is just empty.

## The one to build first: Veil that learn which way you sneak in

Sneaking past the Veil works, and once you know how, it always works. Opus fixed that without a suspicion meter. **When something leaves for good, they remember where it came in and how much trouble it turned out to be. The next quiet thing from that side starts with that much doubt.** That's the whole rule.

One fight, four visits by the same careful pilot, 26 s away in between, and the crew stays the same. 48 new maps by the lead, guesses first:

![Out alive on each of four visits](lead/learn/learn.png)

| Got out alive, of 48 | 1st visit | 2nd | 3rd | 4th | 4th, but by the far side |
|---|---|---|---|---|---|
| Last round's Veil | 48 | 48 | 48 | 48 | 47 |
| **Veil that learn**, same side every time | 48 | 44 | 33 | **22** | **46** |
| **Veil that learn**, a new side every time | 48 | 46 | 47 | **47** | |
| The same lessons, filed under the opposite side | 48 | 48 | 46 | 46 | 21 |
| Veil that only get warier with time | 46 | 43 | 33 | 12 | 13 |

Going round is worth +24 [17, 31] on the fourth visit, and a new side every time +25 [17, 32]. Opus had 46, 41, 31, 23 and 46 on its own maps. The last two rows are the controls. File the lesson in the wrong place and the wrong side shuts, so they really are learning a place. A crew that just gets jumpier punishes you whatever you do.

- **You can see it coming.** On the second visit, when most pilots still get out, a Veil on your screen has its nose on you 64% of the time you're drifting, up from 46%. Last round's Veil stay at about 42%.
- **There are two ways to beat it, and only one was planned.** Come in 60 degrees round or more (23 of 24; 30 degrees isn't enough), or be stiller. A pilot who never brushes a key gets 21 of 24 on the fourth visit through the same door. (Opus, 24 maps, not repeated.)
- **It stays out of the way until you're good.** A single visit plays out exactly the same with it on.
- **What's wrong with it:** they only learn once you've been gone 25 s. And you can't see the difference in still pictures, because it's about how long they look. It needs somebody to fly it: *Veil: four visits*.

Opus is now trying the same rule on the other two, each remembering the thing *it* cares about.

## The most exciting thing: you can start a war with a piece of scrap

Put all three new factions in one map, each busy with its own work, nobody flying, and no rule anywhere about each other. This is Wonder's test, repeated by the lead on 48 new maps:

| In the middle of the map | Two factions end up fighting |
|---|---|
| Two dead hulls that Shoal want | **48 of 48** |
| No hulls | 6 of 48 |
| The same hulls, but Shoal don't want them | 6 of 48 |

Shoal go to fetch a hull. That takes them through the Veil's patch. The Veil go for whatever has its engine lit. Nobody wrote the fight.

**And the player can start it, without firing a shot.** A simulated pilot who never shoots hooks a dead hull behind Shoal's pile, tows it to halfway between them and the Veil, lets go and leaves. The two factions fight on **36 of 48** maps. Flying the same way without the hook, 2. Sitting still, 2. (+71 points [58, 83], with the game's own bump rules. Before that fix it was 38, 7 and 6.)

![One of the wars a pilot started](lead/carry/war_28436.png)

That picture is one of the clean ones. Starting a war this way is dangerous: the pilot lives through 11 of 48, against 30 for the same flight without the hull. Nearly all of them die after letting go, to the Veil, while burning away with a lit engine. Where you leave a hull decides whether there's a fight (43 of 48 between Shoal and Veil, 8 of 48 behind Shoal's own pile). It hardly decides who's in it, because the Veil come to nearly anything that's being towed.

What's wrong with it so far:
- **Part of the killing was furniture, and isn't any more.** With nobody fighting, 60 of 192 Shoal used to die in 90 s, 49 of them on a dead hull, mostly by flying into their own pile. With the game's bump rule it's 2. Neon has also taught them to steer round wrecks, which takes those deaths from 15 of 48 to 1 even under the old rule.
- **You can see what Shoal want in it, and not what the Veil want.** Somebody who knows nothing about this project looked at an unlabelled war. Shoal: "collect the dead ships and keep them in one pile", 85% sure. Veil: "attack the pinks, or drive them off the pile", 45% sure. They gave 35% to the player having caused it. They also said nobody sensible would keep going in one at a time and dying on the same spot.
- It's a firework. The fight lasts about 19 s, two thirds of the ships in it die, and then the map is usually quiet for good.
- Each crew was only told about one enemy at a time, the nearest it can see. Astra has fixed that. The war still starts, and it's harder to live through (below).
- **Towing it in yourself doesn't pay.** The job was to clear out both crews and live, on 48 maps, with realistic aim and the game's own rules:

| | Best tenth of real aim | A middling run's aim |
|---|---|---|
| Just fight them | 30 of 48 | 9 of 48 |
| Start a war, wait, then fight what's left | 9 | 2 |
| The same trip and the same wait, no hull | 9 | 2 |

That's 44 points worse than fighting [25, 60]. An earlier version of this page called it a tie. That was measured with rocks that were too soft, and the player wasn't healed for every kill.

### Any two of them, by moving the thing one of them cares about

The doorstep war is between Shoal and the Veil. Wonder then asked whether a player can pick *which* two crews fight. You can. **Steal what one crew wants and drag it to another crew's place.** They come after it, and they're now fighting on somebody else's doorstep. All three crews on one map, a pilot who never fires, guesses first. Wonder ran 48 maps and the lead ran 48 new ones with the newest crews:

| What the pilot does | Who ends up fighting | Wonder, of 48 | The lead, of 48 | Same flight, nothing in tow |
|---|---|---|---|---|
| Tow the hull Bastion are covering to Shoal's pile | Bastion and Shoal | 45 | **44** | 1 |
| Tow the hull Bastion are covering into the Veil's patch | Bastion and Veil | 38 | **40** | 0 |
| Tow one of Shoal's wrecks onto Bastion's deck | Bastion and Shoal | 41 | **41** | 1 |

(The last column is the lead's. Wonder's were 2, 0 and 2.) In most of them both sides hit each other: 40, 35 and 37 of the lead's 48.

**It's what they want that does it, and not the noise you make.** The lead towed the *same* hull along the *same* route with Bastion not caring about it, and got 0 and 1 wars instead of 44 and 40. That's +92 points [83, 98] and +81 [71, 92].

![Top: towing Bastion's hull to Shoal. Bottom: the same flight with nothing in tow](wonder/strip18s_bs.png)

White is you, orange Bastion, pink Shoal, teal the Veil, and the square is the hull. In the top row Bastion leave their deck and cross the map after it. In the bottom row they stay at home.

- **It's dangerous.** The pilot lives through 26, 34 and 24 of 48, against 36, 41 and 47 for the empty flights. About half the deaths are rocks. The simulated pilot tows in a hurry and doesn't fight back.
- **The first shot often comes while you're still towing**, because the crew is already on your tail. So it's the towing that starts it, and where you're heading decides who else is in it.
- Bastion pay for it. They lose about 2.6 of their 4 ships when it's their hull.
- Firing a missile over Bastion's deck to bring the Veil does nothing (1 of 48). Throwing a Bastion ship onto Shoal's pile gets it shot at, and it mostly doesn't answer (7 of 48 both ways).

Like every war on this page it needs two enemy crews in one sector, and today's game has one.

**A war doesn't help you do a job.** Wonder guessed it would: start Bastion against the Veil, then spend 3 s in the Veil's emptied patch and leave. It got a good shot 13 of 48 instead of 34, and an average one 9 instead of 7, because two thirds of them died delivering the hull. The lead thought the pilot was the problem, because it stops in the Veil's patch to let go and then burns away. So the lead built one that throws the hull in while gliding past with its engine off, wrote down a guess, and ran it once on 48 new maps:

| Got the job done, of 48 | Straight in | War first | Same trip, nobody wants the hull | Same trip, no hull |
|---|---|---|---|---|
| Best tenth of real aim | **35** | 27 | 20 | 28 |
| A middling run's aim | 5 | 12 | 7 | 10 |

The war does empty the place out, down to 1.7 of 4 Bastion. But for an average player the trip alone does nearly as well as the war, and the lead's guess (20) was wrong too. **So a war is for clearing crews out when you can't outshoot them, and nothing else has been found for it.**

**Bastion follow the hull, and not you.** Wonder wanted to see how long a line of enemies you could grow by never letting go. The twelve-ship parade didn't happen: 6 ships at the median, 8 at most, and 4 with a hull nobody wants. Most of those are Shoal and Veil you're flying past anyway. But Bastion are different. They stay on its tail for a good while on 40 of 48 maps, and on 0 when they don't care about the hull. When the rope lets go and you burn off, 19 of the guards in sight were nearer the hull ten seconds later, 5 were dead, and none had come after you. That's from only 15 maps, so it was tested properly afterwards with one crew alone: see *The clearest proof*, at the top.

### The good way: leave them on the doorstep

You're towing a hull Shoal want, so they chase you and hook it too. Lead them to the edge of the Veil's patch, throw it, and **cut your engine**. The Veil go for whoever is still burning.

![A hull, a doorstep and an engine switched off](lead/carry/doorstep_29401.png)

Same job, clear out both crews and live. A middling player's aim, everybody sees everybody, 96 maps, with the guess and the bar written down first:

| | Clears both crews and lives |
|---|---|
| Just fight them | 15 of 96 |
| The same trip and the same wait, no hull | 15 |
| **Leave Shoal on the Veil's doorstep, then clean up** | **42** |

That's 28 points better than fighting [17, 41]. **A war is what you start when you can't outshoot them.** It's the first tactic here where knowing what each faction wants beats shooting. The war starts on 81 of the 96 maps.

How it got here, because it wasn't a straight line:
- With each crew only seeing its nearest enemy, it passed on 48 maps (18 against 8, +21 [4, 38]).
- With everybody seeing everybody, it shrank to 11 against 6 of 48, which could have been nothing.
- The cause was a bug. Shoal added up all the harm anybody did them and took it out on whoever was nearest, so when the Veil shot them they turned on you. They now keep a separate grudge for each attacker. That's the version in the table, and it got new maps and one try.

What to know about it:
- **It helps good shots too, with the newest crews.** Neon's latest Shoal, Opus's final Veil, friendly fire on, 96 more maps, guesses first:

| Clears both crews and lives, of 96 | Just fight | Same trip, no hull | Doorstep |
|---|---|---|---|
| A middling run's aim | 12 | 16 | **39** |
| Best tenth of real aim | 53 | 51 | **71** |

  That's +28 [16, 41] and +19 [5, 32] over fighting. With the older crews a good shot gained nothing certain (68 against 59), so the good-aim half has passed once and not twice. That's the version you can fly.
- You're not invisible while you drift. The Veil hit you at least once on 21 of 48 maps.
- Throwing the hull beats just dropping it by 15 points [4, 27], but not because it flies far. A Shoal always has a line on it already.
- **It still works if dead hulls hurt like rocks when you bump them.** 96 more maps, average aim: 36 against 11 for fighting and 9 for the empty trip, +26 [15, 38]. So it doesn't depend on that choice.
- Only a simulated pilot has done it.

You can fly it: *Two crews, one of you* and *One sky* on the list, see *Fly it* below.

## The short version

1. **Give them something to win besides your death.** While killing you is all they want, staying far away and shooting beats every faction. This is the biggest lever found. **Put that thing in a place, not on you.** When the prize was a photo of you, backing off to 49 u cut their success from 67% to 13%. When it was a ship going home, backing off barely helped: 58% to 71% for the captain, 58% to 46% for dead mates (24 fights each).
2. **Let them turn their backs.** Enemies' noses are locked on you, in the shipped game too, so they can follow you but barely overtake or fly beside you. It makes every faction move alike. Let them turn when they're too far off to shoot well, and three factions get three chases you can tell apart.
3. **Let them be wrong about where you are.** For 3 seconds after you break an enemy's view, it still knows exactly where you are. That is what makes a feint impossible today. The best place to be wrong is on arrival: a squad re-plans too fast in a fight for a mistake to show, but it can't take back where it came in. So far that buys the player quiet time, about 20 s, and not less damage.
4. **One simple rule per reaction beats a formation.** The best ideas are single geometric wants. The best behaviour falls out of them unasked.

**The clearest way to tell factions apart so far: what they do when you're not there.** Shoal shove loose wrecks into a pile, Bastion patrol a line between two rocks, Veil watch one rock from several angles. Each is one want, with no script. The lead sorted 12 of 12 unlabelled pictures, then 16 of 16 on a harder set where every picture had the same ships and the same drifting wrecks, then 16 of 16 again with a fourth kind mixed in that the lead had never been shown. They also leave you alone until you come close, and nobody wrote that rule.

![Three ordinary days](lead/ordinary_sheet.png)

**The best evidence so far: chase the tug, or get to the thing.** Today, backing off or holding your distance beats all three factions. Give each faction its own prize and no tactic does. Backing off to 49 u drops from 100% to between 11 and 27%. The best answer also changes with who you're facing. Against Shoal, fly at the ship doing the hauling. Against Bastion and Veil, fly to the prize and shoot from there. Two separate experiments found that same swap:

- Astra gave all three crews the same ships and the same prize, and changed only where the pilot flies. Going to the prize instead of the ship took wins from 104 to 134 against Bastion and from 68 to 135 against Veil, and from 223 down to 185 against Shoal (256 maps each).
- The lead gave each faction its own prize. The same change cost 24 points against Shoal and gained 8 and 2 against Bastion and Veil (128 maps each; only the Shoal number is certain on its own).

![Where to fly against each faction](lead/swap_chart.png)

That is two answers, not three. Picking the best of nine tactics per faction is worth about 10 points over one fixed tactic (279 wins of 384 against 239).

![Nine tactics against three factions, today and with prizes](lead/matrix_chart.png)

**It survives fights that keep going, but only as delay.** In the real game you mostly can't wipe them: 72% of squads land while an earlier enemy is still alive. So both experiments were run again with new squads landing on top of the old ones. Flying to the prize instead of the ship changed how long you kept it from them, in seconds:

| | Bastion | Shoal | Veil |
|---|---|---|---|
| Lead, own prizes, 128 maps | +8.6 | -13.6 | +2.2 |
| Astra, shared prize, 128 maps | +8.7 | -10.6 | +2.7 (could be zero) |

**The biggest problem right now: if squads keep coming, they always get one.** Against Shoal and Veil, none of nine tactics held out for 90 s, not once in 128 fights each. They got their prize after 12 to 28 s. So what they take has to be small enough to lose and possible to take back. A prize that decides the whole fight is the wrong shape for this game.

The swap also depends on how you shoot. It held up with very bad aim (+8 to +9 s) and vanished for a pilot who fires only every 4.5 s (+1.75 s, could be zero). Nobody knows yet which is closer to a person.

The habit of killing everybody does die, though. The best clear-the-squad tactic won 244 of 384 shared-prize fights with one squad, and 3 of 384 when squads kept landing.

## Whole factions, built from one want

**Shoal want hulls** (Neon, checked by the lead on 48 new maps). They sort wrecks into a pile before you show up. They'll haul off your dead and theirs, bolt dead mates on as armour, and leave when they've got enough. If they kill you, they strip your ship.

![Drop the wreck and they go home with it. Keep it and they swarm you.](neon/thumbnail_r5_feed_and_run.png)

| What you do | Result | Today's Shoal |
|---|---|---|
| Fly past at 38 u, don't shoot | never hit 98% | hit every time |
| Steal a wreck and keep it | 17% live | |
| Steal a wreck, then drop it | 69% live | |
| Back off to 49 u and shoot | kills them all 23% | 100% |
| The same, with your last wreck on the field | kills them all 2% | |
| Shoot the nearest from mid range, and get behind any that are wearing wrecks | kills them all 96% | 98% |

Weak spots: backing off leaves 44% of fights unfinished at 90 s. A hand-written goodwill score is in there and barely matters (81 to 83% of helpers live without it, 92 to 94% with it), so it should go. You can't see them start to mind you from 30 u. Dropping the wreck needs a tow line: ramming it out with your nose gives 6%.

**And the boss has an answer that isn't aim: pull its armour off.** One Shoal wearing three dead hulls. Hook it with the harpoon and yank, and a hull comes away. 48 new maps, game bump rules (Neon found it, the lead repeated it):

| Killed it and lived, of 48 | Best tenth of real aim | A middling run's aim | Best tenth, boss has two friends |
|---|---|---|---|
| Just shoot it | 21 | 3 | 10 |
| Hook it and only spin it round | 20 | 12 | |
| **Hook it and rip the hulls off** | **47** | **34** | **43** |

For a middling player that's 3 to 34, the biggest gap between knowing and not knowing on this page. The catch: today's harpoon can't do this. It throws whole ships, so ripping a piece off would have to be built, and so would the boss.

In that test the hook never misses with a clear line. Neon then made it miss like a person, on 48 more maps, with the boss alone: with good aim ripping wins 47 of 48 even when a quarter of the throws miss, against 31 for shooting. With average aim it wins 24 to 29 with a third to two thirds of them missing, against 7. With two friends around, average aim gets 9 with ripping and 0 without, so that one is still mostly a loss.

**The boss fights you for the hull.** It keeps a hull between you and itself 85 to 92% of the time, and it goes after the one you pulled off in over nine fights out of ten. In about half it gets one back on before you finish it. (Neon, not repeated yet.) You can fly it: *Shoal · Three-Hull Scrap Boss*, E on the boss, then E again. ![You hook a hull, pull it off, and the boss ropes it back](neon/r6_boss_tug.png)

**Ripping works on ordinary Shoal too, if you're a good shot.** In a fight that never stops, most Shoal squads have somebody wearing a hull within 30 s. Alive after 90 s, of 48, on the lead's maps:

| | Just shoot | Hook and spin | Hook and rip the hull off |
|---|---|---|---|
| Best tenth of real aim | 24 | 27 | **36** |
| A middling run's aim | 18 | 19 | 19 |

For a good shot that's 12 more than shooting [4, 19] and 9 more than spinning [1, 17]. Neon got 26, 27 and 40 on its own maps. A middling player misses about six hooks in ten on these small, quick ships, and gets nothing out of it. So against the big slow boss it's an answer for everybody, and in an ordinary fight it's a move for good players.

**A warning about the newest Shoal.** Neon taught them to stay and protect what they're wearing whenever you're near their pile. They stopped wandering off home, and they got a lot harder: with middling aim, just shooting, survivors go from 18 to 7 of 48 (11 fewer [3, 19]). With just shooting, bosses didn't turn up any more often either. The gentler version is the normal one again.

**You can wear their dead on your own nose, and they want him back.** Q on a dead hull winches it onto your prow, with its weight and its gun. As a shield it's bad: a good shot lives through 90 s 23% of the time instead of 56%, and an average one 15% instead of 31%. But they come for it. They pull it off you about five times a fight, against never when they don't care about it, and they go round behind you more (40% of the time against 30%). You land 50 to 65% more shots than with a bare nose, because they're close, and you die sooner. Nobody wrote a reaction to it. (Neon, 48 maps, not repeated by the lead. Neon also says they stay when they'd have gone home. That isn't shown: Shoal who don't want him back stay just as often. It needs dead ships to leave hulls. Fly any Shoal fight and press Q.)

**You can't read the tug-of-war from a picture yet.** Neon drew six unlabelled fights, three where the boss wants its hulls back and three where it doesn't. A fresh reader sorted all six, but only by noticing that three of the pictures had a yellow line in them. They took the tow rope for a shield and never saw anything being dragged. So that doesn't count. Neon redrew it at the size the game shows, with one rope colour for everybody, and it failed again. The new reader sorted all six, and noticed that a boss who wants its hulls chases you less. But they took the dead hulls for living helpers and the rope for repairs, and their advice was to get close and hit hard. **Dead ships have to look dead at a glance, or none of the hull ideas can be read.** That's a note for the art as much as for the AI.

**Hiding behind a dead hull doesn't work with today's harpoon.** 28 of 48 live 20 s with one hanging in front of them, and 34 with nothing. The rope is so long that the hull stops about 1 shot in 100, and Shoal fire more than twice as much at somebody who's stealing one. (Neon)

**Shoal don't fit "I'm no use dead".** With that rule they slide off your aim, but a good shot does only 10 points worse, which could be nothing, and somebody just running past gets out more often (58% against 44%). It's off. So it's a Veil idea and not a law for everyone. (Neon)

**Bastion want something covered** (Astra, first part checked by the lead). They keep the lifeboats out of the light and out of your gunline, and any ship or rock will do as cover. They don't care whose lifeboat it is, so tow one past the middle, let go, and **they finish the crossing for you**: 61 of 64 times on new maps, 1 of 96 when they can't push. Stop short of the middle and they take it back, 59 of 64. **The game's own harpoon does it.** Hook the ship once, burn for a second, then don't touch anything until the line drops by itself: across and at rest 76 of 80 times, 9 of 80 if the crew doesn't push. The lead got 58 and 6 of 64 on new maps, and 56 and 11 with slow, sloppy hands. Throwing it is worse (50 of 80 aimed at the far guard, 8 of 80 aimed straight at the berth). It fails when the rocks are more than about 40 u apart, and you have to be able to see the light. The lead could: with the labels off, 4 of 4 safe places picked and no wrong ones. ![Where would you leave a hull?](astra/r4/shadows.png)

They also react to where you point your gun. Aim silently at the lifeboats and they move into the way, blocking 94% of the straight shots, against 34% from a matching spot on the other side. Turn away and they go back to shading. With the gun pointed away they never fired on 64 maps. (Astra's numbers, not repeated yet. They give almost no warning before they fire.) **You can see them decide.** Shown 12 still pictures with no labels, the lead said which crews were about to carry the lifeboat home and which would only shade it, and got all 12. When they've left the hatches and are standing on its far side, they're taking it home. ![Which crews are carrying it?](astra/r4/flight.png)

**You can stare a hole in the wall** (Astra, repeated by the lead on 48 new maps). A guard now counts cover only for as long as it expects to live there, because a dead guard covers nothing. So your gun becomes a handle, and you don't have to fire it. Hold your nose on one end of the deck and the guards there step out of the way:

| One ship that never fires, 5 s on each end | Opened an end: Astra | The lead | Opened both ends: Astra | The lead |
|---|---|---|---|---|
| Guards who count living | 42 of 48 | **42 of 48** | 18 | **23** |
| Guards as they were | 11 | 12 | 1 | 3 |
| Guards who read your nose backwards | 12 | 18 | 0 | 0 |
| Same guards, nose turned away | | 0 | | 0 |

It makes little difference in a fight between Bastion and Shoal, where every guard still dies to guns. A shot fits through the hole on 39 of Astra's 48 maps, against 10 and 10. It's slow: at 2.5 s an end it works on about half as many maps (23, 6 and 0), nearly always at the second end you look at. And they shoot back while you stare, about 55 damage in 20 s.

**But it isn't a good way in.** Astra gave it an exam and bet against it, correctly. The job: hit a hatch three times and get out alive within 26 s, on 48 new maps.

| Got it done, of 48 | A middling run's aim | Best tenth of real aim |
|---|---|---|
| Fly straight at it, shooting | 48 | 48 |
| Fly round the end of the wall | 48 | 48 |
| Stare, then shoot through the hole | 42 | 45 |
| Shoot the guards first | 12 | 30 |

So the hole is real, and nobody needs it. The lead then checked what the new rule costs Bastion, on 48 more maps. A middling pilot flying straight in gets out 40 of 48 times against the old guards and 46 against the new ones, for 82 damage and 51. The new guards hurt you a third to a half less.

**What the wall is good for: it has a front.** That job was too easy to show it. So Astra took the shield pylon from the game's own Strongpoint (240 health, ten hits, solid), put it behind the wall, and fixed that choice before running anything. 48 new maps:

| Destroyed it and got out, of 48 | A middling run's aim | Best tenth of real aim |
|---|---|---|
| Straight at it | 4 | 1 |
| Straight at it, guards there but not shooting | 48 | 46 |
| Straight at it, no guards | 48 | 48 |
| Round the end | 48 | 48 |

It's their guns and nothing else. All 91 pilots who died going straight in were shot. Going round works because the pylon then soaks up their shots. They can still see you, and in 96 runs they put 706 shots into the thing they were guarding. So what a player can learn about Bastion is *don't stop in front of them, get round behind the thing they're guarding*. There's no trap: once you're in, you get out. Going round works every time against the old guards too, so it isn't a hard fight yet, and **the "dead guard covers nothing" rule adds nothing here. Astra's advice is to drop it from Bastion, and the lead agrees.** The table was measured before the friendly fire fix. With it on, and the guards able to see past the pylon as they can in the game, Astra got 3 and 0 straight in, 48 and 48 round the end.

**Why they can't stop you going round: they're 0.6 s late.** They do notice in time. But your first shot from behind lands 0.3 s after you cross, and even the fastest guard, moving perfectly, gets there a median 0.6 s after that (late in 92 of 96 runs). By your last shot you're so close to the pylon that nobody fits in between. And half the time they're still busy shoving a wreck around at the front. So reacting faster won't fix it. ![How late they are](astra/r6/front.png)

**Covering everywhere you could be didn't fix it either.** On 48 new maps the wall did wrap into a horseshoe as you got close, and going round still worked 47 of 48 times, for more damage (28 up to 47). The bar was 36 or fewer. It also made the front softer: 8 up to 15 of 48 got through with average aim, 3 up to 16 with good aim. Four guards can't be everywhere. So this is what Bastion are: a dangerous front and an open back.

**What does close the back is somebody else turning up there.** Nobody wrote a rule for it. Bastion keep things covered, and a second enemy behind them is one more direction to cover. You happen to be standing in it.

![Where the guards stand, with and without someone noticed behind them](lead/turn/turn.png)

It only bites if the job keeps you there. Astra put a Veil crew 85 u behind the pylon, where the two crews mostly leave each other alone until you start shooting, and made the pylon tougher. The game's pylon has 240 health. The other two are longer jobs that don't exist in the game.

| Pylon health | Out alive, Bastion alone, of 48 | With the Veil behind |
|---|---|---|
| 240 | 48 and 48 | 48 and 47 |
| 480 | 46 and 46 | 35 and 31 |
| 720 | 42 and 36 | **11 and 9** |

(Average aim, then good aim.) On the 720 pylon, six seconds after getting behind it 1 of 96 pilots was dead. After ten seconds 47 were, against 6 with Bastion alone. ![Time behind the pylon](astra/r7/clock.png)

61 of those 76 deaths were Bastion's guns and not the Veil's, and every one of those shots came from a guard who was already round the back (Astra). So the lead took the reasons apart on 48 new maps, guesses first, 720 health, both kinds of aim together:

| | Out alive, of 96 |
|---|---|
| Bastion alone | 80 |
| Veil behind, as they are | 21 |
| Veil behind, never firing | 25 |
| Veil behind, but Bastion can't notice them | 60 |
| Veil behind, never firing and never noticed | 85 |

Being noticed is what does it: 62 points [51, 74] with the Veil's guns off. Guards spend 25% of their time behind the pylon instead of 5%. They hardly ever go for the Veil, who are their main target about 3% of the time. There was a dull explanation, that any enemy can set a guard off and it then shoots whoever's nearest. Taking that out of the code changed nothing (20 and 24).

**The catch: nobody has found a good way out of it.** A trap you can't learn to beat isn't a good fight. The lead tried five pilots who react to what's on the screen. On practice maps, going round to the front when the guards come to the back was useless, because the front never opens. Circling to keep the pylon between you and them, drifting with the engine off between goes, and starting the fight and clearing off for 20 or 40 s didn't work either. Leaving for that long is the worst of them, because the Veil hunt you. The best was going in bites: leave sideways when you see a guard come round, wait a few seconds, go back in. On 48 new maps with a written guess, out of 96:

| | Stay and keep shooting | Bites |
|---|---|---|
| Bastion alone | 77 | 85 (+8 [0, 17]) |
| With the Veil behind | 20 | 33 (+13 [4, 22]) |

It probably helps, and it missed both bars set beforehand (+8 with the interval clear of zero, and +20). So for now the only good answer is to be finished in about six seconds.

**Part of the trap was the starting line.** In that scene you begin right in front of the wall. Opus started the same pilot 105 u out and let it fly in, and 35 of 96 got out instead of 10 (+26 points [11, 40]). Bites on top of that don't help (26). Without the Veil it's 69, so the trap is real and shallower than the tables above say. Opus also tried making the two crews fight first, throwing missiles, and waiting. None of them is a way out. Its advice is a shorter job. (Not repeated by the lead.)

And in the game a sector has one faction, all on one team (`WaveDirector.cs`), so this needs two crews that are enemies of each other, and a longer job.

**What it was meant to be didn't work.** The idea was two crews where the answer to one is the mistake against the other: burn round Bastion's wall and the Veil behind it get you. On the game's own pylon burning round still got out 25 and 26 times of 26, so Astra stopped there. The Veil first shoot at you about 2 s after they notice you burning, and by then the job is nearly done. "Out" there means crossing a line 30 u past the pylon, on the Veil's side, so the lead checked that those pilots live. On 48 new maps, 86 to 90 of 96 who flew away were alive 20 s after the pylon fell.

One way it goes wrong: chase the guards about without shooting, and 20 of 24 lifeboats get destroyed, 2 of 24 if they can't tell where your gun points (Astra). Full write-up: `astra/round4.md`.

**Veil want to see** (Opus, checked by the lead on 64 new maps). They watch whatever isn't drifting. About everything in their patch they ask one question: how wrong could my picture of this be if nobody looks? A rock or a dead ship, not at all. A burning engine, a lot. There's no alarm and no patrol mode. A patrol is what it looks like when nothing is surprising.

| Get in, do a job, get out alive | This Veil | Today's Veil |
|---|---|---|
| Burn straight through | 14% | 53% |
| Cut your engines whenever they look at you | 42% | 0% |
| The same, and fire missiles at nobody | 86% on the real rack, in a different job | |
| Fight your way through | 44% | 62% |

![You burn, you drift, you send off a missile](opus/veil.png)

On the game's real missile rack, 64 more maps (Opus): coast only 36%, one missile 41%, two 52%, everything the rack gives you 70%. The gain from one or two could be luck. The gain from the full rack isn't (31 points, [16, 47]). It holds with nine ships on the field. It needs steady hands: brush a key every 3 s while drifting and it drops from 66% to 28%. Full report: `opus/round3.md`.

**They can explain themselves in ten seconds, with no text** (Opus). You drift in with your engine off. A dead hull coasts through the middle of them and they let it go. Then somebody else's ship flies through with its engine lit, no closer than the hull was, and they turn, shoot it down and follow it out. That comes off on 29 of 40 maps. It never does with today's Veil, who only care about you, or with a crew that looks at anything moving. The lead matched all six unlabelled strips to the right crew, and so did somebody who knows nothing about the project, 88 to 95% sure of each kind. Asked what they'd do differently after watching it, they said: cut the engine, coast past, don't shoot. They were 70% sure it was about the engine. The rest was that it could be a grudge against the other ship, because nobody in the scene tries it on *you*. Opus staged a version where they try it on you, and **it taught the wrong lesson**. A new stranger still sorted the crews 6 of 6, but came away thinking the Veil were guarding the dead hull, and that you should leave it alone. The hull floated right past you just before they turned.

**Staged again, with the hull gone before you do anything, it teaches the right lesson.** A third stranger got all six rows, 93% sure, and then said what they'd do next time: thumb off the thrust, one short push if you have to move, coast, and don't touch it again even with one right on top of you. What told them was one pair of frames, the same ships in the same places, engine off and nothing happens, engine lit and you're hit. About today's Veil they said they couldn't name a rule beyond "they shoot you on sight". ![Six meetings, two kinds of crew](opus/r4/meet_sheet.png)

What's still missing: the reader couldn't tell from it how much burning is too much, or whether the Veil ever calm down again. (Opus measured both. A 0.3 s push is nearly free, 0.6 s gets you shot at on 36 of 40 maps, and they calm down about 2 s after you stop.) The reader also said they'd have missed the dead hull's hint in play, because it's over before you know there's something to learn. On the game's real camera, a player who does it right only sees the lesson land on 23 of 40 maps. It needed the Veil to be three to four times less jumpy. Opus checked what that gives away, and to a good shot it gives nothing: they get out 12% of the time however jumpy the Veil are. What it does is make sneaking nearly free, 75% up to 94%, so sneaking needs to be harder some other way. Opus is on that now. (All three readers were fresh AI sessions, and this one pointed out that it could see the project's notes. Nothing in them gives this answer, but it isn't the same as a person.)

![The same ten seconds with the new Veil and with today's](lead/opening_two.png)

### One rule that stops them queueing up to die

The Veil fly at whatever they can't account for, one after another, and a good shot parked at 26 u picks them off as they come. Opus changed how they count: **a look is only worth something if I live to finish it.** Nothing about ranges, retreating or player skill. The lead ran the same test again on 48 new maps, with the game's bump rules and the guess written down first:

| Did the job and lived, of 48 | As they were | With the rule | The rule, reading your nose backwards |
|---|---|---|---|
| Good shot, sits at 26 u and shoots | 36 | **17** | 39 |
| Coasts in quietly, sometimes brushing a key | 33 | 34 | 36 |
| Coasts in quietly, steady hands | 42 | 39 | 43 |
| Middling shot, sits at 26 u and shoots | 2 | 0 | 6 |

The rule costs the good shot 40 points [21, 58], and sneaking in is as good as it was. Before, shooting and sneaking were about even. Now sneaking wins by 35 [17, 54]. Opus got the same on its own maps (77% to 31%, quiet 56% to 58%). The last column is the control: with the rule in and the direction of your gun read backwards, the good shot is back where they started. So it works because they can see where you're pointing. They only weigh *your* gun. Opus also built one that weighs everybody's. They still walk into the Shoal, just as many of them die, and a good shot does better against them, so it's staying out.

**The version to build is this one with more patience** (Opus's round 4: `last: true, calm: 12, mates: true`). The lead ran it on 48 more maps with friendly fire on:

| Did the job and lived, of 48 | The old Veil | The final Veil | Final, reading your nose backwards |
|---|---|---|---|
| Good shot, sits at 26 u and shoots | 39 | **18** | 32 |
| Coasts in quietly, sometimes brushing a key | 28 | **47** | 42 |
| Middling shot, sits at 26 u and shoots | 1 | 0 | 0 |

The good shot loses 44 points [27, 60] and the quiet player gains 40 [27, 54]. That's a faction where the obvious way in is bad and the way you can learn is good. By itself it was too good: 47 of 48 means there's nothing left to do once you've learned it. Letting them learn your way in fixes that (see *The one to build first*, near the top).

**You can tell when they're looking at you**, because the nose is the eye: the lead called 21 of 24 frozen moments right, and caught all 7 real ones. **Correction:** an earlier 84% here came from a pilot who reloaded faster than the game allows. On the real rack, in the shared job at the top of this page, it's 86%, using a median of 5 missiles in 54 s. ![Are they looking at you? You are the blue dot](lead/veil_point/seen.png)

**The Veil will shoot your Shoal for you.** Lead three Shoal into the Veil's patch and cut your engines. The Veil go for the ships still burning. You live 31% of the time, against 2% if the Veil can't notice the Shoal, and 1.5 of the 3 Shoal die against 0.25 (64 new maps by the lead, after 64 by Opus). You still die two times in three, and running straight through instead of coasting gains nothing. In the shipped game two ships are enemies whenever their team numbers differ, so this needs no new combat rules.

**Put two crews round one wreck and you can see they're fighting over it.** From the tracks alone, the lead picked out the six fights where Shoal and Bastion both wanted it from six where they were only enemies, 12 of 12 (Astra). It isn't a story yet: the wreck gets shot to pieces every time, and when it can't be destroyed Shoal just take it (32 of 32) and Bastion let them. ![Six of these are about the wreck](astra/r5/tracks.png)

**Unless it's a brick in Bastion's wall.** When Shoal take a wreck that's plugging the wall, most of the Bastion crew leave the deck and go after it. When they take one from 25 u away, the crew hardly moves. From the Bastion tracks alone, the lead sorted 12 of 12. In the first ten seconds the middle of the deck is covered for 2 to 4 s, not 9. Nobody wrote that. They're going to fetch it: every push they plan would put it back over the deck. You can pull the brick yourself with the harpoon, and it's a real shortcut through the middle, but **you never need it**. On a job where you have to shoot the deck, with late hands, pulling the brick gets 47 of 64 out and just flying round the end of the wall gets 50, for less damage. With the game's bump rules it's 55 and 56, so still no reason to do it. What a wall needs is rocks at its ends. ![In six of these somebody took a brick out of the wall](astra/r5/watch.png)

**The game already has the tools.** The player's harpoon hooks a body, drags it for up to 6.5 s and throws it at the cursor (`Harpoons.cs`, Trawl mode), which is what Shoal and Bastion need. Missiles are what Veil need. Harpoon and missiles share one slot, so what you brought would decide which faction you can slip past. What's missing is a loose hull to use them on (see *What it would take in the game*).

Whether the three ways past are really different: yes for Bastion and Veil, weakly for Shoal, and not if you sit at mid range and kill everybody. See the headline at the top.

## What works

Each result was compared with the same AI minus the one thing that is meant to cause it.

| Idea | From | Evidence | Weak spot |
|---|---|---|---|
| **They race you for your own wreck.** Your ship from your last death is drifting on the field. If Shoal rope it, they bolt it on and shoot you with your own gun. | Neon, checked by the lead | The first thing here that kills a player who backs off. Backing off to 38 u died in 27% of 64 fights, 2% against the same squad with no wreck. It's the gun that does it: with a weak gun on your wreck, nobody backing off died. Cutting the tow kept the wreck from them 80% of the time and won 80%. Killing the others first and then getting behind won 89%. | It also punishes fighting close: circling wins 19% instead of 45%. If they start the fight already wearing it, most tactics lose every time, so they must have to fetch it. How your last wreck gets there is a new rule for the game. |
| **You start the turn, they finish it.** A Bastion carrier has four shield plates, and the crew wants one of them covering the open side. They don't care which. Shove it past halfway and they finish the move and defend the new side. A weak shove gets undone. ![Four frames of the turn](lead/carrier_sheet.png) | Astra, attacked by the lead | A minute after one good shove the carrier still sits where you put it 95% of the time, and 94% after two minutes. It hardly ever turns by accident: 5% with a player fighting right beside it, 76% if no crew looks after it. Shove and leave killed the pilot 9% of the time, about the same as leaving without shoving. **It has a point, too.** Give the carrier one working hangar and the next pair launches from wherever you left it. A minute after the shove they do 2.7 damage if you sent them away and 80.4 if you turned it toward yourself, about 31 if the door is random. A pilot who flies out and comes back dies 22 times of 128 against 64. ![A minute later the door still opens your way](astra/r3/regret.png) | You have to boost into a gap from close range. 30 degrees off drops it to 33%, and hitting a plate head-on to 5%. The carrier's weight is tuned: twice as heavy and nothing moves. Letting the pilot miss and try again for 15 s fixes that: 241 of 256 from a scattered start, and 252 with a notch cut in each plate. **The hangar only matters if you have to stay near one spot.** A player who can just move takes 10 damage instead of 90 after a bad turn, and then steering it is worth nothing. **So park something nearby that can't move.** With a disabled ship 20 u away and the pilot off fighting whoever is closest, that ship ends up 9.9 u from its berth if launches were sent away and 32.3 u if they were sent at it. With random exits, 19.4 and 20.5 (128 maps, recomputed by the lead). ![You can leave, the disabled ship can't](astra/r3/berth.png) |
| **An ordinary day.** The squad is already busy when you find it, and you decide whether it becomes a fight. | Wonder, tested by the lead | A player who parks 55 u away and never fires goes 40 s without being hit 66% of the time against Shoal, against 3% today. At 25 u that drops to 13%. There is no switch: the nearer you are, the more the fight outweighs the job. If you attack, rushing is about as hard as today. The shipped game has a natural place for this: strongpoint patrols already fly unaware until they see you, on a route that ignores faction (`StrongpointPatrol.cs`). | One judge, who had seen the first key before the harder set. Bastion only ignore you from about 65 u, and Veil barely do. Circling gets easier, and backing off still beats everyone. Shoal are poor at actually finishing the pile. **A version that warns you first has two holes.** It holds fire until about 8 s on a slow approach (2 to 3.5 s today), and a pilot who turns round after 5 s gets hit in 0, 1 and 0 of 64 approaches (52, 58 and 59 today). But that warning couldn't be seen: with the player hidden from the picture, the lead's guess at where they were was 94 degrees off, no better than chance. **Turning their noses to you while they keep working fixed that:** 16 degrees off, 14 of 15 close. It broke something else. Shoal now hit the pilot who turns round after 5 s in 36 of 48 approaches (Bastion 1, Veil 3), and nobody could tell from the picture that they were about to shoot (12 of 24). **The next version fixed both.** The bug was that a towed wreck bumping into them counted as being shot. Wonder now gets 2 of 48, the lead gets 4 of 48 on other maps (Bastion 0, Veil 0), and on a slow approach their first shot comes at 9 s with about 6 s of warning before it lands. It holds for all three crews: fly past and you're hit in 0 to 4 of 48, park nearby and it's 0 to 5, creep right up to the work and it's 46 to 48. The lead reads "about to shoot" right 18 times of 24: they've dropped the ropes and turned round. ![Which of these are about to shoot?](wonder/shoot14_sheet.png) They also let you shoot them: backing off to 49 u costs you 6 to 15 damage, 8 to 18 today. |
| **Bring it back.** Disable a Bastion captain and the crew shoves the ship home with their noses. You can shoulder it the other way. | Astra | In 64 open fights each, the crew got their captain home 51 times against circling and 47 against backing off. In 64 open fights an autopilot trying to steal it succeeded 44 times. With the crew's noses locked on the player it succeeded 0 times. | Shooting the disabled ship is too easy unless you need it intact. No person has tried the steal. A clumsy simulated pilot with 0.2 s of delay never managed it on the bare hull, and 26 times of 64 with a grippy rim around the ship, the same for both sides. **How to do it:** get within about 5 u before you start pushing. Lining up the perfect push from far away took that pilot 2 of 64, getting close first took 21 to 30, and overtaking the captain first took 25 to 27. The lead repeated the free nose, the rim and the overtaking on 64 new maps and all three held. |
| **The Photograph.** Veil need two clear views of you from different angles for about 4.5 s, then leave with it. | Wonder, built by the lead | Backing off wins 38%, down from 100% against today's Veil. Breaking their sightlines wins 69%. 16 fights each. | Rushing them still wins 58 to 81% depending on the maps. Wonder's version, which wants you moving across their view, cuts rushing from 58% to 33% on 24 new maps. It overshoots: circling became nearly hopeless, and a second version didn't fix that. The bigger problem is that backing off to 49 u beats every version, because you are faster than they are. **Moving the subject fixes that:** aimed at a fixed object, the same Veil got their picture 100% of the time against 49 u, and 0% when it was of you (24 maps). The first fixed-object version was over in 6 to 7 s and rushing beat it 79%. **A slower one** takes 13 to 24 s: parking your ship in the camera's way wins 92%, rushing 54%, backing off to 49 u 17%. Much of its picture comes from cameras you kill while they're looking, which may feel unfair. |
| **Self-feeding salvage.** Shoal weigh hauling a dead cousin home against screening, hunting you and leaving. No fixed roles. | Neon | Checked by the lead on 20 new seeds per player style: ships switch jobs mid-fight and stick with it in 50 to 100% of fights, 0% without salvage. Backing off destroys 2.2 of 4 ships, down from 3.9. | Easier to survive (rushing goes from 45% to 100% alive), so it needs losing the hulls to matter. It is a scored menu of actions with hand-set values, close to the utility scoring rejected before. |
| **Three ways to be chased.** Shoal follow your exact trail, Bastion charge past you and swing back, Veil fly alongside. ![Three chases](lead/chase_sheet.png) | Wonder, tested by the lead | The lead sorted 12 unlabelled pictures without a mistake. In armed fights on identical ships a program names the faction 67% of the time, against 46% for today's factions and 33% for guessing, and the squads stay as dangerous. | Backing off gets a little easier. The judge knew what to look for. |
| **Same prize, three crews.** Bastion push it with their noses, Shoal pull it on ropes, Veil move it without touching it. ![Three ways to move it](astra/r2/three.png) | Astra, judged by the lead | From the ships' tracks alone the lead named 24 of 24 unlabelled pictures, half of them with a pilot fighting for the prize. From the prize's path alone it was 0 of 24, but every picture went into the right pile with the wrong name on it: each crew looks different, and you have to learn whose is whose. The best place to fly also differs, see the top of this page. | First four seconds only, one informed judge. Two answers between three crews. A pilot who can pick from more tactics closes most of the gap. |
| **They arrive where you were last seen.** Today every wave lands in a ring around you, facing you. Here the next squad lands around the last place its dead friends saw you. | Opus, tested by the lead | **It buys you quiet.** Move on after the last kill and you get about 20 s with nobody on you against Bastion or Veil. Today you get 2 to 3 s whatever you do. A simple learner worked out how to steer where Veil and Bastion land (36% to 86% over 20 squads), so a person might too. When you clear the field the game already waits 6 to 12 s before the next wave. | **It doesn't make you safer, and this page used to say it did.** The old number, 28% less damage per kill against Bastion, came from fights that ended too fast. At real fight length it's about 8% and could be zero (64 new maps). The basic rule never finds a player who keeps running. Adding the engine glow you leave and your heading fixes that (Veil 12 s instead of 86, 11 today), and then moving on saves nothing at all. Shoal land about 200 u off whatever you do. Only 28% of squads arrive to an empty field. So it needs something worth doing with 20 free seconds. |
| **Shoal wear their dead.** A ship ropes a dead wingmate, drags it clear of you and bolts it on. The dead hull stops your shots, its gun still fires, and the ship turns heavy and slow. No stat bonus, no roles, no menu. ![From the front, then from behind](neon/thumbnail_r3_boss.png) | Neon, checked by the lead | One ship wearing three dead mates is a boss nobody designed. Backing off, circling and rushing cleared 0 of 48 fights each, and rushing died every time. Getting behind it cleared 48 of 48 in 14 s. A simulated pilot who knew nothing about the shield and just circled close, with 0.2 s of delay, cleared 54% and died 4%. In squad fights, backing off to 49 u clears 54% instead of 100%. | In a single squad it rarely builds itself, 1 or 2 fights in 24. **When squads keep landing it does:** 35 to 38% of fights by 90 s against a patient player and 50 to 60% by 180 s, about 50 s from the first hull to the third. At long range it's a standoff where nobody gets hurt. The gun without the shield does nothing. An earlier version gave a stat bonus and was far too strong. |
| **A feint that fools the whole squad.** Run at the edge of a rock, dash back, hide. | Astra | A clean opening in 28 of 32 fights, 0 of 32 when ships don't guess from their last sighting. It still worked 28 of 32 when every ship had only its own eyes, and 32 of 32 on new maps when they couldn't talk to each other at all. | Going around was still the quicker way to the prize. It needs those 3 seconds of free knowledge gone. That exact comparison, the game's rule against guessing, is still being run. |
| **The wall that falls back.** Bastion only value a gap they have enough ships to close, so each kill sends the line back to a narrower one. | Astra | Fell back in 32 of 32 runs, 0 of 32 without the rule. | Flying around it won 32 of 32 live fights, and random rocks almost never give two good gaps in a row. A fortress idea, not a field one. |
| **What they do about their wounded.** One number sets where the others go: between you, behind you, or beyond. | Wonder, built by the lead | Mates shield a wounded ship 24% of the time, up from 7%. On identical ships, hiding behind rocks wins 75% against shielders and 25% against ambushers. | The ambush can't be seen by eye. Shielding doesn't save the wounded ship. 16 fights each. |
| **Evolved squads.** An offline search finds different ways to fly the same ships. | Neon | A program told three squads apart by motion 80 to 86% of the time (guessing 35%). Today's factions score 48 to 56%. | Pure combat never beat backing off, in any of 29 evolved squads. |

## What failed, so nobody repeats it

- **Lying to the squad's last survivor.** It works: they'll land 200 u the wrong way. It hardly pays. Against Bastion it saved about 7% damage per kill on the simple arrival rule (seen twice), and exactly nothing once squads also land where you were heading (96 maps). Against Veil and Shoal nothing could be shown. Fancier lies added nothing. What a lie buys is 20 to 30 s alone, and Petri has nothing to spend that on yet. (Opus)
- **Shoving their orders somewhere else.** The marker for where they'll land can be rammed out of place. The first run looked good, and the repeat with a better control said no. Standing behind the spot where a Bastion squad will land does pay, about 20% less damage per kill, but any marker would do that. (Opus)
- **A warning only a program can see.** See *An ordinary day* above. If the point of a behaviour is that you read it, test it with the player hidden and try to point at them. (Lead)
- **The ship that gets away brings friends to where it last saw you.** Staying put, moving, showing yourself in the wrong place, shooting the messenger and following it home were all worth 2 s or less. Following a ship that's leaving only pays if it leads somewhere. (Wonder, 12 maps each)
- **Hiding so well you never do the job.** A pilot who kept rocks between himself and them took almost no damage and finished 0 of 72. (Wonder)
- **Covering each other's backs.** Bastion tried more often and it changed nothing: 30 of 32 got out with it and without it. You're only lined up on somebody's back for about 0.4 s, and the ship that wants to help is typically 8 u away. Even flying perfectly it could get there in time in 19 of 96 cases. They can cover a place, and they can't cover a line that moves with your nose. (Astra)
- **A neighbourhood that stays busy because nobody may shoot.** Three factions kept each other company for nearly ten minutes out of ten with almost nobody dead. It worked by telling the Veil never to be worried enough to fire. It has to simmer and still go up when you light it. As they are, the three factions give one busy minute in ten. One part is worth following: start a big wreck on Bastion's deck, drifting away, and they follow it out of their corner for most of ten minutes (2 maps of 3). (Wonder)
- **Neighbours who get used to each other.** Animals with territories mostly leave known neighbours alone, so the Veil learned to stop caring about anything that always flies the same way. It broke their ten-second introduction and halved the wars a player can start. What it did show: tow a hull at a steady speed and they never hit you, jink and they do. (Wonder)
- **Helping them with their job.** Towing wrecks to the Shoal pile gets you shot slightly less. Filling a gap in the Bastion line does nothing. (Wonder)
- **Predicting the player better.** Even perfect knowledge of your future didn't make squads fly better, only aim better. They re-plan 8 times a second in Petri, so a wrong guess costs nothing. Learned habits, learned reflexes and timing your overheats were all no better than simple guesses. (Opus)
- **Fooling them in the middle of a fight.** Under six different rules about who knows what, a player who hunted whoever wasn't looking did no better. If you can shoot a ship, it can see you. (Opus)
- **The wall charges a ghost.** Bastion ships that commit to a charge missed 75 to 99% of the time even when they knew exactly where you were. (Wonder)
- **The auction**, where a harpoon line makes a ship protect "its" part of you. Ships shielded you just as often with ownership switched off. Lines last 3 to 6 s, too short to read.
- **"The middle is the medal"**, Bastion crowding their captain for rank. It never closed a gap, and it looks like sloppy flying.
- **Chasing styles with a locked nose.** All three looked the same, which is why the new ones let the nose go.
- **Hiding-behind-a-rock reactions.** They added nothing to telling factions apart.
- **Veil photographing where you aren't.** Ships that had lost you could still finish the picture of where they thought you were. It happened, and it never changed who won.
- **Two-angle positioning alone.** It changed the geometry and not the result.
- **Evolving Shoal that turn their noses freely, combat only.** 0 kills in 40 against backing off, and less damage than with the nose locked. A free nose pays only when a ship has something else to do.
- **Making each faction's dead do something different to the prize.** Bastion wrecks jam the rim, Shoal wrecks hang on the rope, Veil wrecks keep pushing. It made the factions no more different to beat than letting wrecks vanish. (Astra, 128 maps per arm)
- **A wingmate's pod carried off alive.** Once they had it, no tactic got it back in 196 tries. (Wonder)
- **Your old hull worn as their shield.** With escorts around, every close tactic fell to 0 or 1 win of 28 and backing off was still best. It punishes the revenge it's meant to provoke. (Wonder)
- **Using a corpse as bait.** Neon saw 29 points of gain. On 48 new maps it was 12.5, anywhere from -6 to +31, and the same pilot does nearly as well when there are no corpses.
- **Three different answers for three crews.** Tried with one squad, endless squads, ships that can't die and tougher ships. A single well-chosen tactic always came within a few points of picking one per crew. Two answers is the most anyone has found. (Astra)
- **Two factions fighting each other over the same prize.** You can fly so they hit each other by accident (54 of 64 fights), but nobody turns on the other side. (Astra)
- **Letting squads learn over generations.** Three clans fought 15 generations against different players. They got deadlier and also more alike: a program told them apart less often than clans that had changed at random.
- **Bribing Shoal with a hull before you rob them.** They keep the hull and chase you just as hard. (Wonder)
- **Buying your way off a Shoal's rope with a better hull.** Flying on works just as well. (Wonder's idea, the lead's control)
- **Giving Bastion cover as a present.** They push it off. (Wonder)
- **Starting a war so you can do a job in the place it empties.** Tried with two different pilots. The trip costs more than the war gives back. (Wonder, the lead)
- **A long parade of all three crews behind one stolen hull.** Only the crew that wants it follows. (Wonder)
- **Veil that get warier the longer you're around.** They shut you out whatever you do differently. (Opus, the lead)
- **Raising or lowering a squad's fear.** Sixty times more or less fear moved damage about 25%.

## Facts about the game as shipped

- Making squads arrive where you were last seen would take two changes together: where the ring is centred (`WaveDirector.cs`), and the 3 s of live position every arrival is given.
- With a target, an enemy's gun aim owns where the ship points, except during a ram: `AIFlight.cs:214-217`, `Gunner.cs:144`, `Rollout.cs:79-87`.
- Turning all the way round takes 0.9 to 1.6 s depending on the ship. Bastion are slowest. Turning away is already a real opening.
- Waves, patrols, hunts and elite escorts all hunt by their own sight, 70 u with a clear line, and don't share it. A ship loses you 3 s after its own view breaks. During those 3 s it still reads your live position. Then it circles where it lost you, wanders if it has to, and takes you back: `Senses.cs`, `Pilot.cs` (`Roam`), `WaveDirector.cs:758`. The elite itself has no such limit. **An earlier version of this page said enemies never lose you. That was wrong.**
- **Enemies can hurt each other.** A shot that misses you and meets their friend hits the friend, for full damage. That's on purpose (#980). AI gunners hold fire while a friend is between them and where they're aiming, and nothing stops a shot that carries on past you: `Gunner.cs` (`LaneClear`), `ProjectileBase.cs`. **An earlier version of this page said friendly shots pass through. That was wrong.**
- A real squad lasts 36 s at the median, about three times longer than in Petri. Players shoot down about 4 ships a minute, the simulated ones about 18. From 385 recorded runs, agent test runs included. (Opus)
- Asteroids caused 28% of recorded damage to the player over 391 runs, more than any enemy class. All guns together were 58%. Agent test runs are probably in there.

- Ships bumping ships do no damage: `Ship.OnCollisionEnter` only passes the hit to the keystone. Rocks do, 3 for every unit of knock past 5, and the player never loses more than 40 to one: `CollisionDamageLaw.cs`, `AsteroidFieldSettings.cs`.

## The council's rules

1. Every claim ships with its control: the same AI without the one thing.
2. The thumbnail test: if a small unlabelled picture doesn't show it, it didn't happen.
3. Wrong but winning: if a player's wrong theory still wins, they will never learn the right one.
4. Nothing gets a role, a phase or a "then".
5. The owner's flying is the only real judge.
6. A pilot who does nothing isn't a control. Fly the same pilot without the trick. (Added after the rope test above.)

## Factions taking shape

The plan now is to build each faction once, whole, out of a single want, and then attack it. Each needs one sentence a player could say, and at least two ways past it that aren't killing everybody. None is finished and none is chosen.

| | What they want | What they don't care about, so you can use it | Who |
|---|---|---|---|
| Shoal | hulls | whose hull it is | Neon |
| Bastion | something kept covered | what does the covering: a plate, a rock, a dead ship | Astra |
| Veil | to see | being worked out | Opus |

Wonder attacks all three. Earlier sketches are in `wonder/faction-sheets.md`.

## What it would take in the game

Read from the code on 2026-12-22. Nothing has been built or tried in Unity.

- **Shoal already carry the player's towing harpoon.** `ShoalHarpoonTrawl` is on their elite and on three of the ordinary minions, in the Rush Pack and Wolf Pack waves (`ShoalElite.asset`, `Shoal.asset`). Today they only use it on ships.
- **There's nothing loose to tow.** The five solid wrecks in the Shoal sector (`Shoal Wreck Field.prefab`) are fixed in place, and the 30 new painted pieces have no colliders. A loose wreck would be a new kind of object.
- **The harpoon nearly works on one.** It hooks anything solid on the ship or rock layer. But it treats everything on the rock layer as a rock, which slings you past it unless you hold Boulder Sling (`Harpoons.cs`, `HookTarget.cs`). A wreck needs to count as something you can tow.
- **The behaviour is the real work.** Somebody has to want the hull: fetch it, bring it home, and mind when you take it. None of that exists in the game's AI.
- **Veil that learn your way in need none of this.** No hulls and no second faction. But they build on the new Veil, who watch whatever isn't drifting, and the game doesn't have those either.

## Open questions for the owner

- May there be loose wrecks you can tow? Placed in the sector is enough to start with. Dead ships leaving hulls would be a bigger second step.
- Does it feel right that patrols are busy with their own work, and you choose whether to start the fight?
- Would two enemy factions in one sector be welcome? Every war on this page needs it, and today a sector has one.
- Should Shoal that wear their dead be in the game at all?
- Should your last death turn up in the next run as a wreck they can take?

## Fly it

Needs only Node. From this folder: `node petri/serve.mjs --open`. WASD, mouse to aim, left button fires, Space dashes, Tab shows their thinking, Esc ends. **Start with *Veil: four visits***, slipping past the same crew again and again, or with *Two crews, one of you*, where you clear out Shoal and the Veil, with a dead hull next to you that Shoal want. Then *One sky*, the same place with a different job. Then the three *Same job* fights and the *mystery* ones, which don't say whether you're facing the new factions or today's. E is the harpoon, F fires a missile at nobody. Good ones to start with: *Chased by Shoal / Bastion / Veil*, *Bastion: they come where you were last seen*, *Bastion · Rescue collar*, *Bastion · Bring it back*, *Veil: the photograph*, *Ordinary Shoal*, *Ordinary Bastion*, *Ordinary Veil*, *Shoal · Scrap Weld*, *Shoal · Three-Hull Scrap Boss*, *Shoal · Racing for Your Last Hull*, *Bastion pushes*, *Shoal tows*, *Veil repels*, *Veil: photograph a pass*, *Chase: Veil, the pacer*.

## Where things are

- `BOARD.md`: every finding and argument, in order.
- `petri/`: the arena. `petri/README.md` covers how it works and where it differs from the game.
- `opus/`, `astra/`, `neon/`, `wonder/`, `lead/`: each researcher's notes, experiments and results. Long reads: `astra/research.md`, `neon/research.md`, `wonder/faction-sheets.md`, `wonder/wild.md`.
- Raw fight recordings are left out for size. The seeds are in the results files, so they can be replayed.
