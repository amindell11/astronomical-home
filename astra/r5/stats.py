from pathlib import Path
import sys,numpy as np,csv
def data(name):
    with open(name+'.csv') as f:rr=list(csv.DictReader(f))
    grouped={}
    for k in dict.fromkeys(r.get('variant','all') for r in rr):
        a=[r for r in rr if r.get('variant','all')==k]
        grouped[k]={j:np.array([float(r[j]) if r[j] else np.nan for r in a]) for j in a[0] if j!='variant'}
    return grouped
def ci(x,n=10000):
    v=np.asarray(x,dtype=float)
    if not len(v):return 'empty'
    y=v[np.random.default_rng(31415).integers(0,len(v),(n,len(v)))].mean(axis=1)
    a,b=np.quantile(y,[.025,.975])
    return f'{v.mean():.2f} [{a:.2f},{b:.2f}]'
def split(x):
    return f'{np.nanmean(x[::2]):.2f}/{np.nanmean(x[1::2]):.2f}'
def show(name):
    a=data(name)
    print(name)
    for k,r in a.items():
        if 'reverse' in r:
            print(f'{k:14} reach {split(r["entered"])} work {split(r["worked"])} block {split(r["ahead"])} bounce {split(r["bounce"])} cover {split(r["guard"])} speed {split(r["speed"])} D {split(r["closest"])}')
        else:
            fields=['done','died','t','damage','stops','bumps','bounces','pointed','fire','finish','stay','alive']
            print(f'{k:14}',len(r['seed']),*[f'{j} {np.mean(r[j]):.2f}' for j in fields if j in r])
if __name__=='__main__':
    for name in sys.argv[1:]:show(name)

