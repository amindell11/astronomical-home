"""Scores E37 against the rules in last_game.mjs."""
import json, random, glob
R = random.Random(37); D = {(r['last'], r['probe'], r['seed']): r for f in glob.glob('e37_held_*.jsonl') for r in map(json.loads, open(f))}; P = ('best10+', 'typical+', 'quiet5', 'quiet'); L = ('false', 'true', 'wrong'); S = sorted({k[2] for k in D if all((l, p, k[2]) in D for l in L for p in P)}); print(len(S), 'maps', S[0], 'to', S[-1]); name = dict(false='as it is', true='live to finish', wrong='nose backwards')
def diff(a, b): g = lambda I: 100 * sum(D[a[0], a[1], s]['ok'] - D[b[0], b[1], s]['ok'] for s in I) / len(I); v = sorted(g([R.choice(S) for _ in S]) for _ in range(4000)); return f"{g(S):+.0f} [{v[100]:+.0f}, {v[3899]:+.0f}]"
for p in P:
    for l in L:
        A = [D[l, p, s] for s in S]; n = len(A); T = sum(r['t'] for r in A); N = max(1, sum(r['n'] for r in A)); m = lambda k: sum(r[k] * r['n'] for r in A) / N; c = sum(r['con'] for r in A) or 1; V = {k: sum(r['theirs'][k] for r in A) for k in ('you', 'rock', 'ship')}
        print(f"  {p:8s} {name[l]:15s} out {100*sum(r['ok'] for r in A)/n:3.0f}%  died to guns {sum(r['how']=='gun' for r in A)}, rocks {sum(r['how']=='rock' for r in A)}, ran out of time {sum(not r['ok'] and not r['dead'] for r in A)}  kills/min {60*V['you']/T:4.1f}  hits/min {60*sum(r['hits'] for r in A)/T:3.0f}  rocks took {sum(r['rocks'] for r in A)/n:.0f} a run  alive {sum(r['alive']*r['con'] for r in A)/c:.1f}  {m('off'):.0f} degrees off your nose at {m('r'):.0f} u  Veil killed by you/rocks/each other {V['you']}/{V['rock']}/{V['ship']}")
    for a, b in (('true', 'false'), ('true', 'wrong')): print(f"    {name[a]} minus {name[b]}: {diff((a, p), (b, p))}")
for l in ('false', 'true'):
    for p in ('best10+', 'typical+'): print(f"  against {name[l]}: {p} minus quiet5 {diff((l, p), (l, 'quiet5'))}")
