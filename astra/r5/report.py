from pathlib import Path
import json, numpy as np
from stats import data, ci

def read(name):
    d=data(name)
    m=json.loads(Path(name+'.json').read_text(encoding='utf8'))
    if 'plan' in m:
        assert list(d)==list(m['plan'])
    for values in d.values():
        np.testing.assert_array_equal(values['seed'],np.arange(m['base'],m['base']+m['count']))
    return d

def paired(a,b):
    np.testing.assert_array_equal(a['seed'],b['seed'])
    return ci((a['out']-b['out'])*100),ci(a['damage']-b['damage'])

def passage(name,d):
    print(name,'out, damage, seconds, two leave, hook, guard deaths')
    for k,r in d.items():
        assert not np.any(r['shots']) and not np.any(r['guardKills'])
        print(k,int(sum(r['out'])),round(r['damage'].mean(),2),round(np.minimum(r['seconds'],8).mean(),2),
              np.isfinite(r['depart']).sum(),int(sum(r['threw'])),int(sum(r['guardKills'])))
    if 'late_plug' in d:
        a=d['late_plug']
        for k,b in d.items():
            if k.startswith('late_') and b is not a:
                print('plug minus',k,*paired(a,b))

def shots(name,d):
    print(name,'out / damage / hits per minute / guard deaths, hits from south, median exit among successes')
    for k,r in d.items():
        assert not np.any(r['guardDeaths'])
        assert np.all(r['hits']<=r['fired'])
        assert np.all(r['out']<=r['complete'])
        print(k,int(sum(r['out'])),round(r['damage'].mean(),2),round(60*r['hits'].sum()/r['time'].sum(),1),
              int(sum(r['guardDeaths'])),int(sum(r['fromSouth'])),round(np.median(r['time'][r['out']>0]),2))
    for k,r in d.items():
        if k.startswith('late_') and k!='late_plug':
            print('plug minus',k,*paired(d['late_plug'],r))
    if 'late_hold' in d:print('standoff minus around',*paired(d['late_hold'],d['late_around']))

def repairs(name,d):
    print(name,'starts, departed, returned, stable center / physical / anywhere, lost again, median time away / late travel, far in first ten, late occupancy')
    for k,r in d.items():
        assert np.all(r['retaken']<=r['left'])
        assert np.all(r['stable']<=r['endSecond'])
        anywhere=np.maximum(r['stable'],r['anyStable'])
        physical=r['stable']*r['originalGap']
        everyone=np.ones(len(r['left']),dtype=bool)
        for actual in ([False,True] if r['threw'].sum() else [False]):
            mask=(r['threw']==1) if actual else everyone
            away=(r['left']==1)&mask
            back=(r['retaken']==1)&away
            print(k+(' connected' if actual else ''),mask.sum(),away.sum(),back.sum(),
                int(r['stable'][away].sum()),int(physical[away].sum()),int(anywhere[away].sum()),
                (r['releases'][back]>=2).sum(),round(np.median(r['delay'][back]),2) if back.any() else '—',
                round(np.median(r['path10'][away]),2),int((r['maxFar'][mask]>0).sum()),round(r['crewLate'][mask].mean(),2))

def audit():
    for k,r in read('causes').items():
        print('guard deaths',k,*[int(sum(r[j])) for j in ('total','shots','ram','rock','dead10')])
    launch=data('sightlines')['all']
    impact=data('atDeath')['all']
    for k,r in launch.items():np.testing.assert_array_equal(r,impact[k])
    np.testing.assert_array_equal(impact['fatal'],data('causes')['live']['shots'])
    for k in ('decisions','gunDecisions','fatal','correct','inSight','detected','physicallyPresent','chosenAtDeath','closeAtDeath','sShots','bShots'):
        print(k,int(impact[k].sum()))
    for k,v in read('shadowOnly').items():
        back=np.isfinite(v['duration'])
        print(k,'depart, return, duration, home at 60, requests on deck / all',
            np.isfinite(v['depart']).sum(),back.sum(),round(v['duration'][back].mean(),2) if back.any() else '—',
            round(v['at60'].mean(),2),round(v['homeMarks'].sum(),2),round(v['visiblePress'].sum(),2))
    key=json.loads(Path('watch-key.json').read_text())
    assert [i for i,v in enumerate(key,1) if v['mode']=='pull']==[2,3,4,7,9,12]

def main():
    audit()
    for k in ['heist','planDenied','twinPower','costRaid']:passage(k,read(k))
    gun=read('laser')|read('engines')
    shots('Full shooter power',gun)
    shots('Paid travel',read('costGun'))
    original=read('return40')|read('free40')
    changed=read('cost40')
    for k in ['pilot','flee']:np.testing.assert_array_equal(original[k]['threw'],changed[k]['threw'])
    repairs('Ordinary repairs',original)
    repairs('Paid travel',changed)
    for k in ('pilot','drift','shoal','oblique'):
        print(k,'change in original gap stable at 40',ci(100*(changed[k]['stable']-original[k]['stable'])))
    print('All table, trial count and seed checks passed.')
if __name__=='__main__':main()
