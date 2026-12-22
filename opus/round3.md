# Opus, round 3: the whole Veil

**They want to see.** What a player could say out loud: *"If it drifts, it's junk to them. If it burns, they have to look."*

**Short version.** That one rule runs a whole faction, from before they know you're there to the last ship. You can see it happening: they look with their noses, and the lead could tell when they were looking at them 21 times out of 24. It changes the best quiet way through. Coasting past today's Veil is death. Past these, burning is death, about a third get through by cutting their engines when they're looked at, and 70% get through if they also fire a missile at nobody whenever they're stuck. The hole is the straight fight: get behind them, or hang back and shoot, and it works as well as it does today.

All of this is Petri with scripted pilots. Nobody has flown it. "Out alive" means the pilot fixed three things in the Veil's patch (3 s at each) and got away, on an ordinary hull, with keys 300 ms late, in 150 s. Brackets are 95% intervals over maps.

## What failed

1. **Killing them all from behind still works.** In the lead's table that pilot gets out 97% of the time, against 94% with today's Veil. If you're happy to kill everybody, this faction asks nothing new of you.
2. **Hanging back still works.** Back off to 49 u and shoot: hit for 138 a minute against 162 today, -25 [-55, 6]. In practice I'd seen this Veil be harder on everybody, and that didn't hold up. It is harder up close: circling costs 129 more a minute [51, 210], rushing 87 [27, 147]. Shooting once and then drifting doesn't hide you either, because the shot is what they look at. That pilot dies in every fight, against 34% today. (32 maps, 522001–032. I set no rule for these.)
3. **My missile pilot had free ammunition.** The shipped missile gives back one round every 10 s. Mine got both back at once. So my 89% and the lead's 84% are withdrawn. The real rack gives 70%.
4. **One or two well-timed missiles.** This is what a player would actually do, and neither passed the rule I wrote first. One: 12 points better than the same pilot when they can't notice it [-2, 27]. Two: 14 [-2, 30]. It might be real and small. I can't say so.
5. **It wants steady hands.** Brush a key every 5 s while drifting and the missile pilot drops from 66% to 41%. Every 3 s, 28%. Every 1.5 s, nothing. (32 maps each, 524001–032)
6. **"The next squad lands where their picture is worst."** +12 points the first time, then **+2 [-5, 9]** on 96 fresh maps and +2 [-12, 19] with squads piling up. Dead. What they see decides where they look, how hard they fly and whether they shoot. It doesn't usefully decide where help lands.
7. **Coasting alone is weaker than practice said.** Practice said 42 to 50%. Held out: 25%, 36% and 27%. The lead got 42% twice. Call it a third.
8. **Bringing them someone louder only works if you go quiet.** Three Shoal on your tail: fly through the Veil or round them and you die anyway (2% live).
9. **Ramming a dead hull as a decoy.** Worse than leaving it alone. Dropped for the missile.
10. **Quiet between squads buys working time only against Bastion** (below).

## The idea

The Veil keep a picture of their patch. Anything they aren't looking at, they expect to drift on like a rock. For each thing they ask one question: *how far out could my picture of this be in two seconds, if nobody looks?* A rock, a wreck or a ship with its engines off: hardly at all. An engine burning, a hard turn, a shot: a long way.

That number does everything. It picks where each nose points, how hard they fly, and whether you're worth a shot. Friends already looking make a thing less worth looking at, so they spread out. There's no alert state and nobody has a job. A patrol is just what it looks like when nothing is surprising.

It needs one change to how they see: only forward, 60 degrees either side of the nose. That's why you can read them. The nose is the eye.

`veil.png` shows it: you're blue, they're green. I picked the moments because they were the clearest.

## What held up

**The best answer flips.** 64 maps, 521001–064. Rules written before the run.

| out alive | burn straight through | shoot your way through | coast when they look |
|---|---|---|---|
| today's Veil | 39% | **58%** | 0% |
| this Veil | 6% | 48% | 25% |

The controls for coasting: the same trip with a tiny sideways puff every 1.5 s gets **0%**. Reading their noses back to front gets **0%**. So it's the drifting that works, and you do have to watch them.

**Missiles, on the game's real rack.** 64 fresh maps, 527001–064.

| | out alive | same pilot, they can't notice it | difference |
|---|---|---|---|
| coast only | 36% | | |
| one missile | 41% | 28% | 12 [-2, 27] |
| two | 52% | 38% | 14 [-2, 30] |
| real rack, median 5 in a minute, most 12 | **70%** | 39% | **31 [16, 47]** |

