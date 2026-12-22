from pathlib import Path
import numpy as np,csv,sys
from stats import ci
strings={'variant','first','last','end','end90','owner35','priorOwner','priorFirst','firstLook'}
def load(name):
    with open(name+'.csv')as f:rows=list(csv.DictReader(f))
    assert all(None not in r for r in rows)
    groups={}
    for key in dict.fromkeys(r['variant'] for r in rows):
        a=[r for r in rows if r['variant']==key]
        groups[key]={k:np.array([r[k] if k in strings else float(r[k]) if r[k] else np.nan for r in a]) for k in rows[0]}
    return groups
def count(a):
    return '/'.join(str(int(sum(a==tag))) for tag in ['shade','pile','lost','none'])
def show(name='rivals'):
    groups=load(name)
    print('arm, n, shade/pile/lost/unclaimed at first possession and at the end, time to claim, deaths by claim, total deaths B/S, hull life, swaps, seconds opposed, distance travelled')
    for k,r in groups.items():
        ok=r['at']>=0
        m=lambda k:round(r[k].mean(),2)
        at=np.median(r['at'][ok]).round(2) if ok.any() else None
        dead=np.mean(r['killsAt'][ok]).round(2) if ok.any() else None
        print(k,len(ok),count(r['first']),count(r['end']),at,dead,*[m(key)for key in ['bDead','sDead','t','swaps','overlap','travel']])
    b=groups['both']
    for k in ['bastion','shoal','neither','war','silent','contest','quietContest']:
        a=groups[k]
        np.testing.assert_array_equal(a['seed'],b['seed'])
        print('both minus',k,'first pile',ci(100*((b['first']=='pile').astype(float)-(a['first']=='pile'))),
          'alive at end',ci(100*((b['end']!='lost').astype(float)-(a['end']!='lost'))),
          'dead',ci(b['dead']-a['dead']),'travel',ci(b['travel']-a['travel']))
    print('average damage by B, S, sun',*[np.mean(b[k]).round(2) for k in ['harmB','harmS','sun']])
    print('last hit 2=B 4=S 5=rock 6=sun',np.bincount(b['deathCause'].astype(int)))
    print('who had lost a ship when it settled',np.bincount(b['killsAt'][b['at']>0].astype(int)))
if __name__=='__main__':show(*sys.argv[1:])

