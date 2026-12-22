"""Scores E34 and E36 against the rules in last_held.mjs and last_again.mjs."""
import json, random, sys
R = random.Random(36); f = sys.argv[1] if len(sys.argv) > 1 else 'e36_held_533301.jsonl'; D = {(r['last'], r['probe'], r['seed']): r for r in map(json.loads, open(f))}; S = sorted({k[2] for k in D if all((l, p, k[2]) in D for l in ('false', 'true', 'wrong') for p in ('best10+', 'quiet5', 'quiet'))}); print(len(S), 'maps', S[0], 'to', S[-1])
for p in ('best10+', 'quiet5', 'quiet'):
    for l in ('false', 'true', 'wrong'):
        A = [D[l, p, s] for s in S]; T = sum(r['t'] for r in A); N = max(1, sum(r['n'] for r in A)); m = lambda k: sum(r[k] * r['n'] for r in A) / N; c = sum(r['con'] for r in A) or 1
        print(f"  {p:8s} {dict(false='as it is', true='live to finish', wrong='nose backwards')[l]:15s} out {100*sum(r['ok'] for r in A)/len(A):3.0f}%  dead {100*sum(r['dead'] for r in A)/len(A):3.0f}%  kills/min {60*sum(r['kills'] for r in A)/T:4.1f}  hits/min {60*sum(r['hits'] for r in A)/T:3.0f}  a kill costs {sum(r['taken'] for r in A)/max(1,sum(r['kills'] for r in A)):4.0f}  alive {sum(r['alive']*r['con'] for r in A)/c:.1f}  able to shoot you {sum(r['able']*r['con'] for r in A)/c:.2f}  they sit {m('off'):.0f} degrees off your nose at {m('r'):.0f} u, {100*m('inline'):.0f}% of the time within 15 degrees of it")
    for a, b in (('true', 'false'), ('true', 'wrong'), ('wrong', 'false')):
        g = lambda I: 100 * sum(D[a, p, s]['ok'] - D[b, p, s]['ok'] for s in I) / len(I); v = sorted(g([R.choice(S) for _ in S]) for _ in range(4000)); print(f"    {a} minus {b}: {g(S):+.0f} [{v[100]:+.0f}, {v[3899]:+.0f}]")
