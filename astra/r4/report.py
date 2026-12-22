"""Map-paired summaries. Run beside the manifests and CSV files."""
from summary import data,ci,np

def paired(a,b,key):
    assert np.array_equal(a['seed'],b['seed'])
    return ci(a[key]-b[key])

def main():
    a=data('winch')
    print('Trawl    hooks, throws, settled, still, both alive, arrivals, seconds')
    for v,r in a.items():
        x=r['rest'][r['finish']>0]
        print(v,*[int(r[k].sum()) for k in ('hooked','fired','finish','stay','alive','arrivals')],round(np.median(x),2) if x.size else None)
    for k in ['time','guard','center','far']:
        x=a[k];y=a[k+'No']
        for j in ['rx','ry','rv','release']:
            np.testing.assert_allclose(x[j],y[j],atol=1e-6,rtol=0)
        print(k,'gain in percentage points',ci((x['finish']-y['finish'])*100,1))
    for file in ['held','furnace','crossing30','current30','hard']:
        print(file,'settled, still, alive, arrivals')
        for k,r in data(file).items():print(k,*[int(r[j].sum())for j in ('finish','stay','alive','arrivals')])
    print('Aiming    sunlight before/during/after, screen and decoy, shots, diagnoses, rescues')
    for k,r in (data('sight')|data('nowSight')).items():
        print(k,*[round(r[j].mean(),3) for j in ('prior_shade','during_shade','post_shade','during_direct','during_falseSide','incoming')],int((r['capTime']>=0).sum()),int(sum(r['rescued'])))
    print('Gaps    shade before, immediate, 4 s, 15 s, final wreck and mates')
    for k,r in data('cover').items():print(k,*[round(r[j].mean(),3) for j in ('before_local','first_local','four_local','late_local','late_shell','late_others')])
    print('Passes    line position, three lines held in order')
    for k,r in data('passes').items():print(k,*[round(np.median(r[j]),2) for j in ('aY','bY','cY','dY')],int(sum(r['three'])))
    print('Rock fields    available, settled, nearest, shield-assisted, alive')
    for k,r in data('wilderness').items():
        print(k,*[int(sum(r[j])) for j in ('possible','stable','same')],int(sum((r['solar']>=.1)&(r['shield']<.1)&(r['alive']>0))),int(r['alive'].sum()))
    a=data('stone')
    def both(k,j):
        return (a['left'+k][j]+a['right'+k][j])*.5
    for k in ['', 'Still','Blind','Park','ParkBlind','Lost','LostBlind']:
        print('Stone',k,'stone after 7 s',ci(both(k,'mid_x')),'crew center',ci(both(k,'mid_mean')),'captain 13 s',ci(both(k,'late_cap')))
    print('Park, mean against blind',ci(both('Park','mid_mean')-both('ParkBlind','mid_mean')))
    print('Disabled, mean against blind',ci(both('Lost','late_cap')-both('LostBlind','late_cap')))
    print('Shot, displacement against blind',ci(both('','mid_x')-both('Blind','mid_x')))
    print('Long fights    kills/min, pairs, first captain lost and sheltered')
    for k,r in (data('relief')|data('nowRelief')).items():
        print(k,round(60*r['killsIn'].sum()/np.clip(r['time'],0,90).sum(),2),int(r['arrivals'].sum()),int(np.nansum(r['capLost'])),int(r['rescued'].sum()))
    a=data('casualty')
    for k,r in a.items():
        print('After handoff',k,'settled, lost, both, still',*[int(sum(v)) for v in [r['finish'],r['lost'],r['finish']*r['lost'],r['stay']]])
        print('last damage codes',np.bincount(np.nan_to_num(r['deathBy']).astype(int)))
        print('after docking, damage totals from pilot, guards, light, collisions',*[round(r[j].sum(),1) for j in ['lateBlue','lateGuard','lateSun','lateBodies']])
    for k,r in data('whyLoss').items():
        x=a['cease']
        print(k,'lost',int(sum(r['lost'])),'prevented',ci(x['lost']-r['lost']))
    f=data('furnace')['hand']
    for k,v in f.items():np.testing.assert_allclose(v,a['fight'][k],rtol=0,atol=1e-6,equal_nan=True)

if __name__=='__main__':main()

