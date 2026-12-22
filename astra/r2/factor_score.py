from factor import analyze,bits
from pick import crews,load
from score import metric
import json
from pathlib import Path
picks=json.loads(Path('factor_picks.json').read_text())
out={}
for arm in ['links','vanish']:
    table=arm+'_factor_held'
    choice=picks[arm+'_factor']['best']
    res=analyze(table)
    rows=load(table)
    seeds=list(range(415101,415229))
    D={(r['crew'],bits(r),r['seed']):int(r['result']=='blue') for r in rows}
    res['selection']=choice
    print('no hindsight:',choice)
    res['gain']=metric([sum(D[f,choice[f],s]-D[f,choice['fixed'],s] for f in crews)/3 for s in seeds],arm+' gain')
    for a,b in [('0001','0000'),('0011','0001'),('1111','0111')]:
        for c in crews:
            res[c+' '+a+'-'+b]=metric([D[c,a,s]-D[c,b,s] for s in seeds],c+' '+a+'-'+b)
    out[arm]=res
Path('factors.json').write_text(json.dumps(out,indent=2))

