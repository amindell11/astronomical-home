import json, glob, sys, random, statistics as st
random.seed(2)
D = {}
for tag in sys.argv[1].split(','):
    for f in glob.glob(f'single/{tag}_*.jsonl'):
        for l in open(f):
            r = json.loads(l); D[r['arm'], r['seed']] = r
arms = sorted({a for a, s in D})
S = sorted({s for a, s in D if all((q, s) in D for q in arms)})
print(len(S), 'full maps; arms:', ', '.join(arms))
for a in arms:
    v = [D[a, s] for s in S]
    print(f"\n{a}: alive {sum(r['alive'] for r in v)}/{len(S)}, anchored {sum(r['anchorT'] is not None for r in v)}, audience>=1 {sum(r['audience']>0 for r in v)}")
    n2 = [r['nose2'] for r in v if r['nose2']]
    if n2:
        print(f"   nose+2s totals: hull {sum(x['hullFacing'] for x in n2)}  you {sum(x['youFacing'] for x in n2)}  home {sum(x['homeFacing'] for x in n2)}  (maps {len(n2)})")
    for k in ('p5', 'p10', 'p20'):
        rows = [r for r in v if r['follow'].get(k)]
        if rows:
            hu = sum(r['follow'][k]['hull'] for r in rows); yo = sum(r['follow'][k]['you'] for r in rows)
            ho = sum(r['follow'][k].get('home', 0) for r in rows); go = sum(r['follow'][k]['gone'] for r in rows)
            print(f"   +{k[1:]}s: hull {hu}  you {yo}  home {ho}  gone {go}  (over {len(rows)} anchors)")
    hh = [(r['follow']['p20']['hullHome'] - r['hullHomeAtAnchor']) for r in v if r['follow'].get('p20') and r['hullHomeAtAnchor'] is not None]
    if hh: print(f"   hull home-distance change by +20s: median {st.median(hh):+.0f}u (negative = carried home), homeward on {sum(x < -5 for x in hh)}/{len(hh)}")
def ci(a, b, f):
    d = [f(D[a, s]) - f(D[b, s]) for s in S]
    q = sorted(sum(random.choice(d) for _ in d) / len(d) for _ in range(4000))
    return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
def fracHull(r):
    f = r['follow'].get('p10')
    if not f or (f['hull'] + f['you'] + f.get('home', 0)) == 0: return 0
    return f['hull'] / (f['hull'] + f['you'] + f.get('home', 0))
for fac in ('bastion', 'shoal'):
    for b in ('dull', 'today'):
        a, bb = f'{fac}-new', f'{fac}-{b}'
        if a in arms and bb in arms:
            print(f"{a} - {bb}: hull-share@10s {ci(a, bb, fracHull)}  alive {ci(a, bb, lambda r: r['alive'])}")
cand = []
for s in S:
    for fac in ('bastion', 'shoal'):
        n, t = D.get((f'{fac}-new', s)), D.get((f'{fac}-today', s))
        if n and t and n['anchorT'] and t['anchorT'] and n['audience'] >= 3 and t['audience'] >= 3 and n['alive'] and t['alive']:
            cand.append((fac, s, n['anchorT'], t['anchorT']))
print('strip candidates (faction, seed, anchorNew, anchorToday):', cand[:6])
