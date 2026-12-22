"""Scores E33 against the claims written in older.mjs."""
import json, glob, random
R = random.Random(33); D = {}
for f in glob.glob('e33_held_*.jsonl'):
    for l in open(f): r = json.loads(l); D[r['what'], r['world'], r['pilot'], r['hands'], r['seed']] = r
def boot(S, stat, n=4000): v = sorted(stat([R.choice(S) for _ in S]) for _ in range(n)); return stat(S), v[int(n*.025)], v[int(n*.975)-1]
def rows(*k): return {s[-1]: r for s, r in D.items() if s[:4] == k}
rate = lambda A, k: 60 * sum(r[k] for r in A) / max(1e-9, sum(r['t'] for r in A))
H = ('was', 'best10', 'typical')
for what, pilots in (('fight', ('back49', 'circle', 'rush', 'kite')), ('job', ('armed',))):
    for p in pilots:
        print(f'\n{what} {p}')
        for h in H:
            for w in ('today', 'veil'):
                A = list(rows(what, w, p, h).values())
                if A: print(f"  {h:8s} {w:6s} n {len(A)}  dead {100*sum(r['dead'] for r in A)/len(A):3.0f}%  " + (f"out {100*sum(r['ok'] for r in A)/len(A):3.0f}%  " if what == 'job' else '') + f"lived {sum(r['t'] for r in A)/len(A):3.0f} s  my hits/min {rate(A,'hits'):3.0f}  kills/min {rate(A,'kills'):4.1f}  hurt/min {rate(A,'taken'):4.0f}  a kill costs {sum(r['taken'] for r in A)/max(1,sum(r['kills'] for r in A)):4.0f}")
            a, b = rows(what, 'veil', p, h), rows(what, 'today', p, h); S = sorted(set(a) & set(b))
            if len(S) > 4:
                x = boot(S, lambda I: rate([a[s] for s in I], 'taken') - rate([b[s] for s in I], 'taken')); y = boot(S, lambda I: 100 * sum(a[s]['dead'] - b[s]['dead'] for s in I) / len(I)); print(f"    this Veil minus today's: hurt/min {x[0]:+.0f} [{x[1]:+.0f}, {x[2]:+.0f}]   dead {y[0]:+.0f} [{y[1]:+.0f}, {y[2]:+.0f}]")
        k = 'ok' if what == 'job' else 'dead'
        for w in ('veil', 'today'):
            for h in H[1:]:
                a, b = rows(what, w, p, h), rows(what, w, p, 'was'); S = sorted(set(a) & set(b))
                if len(S) > 4: x = boot(S, lambda I: 100 * sum(a[s][k] - b[s][k] for s in I) / len(I)); print(f"    {w}: {h} minus was, {'out alive' if k == 'ok' else 'dead'} {x[0]:+.0f} [{x[1]:+.0f}, {x[2]:+.0f}]")
