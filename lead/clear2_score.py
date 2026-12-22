import json,glob,random,sys
random.seed(2); D={}
for f in glob.glob(f'clear2/{sys.argv[1]}_*.jsonl'):
    for l in open(f): r=json.loads(l); D[r['hands'],r['arm'],r['seed']]=r
S=sorted({k[2] for k in D if ('typical','overwait',k[2]) in D}); print(len(S),'maps')
def ci(d): q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{sum(d)/len(d):+.2f} [{q[100]:+.2f}, {q[3899]:+.2f}]"
for h in ('best10','typical'):
    for a in ('fight','over','overwait'):
        v=[D[h,a,s] for s in S]; T=sum(r['t'] for r in v)/60; print(h.ljust(8),a.ljust(6),'cleared and alive',sum(r['ok'] for r in v),'dead',sum(r['dead'] for r in v),'enemies left at the end',round(sum(r['left'] for r in v)/len(v),1),'left when it starts shooting',round(sum(r['leftAtGo'] for r in v)/len(v),1),'damage',round(sum(r['taken'] for r in v)/len(v)),'s',round(60*T/len(v)),'hits/min',round(sum(r['hits'] for r in v)/T))
    for a,b in (('over','fight'),('over','overwait')): print('   ',a,'-',b,'cleared',ci([D[h,a,s]['ok']-D[h,b,s]['ok'] for s in S]),'enemies left',ci([D[h,a,s]['left']-D[h,b,s]['left'] for s in S]))
