from pick import crews,load
from score import metric
from statistics import mean
import sys
import json
from pathlib import Path
tag=sys.argv[1] if len(sys.argv)>1 else 'swap'
R=load(tag);D={(r['crew'],r['seed'],r['reinforce'],r['driveHull']):r for r in R}
seeds=sorted(set(r['seed'] for r in R));assert len(seeds)==128
assert len(R)==len(D)==128*12
score=lambda r:90 if r['result'] in ['blue','timeout'] else min(r['t'],90)
blue=lambda r:int(r['result']=='blue')
out={}
for more in (False,True):
    sub=out['more' if more else 'single']={}
    for f in crews:
        entry=sub[f]={}
        for follow in [False,True]:
            A=[D[f,i,more,follow] for i in seeds]
            s=entry['prize' if follow else 'escort']={}
            for z in ['blue','death','timeout',f]:s[z]=sum(r['result']==z for r in A)
            s['seconds']=mean(map(score,A));s['minutes']=sum(r['t']for r in A)/60
            s['waves']=sum(r['arrivals'] for r in A)
            s['kpm']=sum(r['kills'] for r in A)/s['minutes']
            s['activeWins']=sum(r['result']=='blue' and not r['unopposed'] for r in A)
            print(more,f,follow,s['blue'],s['death'],s['timeout'],round(s['seconds'],2),round(s['kpm'],2))
    for k,func in [('denial',score),('recovered',blue)]:
        def effect(f,i):return func(D[f,i,more,True])-func(D[f,i,more,False])
        for f in crews:sub[f][k]=metric([effect(f,i)for i in seeds],f+' '+k)
        sub[k]=metric([(effect('bastion',s)+effect('veil',s))*.5-effect('shoal',s) for s in seeds],'B/V minus Shoal '+k)
Path(tag+'_scores.json').write_text(json.dumps(out,indent=2))
