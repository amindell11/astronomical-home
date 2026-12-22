from pathlib import Path
import csv,json
from collections import Counter
import numpy as np

def read(name):
    with Path(name+'.csv').open() as file:rows=list(csv.DictReader(file))
    assert rows and all(None not in r and None not in r.values() for r in rows)
    d={}
    for key in dict.fromkeys(r['variant']for r in rows):
        a=[r for r in rows if r['variant']==key]
        d[key]={k:np.array([r[k] if k in ('killer','initiator') else float(r[k]) if r[k] else np.nan for r in a])for k in rows[0] if k!='variant'}
    if Path(name+'.json').exists():
        m=json.loads(Path(name+'.json').read_text())
        for r in d.values():
            np.testing.assert_array_equal(r['seed'],np.arange(m['base'],m['base']+m['count']))
    return d

def ci(v):
    x=np.asarray(v,dtype=float)
    assert np.isfinite(x).all()
    boot=np.random.default_rng(702).integers(0,len(x),(10000,len(x)))
    a,b=np.quantile(x[boot].mean(axis=1),[.025,.975])
    return f'{x.mean():.1f} [{a:.1f}, {b:.1f}]'
def rate(r):
    return tuple(round(60*x.sum()/r['active'].sum(),1)for x in [r['hits']+r['guardHits'],r['hits'],r['guardHits'],r['guardKills']])
def n(r,k):return int(np.nansum(r[k]))
def mean(r,k):return round(np.nanmean(r[k]),2)
def med(x):return round(np.nanmedian(x),2) if np.isfinite(x).any() else None
def diff(r,k,j):
    x=r[k]-r[j]
    return (int(np.isfinite(x).sum()),med(x))
def cause(r,who):
    return '/'.join(str(n(r,who+k+'Dead'))for k in ('Gun','Rock','Wreck','Hull'))
def report(r):
    return [len(r['out']),n(r,'out'),n(r,'late'),n(r,'personal'),n(r,'pylon'),med(r['exit']),mean(r,'damage'),*rate(r),n(r,'war'),n(r,'warBefore'),*[cause(r,k)for k in ('p','b','e')]]
def timing(r):
    print('exposure, time left at fall, burn observed, lag to range, fire, damage, total since burn, hits after fall, no burn')
    print(med(r['behind']),diff(r,'exit','done'),med(r['firstBurn']),*[diff(r,k,'firstBurn')for k in ('firstRangeAfterBurn','firstRoundAfterBurn','firstHitAfterBurn','t')],
          int((r['firstVeilHit']>=r['done']).sum()),np.isnan(r['firstBurn']).sum())
    print('first sight, alert, first discharge aimed, shot registered, damage, retained combat',*[med(r[k])for k in ('firstActualSight','firstLoud','firstOwnShot','firstHeard','firstVeilHit','engaged')])
    print('shots, immediate, immediate pylon, heard, shots alerted',*[n(r,k)for k in ('shots','instant','sameTickHit','heard','shotAlert')])
def profile(profile):
    d=read('length_'+profile)
    for k,r in d.items():
        print(k,*report(r))
        if k.startswith('rear'):timing(r)
    for hp in (240,480,720):
        a,b=d['base_'+str(hp)],d['rear_'+str(hp)]
        print(profile,hp,'exit tax',ci((a['late']-b['late'])*100),'harm extra',ci(b['damage']-a['damage']),
              'harms front, other, assist',*[mean(b,k)for k in ('frontDamage','backDamage','external')],
              'B-only time behind',med(a['engaged']), 'rear time',med(b['engaged']),'source',Counter(b['killer']))
        assert np.all(b['late']==b['out']) and np.all(a['late']==a['out'])
    for layout in ['rear','base']:
        first=d[layout+'_240']
        for hp in (480,720):
            v=d[layout+'_'+str(hp)]
            for k in ['atRear','first240','firstShot']:np.testing.assert_array_equal(first[k],v[k])
    return d
def check_stop():
    d=read('primary')
    def no(k):
        return all(max(d[h+'_'+m]['out'][:k].sum()for m in ('burn','coast'))>=25 or k-d[h+'_mixed']['out'][:k].sum()>=15 for h in ('typical','best10'))
    size=len(d['typical_burn']['seed'])
    assert no(size)and not no(size-1)and size==26
    for k,r in d.items():
        print(k,*report(r))
        if k.endswith('burn'):timing(r)
def traces(hand):
    name='trace18' if hand=='typical' else 'trace4'
    d=read(name);raw=read('length_'+hand)
    packets=[json.loads(l)for l in Path(name+'.jsonl').read_text().splitlines()]
    for key,v in d.items():
        r=raw[key];np.testing.assert_array_equal(v['seed'],r['seed'])
        np.testing.assert_allclose(v['bAimedDamage']+v['bUnintendedDamage'],r['frontDamage'])
        assert n(v,'bDirected')+n(v,'bUnintended')+n(v,'vDirected')+n(v,'vUnintended')==n(r,'pGunHits')
        events=[(p['seed'],u)for p in packets if p['variant']==key for u in p['bullets']]
        final=[(s,q)for s,q in events if q['fatal']]
        assert len(final)==n(r,'pGunDead')
        cnt=lambda f:sum(f(q)for _,q in final)
        print(hand,key,'lethal B, aimed, rear, extra only, lethal V, aimed, B after Veil damage',
            cnt(lambda q:q['who']=='b'),cnt(lambda q:q['who']=='b' and q['aimID']==0),
            cnt(lambda q:q['who']=='b' and q['past']),cnt(lambda q:q['who']=='b' and q['extraOnly']),
            cnt(lambda q:q['who']=='v'),cnt(lambda q:q['who']=='v' and q['aimID']==0),
            sum(1 for s,q in final if q['who']=='b' and any(x==s and u['who']=='v' and u['impact']<q['impact']for x,u in events)))
        print('  B shots (player, other), hits (player, other), enabled by other only, Veil hits (direct, other)',
            *[n(v,k)for k in ['bFiredAtPilot','bFiredAtVeil','bDirected','bUnintended','bByVeil','vDirected','vUnintended']],
            'rear share',round(v['hasRear'].sum()/v['rearTime'].sum(),3))
    return d
if __name__=='__main__':
    check_stop()
    for hand in ('typical','best10'):
        profile(hand)
        traces(hand)
    for name in ['side','double','wait']:
        for k,r in read(name).items():print(name,k,*report(r))
