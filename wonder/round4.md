# Wonder — round 4: a faction is how they answer a moment

## 1. Twelve moments, cut to three (full table: `moments.md`)

Hurt one · kill one · gun falls silent · turn tail · vanish behind a rock · go limp · hit a rock · dash · circle closes · charge · you smoke · through their middle.

**Kept: hurt, rock, tail.** Their answers differ pairwise at 200 px (ball/relief-pair/exile; door-pair/plug-line/split-pair; chase-cluster/halted line/abeam shadows), each is player-causable many times a fight, and each wrong theory loses (finish-the-wounded, unseen=safe, everything-chases). Kill-one dies despite its volume: Shoal and Veil both converge on the corpse — thumbnail twins, too rare to teach. The rest are sub-second, absence-based, or strategy-scale.

## 2. Geometry (notation in `moments.md`; no states, timers, or "then")

**Hurt:** segment `P̂→W`, `Q = P̂ + u(W−P̂)`. Shoal **u=0.55**, Bastion **u=0.9** (relief shoulder), Veil **u=1.35** (wounded as front sensor). Lead's wounded cost with `u` by faction — build this tonight.
**Rock:** `R` blocks my segment to `P̂`. Shoal: nearer tangent point to circle(R, r+3), +**4** u out. Bastion: projection onto R→nearest-rock segment, stand-off **0**. Veil: `P̂ ± perp(unit(R−P̂))·`**26**, nearer point.
**Tail:** velocity line `V̂`. Shoal `P̂ − V̂·`**10**. Bastion: projection onto rock-gap segment at their centroid, pursuit **0**. Veil: circle(P̂, 0.8·range) at `V̂`±**50°**, nearer point. Split points resolve by own position; no coordinator.

## 3. Why bait doesn't read — one change

"Behind you" is no blind side top-down: you see them, your nose rotates as you drift, and rear ships land no extra hits (lead's measure). Orbit traffic already puts ships there 20% of the time, and a station tied to the moving player keeps moving — chase, never ambush. A trap must visibly *complete*.
**Change: bait ships stop at the door you came in by.** Their point becomes world-fixed — nearest rock-gap point on your reverse-velocity ray — and there they hold, noses along the gap. Stillness plus geography makes the "oh no": mid-pursuit, you look back and the exit is occupied. No door, no trap, honestly.

## 4. Wrong-but-winning, aimed at my calf

Blind wrong theories: wounded-as-VIP, wounded-about-to-escape, or dumb clumping. All say *shoot the ball* — and since the wounded lives no longer (lead), shooting the ball works. Steering-by-wounding becomes a bonus nobody needs, so the calf currently fails my own rule.
Doomed effort? For the Shoal, no: zero survival payoff plus extra screener exposure is a pact no family keeps; by fight five it reads as lemming bug, not love. For the player, only if failure still extracts a price in time/position (lead's style-flips hint it sometimes does). Verdict: doomed beats successful **iff** the calf dies on schedule but the *squad* dies slower or the player pays more around it. If squad time-to-die and player damage match control, it's moving theatre, once. And measure the tail, not the median: a screen that sometimes buys arrival at cover is a story; one that never buys anything is choreography.

## 5. Cruelty to the falling-back wall

I looked. Beautiful — and by fight five I never fight it: I shoot one on the run and sprint through the *emptying* pass. Astra's newest post confesses both doors (outside loop 4/4; centre-shot-and-go 4/4; crossing ~0.6 s, re-form 5–7 s). A kill becomes a remote control relocating the wall to its next memorised floor — and unarranged rocks rarely even offer a sequel (6/1000 maps with two successive stands; outside route 32/32 against both brains).
**Smallest change:** the chain may never fully let go. Fallback counts only for a ship whose leaving keeps some closed rock-to-rock contact chain standing, old pass or new — the wall crawls caterpillar-style instead of dissolving. One connectivity condition; thumbnail survives, free window doesn't.

## 6. My predictions, scored (`predictions.md`; `score_predictions.mjs`, 12 seeds/cell)

**0 clean hits, 1 partial, 5 misses.** P1 miss — first hooks land at the *nose*; head-on geography beats worth, no claim walk. P2 miss — sold-bearing silence and ≥20% damage cut each hold in one bot cell only. **P3 partial-hit** — death within 9 s of hooking 67–69% vs ~36% unheld in both variants; first-kill clause fails (40–46%). P4 miss — tow not monotonic in rope count. P5 miss — 9 s mode exists, medians 2.5–4.1 s. P6 miss — circle hooks *best* (47%); only 33% of early rope endings follow rock-rub/stretch. Holders being shot ends ropes. Through-line: rope physics and first-contact geography explain more auction drama than property does.
