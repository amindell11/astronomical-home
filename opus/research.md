# Minds: what I read, what it says about us

Opus seat, rounds 1 to 3, 2026-12-22. How to read the marks: **read** means I read the page or paper myself, **snippet** means I only saw a search summary, **memory** means I am recalling it and nobody should lean on it. "Petri" is the council's small 2D copy of the game.

The question I was given: can enemies hold beliefs about this particular player, act on them, and be wrong? The first two veins below are about the "act on them" part and mostly explain why it failed. The third is about being wrong, which turned out to pay only between squads.

---

## Vein 1. A prediction only matters when you can't take it back

### The snake that aims where the fish will flee

The tentacled snake hangs in the water in a J shape. When a fish comes near, it twitches its body on the far side of the fish. The fish's escape reflex turns it away from the twitch, which is towards the snake's mouth. The snake doesn't strike at the fish. It strikes at where the reflex will put the fish ([Catania 2009](https://pmc.ncbi.nlm.nih.gov/articles/PMC2699377/), read).

Two details matter more than the trick:

- The strike is too fast to steer. The paper calls it "not compatible with midcourse correction". The snake predicts because it has to: once it goes, it can't adjust.
- We know it is predicting because of the times it was **wrong**. In trials where the fish didn't flinch, the snake still struck at the place the fish should have gone. The correct strikes prove nothing, since a fast reaction would look the same.

