import csv, json, sys
from pathlib import Path
from collections import Counter
import numpy as np

codes=('Gun','Rock','Wreck','Hull')
def read(name,complete=True):
    path=Path(name)
    with path.with_suffix('.csv').open() as src:
        raw=list(csv.DictReader(src))
    spec=json.loads(path.with_suffix('.json').read_text())
    groups={}
    for k in dict.fromkeys(r['variant'] for r in raw):
        rows=[r for r in raw if r['variant']==k]
        if complete:assert len(rows)==spec['count'],(name,k,len(rows),spec['count'])
        assert all(None not in r and None not in r.values() for r in rows)
        values={f:np.array([float(r[f]) if r[f] else np.nan for r in rows]) for f in rows[0] if f!='variant'}
        if 'base' in spec:
            np.testing.assert_array_equal(values['seed'],np.arange(spec['base'],spec['base']+len(rows)))
        groups[k]=values
    return groups

def ci(v):
    v=np.asarray(v)
    p=np.random.default_rng(6006).integers(0,len(v),(10000,len(v)))
    l,h=np.quantile(v[p].mean(axis=1),[.025,.975])
    return f'{v.mean():.2f} [{l:.2f}, {h:.2f}]'

def compare(a,b,metrics):
    np.testing.assert_array_equal(a['seed'],b['seed'])
    for k in metrics.split():
        scale=100 if k in ('hit','sv','svGun','bs','bv','late','out','gun') else 1
        print(' ',k,ci(scale*(a[k]-b[k])))

def tally(r,k):return int(np.sum(r[k]))
def death(r,side):
    sums=[tally(r,side+c+'Dead')for c in codes]
    if side+'Loss'in r:assert sum(sums)==tally(r,side+'Loss')
    return '/'.join(map(str,sums))
def mean(r,k):return round(float(r[k].mean()),2)
def median(v):
    u=v[np.isfinite(v)]
    return round(float(np.median(u)),2) if len(u) else '—'

def war(name):
    g=read(name)
    print(name,'any, SV, SV gun, Bastion vs Shoal, vs Veil, active after 90, first and span, B / S / V shots, losses per cause G R W H')
    for k,r in g.items():
        print(k,*[tally(r,j) for j in ['hit','sv','svGun','bs','bv','late']],median(r['first']),median(r['span'][r['hit']>0]),
            *[tally(r,q+'Shots') for q in 'bsv'],*[death(r,q)for q in 'bsv'],dict(Counter(int(v)for v in r['gunSource']if np.isfinite(v))))
    for other in ['empty','unwanted']:
        if other in g:
            print('wanted minus',other)
            compare(g['wanted'],g[other],'hit sv svGun')
    return g

def wall(name):
    g=read(name)
    print(name,'B dead G/R/W/H, S dead G/R/W/H, victims with known shooter, seen, chosen, deck ray, recognized risk, near at launch/impact, B/S shots')
    for k,r in g.items():
        print(k,death(r,'b'),death(r,'s'),*[tally(r,j)for j in ['recognizes','direct','focused','inRay','danger','near','atPostGun','bShots','sShots']])
        print(' avg lifetime, at post, living shade, shot screen, bare, near previous, any repeat',
            *[mean(r,j)for j in ['lifetime','post','added','screened','bare','repeat','killOnSameSpot']],
            'median first / wipe seconds',median(r['firstLoss']),median(r['bGone']),'wipes',sum(np.isfinite(r['bGone'])))
        print(' within 8',round(sum(r['post'])/sum(r['lifetime']),3),'blocked',round(sum(r['screened'])/sum(r['screened']+r['bare']),3))
        if 'short' in r and r['short'].sum():
            print(' decisions, reduced, improved',*[tally(r,j)for j in ['plans','short','withdraw']])
    if 'all' in g:
        for k in ['old','single','life','today']:
            if k in g:
                print(k,'minus all')
                compare(g[k],g['all'],'bLoss sLoss lifetime post added screened bare killOnSameSpot bShots')
    return g

def pilot(name):
    g=read(name)
    print('out, damage, hits/min, credited kills/min, pilot hits/deaths, guard hits/deaths (gun, rock, wreck, hull), hits by thrown wreck')
    for k,r in g.items():
        print(k,tally(r,'out'),mean(r,'damage'),*[round(60*r[q].sum()/r['time'].sum(),2)for q in ['hits','pilotKills']],
              *('/'.join(str(tally(r,side+q+'Hits'))for q in codes)+' | '+death(r,side)for side in 'pb'),tally(r,'thrownHits'))
    return g

if __name__=='__main__':
    for name in sys.argv[1:]:
        if 'sky' in name.lower():war(name)
        elif 'brick' in name.lower():pilot(name)
        else:wall(name)
