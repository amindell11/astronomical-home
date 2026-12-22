"""python e27_show.py <glob>: share out alive per arm, and the kill rules when the controls are there"""
import json, sys, glob, random
R = random.Random(27); D = {}
for f in glob.glob(sys.argv[1]):
    for l in open(f): r = json.loads(l); D[str(r['total']), r['when'], r['deaf'], r['seed']] = r
A = sorted({k[:3] for k in D}); S = sorted({k[3] for k in D}); S = [s for s in S if all((*a, s) in D for a in A)]; print(len(S), 'maps', S[0], 'to', S[-1])
med = lambda v: sorted(v)[len(v) // 2]
for a in A:
    v = [D[*a, s] for s in S]; n = len(v); u = [r['used'] for r in v]
    print(f"{a[0]:5s} {a[1]:6s} {'cannot notice' if a[2] else 'notices      '} out alive {100*sum(r['ok'] for r in v)/n:3.0f}%  dead {100*sum(r['dead'] for r in v)/n:3.0f}%  unfinished {100*sum(not r['ok'] and not r['dead'] for r in v)/n:3.0f}%  hit for {sum(r['taken'] for r in v)/n:4.0f}  {med([r['t'] for r in v]):4.0f} s  nobody within 60 u {100*sum(r['far'] for r in v)/n:3.0f}%  missiles median {med(u)} max {max(u)}, {60*sum(u)/sum(r['t'] for r in v):.1f} a minute")
def ok(a, I): return 100 * sum(D[*a, s]['ok'] for s in I) / len(I)
def ci(a, b): f = lambda I: ok(a, I) - ok(b, I); v = sorted(f([R.choice(S) for _ in S]) for _ in range(4000)); return f'{f(S):+4.0f} points [{v[100]:+.0f}, {v[3899]:+.0f}]'
z = [a for a in A if a[0] == '0']
for t in ('rack', '2', '1'):
    n = [a for a in A if a[0] == t and not a[2]]; d = [a for a in A if a[0] == t and a[2]]
    for a in n:
        if d: print(f'{t:5s} noticed minus cannot notice', ci(a, d[0]))
        if z: print(f'{t:5s} minus none at all         ', ci(a, z[0]))
