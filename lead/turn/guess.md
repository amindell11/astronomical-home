# Why do Bastion's guns kill you when the Veil turn up behind them?

Written before running 460001-460048. Practice was 460101-105. The copy of Astra's setup matches Astra's rows exactly on 448201-203 (264 values, none different).

Pilot flies round the end of the wall and shoots the pylon from behind. Veil start 85 units behind the pylon. Pylon has 480 or 720 health (the game has 240, so these are longer jobs than the game's). Two hands, 48 maps, 90 s. Counted: pylon dead, pilot out alive within 26 s, as Astra counted it.

Arms: alone (no Veil), both (Veil as they are), truce (Bastion never notice Veil), mute (Veil never fire), ghost (truce and mute, so the Veil are there and do nothing).

Guess for 720, both hands pooled, out of 96: alone 80, both 18, truce 45, mute 15, ghost 80.
Guess for 480, pooled: alone 92, both 65, truce 75, mute 65, ghost 92.

I'll say "Bastion noticing the Veil is what kills you" only if, at 720 pooled over hands (maps resampled whole):
1. mute is at least 20 points below ghost, 95% interval clear of zero, and
2. truce is at least 20 points above both, interval clear of zero, and
3. ghost is within 10 points of alone.
If 1 holds and 2 doesn't, noticing is enough on its own but Veil guns would kill you anyway.
I also expect Bastion's noses to be on the pilot more in mute than in ghost. They almost never pick a Veil as their main target (2 to 3% in practice), so I won't say "they turn to fight the Veil" unless that changes.

## Added before scoring the third switch (own_score), after practice on 460102-105 only

own: a guard may only raise its gun because of the enemy it's aiming at (always the nearest one). It still sees the Veil and still moves to cover against them. If the deaths came from "the Veil set the guard off, the guard shoots you", own should bring the escapes back.
Guess at 720, both hands pooled, of 96: own 18, same as both. ownmute 15, same as mute.
The quirk is ruled out as the main reason if own is within 10 points of both AND ownmute is within 10 points of mute.
New measure, share of guard time spent on the back side of the pylon while the pilot is back there: guess ghost 20%, mute 40%. If it doesn't rise by at least 10 points, "they come round to cover their back" is wrong too.
"both", "mute" and "ghost" are rerun here with the new measure and must equal the first run on every shared field.
