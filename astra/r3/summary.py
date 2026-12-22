import csv,sys
import numpy as np
def data(path):
    with open(path+'.csv', encoding='utf-8') as f:
        rows=list(csv.DictReader(f))
    out={}
    for v in dict.fromkeys(r['variant'] for r in rows):
        block=[r for r in rows if r['variant']==v]
        out[v]={k:np.array([float(r[k]) if r[k] else np.nan for r in block]) for k in block[0] if k!='variant'}
    return out
def signed(r,key='y'):
    return r[key]*r['sign']
def brief(path):
    print(path,'       impact   coast   early   final   gt6    lost   1min    time   hit  saved  KPM  cohorts clears  out')
    for v,r in data(path).items():
        a=signed(r)
        stats=[signed(r,'heroBump'),signed(r,'earlyCoast'),signed(r,'earlyY'),a,a>6,a<-6,r['mean'],r['toward']-r['away'],r['returned'],r['deflect'],r['kills']*60/r['t'],r['post']>0,r['clears']>0,r['out']]
        print(f'{v:13} '+' '.join(f'{np.nanmean(x):6.2f}' for x in stats))
if __name__=='__main__':
    for name in sys.argv[1:]: brief(name)

