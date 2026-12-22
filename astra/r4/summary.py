import csv,sys
from pathlib import Path
import numpy as np

def data(name):
    with open(name+'.csv') as f:
        records=list(csv.DictReader(f))
    groups={}
    for v in dict.fromkeys(r['variant'] for r in records):
        a=[r for r in records if r['variant']==v]
        groups[v]={k:np.array([float(r[k]) if r[k] else np.nan for r in a]) for k in a[0] if k!='variant'}
    return groups

def ci(x,prec=2):
    a=np.asarray(x,dtype=float)
    ix=np.random.default_rng(7949).integers(0,a.size,(10000,a.size))
    l,h=np.quantile(a[ix].mean(axis=1),[.025,.975])
    return ('%.*f [%.*f, %.*f]'%(prec,a.mean(),prec,l,prec,h))

def show(name,fields):
    a=data(name)
    print(name,' '.join(s[:7].rjust(7) for s in fields))
    for v,r in a.items():
        z={**r}
        if 'goal' in r:z.update(onTime=r['goal']>0,near=r['capEnd']<.05,hit=r['firstHit']>=0,push=r['ever']>0)
        print(v.ljust(14)+' '.join(f'{np.mean(z[k]):7.2f}' for k in fields))
if __name__=='__main__':
    show(sys.argv[1],sys.argv[2:] or 'before speed after guard crewGuard charge own escort landed pass damage hit kills'.split())

