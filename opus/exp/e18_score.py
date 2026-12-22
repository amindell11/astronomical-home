"""Scores e18 or e20 rows. python e18_score.py e18|e20"""
import json, glob, math, random, sys
R = random.Random(18)
for f in [(sys.argv[1:] or ['e18'])[0]]:
    d = {(r['rule'], r['policy'], r['seed']): r for g in sorted(glob.glob(f + '_rows_*.jsonl')) for r in map(json.loads, open(g))}; S = [s for s in sorted({k[2] for k in d}) if all((r, p, s) in d for r in ('seen', 'today') for p in ('afterlast', 'early'))]
    def L(k, rule, p, I): return math.log((1 + sum(d[rule, p, s][k] for s in I)) / (0.5 + sum(d[rule, p, s]['kills'] for s in I)))
    def ci(g): v = sorted(g([R.choice(S) for _ in S]) for _ in range(4000)); return f'{g(S):+.2f} [{v[100]:+.2f}, {v[3899]:+.2f}]'
    print(f'{f}: {len(S)} seeds, {S[0]}..{S[-1]}')
    for k in ('taken', 'hull'):
        G = lambda rule: (lambda I: L(k, rule, 'early', I) - L(k, rule, 'afterlast', I)); a, b = G('seen'), G('today')
        print(f"  {k:5}{'  (primary)' if k == 'taken' else ''} afterlast over early: told {ci(a)}   knows {ci(b)}   difference {ci(lambda I: a(I) - b(I))}")
