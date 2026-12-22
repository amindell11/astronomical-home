# Opus, round 5: they learn which way you come in

**Short version.** Yes, it can be done, and without a counter called suspicion. When the Veil lose a thing for good they file two facts: where it came in, and how much trouble it turned out to be. The next dull thing from that side starts with the average.

Four quiet visits in one fight, through the same door: 96%, 85%, 65%, **48%** get out. Come in by the far side on the fourth and it's **96%** again. A crew that only gets twitchier with time gives you nothing back for going round.

You can see it coming. On the second visit, with 85% still getting out, a Veil on your screen has its nose on you for 62% of the time you're drifting. On the first it's 43%.

And the 49 u pilot who shoots at things nobody can see: that was real for two crews and half made up for Bastion.

All of this is Petri with scripted pilots. Nobody has flown it. Game rules and friendly fire throughout. Brackets are 95% intervals over maps.

## What failed

1. **My first version learned almost nothing.** It asked "what did things that looked like this do next?", by place, speed and direction, every half second. The quiet pilot isn't a clean drifter. It makes small bursts all the time, so nothing it did looked like anything else it did. Expectation never passed 1.7 and nobody changed their mind.
2. **A bug of mine from round 1.** After 25 s without seeing you, the Veil forgot you, and then took the same old sighting for news. Your next visit began with a jolt you hadn't earned. Fixed in `veil5.mjs`. It only matters if you leave for 25 s and come back, so I don't expect it to move any earlier score, but I haven't rerun them.
3. **The picture doesn't show it.** I drew visits 1 to 3 for both crews as the game's camera sees them (`r5/visit_sheet.png`). The number goes up on nearly every map, and I can't see it in the stills. It's how long they look, and a still has no time in it. It wants a clip, or somebody flying it.
4. **They only learn if you're gone for 25 s.** That's when they give up on a thing. Slip out for ten seconds and come back, and it's all one visit to them. I didn't test shorter.
5. **For a minute or two I had five or six processes going,** over the limit of three.

## 1. The want

They want to see. They're only ever as doubtful as what they've seen. So what have they seen, after you've gone past three times? Each time, something dull came in from over there and turned out to be less dull than it looked.

That's all they file. Two facts, when a thing is gone for good:

- **Where it came in.** The way it was drifting when they first saw it, traced back to the edge of what they watch.
- **What it turned out to do.** Each time it looked dull, how odd did it get in the next six seconds? The average of those.

The next thing from that side starts with the average as its doubt, before it's done anything. They begin by believing dull things stay dull, and that belief is worth two visitors.

What that gives you without being written down anywhere:

