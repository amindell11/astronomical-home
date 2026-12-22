import json,glob,random
random.seed(5)
def ci(d): q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{sum(d)/len(d):+.2f} [{q[100]:+.2f}, {q[3899]:+.2f}]"
for tag in ('rock','good'):
    D={}
    for f in glob.glob(f'clear3/{tag}_*.jsonl'):
        for l in open(f): r=json.loads(l); D[r['arm'],r['seed']]=r
    S=sorted({s for a,s in D if all((x,s) in D for x in ('fight','over','overwait'))}); print(tag,len(S),'maps')
    for a in ('fight','over','overwait'): v=[D[a,s] for s in S]; print('  ',a.ljust(9),'ok',sum(r['ok'] for r in v),'dead',sum(r['dead'] for r in v),'left',round(sum(r['left'] for r in v)/len(v),1),'war',sum(r['war'] for r in v),'died before go',sum(r['dead'] and r['go'] is None for r in v),'dmg',round(sum(r['taken'] for r in v)/len(v)))
    for b in ('fight','overwait'): print('   over -',b,ci([D['over',s]['ok']-D[b,s]['ok'] for s in S]))
