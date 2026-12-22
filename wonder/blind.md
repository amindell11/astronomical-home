# The blind player — three first fights, from inside the wrong beliefs

No designer knowledge in the transcripts. The player is competent at shooters, new to this game, thinking aloud. Verdicts after each fight are mine.

## Fight 1 — Shoal, the auction as built

**0:00** Five fast little ships, coming in noisy. Fine: keep range, circle left, shoot what's close.
**0:07** Something just *clinked* onto my tail. There's a cable. My turn feels drunk. Okay, grapple = slow debuff, every game has one. Burn away from him, snap it.
**0:12** He's not shooting. Grapple ships can't shoot, probably — tradeoff. He's just… hanging back there, matching me. The others are shooting plenty.
**0:18** Cable's gone. Timed out or I broke it, whatever. A different one hooks my right side almost straight away. So this is just what this faction *does*, constantly. Annoying.
**0:26** The right-side guy drifted across between me and his mate and the mate's shots just — stopped. Pathing bug? He flew into his own guy's lane like an idiot. I'll take it.
**0:34** Hooked again, tail again. Wait. That first guy is back at my tail. Is it the same ship? They all look alike. Stop it. Circle harder, shoot the cable guy first from now on, he's defenceless while he's holding me.
**0:45** Shooting the holder works great, he barely dodges. But while I chase him another cable lands on my left. And — huh. The left guy swung *wide* around, like he wanted that exact spot.
**0:55** I'm barely taking hits from behind anymore. All the damage is coming from front-left. Coincidence? I turn my tail toward the big one on purpose, just to see. …He's holding fire. He's right there, lined up on my engines, *not firing*, while his little mate at my nose shoots freely.
**1:05** Turn slowly. The quiet zone turns with me. It's about which part of my ship faces them?! The back of my ship is… sacred? Is this a rear-shield thing the tutorial skipped?
**1:15** New cable, left side. Now left goes quiet instead and the tail starts taking fire again. So the safe side is wherever the cable is. The cable guy is *protecting his spot*?
**1:25** Okay: keep the cable side toward the scariest gun, shoot everybody else. This is bizarre and I love it. Fight's nearly over though — I got this on basically the last ship.

**Verdict — belief breaks at ~0:55, too late and only halfway.** The player learns "cable side = safe side," a usable rule, but never "auction," and in a real 30-second fight (lead's board number) there is no 0:55. Worse, lines live 3–6 s: between 0:07 and 0:34 above, three different claims blur into "this faction grapples a lot." **Fix the body language, don't kill it:** (a) on hook, the claimant must visibly swing to the *outside* of its quarter and fly parallel to the player for a beat — escort posture, nose aligned with yours, unmistakably not attack posture; (b) let the claim outlive the rope (round3 §3), so the *same ship keeps coming back to the same side* — repetition by one identifiable ship is how a blind player learns any relationship. Without (b), I now believe this reads as grapple-spam forever.

## Fight 2 — Bastion, the middle is the medal

**0:00** Big slow ships in a line in a rock gap. Shield wall, classic. Don't charge the middle, work an edge.
**0:10** The line is… bunching? They're all drifting toward the big one in the centre. Protect-the-VIP formation, or their spacing AI is just bad. Edge is hanging open.
**0:20** Went for the left edge. The edge guy barely contested me — he was still sliding inward as I passed him. Thanks? Shot him twice on the way through.
**0:32** Behind them now. They're turning like a bus. The two middle ones keep bumping and re-sorting. It honestly looks like a traffic jam.
**0:45** Killed the big centre one while they re-formed. The rest all lunged toward the middle at once — panic? Aggro reset? For two seconds the line was just a ball. Easy shots.
**0:58** They're a wall again, sort of, minus one, still favouring the middle, right edge thin now. Same trick: go right.
**1:10** Through again. They never close the edge behind me. Note to self: this faction's formation is for show. Bait middle, take edges, done.
**1:25** Mopping up. One keeps abandoning a good spot to squeeze back between the others. Buddy, that is why you're losing.

**Verdict — belief never breaks. Kill it.** "They want the middle for rank" is indistinguishable, from motion alone, from protect-the-leader, from boid separation failure, and from a formation controller with a spacing bug. A blind player's wrong theory ("sloppy formation, take edges") is *fully rewarded* — Astra has since measured my promotion wall in Petri: it never closed the pass. An idea whose wrong reading wins the fight will never be re-read. No body-language patch saves it either: exaggerated shoving reads as collision bugs, not ambition. The middle is the medal is dead as a wall. Astra's conductance wall is the honest Bastion geometry; if Bastion get a relationship from me, it won't be this one.

## Fight 3 — Veil, cold sky

**0:00** Two ships just appeared at long range. Keeping their distance. Snipers, probably. Close in.
**0:10** They back off as I come, keep a big bubble. Standard kite spacing. A third one further out. They're all weirdly far apart from *each other* too.
**0:22** They pulsed — all drifted apart at the same moment, then settled. Attack-wave timing? Some cooldown thing. Whatever, shoot the near one.
**0:34** Hurt the near one. It's leaving. And the others are… also moving away from *it*, not just from me. Formation resets around damage, I guess.
**0:47** Chased the hurt one toward the rocks. The other two won't come into the gap with us. Rock avoidance is strong with these.
**0:58** New experiment: stop shooting. Just park next to a healthy one, close, guns cold. …It leaves a perfectly good position. It just wants *away from me*, specifically sideways, and it turns the same glowing flank outward every time it settles.
**1:08** Follow it. It moves again. And again. Its mate is doing the same dance around *it* now. These things have personal space like cats. Everything needs its own empty patch of sky.
**1:18** So: crowd them. I herd two toward the same rock gap and they scatter before I fire a shot — one breaks right across my nose, free kill.
**1:28** Last one keeps presenting that lit flank to open space, even when it means not facing me. No idea why. Don't care. Crowding works.

**Verdict — belief breaks at ~0:58, into the wrong word for the right verb.** The player never thinks "radiator" or "heat"; they learn "personal-space cats — crowd them," which is *exactly the intended counter-play*. That's a pass by the only test that matters, but it's luck-dependent on two tells: the glowing flank presented to void, and scatter *before* shots when herded. **Fix to make it robust:** radiator glow must visibly rise ~0.5 s before each spacing pulse (cause before effect), and settling ships must orient the glowing side to empty sky even at the cost of nose-off-player — posture debt a blind player can see. If art can't afford the glow, kill the thermal story and keep the geometry honestly named: a bubble term. A relationship the player can use but can't name is a pass; one they can name is a story.