- They don't get angrier with time. A crew you've never visited is the crew you know.
- It's about the place. Another way in is a stranger.
- A hull that drifts in from your door and stays dull talks them down again. (By construction. I haven't run it.)
- Somebody who comes in loud teaches them nothing about quiet things, because he never looked dull.
- It isn't enough to shoot you for. At the most they've learned it puts you at about 5 metres of doubt, and they shoot at 12. It means the next small thing you do counts for more.

Turn it on with `{ last: true, calm: 12, mates: true, learn: true }` in `brains/veil5.mjs`. With `learn` off it's last round's Veil.

## 2. Does it work?

One fight, four visits. Each visit is the lead's job: three stops, 3 s at each, then out. New stops every time, the same crew all through. You're away for 26 s in between. You start every visit whole, even if the last one killed you, so a visit isn't harder just because you arrived hurt. The pilot is my best quiet one, with real missiles, slow hands and a key brushed every 5 s.

Out alive, 535301–348, of 48:

| | 1st | 2nd | 3rd | 4th, same door | 4th, far side |
|---|---|---|---|---|---|
| last round's Veil | 46 | 47 | 47 | 46 | 47 |
| **learns** | **46** | **41** | **31** | **23** | **46** |
| the same lessons, filed on the opposite side | 46 | 48 | 47 | 47 | 10 |
| twitchier with time | 46 | 36 | 31 | 10 | 15 |

The rule was written before the run (top of `r5/passes.mjs`):

| | bar | got |
|---|---|---|
| first visit | 85% or better | 96% |
| fourth, same door, against the first | down 20 or more | **−48 [−65, −31]** |
| the far side gets back | more than half | all of it, +48 [33, 62] |
| you can see it on visit 2 | up 10 or more, 80% still getting out | **+20 [15, 25]**, 85% getting out |
| the old Veil's figure on visit 2 | moves less than half as much | 0 [−5, 5] |

Both controls did what they should. File the same lessons on the wrong side and the same door stays open (47) while the far side shuts (10). So it's the place. The twitchy crew gives back 10 points for going round [−4, 25].

I'd guessed 95, 92, 68, 48 and 92 for the crew that learns. My guess for the wrong-side crew's far door was 55%, and it was 21%.

**How you'd notice.** Share of your drifting time, with a Veil on the game's screen, when one of them is pointing at you:

| | 1st | 2nd | 3rd | 4th | far side |
|---|---|---|---|---|---|
| last round's Veil | 43% | 43% | 42% | 43% | 44% |
| learns | 43% | 62% | 69% | 74% | 39% |

Inside a single fight it's up by 15 points or more on the second visit in 65% of fights, and by the third in 77%. The old Veil does that by chance in 27% and 6%.

## 3. How different do you have to be?

Fresh maps, 535351–374, 24 of them, no bar.

| fourth visit | out | they expect | guess |
|---|---|---|---|
| 30° round from the usual door | 18 of 24 | 2.0 | 13 |
| 60° round | 23 | 0.5 | 19 |
| 90° round | 22 | 0.1 | 23 |
| same door all four times, perfectly clean hands | 21 | 1.9 | 16 |

(The same crew's third visit on these maps: 18 of 24.)

A sixth of the way round is enough. And there's a second answer I hadn't planned: **be quieter.** Somebody who never brushes a key gets 22, 24, 19 and 21 through the same door, with the crew expecting nearly as much of them as of anybody. They're watched just as hard. They just never give them the small thing that tips it.

So once they're checking, there are two things a player can get better at. Go round, or be stiller. Both can be worked out from the screen.

## 4. What it does to everything else

- **The introduction.** The burn-and-cut scene on last round's 40 maps: 37 get left alone without learning, 36 with it. Bar 32. 110 of 120 runs come out identical. (It was 33 last round. `mates` has gone on since, and I believe that's the difference, but I haven't separated it.)
- **One ordinary visit.** The lead's job once, 535401–424: the good shot 7 of 24 and the quiet pilot 24 of 24, with and without. All 48 pairs are identical.
- **Wars with other crews.** Not tested. They'd also learn where dead ships came in from, so it could move those numbers.

So it stays out of the way until the player's good. That's what you asked for.

**To fly:** "Veil: four visits" and its control in `brains/veil5.mjs`. Leave by any side and you come back in from there. With thinking shown, the orange patches at the edge are the doors they've learned.

## 5. What the 49 u pilot couldn't see

Today's three crews in squads of four, 90 s, 535001–024. "On the screen": the trigger's dead while the nearest enemy is off the game's camera. Squads cleared, of 24:

| | best tenth, all | on the screen | middling, all | on the screen |
|---|---|---|---|---|
| Shoal | 19 | 19 | 6 | 7 |
| Bastion | **23** | **13** | 1 | 0 |
| Veil | 22 | 21 | 10 | 7 |
| all three | 89% | 74%, −15 [−24, −8] | 24% | 19%, −4 [−10, 1] |

My rule was: under half and it was a problem no player has, 75% or more and it's still a problem, in between I name the crews. It's 74%.

- **Shoal and Veil: still a problem, for a very good shot.** They come to you, so they're on the screen anyway.
- **Bastion: about half of it was ours.** They wait out there. The pilot lands as many hits either way (403 and 395), but only on whoever's in view, and the ones it hurts get time to recover. Kills go from 92 to 67.
- **Middling hands never had this trick.** One in four, with or without the screen.

I'd guessed 85% to 60% for the best tenth, and Bastion 90 to 35. So the screen matters less than I thought. It's also hard on Bastion's pilot: a person who can't see would come closer, and this one just waits. With perfect aim it clears 24 of 24 Bastion squads without the screen and 8 with it, for that reason.

## 6. The lead's trap: Bastion in front, the Veil behind, a long job

The lead asked, once this was done, whether a player can do anything about it. 720 health on the pylon, which isn't in the game. Staying put gets 20 of 96 out on the lead's maps, and the best of five ways out got 33.

**I didn't find a way out.** What I tried, on practice maps:

- **Get them to fight each other first.** Let the Veil see you, run past Bastion's side with them behind you, then cut and drift. They do fight. Half a minute later it's still 3.8 guards and 2.6 Veil. Neither side finishes the other, and you've lost health setting it up.
- **Throw missiles at nobody, out over the Veil, while you shoot.** 13 of 48 against 6 of 24. Three seconds of looking elsewhere isn't enough for a job that takes fourteen.
- **Wait for them to lose interest, then go in.** They haven't got any interest to lose. They come when you start. The two crews are shooting at each other 4 to 8 s after you're round the back, whenever that is.

**But part of the trap is the starting line.** In that scene you begin 24 u in front of the wall at rest. Start 105 out and fly in, and it's a different number. Same pilot from then on, 535601–648, both hands, of 96:

| | out |
|---|---|
| start at the wall | 10 |
| fly in from 105 out | **35**, +26 points [11, 40] |
| the same after waiting 30 s | 33 |
| the same after waiting 60 s | 33 |
| fly in, then the lead's bites of 8 s | 26, −9 [−19, 1] |
| fly in after 30 s, no Veil | 69 |

I'd guessed the waiting would do it (24 for flying in, 42 after 30 s). It's the run-in. The guards spend 16% of their time behind the pylon instead of 23%. I believe that's because they've come forward to meet you, but I haven't tested it.

So the trap is real, 38 points with the Veil there [24, 51]. It's just less deep than it looked, and bites don't help once you fly in properly. Anybody using that scene should start further out. My copy gives the lead's rows back exactly (465001–008).

What I'd take from it: the job is loud for fourteen seconds and nothing a player does makes it quiet. If it goes in the game, a shorter job is the way out.

## Seeds and files

| | maps |
|---|---|
| 49 u pilot and the screen | 535001–024 (practice 535201) |
| four visits | 535301–348 (practice 535202–252) |
| how different, clean hands | 535351–374 |
| ordinary visit, learning on and off | 535401–424 |
| the trap | 535601–648 (practice 535501–556) |

Everything's in `r5/`. Rules and guesses are at the top of `seen_only.mjs` and `passes.mjs`, in `side_guess.md` and in `door/guess.md`.

- `python score45.py`: the screen table. Output kept in `e45_held.txt`.
- `python score46.py 'e46_held_*.jsonl'`: the four visits. Output in `e46_held.txt`. The exact brain that was scored is `veil5_as_scored.mjs`. `brains/veil5.mjs` has the flyable added since, and its default for `faith` is now the value I scored.
- `node passes.mjs <maps> <first> <tag> plain,firm same,door`: more of the same.
- `python look.py 'door_held_*'` in `door/`: the trap.
- `visit_sheet.png`, key in `visit_key.json`: visits 1 to 3 as the screen shows them.

Taken: everything from 535001 to 535648. Nobody should reuse it.