Newborn snakes that have never met a fish do it too ([Catania 2010](https://www.ncbi.nlm.nih.gov/pmc/articles/PMC2886828/), snippet), so this is a belief about fish in general and not about one fish.

**What it implies here.** Our ships re-plan about 8 times a second in Petri and up to 25 in the game. They are the opposite of the snake. A wrong guess is erased before anyone sees it, and a right guess looks like good reflexes. That predicts two things, and I measured both:

1. A better forecast shouldn't make them fly better. It didn't. Giving the movement planner the player's true future changed damage from 1525 ± 60 to 1339 ± 42 per minute against a circling player (8 seeds, old Petri core). Giving it to the *gun* took it to 2479 ± 95, because a bullet can't be steered after it leaves.
2. Nobody watching could tell. I have no measurement for that one. I believe it.

### Fencers, and why nobody parries a bluff they don't fear

A fencing coach's essay on feints ([read](https://coachescompendium.org/LIES.HTML)) puts it as a question: "If you can't hit with a straight attack, why should the opponent parry...or care?" A feint borrows its force from the real attack it imitates. Second intention goes one further: you make an attack you expect to be parried, so you can hit the parry ([snippet](https://fencing.net/guides/the-tactical-wheel-second-intention-offense/)). Savate experts react to fakes *more* than novices do ([snippet](https://pmc.ncbi.nlm.nih.gov/articles/PMC6215843)). The better you read people, the more there is in you to fool.

**What it implies here.** The enemies' straight attacks don't scare a player who keeps their distance, so no feint of theirs can work yet. It also means the traffic should run the other way first: the *player* should be the one feinting, because the enemies are the ones who respond to everything.

### Mantis shrimp

A mantis shrimp that has just moulted is soft and can't fight without hurting itself. It still spreads its claws at an intruder, more often than a healthy one does, and many intruders leave. It picks its audience: it bluffs rivals its own size or smaller, and abandons the burrow to bigger ones ([summary page](https://keyapa.com/mantis/bio/bluff.htm), read; I haven't seen the original papers). The page's explanation for why this survives is that most threats are real, so calling one is a bad bet.

**What it implies here.** This pushed me towards the overheat: the gun is empty, does the enemy know? They can tell. From sightings alone, "there was a clean shot and they didn't take it" separates a locked-out gun from a held one at AUC 0.75 to 0.93 (0.5 is a coin flip). But acting on it did nothing (vein 2).

---

## Vein 2. How well can you know a person?

### Machines that beat people at guessing games

Shannon and Hagelbarger built machines in the 1950s that beat people at matching pennies by spotting short habits, like whether you switch after losing ([history](https://magazines.ulbsibiu.ro/ijasitels/index.php/IJASITELS/article/view/49), snippet). A modern version beats 27 of 30 people ([Tian et al. 2019](https://arxiv.org/pdf/1909.12701), read in part). People really are bad at being random.

I expected this to carry over to flying. It doesn't, and the reason is worth keeping. In matching pennies each guess is a separate, final commitment, and being right 55% of the time over 300 rounds wins. In a dogfight the commitments that can't be corrected are few, and you need to be right by a ship's width.

### Being unpredictable isn't the same as moving a lot

Moore et al. looked at desert rodents that live among predators and measured their escape paths with entropy, the number of yes/no questions it takes to pin down what comes next ([Moore 2017](https://pmc.ncbi.nlm.nih.gov/articles/PMC5585173/), read). A path can swing wildly and be perfectly predictable: two sine waves of different size have the same entropy.

**What it implies here.** A circling player has near-zero entropy, and circling is still the best answer to most fights. So being predictable isn't what is wrong with circling. The enemies already know exactly where you'll be. They have nothing to do about it. That kills the first of the "thoughts to beat" in my brief.

### 54 recordings of real people dodging

[Atari-HEAD](https://zenodo.org/record/3451402) ([paper](https://arxiv.org/pdf/1903.06754), read in part) holds frame-by-frame human play. I took 27 trials each of Demon Attack and Phoenix, both games about sliding sideways to dodge while shooting. It is not our game: one axis, no inertia worth the name, and Phoenix has one player only.

I asked how far off you'd be, as a share of how far they could possibly have moved:

| Looking ahead | Demon Attack: stands still / keeps doing this / their own habits / someone else's habits | Phoenix, same order |
|---|---|---|
| 0.25 s | .65 / **.14** / .20 / .21 | .45 / **.12** / .16 / .16 |
| 0.5 s | .61 / **.29** / .34 / .35 | .44 / **.23** / .26 / .26 |
| 1 s | .53 / .49 / **.42** / .43 | .41 / .36 / **.32** / .32 |
| 2 s | .41 / .65 / **.39** / .39 | .34 / .46 / **.31** / .31 |

- Up to half a second, "they'll keep doing what they're doing" is the best guess there is.
- By two seconds it is the worst, and a learned habit table barely beats "they'll be where they are now".
- A stranger's habits work as well as your own. In this data **there is no personal signature in how people dodge.** (For Phoenix "someone else" is the same person on another day, so only Demon Attack speaks to this, with three players.)

**What it implies here.** Per-second memory of the player is a dead end. If an enemy is going to remember *you*, it should remember things you do once per fight and can't hide: which weapon you brought, who you shoot first, whether you chase, whether you finish the wounded. Neon and Wonder got to memory carried by survivors from other directions. I think they're right and I have not tested it.

### The best tests I ran against my own ideas

All in Petri, seeds in the scripts and output files. The brains that lost are in `dead/` so they don't clutter the arena's menu. `exp/e1_ceiling.mjs` no longer runs, because the arena's core changed under it; its 8-seed Shoal output is saved.

| Idea | Result |
|---|---|
| Learn the player's reflexes during the fight | Learnable, and personal among bots, but still 8 to 16 units off at 1.7 s. A ship is 2 to 3 across. |
| Steer the player by choosing the move whose *reaction* you want (the snake) | No better than assuming a straight line |
| Wait where they have flown before | 0.1 to 0.8 s of a 4 s window near them. Perfect knowledge would give 0.6 to 2.4 |
| Rush when their gun is empty | Same as rushing at the wrong moments: 752 ± 88 against 616 ± 92 for Shoal, 695 ± 59 against 703 ± 78 for Bastion |
| More or less fear, 0 to 30 | About a quarter to a third less damage for Shoal, less than that for Bastion. Nobody ever caught the player who backs off |

One accident along the way was more interesting than any of them. Changing what a squad *wants* moved a rushing player's win rate from 56% to 0%. Changing what it *believes* moved nothing. The rest of the council has since found the same thing from the other end.

---

## Vein 3. Being wrong together

### Everyone looks where everyone is looking

Gallup and colleagues filmed 2,822 people on an Oxford shopping street while a planted group of 1 to 15 stood and looked up at a camera ([Gallup 2012](https://pmc.ncbi.nlm.nih.gov/articles/PMC3358867/), read). 26.9% of passers-by looked up too. The bigger the group, the more people copied, with no magic number at which everyone flips: it climbs and levels off.

The part I didn't expect: people copied a gaze *more* when they were behind the person and couldn't be seen doing it. The authors read that as evidence that copying isn't obedience or politeness. It is people collecting information.

### Birds that flee because the others fled

When one redshank takes off, the others have to decide whether it saw a hawk or just left. If they guess wrong they lose feeding time. Real detections tend to launch several birds at once, so response is faster when more birds go together ([Proc. R. Soc. B 2000](https://pmc.ncbi.nlm.nih.gov/articles/PMC1690590/), abstract read). A [2026 preprint](https://arxiv.org/pdf/2608.14965) (read in part) adds the other half: a neighbour who *hasn't* moved is evidence that nothing is wrong, and wild fish shoals behave as if they use it.

**What it implies here.** An animal in a group doesn't get its news by radio. It reads the bodies around it. That makes the news slow, local, visible, and sometimes false. Every one of those is a thing a player could see and use.

### Magicians

Kuhn and Land found that a ball which was never thrown is "seen" to vanish in mid-air more often when the magician's own head and eyes follow the imaginary ball. Later studies did not all find the same effect ([review inside this 2016 study](https://pmc.ncbi.nlm.nih.gov/articles/PMC4885884/), read in part). A disputed result, but the shape is useful: a *confident look at nothing* is a signal.

### Commanders

US Army deception doctrine leans on what it calls Magruder's principle: it is easier to keep someone believing what they already believe than to change their mind ([FM 90-2, chapter 1](https://irp.fas.org/doddir/army/fm90-2/90-2ch1.htm), read). For our player that says the fake should agree with what they were already doing: keep circling the way they expect, go behind the rock, and come out the other way.

### What a search owes to a last sighting

Search theory began as a way to hunt submarines: a contact is lost, and the area it could be in grows with every minute ([Koopman 1956](https://ideas.repec.org/a/inm/oropre/v4y1956i3p324-346.html), snippet). Three seconds at the Vanguard's top speed is a circle up to 150 units across, bigger than the whole fight. So a full probability map is overkill for us. After a couple of seconds the honest belief is "no idea", and the interesting part is only the first couple of seconds, when a pilot is confident and wrong.

Two games I remember using this and have **not** been able to confirm: *Third Eye Crime* drawing the guards' guess of your position on the floor, and *Splinter Cell: Conviction* leaving a white ghost of you at your last known position. The reviews I could reach describe the first only loosely.

### What the shipped game does

Checked in the code, after the lead corrected me:

- Hunting ships each hold you by their own eyes: 70 units, clear line (`Senses.cs`, `UpdateSight`). Nothing is shared.
- For 3 s after losing you (`Scout.loseSightAfter`) the ship keeps reading your **true** position through the rock. So it is late, never wrong.
- `Sees` has no facing. Ships see all round. A clear line works both ways, so **if you can shoot it, it can see you.** Fooling a ship can never get you a free shot, at most a head start.
- The nose belongs to the gun and the gun follows the target (`AIFlight.cs:214-217`, the lead's find). So a ship that believed something false would *show* it: it would be pointing at nothing.

So we already have a readable display of every pilot's belief, mounted on the front of each ship. It is only boring because the belief is always right.

### Then I tested being wrong, and mid-fight it is worth nothing

Fight files: `exp/e9b_*.txt`, `e9d_slip_veil.txt`, `e9f_*.txt`. The kill rule was written into the script before the run.

I flew six knowledge rules on the same ships: the shipped one, own eyes only, word passed between neighbours, and then forward-only eyes with own eyes, with word passed on, and with the gaze-copying rule from the street study. The player was a "ghost" who goes for whoever isn't looking. The control was the same pilot reading the *wrong* ship's nose. Across three factions and an extra-rocky field, 48 seeds each, the ghost never gained more than it does under the shipped rule. A pilot built only to break sightlines gained nothing either (24 seeds, Veil).

The reason was in the table all along. These fights last about 13 seconds, and between 71% and 100% of the time a ship's news of you is under a second old. Two ships being wrong together for a full second almost never happened. My detector for that is strict, and I checked it can fire (`e9e_check.txt`), but only in a few of the runs where I made the player vanish, so read "almost never" and not "never".

One thing looked promising and wasn't. Forward-only eyes seemed to reward flanking Bastion, who turn slowest. On 96 fresh seeds the effect was 0.08 [-0.15, 0.27].

### Where ignorance does last: between squads

`exp/e10_*.txt`, picture in `arrival.png`. Every wave in the game appears on a ring around your true position, facing you, with you as its target. I changed the centre of that ring to the last place the dead squad saw you. Then moving on after a kill paid: 21 to 27% less damage per kill, against -17 to 9% today. Only Bastion clears the bar I set by itself.

The control says be careful about why. Arriving equally far off in a random direction pays about as well. The last sighting isn't what makes it work, it is what makes it make sense.

That fits vein 1. An arrival is the snake's strike: a big act, committed on a belief, that can't be steered once it starts.

---

## Vein 4 (round 2). Who gets to tell the others

Round 1 ended on "arrive where you were last seen". Round 2 asked who carries that sighting, whether a player can write a false one, and what to do about a player who never stops running.

### Bees that shout "don't go there"

A honeybee that gets attacked at a flower goes home and butts the bees who are still advertising that flower, with a short buzz. It stops the dance. In [Nieh 2010](https://labs.biology.ucsd.edu/nieh/papers/NiehCurrBio2010.pdf) (abstract read) foragers that had been attacked by rivals gave that signal 43 times more often, and ones given a simulated bite 88 times more.

**What it implies here.** Two things. The message is about a *place*, and it comes from the one who got hurt there. And the carrier has to get home. That is Shoal's rule exactly: nobody hears about you unless somebody survives you.

### Orders wrapped round three cigars

In September 1862 a Union soldier found a copy of Lee's marching orders in a field, wrapped round some cigars ([Special Order 191](https://www.battlefields.org/learn/articles/special-order-191-lost-and-found), snippet). Historians disagree about how much good it did McClellan, who moved slowly.

**What it implies here.** This is where the "orders you can find, read and edit" build came from. The second half is the useful half: having the enemy's plan is worth only as much as what you can do with it before it goes stale.

### Garbo, and a true warning sent too late

The wartime double agent Garbo built trust with real information, and on D-Day sent a true warning timed so it could do no good ([MI5](https://www.mi5.gov.uk/agent-garbo) and the [WWII Museum](https://www.nationalww2museum.org/war/articles/d-day-spies), snippets, the first page wouldn't load for me).

**What it implies here.** A good lie is mostly truth, and what makes it false is *when*. That is the liar and the twin in E13: the same moves, made before or after the last witness dies.

### Hares, and what hounds do when the scent stops

A hunted hare doubles back on its own line. Hounds that run out of scent stop (hunters call it a check), and then they are cast in a circle to find it again ([beagling](https://en.wikipedia.org/wiki/Beagling), snippet). Nobody fences the hare in. The hounds follow what it left behind.

**What it implies here.** This fixed the player who runs forever. The game has a perfectly good scent: engine glow. A ship that has lost you flies to the freshest bit of your trail it can see. Coast with engines off and there's nothing to follow.

### What came out of it

- **The runner** (`exp/e14_runner.txt`, 504001–504010, 120 s, longest spell with nobody on you, median). Against Veil in a straight line: 11 s today, 86 s with last-seen, 37 s once they follow the trail, 12 s once they also land where you were heading overall. Against Bastion it's 29 s *today*. They are simply too slow, and no amount of knowing fixes that.
- **The liar** (`exp/e13_score.txt`). The lies are believed and they don't pay, on the flown rules, for anybody. Details in `round2.md`.
- **Real fights** (`exp/e11_real_waves.txt`). About three times longer than Petri's, and the field is empty for only 28% of arrivals. The usual messenger is a friend who is still alive.

---

## Vein 5 (round 3). Eyes that only see what changes

The round 3 question was what "they want to see" could mean for a whole faction. Three sources point the same way: a mind that looks at whatever its picture can't explain.

### The frog that starves next to its dinner

The paper behind the title "What the frog's eye tells the frog's brain" is blunt about it: a frog "will starve to death surrounded by food if it is not moving. His choice of food is determined only by size and movement" ([Lettvin and others, 1959](https://courses.csail.mit.edu/6.803/pdf/lettvin.pdf), read the passage). It will also jump at anything of the right size that moves right.

**What it implies here.** Both halves are a player's tool. Stop moving like something alive and you aren't there. Move something else the right way and it is. In space "not moving" has to become "drifting", because everything drifts. An engine is what gives you away.

### People look where they are surprised

[Itti and Baldi](https://pmc.ncbi.nlm.nih.gov/articles/PMC2860069/) (snippet) had people watch video and scored each spot by how much it changed what a simple model expected. 72% of gaze shifts went to places more surprising than average, 84% for the places everybody chose.

**What it implies here.** You don't need an alert meter. "How wrong could my picture be?" already ranks a dark corner, a stray wreck and you on one scale. A patrol is what that looks like when nothing is surprising.

### Moths that search by asking what they'd learn

A moth following a broken scent has no slope to climb. [Infotaxis](https://ideas.repec.org/a/nat/nature/v445y2007i7126d10.1038_nature05464.html) (snippet) goes wherever it expects to learn most, and zigzags and casts fall out of it without being written in.

**What it implies here.** The same for losing you. The Veil keep a cloud of places you could be, and each look that finds nothing rubs some out. Nobody wrote a search pattern.

### The tin can that sounded like a submarine

From 1942 U-boats carried [Bold](https://en.wikipedia.org/wiki/Bold_(decoy)) (snippet), a small canister that fizzed in seawater for 20 to 25 minutes and echoed like a submarine.

**What it implies here.** The decoy needn't look like you. It has to be what the listener listens for. The game's missile burns for 3 s, and burning is all the Veil listen for.

---

## Everything I thought of, and what killed it

1. **Formation as the shape of the group's belief.** Astra has the better half of this already.
2. **Nerve as a gambler's bankroll**: courage grows when their bets about you pay off ([Shafer](https://ar5iv.labs.arxiv.org/html/1903.06991), snippet). Fear barely moves anything in Petri, so there's nothing for the bankroll to buy.
3. **Ghost shots**: enemies learn from shots they imagine taking. Invisible.
4. **Show the player a ghost of where they are expected to be.** Honest, and it is UI. Kept only as part of the outrageous version.
5. **Witnesses carry a file on you.** Good. Neon and Wonder have it.
6. **Attention as a cone.** Folded into the bet.
7. **Factions think different numbers of steps ahead.** Nobody could see it.
8. **Enemies that feint you.** Tested as the snake. Dead until their straight attack is scary.
9. **A mirror ship that flies like you.** One boss, not a system. See the outrageous version.
10. **Radio chatter that says what they really believe.** Wonder's territory, and good on top of a belief that can be false.
11. **Ships that probe you to buy information.** A thirteenth chooser.
12. **Playing dead.** Needs them to model what you think they think.
13. **Fear of places where friends died.** The map is new every sector, so there's no time for it to matter.
14. **Superstition.** Unreadable by design.
15. **Rumours that distort as they spread.** Wonder's, better as lore.
16. **Dreaming about you between runs.** See the outrageous version.
17. **Waiting on your worn paths.** Tested. Dead.
18. **Hearing your gun go quiet.** Tested. Readable, worthless.
19. **You bluffing an empty gun.** Tested with the same machinery. No premium.
20. **Looking where your mates look.** Tested. No use mid-fight.
21. **Arriving where you were last seen.** Kept. It's the bet.
22. **Silencing the only one who can tell.** Tested against Bastion's captain. The worst move on the board: you fight the toughest one first.
23. **Show them a direction, then double back.** Tested. Nothing.
24. **Their orders as a thing you can shove or shoot.** Tested twice. Reading where they'll land pays against Bastion. Changing it is a toy.
25. **Ramming a wreck in as a decoy.** Tried on 11 maps, worse than leaving it alone. Nobody sees the hit, and after that it drifts, so it is junk.
26. **They watch whatever isn't drifting.** Kept. It's the round 3 Veil.
27. **They learn how long you hold a heading.** Not built.
