import json, random
R = random.Random(38); D = {(r['idea'], r['hands'], r['seed']): r for r in map(json.loads, open('e38_held_533601.jsonl'))}; S = sorted({k[2] for k in D if (('pass', 'typical', k[2]) in D)}); print(len(S), 'maps'); I = ('photograph', 'pass'); got = lambda r: r['photo'] or r['died']
for i in I:
    for h in ('was', 'best10', 'typical'): A = [D[i, h, s] for s in S]; n = len(A); print(f"  {i:11s}{h:8s} you clear them {100*sum(r['won'] for r in A)/n:3.0f}%  they get their picture {100*sum(r['photo'] for r in A)/n:3.0f}%  you die {100*sum(r['died'] for r in A)/n:3.0f}% (rocks {sum(r['how']=='rock' for r in A)})  either {100*sum(got(r) for r in A)/n:3.0f}%  hurt {sum(r['taken'] for r in A)/n:.0f}  {sum(r['t'] for r in A)/n:.0f} s")
for h in ('best10', 'typical'):
    g = lambda X: 100 * sum(got(D[i, h, s]) - got(D[i, 'was', s]) for s in X for i in I) / len(X) / 2; v = sorted(g([R.choice(S) for _ in S]) for _ in range(4000)); print(f"  {h} minus perfect aim, picture or death: {g(S):+.0f} [{v[100]:+.0f}, {v[3899]:+.0f}]")
