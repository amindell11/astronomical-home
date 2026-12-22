"""Hit for per minute, this Veil minus today's, same maps, bootstrapped over maps. A description: no rule was set for it."""
import json, glob, random
R = random.Random(23); D = {}
for f in glob.glob('e23_held_*.jsonl'):
    for l in open(f): r = json.loads(l); D[r['pilot'], r['world'], r['seed']] = r
S = sorted({k[2] for k in D}); print(len(S), 'maps', S[0], 'to', S[-1])
for p in sorted({k[0] for k in D}):
    rate = lambda w, I: 60 * sum(D[p, w, s]['taken'] for s in I) / sum(D[p, w, s]['t'] for s in I); dead = lambda w, I: 100 * sum(D[p, w, s]['dead'] for s in I) / len(I); B = [[R.choice(S) for _ in S] for _ in range(4000)]
    a = sorted(rate('veil', I) - rate('today', I) for I in B); b = sorted(dead('veil', I) - dead('today', I) for I in B)
    print(f"{p:8} hit for a minute {rate('veil', S):4.0f} against {rate('today', S):4.0f}, {rate('veil', S) - rate('today', S):+4.0f} [{a[100]:+.0f}, {a[3899]:+.0f}]   dead by 90 s {dead('veil', S):3.0f}% against {dead('today', S):3.0f}%, {dead('veil', S) - dead('today', S):+3.0f} [{b[100]:+.0f}, {b[3899]:+.0f}]")
