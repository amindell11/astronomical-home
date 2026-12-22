"""Scores e17 rows. PRIMARY, fixed before the run: hull damage per kill. Total damage beside it. python e17_score.py"""
import json, glob, math, random, collections
R = random.Random(17); D = collections.defaultdict(dict)
for f in sorted(glob.glob('e17_rows_*.jsonl')):
    for l in open(f): r = json.loads(l); D[r['faction']][r['rule'], r['policy'], r['seed']] = r
med = lambda a: sorted(a)[len(a)//2] if a else -1
def L(d, k, rule, p, S): return math.log((1 + sum(d[rule, p, s][k] for s in S)) / (0.5 + sum(d[rule, p, s]['kills'] for s in S)))
def ci(f, S): v = sorted(f([R.choice(S) for _ in S]) for _ in range(4000)); return f'{f(S):+.2f} [{v[100]:+.2f}, {v[3899]:+.2f}]'
for fac, d in D.items():
    P = ['ignore', 'showback', 'showon', 'capshowback', 'capshowon']; S = [s for s in sorted({k[2] for k in d}) if all((r, p, s) in d for r in ('seen', 'today') for p in P)]
    if len(S) < 5: continue
    print(f'\n{fac}, {len(S)} seeds, {S[0]}..{S[-1]}\n{"":13}hull/kill told|knows   all damage/kill told|knows   landing off, u   alone, s   got away   unfinished')
    for p in P:
        a, b = [d['seen', p, s] for s in S], [d['today', p, s] for s in S]; g = lambda k, rule: math.exp(L(d, k, rule, p, S))
        print(f"{p:13}{g('hull','seen'):6.0f} | {g('hull','today'):4.0f}          {g('taken','seen'):6.0f} | {g('taken','today'):4.0f}              {med([e for r in a for e in r['errs']]):5}          {med([r['quiet'] for r in a]):4.0f}        {sum(r['left'] for r in a)/len(S):.1f}        {sum(not r['done'] for r in a)}/{sum(not r['done'] for r in b)}")
    for k in ('hull', 'taken'):
        for liar, twin in [('showback', 'showon'), ('capshowback', 'capshowon'), ('showback', 'ignore')]:
            G = lambda rule: (lambda I: L(d, k, rule, twin, I) - L(d, k, rule, liar, I)); a, b = G('seen'), G('today')
            print(f"  {k:5} {liar} over {twin}: told {ci(a, S)}   knows {ci(b, S)}   difference {ci(lambda I: a(I) - b(I), S)}")
