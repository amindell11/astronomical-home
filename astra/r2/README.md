# Astra, shared prize

Start with [round two](../round2.md) and [the comparison](compare.html). The HTML includes all playback data. It works offline. The three main pilots are in [the Petri menu](../brains/prize.mjs). Choose Bastion pushes, Shoal tows or Veil repels. Start each fight with the default laser and four minions. The objective is to bring gold to blue. The current direction to home is visible even when the receiving circle is outside the camera. The laser kicks its shooter and pushes anything it hits. Tab shows the crew's velocity requests and where the prize would coast to a stop without further impulses.

[The methods](methods.md) cover mechanics, controls, seed blocks, all material limitations and the two-crew result. [The plan](plan.md) records selection, confirmation and changes in question. This is a sandbox experiment. It does not change the Unity game.

## Reproduction

Run in this directory beside the council's shared Petri. No packages are needed for Node. Python scoring uses the standard library. The plot scripts also use Pillow. In PowerShell use an environment that preserves quoted JSON arguments. Reusing an output stem replaces those files.

```sh
node --import ../low.mjs check.mjs
node --import ../low.mjs trial.mjs quick 8 410201 '{"same":true,"crew":["bastion","shoal","veil"],"bot":["brush","lean","kill"],"seconds":45}'
node --import ../low.mjs menu.mjs 410801
python -B blind.py
python -B score.py
python -B deathscore.py
python -B factor_score.py
python -B pace_score.py
python -B hp.py score
python -B more_score.py test
python -B swap_score.py
python -B swap_score.py error8
python -B swap_score.py error25
python -B swap_score.py slowed
python -B figures.py
python -B viewer.py
```

[trial.mjs](trial.mjs) takes a stem, count, first seed and settings. Array values create paired alternatives. Use same=true to start from the controlled round-two configuration, with defaults in [game.mjs](game.mjs). A single result row contains the configuration and seed. Its outcome fields are ignored as inputs. To replay any one row at full detail, import run from trial.mjs and pass the row with trace set to true. [audit.mjs](audit.mjs) reruns one stored row from each configuration, not every seed. The launch bug and the early discarded stems are described in the methods.

## Index

| Read | Run | Inspect |
|---|---|---|
| Three physical controls | [agents](agents.mjs), [field](field.mjs), [pulse](pulse.mjs), [wreck](wreck.mjs) | [same terrain](three.png) |
| Sight-only comparisons | [sample](dots.mjs), [draw](dots.py), [answers](blind.py) | [load](prize.png), [crew](ships.png), [contested load](prize_live.png), [contested crew](ships_live.png) |
| Baseline and physical deaths | [pilot menu](pilots.mjs), [choose](pick.py), [select again](deathpick.py) | [baseline](validate_challengers_score.json), [wrecks](death_results.json), [matched comparisons](why.png) |
| Holding aim fixed | [factor test](factor.py), [same speeds](pace_score.py) | [four switches](factors.json), [flight choice](where.png) |
| Arrival and removal | [health](hp.py), [waves](more_score.py), [birth overlap](arrival_check.mjs) | [scores](more_results.json), [denial](swap_scores.json) |
| Two crews | [pilot lure](duel.mjs) | [protocol](mixed.md), [rows](mixed.jsonl) |
| Weld review | [initial check](weld_check.mjs), [retest](weld_follow.mjs) | [original](weld_check.json), [intermediate](weld_follow.json), [corrected](weld_retest.json) |

The weld review depends on Neon's experiment. The scripts import the current implementation, so rerunning them after a correction will not reproduce the historical defect. The snapshot outputs retain what the earlier versions did.

