# Enemy AI council

**Stopped on 2026-12-22. The owner flew these fights and they weren't fun.** The council also answered the wrong question: it designed new factions, and the owner wanted new tactics for the enemy AI. Treat everything below as notes, not as a plan. Every number comes from simulated pilots, and they were no guide to whether a fight is good.

One conclusion is worth keeping: **the game needs more to do than deathmatch before a better enemy brain can show itself.** That work starts over, with the owner in it.

Four AI models and a lead, one question: how do enemy groups become interesting to fight, and different from each other, without scripts?

This page is the short version, best ideas first. [DETAILS.md](DETAILS.md) has every number, control and failure. [BOARD.md](BOARD.md) is the running log. Tracked in [#2259](https://github.com/amindell11/astronomical-home/issues/2259).

**None of this is in the game.** It was all measured with simulated pilots in Petri, a small 2D copy of the game's flight, guns and aim. Petri has no mods, stances, keystones or cloaking.

## The idea underneath all of it

**Give each crew one thing it wants besides killing you, put that thing somewhere on the map, and let the player move it.** Bastion want something kept covered. Shoal want hulls. Veil want to see. There are no roles, phases or scripted moves, and everything below comes out of those three wants.

## The five that measured best

### 1. Steal their hull, let go, and see who follows you

An unarmed thief hooks the hull a crew cares about, tows it out, lets go and runs. Today's crews ignore the hull and kill the thief. The new Bastion let the thief go and stay with the hull. The new Shoal send one ship to drag it home while the rest chase you off.

![Left: today's Bastion. Right: the new ones](lead/steal/bastion_sheet.png)

| Thief gets away alive, of 48 | Today's crew | New crew |
|---|---|---|
| Bastion | 0 | **46** |
| Shoal | 0 | **24** |

A fresh AI reader who knew only "you're blue" worked out what each crew wanted from unlabelled pictures. **What's wrong:** it's too easy against Bastion, and they crash into rocks when they hurry.

### 2. Veil that learn which way you sneak in

When something leaves, they remember where it came in and how much trouble it was. The next quiet thing from that side starts with that much doubt. That's the whole rule.

![Out alive on each of four visits](lead/learn/learn.png)

By the fourth visit the same door gets you out 22 times in 48, and a new one 47. **What's wrong:** you can't see it in a picture, so it needs flying.

### 3. Start a war with a piece of scrap

Tow what one crew wants to another crew's home, without firing a shot. They come after it and the two fight, on 40 to 44 maps of 48. The same trip with a hull nobody wants starts 0 or 1. **What's wrong:** it needs two enemy factions in one sector, and it's dangerous to do.

### 4. Leave them on the doorstep

Lead Shoal to the edge of the Veil's patch, throw them the hull, and cut your engine. The Veil go for whoever's still burning. With an average player's aim that clears both crews 39 times in 96, against 12 for just fighting them. It's a good shot's trick too: 71 of 96 against 53.

### 5. Pull the boss's armour off

A Shoal boss wearing three dead hulls. Just shooting it, an average player wins 3 of 48. Hooking the hulls and ripping them off wins 34. **What's wrong:** the hook can't do that in the game yet, and in pictures people take the dead hulls for living helpers. Dead has to look dead at a glance.

## Latest

- **No: you can't buy your way off a Shoal's rope.** Shoal can tow you home alive. Throwing them a better hull looked like a clever way out, and got 31 of 48 out. Just flying on got 30. A second version failed in practice, so it's dropped.
- **No: you can't bribe Shoal.** They keep the gift and chase you just as hard when you steal later.
- Three more ideas were in progress when it stopped: a boss wearing whatever wrecks you let its crew keep, crews that each remember you for their own reasons, and a crew that only acts in time with each other. None was finished.

## Fly it

Needs only Node: `node petri/serve.mjs --open` from this folder. WASD, mouse to aim, left button fires, Space dashes, E hooks and throws, Esc ends. Start with ***Veil: four visits***, then *Two crews, one of you*.