The lead's table repeats it on their own maps with the same pilot: missile 86%, coast 42%, burn 6%. Against Bastion and Shoal the same missile pilot gets 5% and 0%, so this is an answer to the Veil and to nobody else.

**Bring them someone louder.** 64 maps, 523001–064. Three Shoal are chasing you. Drift in the middle of the Veil's patch and you live 27% of the time, and 1.5 of the 3 Shoal die. With no Veil there, or a Veil that can't notice Shoal, you live 0%. The gap is 27 points [16, 38].

So there are two ways past that aren't killing everybody: go cold and send missiles off, or bring them somebody noisier and go cold. Both start with cutting your engines.

**Can a person read it?** I hid the player and guessed from noses alone which way they were: 12 degrees off on average when I called it, on six panels. The lead then ran it properly with the player drawn in: 21 of 24, all seven real looks caught, three false alarms.

## Does quiet buy anything? (your question 3)

This used round 2's squads and arrival rule, not the new Veil. When the field empties, you get a spot 70 u away to work at. How many seconds do you get before somebody hits you? 40 maps for each faction, 526001–040.

| | squads land on you (today) | squads land where you were last seen |
|---|---|---|
| Bastion | 8.0 s | **12.4 s** |
| Veil | 8.8 s | 12.5 s |
| Shoal | 5.0 s | 46.5 s |

My rule also asked that moving gain more than staying put. Only Bastion passed: 4.2 s [3.0, 5.7]. Shoal's huge number isn't about moving. They lose you wherever you are. And for Bastion and Veil, staying where you are already gives 12 s today.

So late arrivals don't reward cleverness. They remove a penalty for going somewhere. A ten-second job across the field gets done in 63% of gaps against Bastion, up from 19%. I didn't run it on Astra's wheel, because a second of shoving is enough there and the crew finishes the turn. The wheel doesn't need the quiet.

## With squads really piling up

In the first job test the field filled up at five ships after one landing. So I ran it again with two more every 16 s until nine were alive. 48 maps, 528001–048. The average run peaked at eight.

| out alive | burn | shoot | coast | missiles, real rack | the same, they can't notice |
|---|---|---|---|---|---|
| this Veil | 12% | 33% | 27% | **58%** | 17% |
| today's Veil | 44% | 58% | | | |

Being noticed is worth **42 points [25, 58]**, so the way past survives a crowd. It's slower, though: 15% of missile jobs and 25% of coasting jobs weren't finished at 150 s.

**My two numbers don't carry it.** Halve or double either one and the missile pilot stays between 66 and 88%, the burner between 6 and 19% (32 maps each).

## Time and parts

Nobody was within 60 u for 1 to 12% of the time on every line above, today's Veil included. At five ships, coasting leaves 9 to 12% of jobs unfinished at 150 s and the missile pilot 5%. Burning and shooting leave none. The plain fights never end, because squads keep coming. They stop at 90 s.

One rule and two numbers I chose: an oddity fades over 2 s, and under 4 m of doubt they don't shoot. The brain is about 50 dense lines and takes about 1 ms a tick for five ships in JavaScript.

## What it would take in the game

1. Veil sight only works forward.
2. Each ship steers and points at the thing with the most doubt, shared across the squad.
3. A burning missile and other factions' ships count as things to see.
4. Nothing for landings. Leave those alone.

I believe there are two risks. The player may never find it, because coasting feels like doing nothing and today's game never rewards it. And it asks for steadier hands than people have. Somebody has to fly it.

## To run

- `lead/brains/samejob.mjs` is the best way to try this Veil, on the table's own job, next to the other two factions and today's.
- `brains/veil.mjs`: four more flyables. "They watch whatever isn't drifting" is the main one, then the same job against today's Veil. F fires a missile. I ran each for up to a minute without a browser and nothing broke. I haven't seen them on screen.
- `brains/VEIL.md`: how to put the brain in your own scene. `r3/standalone.mjs` proves it needs nothing else from me.
- Not done: why Shoal punish the pilot who flies straight, and a Veil that would rather watch you than kill you.
- Seeds used: 520001–520601, 521001–064, 522001–032, 523001–064, 524001–032, 524101–196, 525001 on, 526001–040, 527001–064, 527501–512, 527901–964 (checks and pictures), 528001–048.
