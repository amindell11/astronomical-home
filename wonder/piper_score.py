import json, glob, sys, random, statistics as st, collections as c
random.seed(2)
D = {}
for tag in sys.argv[1].split(','):
    for f in glob.glob(f'piper/{tag}_*.jsonl'):
        for l in open(f):
            r = json.loads(l); D[r['arm'], r['seed']] = r
arms = sorted({a for a, s in D})
S = sorted({s for a, s in D if all((q, s) in D for q in arms)})
print(len(S), 'full maps; arms:', ', '.join(arms))
for a in arms:
    v = [D[a, s] for s in S]
    print(f"{a:12s} alive {sum(r['alive'] for r in v):2d}  released {sum(r['releaseT'] is not None for r in v):2d}  "
          f"maxTail med {st.median(r['maxTail'] for r in v):.0f} (max {max(r['maxTail'] for r in v)})  stretch6 med {st.median(r['stretch6'] for r in v):.1f}s  "
          f"tailSec med {st.median(r['tailSec'] for r in v):.0f}")
    for crew in ('bastion', 'shoal', 'veil'):
        sec = [r['perCrew'].get(crew, {}).get('sec', 0) for r in v]
        ships = [r['perCrew'].get(crew, {}).get('ships', 0) for r in v]
        print(f"   {crew:8s} wake ship-sec med {st.median(sec):6.1f}  ships-ever-in-wake med {st.median(ships):.0f}")
    for k in ('p5', 'p10', 'p20'):
        rows = [r for r in v if r['follow'].get(k)]
        if rows:
            hu = sum(r['follow'][k]['hull'] for r in rows); yo = sum(r['follow'][k]['you'] for r in rows); go = sum(r['follow'][k]['gone'] for r in rows)
            by = c.Counter()
            for r in rows:
                for cn, d in r['follow'][k].get('byCrew', {}).items(): by[cn] += d['hull'] - d['you']
            print(f"   let-go+{k[1:]}s: audience-ships hull {hu} vs you {yo} (gone {go}) over {len(rows)} releases; net hull-minus-you by crew {dict(by)}")
def ci(a, b, f):
    d = [f(D[a, s]) - f(D[b, s]) for s in S]
    q = sorted(sum(random.choice(d) for _ in d) / len(d) for _ in range(4000))
    return f"{sum(d)/len(d):+.1f} [{q[100]:+.1f}, {q[3899]:+.1f}]"
for a, b in [('piper', 'piperdull'), ('piper', 'pipertoday')]:
    if a in arms and b in arms:
        print(f"{a} - {b}: maxTail {ci(a,b,lambda r: r['maxTail'])}  tailSec {ci(a,b,lambda r: r['tailSec'])}  alive {ci(a,b,lambda r: r['alive'])}")
best = max((D[a, s] for a in arms for s in S), key=lambda r: (r['maxTail'], r['stretch6']))
print('longest tail overall:', best['arm'], best['seed'], 'maxTail', best['maxTail'], 'at', best['tMaxTail'], 'stretch6', best['stretch6'])
