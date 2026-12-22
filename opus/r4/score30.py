"""Scores E30 against the rules written in why.mjs. Out alive with the job done, differences bootstrapped over maps."""
import json, glob, random
R = random.Random(30); D = {}
for f in glob.glob('e30_held_*.jsonl') + glob.glob('e30_gun_*.jsonl'):
    for l in open(f): r = json.loads(l); D[r['f'] + ' ' + r['kind'], r['probe'], r['seed']] = r
def pair(f, a, b):
    S = [s for (g, p, s) in D if g == f and p == a and (f, b, s) in D]
    if len(S) < 8: return None
    d = lambda I: 100 * sum(D[f, a, s]['ok'] - D[f, b, s]['ok'] for s in I) / len(I); v = sorted(d([R.choice(S) for _ in S]) for _ in range(4000)); return len(S), d(S), v[100], v[3899]
for f in ('veil new', 'veil today', 'bastion new', 'shoal new'):
    rows = lambda p: [r for (g, q, s), r in D.items() if g == f and q == p]; print(f"\n{f}")
    for p in ('as is', 'R14', 'R38', 'anyone', 'healthiest', 'hot', 'noclear', 'fours', 'reach', 'sharp', 'noheal', 'best10', 'typical', 'quiet', 'quiet5', 'as is+', 'best10+', 'typical+'):
        v = rows(p)
        if not v: continue
        n = len(v); c = max(1, sum(r['con'] for r in v)); m = lambda k: sum(r[k] * r['con'] for r in v) / c; x = pair(f, 'as is', p); T = sum(r['t'] for r in v)
        print(f"  {p:10s} n {n:2d}  out {100*sum(r['ok'] for r in v)/n:3.0f}%  dead {100*sum(r['dead'] for r in v)/n:3.0f}%  unfinished {100*sum(not r['ok'] and not r['dead'] for r in v)/n:3.0f}%  kills/min {60*sum(r['kills'] for r in v)/T:4.1f}  hits/min {60*sum(r['hits'] for r in v)/T:3.0f}  a kill costs {sum(r['taken'] for r in v)/max(1,sum(r['kills'] for r in v)):5.1f}  alive {m('alive'):.1f}, able to shoot you {m('able'):.2f}" + ('' if p == 'as is' or not x else f"   as is minus this {x[1]:+4.0f} [{x[2]:+.0f}, {x[3]:+.0f}]"))
    for a, b in (('best10+', 'quiet5'), ('typical+', 'quiet5'), ('as is', 'quiet'), ('as is+', 'best10+')):
        x = pair(f, a, b)
        if x: print(f"  {a} minus {b}: {x[1]:+.0f} [{x[2]:+.0f}, {x[3]:+.0f}] on {x[0]} maps")
