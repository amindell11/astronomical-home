"""Scores e13 rows. Damage per kill over squads 2 to 4. python e13_score.py"""
import json, glob, math, random, collections
R = random.Random(7); D = collections.defaultdict(dict)
for f in glob.glob('e13_rows_*.jsonl'):
    for l in open(f): r = json.loads(l); D[r['faction']][r['rule'], r['policy'], r['seed']] = r
def L(d, rule, p, S): return math.log((1 + sum(d[rule, p, s]['taken'] for s in S)) / (0.5 + sum(d[rule, p, s]['kills'] for s in S)))
def ci(f, S):
    v = sorted(f([R.choice(S) for _ in S]) for _ in range(3000)); return f'{f(S):+.2f} [{v[75]:+.2f}, {v[2924]:+.2f}]'
med = lambda a: sorted(a)[len(a)//2]
for fac, d in D.items():
    P = sorted({k[1] for k in d}); S = [s for s in sorted({k[2] for k in d}) if all((r, p, s) in d for r in ('seen', 'today') for p in P)]
    print(f'\n{fac}, {len(S)} seeds, {S[0]}..{S[-1]}'); print(f'{"":13}damage/kill told|knows   landing off, u   news age, s   alone, s   got away  unfinished')
    for p in P:
        a, b = [d['seen', p, s] for s in S], [d['today', p, s] for s in S]; print(f"{p:13}{math.exp(L(d,'seen',p,S)):6.0f} | {math.exp(L(d,'today',p,S)):4.0f}        {med([e for r in a for e in r['errs']]):5}          {med([e for r in a for e in r['ages']]):5.0f}         {med([r['quiet'] for r in a]):4.0f}        {sum(r['left'] for r in a)/len(S):.1f}       {sum(not r['done'] for r in a)}/{sum(not r['done'] for r in b)}")
    g = lambda liar, twin, rule: (lambda I: L(d, rule, twin, I) - L(d, rule, liar, I))
    for liar, twin in [('afterlast', 'early'), ('captainfirst', 'captainlate'), ('afterlast', 'ignore'), ('captainfirst', 'ignore'), ('captainfirst', 'afterlast'), ('captainlast', 'afterlast')] + ([('afterlast', 'letgo'), ('letgo', 'ignore')] if fac == 'shoal' else []):
        a, b = g(liar, twin, 'seen'), g(liar, twin, 'today'); print(f'  {liar} over {twin}: told {ci(a, S)}   when they simply know {ci(b, S)}   difference {ci(lambda I: a(I) - b(I), S)}')
