"""Scores e16 rows. KILL RULE: read beats misread, and shove beats ignore, on damage per kill. python e16_score.py"""
import json, glob, math, random, collections
R = random.Random(16); D = collections.defaultdict(dict)
for f in sorted(glob.glob('e16_rows_*.jsonl')):
    for l in open(f): r = json.loads(l); D[r['faction']][r['how'], r['seed']] = r
med = lambda a: sorted(a)[len(a)//2] if a else -1
def L(d, k, p, S): return math.log((1 + sum(d[p, s][k] for s in S)) / (0.5 + sum(d[p, s]['kills'] for s in S)))
def ci(f, S): v = sorted(f([R.choice(S) for _ in S]) for _ in range(4000)); return f'{f(S):+.2f} [{v[100]:+.2f}, {v[3899]:+.2f}]'
for fac, d in D.items():
    P = ['ignore', 'read', 'misread', 'shove', 'blank']; S = [s for s in sorted({k[1] for k in d}) if all((p, s) in d for p in P)]
    if len(S) < 5: continue
    print(f'\n{fac}, {len(S)} seeds, {S[0]}..{S[-1]}\n{"":9}damage/kill   hit back in first 3 s, per run   landing off, u   orders shot out per run   unfinished')
    for p in P:
        a = [d[p, s] for s in S]; print(f"{p:9}{math.exp(L(d,'taken',p,S)):7.0f}          {sum(r['early'] for r in a)/len(S):7.0f}                     {med([e for r in a for e in r['errs']]):5}               {sum(r['blanked'] or 0 for r in a)/len(S):.1f}                  {sum(not r['done'] for r in a)}")
    for a, b in [('read', 'misread'), ('shove', 'ignore'), ('read', 'ignore'), ('blank', 'ignore')]: print(f'  {a} over {b}: {ci(lambda I: L(d, "taken", b, I) - L(d, "taken", a, I), S)}')
