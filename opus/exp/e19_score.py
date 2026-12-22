"""Scores e19 rows. python e19_score.py"""
import json, glob, math, random, collections
R = random.Random(19); D = collections.defaultdict(dict)
for f in sorted(glob.glob('e19_rows_*.jsonl')):
    for l in open(f): r = json.loads(l); D[r['faction']][r['how'], r['seed']] = r
P = ['read', 'misread', 'shove', 'fake']; med = lambda a: sorted(a)[len(a)//2] if a else -1
def L(d, p, S): return math.log((1 + sum(d[p, s]['taken'] for s in S)) / (0.5 + sum(d[p, s]['kills'] for s in S)))
def ci(f, *SS): v = sorted(f(*[[R.choice(S) for _ in S] for S in SS]) for _ in range(4000)); return f'{f(*SS):+.2f} [{v[100]:+.2f}, {v[3899]:+.2f}]'
SS = {}
for fac, d in D.items():
    S = SS[fac] = [s for s in sorted({k[1] for k in d}) if all((p, s) in d for p in P)]
    print(f'\n{fac}, {len(S)} seeds, {S[0]}..{S[-1]}\n{"":9}damage/kill   hit back in first 3 s, per run   landing off, u   unfinished')
    for p in P: a = [d[p, s] for s in S]; print(f"{p:9}{math.exp(L(d,p,S)):7.0f}          {sum(r['early'] for r in a)/len(S):7.0f}                     {med([e for r in a for e in r['errs']]):5}            {sum(not r['done'] for r in a)}")
    for a, b in [('shove', 'fake'), ('read', 'misread'), ('shove', 'read')]: print(f'  {a} over {b}: {ci(lambda I: L(d, b, I) - L(d, a, I), S)}')
if len(SS) == 2: v, b = D['veil'], D['bastion']; print('\nTHE SWAP, (shove over read) in Veil minus in Bastion:', ci(lambda I, J: (L(v,'read',I) - L(v,'shove',I)) - (L(b,'read',J) - L(b,'shove',J)), SS['veil'], SS['bastion']))
