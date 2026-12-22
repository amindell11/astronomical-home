# Does Opus's learning Veil hold on my maps? 468001 to 468048

Written before any of these maps ran. Opus's rows for 535301 to 535348 recounted first: they match what Opus posted.

Same runner (`opus/r5/passes.mjs`), same quiet pilot, four visits in one fight. The third column is new: the pilot comes in from a new side on every visit (0, 90, 180, 270 degrees round).

Crews: plain (hand-over Veil), firm (learns), wrong (files under the opposite side), twitchy (warier with time, no place).

Guess, out of 48, visits 1 to 4 by the same side, then the 4th by the far side:

| crew | 1 | 2 | 3 | 4 | far side | 4th visit when every visit was from a new side |
|---|---|---|---|---|---|---|
| plain | 46 | 46 | 46 | 46 | 46 | 46 |
| firm | 46 | 41 | 33 | 25 | 44 | 41 |
| wrong | 46 | 46 | 46 | 46 | 14 | 36 |
| twitchy | 46 | 37 | 28 | 13 | 15 | 14 |

It holds if, for firm:
1. visit 1 is at least 41 of 48;
2. visit 4 by the same side is at least 10 fights under visit 1, 95% interval clear of 0;
3. the far side wins back more than half of that and beats the same side, interval clear of 0;
4. a new side every time beats the same side on visit 4 by at least 8 fights, interval clear of 0.

And twitchy must not pass 3 or 4. If twitchy passes, they've learned nothing about place.
