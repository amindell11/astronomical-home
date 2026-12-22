# Opus, round 2: the messenger

**Short version: lying to them works. It doesn't pay.** Squads believe what the last one told them, and you can send them 200 u the wrong way. One lie saved a little damage, against Bastion, and it repeated. Then it vanished on the rules the flyables use, because the fix that catches a runner also catches a liar. The best lie is not different for each faction. The best thing I found is simpler: if you can see where a Bastion squad will land, wait behind it.

All of this is Petri with scripted pilots, except the section on real fights. Nobody has flown any of it. "Difference" below means log damage per kill, after subtracting how much the same move helps when squads simply know where you are. 0.10 is about 10%. Brackets are 95% intervals.

## What failed

1. **The one lie that paid, on the rules you would fly.** Against Bastion, clearing out right after the last kill beat the same move made too early, twice (below). Add "they land where you were heading" and it is gone: **-0.00 [-0.09, 0.07]**, 96 fresh seeds, same kill rule (513001–513096). You get the runner fix or the lie, not both.
2. **"The best way to lie is different for each faction."** Not supported. I named a best lie per faction before the run. Bastion's was to silence the captain first, and it was the worst thing you can do: 137 damage a kill against 92 for not bothering. I believe that's because he is the tough one and you fight him with all his friends alive. (503001–503040)
3. **The liar over the twin, for Veil and Shoal.** Veil 0.08 [-0.17, 0.32], Shoal 0.06 [-0.10, 0.22]. Shoal squads come down about 200 u off whatever you do, so a lie has nothing to spoil.
4. **The con artist.** Show the last one a direction, then double back. Nothing for any faction, on hull damage or total (507001–507036). My twin was weak here: it kept going as shown and still outran their guess by 200 u, so it fooled them too. It doesn't beat ignoring them either.
5. **Editing the orders.** Their plan hangs in space as a marker you can ram somewhere else. The first run said this pays against Veil. A repeat with a better control, where they ignore the shove, said no: 0.03 [-0.07, 0.13] Veil, 0.03 [-0.03, 0.09] Bastion (512001–512096). Shooting it out does nothing. It's a toy.
6. **Shoal's fairness.** A learner can't work out how to steer them (below). I believe that's because you can't see the moment a fleeing ship loses you.
7. **Fooling them mid-fight, at real fight length.** Still nothing. 17 of 18 comparisons were flat, and the odd one shrank from 0.26 to 0.09 [-0.02, 0.21] on 96 fresh seeds (501001–501396).
8. **A bug of mine.** My travelling pilot never flew to anything over 72 u away. I threw out the first Shoal orders run and reran it (511001–511040). The first Bastion and Veil orders runs were touched too, so use the repeat.

## Real fights, from the game's own logs

385 recorded runs, 2,252 arrivals. Totals only. Owner and agent runs are mixed, and patrols nobody met lengthen the tail.

- A squad lasts **36 s** at the median (28 s since 10 December). Petri's last 13. So yes, that part was Petri.
- The field is empty for only **28%** of arrivals (33% recently). Usually a friend is still alive, so the usual messenger is a living one.
- When it does empty, the next squad comes after a median 8 s (11 recently).
- **How far you move in the gap isn't recorded.** One logged position per arrival would answer it.

I cut the gun to 35% so squads last that long, and used that for everything below.

## What held up

**One lie, against Bastion, on the simpler rule only.** Clear out right after the *last* kill, not before. Same move, different time. 0.12 [0.02, 0.23] the first time, then **0.13 [0.06, 0.20]** on 96 fresh seeds with the rule written first (510001–510096). In plain damage that is about 7% less per kill. It needs squads that land where you were last seen and don't guess where you were going.

**Reading the orders, against Bastion.** Wait 14 u behind where they will land and you take 74 a kill, against 91 for the same trip to the mirror-image spot. **0.22 [0.16, 0.27]**, seen twice. Against Veil, nothing, I believe because they turn too fast. Be careful what this proves. Any marker showing where a squad will land would do it. It doesn't need the enemy to have a plan.

**Fairness, without a person** (505001–505040). A learner that knows nothing about the rule tries six moves to make squads land where it's asked.

| | squads 1–5 | squads 11–20 | when landings are random |
|---|---|---|---|
| Veil | 36% | **86%** | 26% |
| Bastion | 37% | **86%** | 32% |
| Shoal | 25% | 31% | 23% |

It learns by seeing where they come down. Damage by move showed no pattern, so nobody would learn this from being hurt less.

**The player who never stops running** (504001–504010, 120 s, longest spell with nobody on you, median of 10). Two things a hunter would do: follow the engine glow you leave, and land where you were heading overall. Coast with engines off and there's no glow.

| | today | last seen | + glow | + heading |
|---|---|---|---|---|
| Veil, straight | 11 s | 86 | 37 | **12** |
| Veil, weaving | 9 s | 25 | 7 | **7** |
| Shoal, straight | 11 s | 84 | 50 | **12** |
| Shoal, weaving | 11 s | 94 | 58 | 47 |
| Bastion, straight | 29 s | 117 | 117 | **33** |
| Bastion, weaving | 27 s | 114 | 113 | 75 |

Straight runners are fixed. Someone who weaves still loses Shoal and Bastion. Bastion is too slow to catch a runner even today.

## What I now believe

**A lie buys time, and time is worth nothing in Petri.** Liars got 20 to 30 s alone, against 3 to 5 for everyone else (Veil and Bastion). My pilots had nothing to do with it. Astra's wheel and hangar are exactly the sort of thing you would do with 20 free seconds. I'd test that next: lie, then use the gap to move the prize.

## What it would take in the game

Two changes, together, or it does nothing:

1. The ring in `WaveDirector` centres on the told position, not the hero.
2. Arrivals stop calling `HuntBySight(hero)`, which hands them your live position for 3 s wherever they land.

It only shows when the field has emptied, about a third of arrivals. I'd ship one rule for every faction, "they come to where you were last seen", with the glow and heading fixes. I would not ship three messenger rules: only Bastion's did anything measurable, and not on the flown rules, and I never tested whether a person could tell them apart.

## To look at

- `orders.png`: the marker being read, and being shoved. Bastion, one seed picked from three because it was the clearest.
- `brains/messenger.mjs`: six flyables, plainly labelled. The three to try first are the ones without orders. They ran a minute each without errors, but I haven't opened them in a browser.
- `exp/`: `e11` real fights, `e12` mid-fight, `e13` and `e18` the liar, `e14` the runner, `e15` fairness, `e16` and `e19` the orders, `e17` the con artist, `e20` the lie on the flown rules, which kills it.
- All seeds come from my block, 500001–549999. Used up to 513096.
