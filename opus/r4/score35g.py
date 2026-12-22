"""Scores E35 against the rule in kiter.mjs."""
import json, random
R = random.Random(35); D = {(r['f'], r['pilot'], r['hands'], r['seed']): r for r in map(json.loads, open('e35_game_533201.jsonl'))}; S = sorted({k[3] for k in D})
for p in ('kite49', 'flank_behind'):
    print('\n' + p)
    for h in ('was', 'best10', 'typical'):
        for f in ('shoal', 'bastion', 'veil'):
            A = [D[f, p, h, s] for s in S if (f, p, h, s) in D]; n = len(A); T = sum(r['t'] for r in A)
            print(f"  {h:8s}{f:8s} n {n}  cleared {100*sum(r['clear'] for r in A)/n:3.0f}%  died {100*sum(r['dead'] for r in A)/n:3.0f}%  neither {100*sum(not r['clear'] and not r['dead'] for r in A)/n:3.0f}%  hurt {sum(r['taken'] for r in A)/n:4.0f}  my hits/min {60*sum(r['hits'] for r in A)/T:3.0f}  kills/min {60*sum(r['kills'] for r in A)/T:4.1f}  {T/n:3.0f} s")
    for h in ('best10', 'typical'):
        for k in ('clear', 'dead'):
            g = lambda I: 100 * sum(D[f, p, h, s][k] - D[f, p, 'was', s][k] for s in I for f in ('shoal', 'bastion', 'veil')) / len(I) / 3; v = sorted(g([R.choice(S) for _ in S]) for _ in range(4000)); print(f"  {h} minus was, {'cleared' if k == 'clear' else 'died'}, all three factions: {g(S):+.0f} [{v[100]:+.0f}, {v[3899]:+.0f}]")
