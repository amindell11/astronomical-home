# Astra flight lab

[Round one](round1.md) is the short verdict. [Research](research.md) has the derivations, source papers, controls and limitations. The [scrubbable replay](replay.html) works as a standalone HTML file offline. It draws recorded positions. It neither simulates a fight nor fabricates the shot between frames.

## See it in a minute

1. Compare [the turn at the dock](near-miss.png) with [letting go](release.png). The two traces agree through 13 seconds.
2. Compare [pushing on a curve](bounded.png) with aiming behind the hull. The [grip trial](grip.png) uses a separate contact surface.
3. Look at [eight unlabelled thumbnails](thumbnail.png), then [the pass comparison](wall.png) and [the feint](feint.png). The feint picture uses the original observation cadence. A stricter version is in the replay.
4. In the [shared Petri menu](../petri/README.md), try **Bastion · Bring it back**, **Bastion · Rescue collar** and **Bastion · The melt yard**. The first two use the same steering law. The collar adds contact grip. Blue wants the gold hull intact at its own dock. Sides of the hull and firing arcs matter. The melt yard has a different objective, reaching a moving relic before it enters the furnace. The approach is mapped and the defenders have eight seconds to assemble before play. Tab shows steering directions or the first eligible opening.

## Reproduce

These experiments used Node 24.13.0. The figure scripts used Python 3.13 with Pillow 12.1.1. They read stored trials. The sandbox sits next to this directory. There is no server requirement for the batch runs. Run commands from this directory. On shells that strip JSON quotes use an argument array or PowerShell 7.

```sh
node --import ./low.mjs verify.mjs
node --import ./low.mjs tow_run.mjs quick 1 1839 '{"method":"bounded","contest":true,"bot":"shove","density":0,"speed":9,"face":"thrust","seconds":30,"trace":true}'
node --import ./low.mjs narrow_run.mjs drill 1 501 '{"mode":["mouth","looseMouth"],"graph":"ships","rounds":3,"trace":true}'
node --import ./low.mjs feint.mjs sight 32 801 '{"strict":true,"targetX":29,"yTurn":32,"dry":false,"lastSide":[false,true],"prune":true}'
node --import ./low.mjs census.mjs mapcheck 1000 2001
python -B draw.py
python -B figures.py
python -B pictures.py
python -B replays.py
```

The grid runners take an output stem, number of seeds, first seed and a JSON object. Arrays mean Cartesian products of alternatives. A true trace flag writes separate position files for illustration. Choose distinct stems for each trace configuration since the trace filenames do not encode every input. The JSONL results retain one row per run. Reusing a stem replaces that output. The low-priority import is optional outside the original experiment.

## What to inspect

| Question | Code | Data |
|---|---|---|
| What does a player actually fly against? | [Menu and overlays](brains/relic.mjs) | [Interactive comparison](replay.html) |
| What makes the crew turn? | [Pusher steering](dipole.mjs), [player](reclaim.mjs), [contest](tow_run.mjs) | [No intervention](confirm.jsonl), [contested](confirm_live.jsonl), [nose control](nose.jsonl) |
| How precise must contact be? | [Rim](collar.mjs), [fork trial](fork.mjs) | [Delayed inputs](keys_fresh.jsonl), [grip](grip_fresh.jsonl), [unopposed](grip_watch.jsonl), [repeat](grip_order.jsonl) |
| Does it matter where I start? | [Pilot policies](reclaim.mjs) | [Four quadrants](start_angle.jsonl), [overtaking](pass_back.jsonl), [simpler approach](approach.jsonl) |
| Does the controller matter to long-range play? | [Neon's range policy adapted here](range.mjs) | [Stock contacts](range_stock.jsonl), [collar](range_grip.jsonl) |
| What causes the wall to move? | [Conductance](bridge.mjs), [joint score](narrows.mjs), [ship plans](pilot.mjs) | [One pass](pass_fresh.jsonl), [repeated kills](cascade.jsonl), [race](live.jsonl) |
| Can it be fooled? | [Feint](feint.mjs), [sight filter](sight.mjs) | [Own sightings](exact_feint.jsonl), [no messages](isolated.jsonl), [repeat](feint_cover.jsonl) |
| Does ordinary terrain offer this? | [Opening search](fieldcuts.mjs), [census](census.mjs) | [Geometry](terrain.jsonl), [drills](random_drill.jsonl), [live](random_live.jsonl) |
| Which other objectives failed? | [Laws](laws.mjs), [arena](arena.mjs) | [Shoal](net_initial.jsonl), [Veil](views_initial.jsonl), [impacts](mass_open.jsonl) |
| Can I repeat the calculations? | [Full hull audit](audit.mjs), [menu test](menu_test.mjs) | [Replay check](audit.json), [menu order](menu_test.jsonl) |
| Will nine ships fit? | [Timer](timing.mjs), [verification](verify.mjs) | [Fixed probes](final_timing.json), [full sample count](fullcost.json) |

For the carry runners, speed is the requested relative approach speed. The field `peakSpeed` records the highest observed load speed. The fields `endX` and `endY` are its final coordinates. The firmest paired comparisons use the same seed, map density and pilot policy with just one parameter changed. Arena win means the player cleared all opponents. A recovery requires getting the disabled hull to blue intact. Arrival means the other side got it. A pilot may survive without recovering anything.

The stored [audit](audit.json) replays 22,630 individual hull runs in 50 files. The outcome, end time, damage taken, closest approach, both final coordinates and peak speed matched within 1e-7. This total includes exploratory runs, controls and repeated seeds. It measures reproducibility, not independent evidence.

The carry and pass experiments ask different questions. Neither exports a universal combat brain. The earlier [dipole](haul.png) and [steal](steal.png) figures use the original unbounded curve and remain for comparison.

