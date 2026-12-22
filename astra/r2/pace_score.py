from pathlib import Path
import json
from pick import crews,load
from score import metric
out={}
for a in ['links','vanish']:
    R=load(a+'_pace');seeds=list(range(415301,415557))
    D={(r['crew'],r['factorPace'],r['driveHull'],r['seed']):int(r['result']=='blue') for r in R}
    assert len(D)==len(R)==len(seeds)*12
    out[a]={}
    for p in [8,9]:
        res={}
        for f in crews:
            counts=[sum(D[f,p,sel,s] for s in seeds) for sel in [False,True]]
            print(a,p,f,counts)
            res[f]={'wins':counts,'gain':metric([D[f,p,True,s]-D[f,p,False,s] for s in seeds],'to prize')}
        res['joint']=metric([sum(D[f,p,f!='shoal',s]-D[f,p,True,s] for f in crews)/3 for s in seeds],'specialist vs always prize')
        out[a][p]=res
Path('pace_results.json').write_text(json.dumps(out,indent=2))

