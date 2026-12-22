import json,glob,random
random.seed(6); D={}
for f in glob.glob('out/w_*.jsonl'):
    for l in open(f): r=json.loads(l); D[r['hands'],r['r'],r['g'],r['seed']]=r
S=sorted({k[3] for k in D}); print(len(S),'maps')
def ci(d): q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
for h in ('typical','best10'):
    for r in ('straight','around'):
        for g in ('old','new','wrong'): v=[D[h,r,g,s] for s in S]; print(h.ljust(8),r.ljust(9),g.ljust(6),'out',sum(x['out'] for x in v),'dead',sum(x['dead'] for x in v),'dmg %.0f'%(sum(x['damage'] for x in v)/len(v)),'guards lost %.1f'%(sum(x['bLoss'] for x in v)/len(v)))
        print('    new - old',ci([D[h,r,'new',s]['out']-D[h,r,'old',s]['out'] for s in S]),'damage',round(sum(D[h,r,'new',s]['damage']-D[h,r,'old',s]['damage'] for s in S)/len(S)))
