# python score46.py e46_held_*.jsonl   Paired by map, 4000 resamples of maps.
import json,sys,glob,random
R=[json.loads(l) for g in sys.argv[1:] for f in glob.glob(g) for l in open(f)]
random.seed(1); crews=[c for c in ['plain','firm','wrong','twitchy'] if any(r['who']==c for r in R)]
def cell(c,k,f='same'): return {r['seed']-0:r for r in R if r['who']==c and r['k']==k and r['fourth']==f}
def med(a):
    a=sorted(x for x in a if x is not None); return a[len(a)//2] if a else float('nan')
def boot(d):
    n=len(d); m=sorted(sum(random.choice(d) for _ in range(n))/n for _ in range(4000)); return f"{sum(d)/n*100:+.0f} [{m[100]*100:+.0f}, {m[3899]*100:+.0f}]"
def diff(A,B,key): S=[s for s in A if s in B and key(A[s]) is not None and key(B[s]) is not None]; return boot([key(A[s])-key(B[s]) for s in S])
ok=lambda r:float(r['ok']); eyed=lambda r:r['eyed']
for c in crews:
    cells=[(f'pass {k}',cell(c,k)) for k in (1,2,3,4)]+[('4, far side',cell(c,4,'door'))]
    print(f"\n{c}")
    for n,A in cells:
        V=list(A.values()); N=len(V); print(f"  {n:12} out {sum(r['ok'] for r in V)} of {N} ({100*sum(r['ok'] for r in V)/N:.0f}%) | gun {sum(r['how']=='gun' for r in V)} rock/hull {sum(r['how']=='rock' for r in V)} out of time {sum((not r['ok']) and (not r['dead']) for r in V)} | lost {med([r['taken'] for r in V])}, {med([r['t'] for r in V])} s, first shot {med([r['shot'] for r in V])} s | watched while drifting {100*sum(r['eyed'] or 0 for r in V)/N:.0f}% (first 10 s {100*sum(r['eyed1'] or 0 for r in V)/N:.0f}%), noses {100*sum(r['nose'] for r in V)/N:.0f}% | expects {med([r['guess'] for r in V])}, missiles {med([r['used'] for r in V])}")
    P=dict(cells); print(f"  4 minus 1: {diff(P['pass 4'],P['pass 1'],ok)}   4 far side minus 4 same: {diff(P['4, far side'],P['pass 4'],ok)}   far side minus 1: {diff(P['4, far side'],P['pass 1'],ok)}"); print("  watched while drifting, minus pass 1:  "+"   ".join(f"{n} {diff(P[n],P['pass 1'],eyed)}" for n in ['pass 2','pass 3','pass 4','4, far side']))
if 'plain' in crews:
    for c in crews[1:]: print(f"\n{c} minus plain: pass 1 {diff(cell(c,1),cell('plain',1),ok)}, 2 {diff(cell(c,2),cell('plain',2),ok)}, 3 {diff(cell(c,3),cell('plain',3),ok)}, 4 {diff(cell(c,4),cell('plain',4),ok)}, far side {diff(cell(c,4,'door'),cell('plain',4,'door'),ok)}")
