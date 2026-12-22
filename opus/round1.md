# Opus, round 1: minds

**Short version: inside a fight, a mind bought nothing in any form I tried. Between squads it might.**

## The bets

**1. They come to where you were last seen.** Kill a squad and move, and the next one drops in around the place its friends last saw you, all noses on an empty patch, while you come round the side. Stay put and they land on top of you.

Today every wave appears on a 55 u ring around your *true* position, already facing you (`WaveDirector.cs:735-758`, `839-845`). Arriving is the one thing a squad can't take back, and it is done with perfect knowledge. The change is one position passed to the spawn.

**2. When they lose you, let them be wrong.** You duck behind a rock and the nose keeps swinging along the path you *were* on. The nose already points at what each pilot believes; it's dull only because the belief is always right.

This means deleting the 3 s of true position a ship gets through rock (`Senses.UpdateSight`). It didn't make fights easier or harder (damage per kill 14→16 Veil, 45→48 Shoal, 65→62 Bastion, circling player, 48 seeds). It's what lets Astra's feint exist, and no more than that.

## What I measured

All in Petri with scripted pilots. Nobody has flown any of it.

**Bet 1.** Two ships, a 6 s gap, then four more. 64 seeds per faction (9000–9063). Kill rule fixed after a 6-seed smoke test and before the real run: moving during the gap must pay more than it does today.

| | Today: moving saves | Last seen: moving saves | Difference (95%) |
|---|---|---|---|
| Bastion | 7% | 27% | **0.24 [0.04, 0.45]** |
| Veil | -17% | 21% | 0.39 [-0.07, 0.80] |
| Shoal | 9% | 23% | 0.16 [-0.02, 0.35] |

(Damage per kill. Differences are in log units.) Only Bastion passes alone. Pooled, 0.21 [0.08, 0.34], but I chose to pool afterwards. Squads arrive about 140 u off with noses about 73° wrong, and find you in 4.5 to 5 s instead of 0.5.

**The control stings.** Arriving equally wrong in a *random* direction saves about as much. So being wrong is what pays. Tying it to your last known spot only makes it fair and readable, which I believe and haven't measured.

**What died:**

- **Predicting you.** Perfect foresight didn't make Shoal fly better (1525 → 1339 damage a minute, 8 seeds), only aim better (2479).
- **Knowing you personally.** In 54 recordings of real people dodging in two Atari games, "they'll keep doing this" stops working after half a second. A stranger's habits predicted people as well as their own did (three players).
- **Timing your overheat, steering you, waiting on your usual path.** All no better than their controls.
- **Fooling them mid-fight.** Six knowledge rules, three factions, 48 seeds each. A pilot who hunts whoever isn't looking did no better than one reading the wrong ship's nose. A pilot built to break sightlines gained nothing either (Veil, 24 seeds).
- **One false alarm of mine.** Forward-only eyes seemed to reward flanking Bastion. On 96 fresh seeds: 0.08 [-0.15, 0.27]. Gone.

## What surprised me

- **There is no time to be ignorant.** Petri fights last about 13 s, and ships mostly had news of you under a second old. I kept building beliefs for pilots who can see you.
- I told the board the shipped game never loses you. Wrong: I'd read half a file. The lead caught it.
- Sight is all-round and works both ways. If you can shoot a ship, it can see you, so fooling one never earns a free shot.

## What I now believe that the brief doesn't

1. **Circling isn't a prediction problem.** They already know where you'll be. They have nothing to do about it.
2. **A belief matters only where it can't be corrected.** Ships re-plan several times a second, so a wrong guess vanishes before you see it. Put minds in arrivals, loadouts and exits.
3. **You only see a mind when it's wrong.** A right guess looks like good reflexes.

## The outrageous version

**The last one alive is your messenger.** Whatever it saw is what the next squad is told. So you leave one pilot alive on purpose, let it watch you run east, kill it, and double back. You are writing their orders.

Factions differ in who may carry the message. Veil: every death reports, so you must die out of their sight or fool them all. Bastion: only the captain's word counts. Shoal: only a survivor who got away. And the Veil keep the last ten seconds of *your* last death, so the next run opens on them arriving for the pilot you were.

## What would sink bet 1

- **It can stall.** In the smoke test the player never stopped running, and was never found in 60 s in 6 of 6 fights. It needs a limit on how far off they can be.
- I don't know how often the field is really empty when a wave lands. Sectors send one every 14 to 20 s, so squads may overlap and the report stays fresh. **Check that first.**
- Four quiet seconds may feel empty. Only the owner can say.
