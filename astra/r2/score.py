"""Resample maps, keeping all matchups of each map together."""
from collections import Counter
from pathlib import Path
from statistics import mean
import random,math,json,sys
from pick import load,crews
def metric(D,label):
    m=mean(D);r=random.Random(142669)
    boot=sorted(sum(r.choices(D,k=len(D)))/len(D) for _ in range(10000))
    signs=Counter(1 if d>0 else -1 if d<0 else 0 for d in D)
    print(label,'estimate and interval',*(round(y,4) for y in (m,boot[249],boot[9749])),'better/worse',signs[1],signs[-1])
    return [m,boot[249],boot[9749],signs[1],signs[-1]]
if __name__=='__main__':
    inputs=sys.argv[1:] or ['validate','challengers']
    rows=[r for f in inputs for r in load(f)]
    data={(r['crew'],r['bot'],r['seed']):r for r in rows}
    seeds=sorted({r['seed'] for r in rows})
    players=list(dict.fromkeys(r['bot'] for r in rows))
    assert len(data)==len(rows)==len(seeds)*len(players)*3
    plan=json.loads(Path('picks.json').read_text())
    def success(c,p,i):return int(data[c,p,i]['result']=='blue')
    fixed=plan['fixed']
    report={'inputs':inputs,'players':players,'n':len(seeds),'matrix':{}}
    print(len(seeds),'starts per cell. Recovered/crew delivered/pilot died/unresolved')
    for p in players:
        a=[]
        for c in crews:
            y=Counter(data[c,p,i]['result'] for i in seeds)
            a.append([y['blue'],y[c],y['death'],y['timeout']])
        report['matrix'][p]=a
        print(p,*('/'.join(str(x) for x in entry) for entry in a),sum(q[0] for q in a))
    print('held-out fixed comparator',fixed,'vs choices on discovery maps')
    diffs={}
    for c in crews:
        d=[success(c,plan[c],i)-success(c,fixed,i) for i in seeds]
        diffs[c]=metric(d,c)
    diffs['all']=metric([sum(success(c,plan[c],i)-success(c,fixed,i) for c in crews)/3 for i in seeds],'joint')
    report['diffs']=diffs
    sortedPlayers=sorted(players,key=lambda p:-sum(a[0] for a in report['matrix'][p]))
    print('post-hoc strongest constant',sortedPlayers[0])
    for c in crews:
        p=sorted(players,key=lambda p:-sum(success(c,p,i) for i in seeds))
        print(c,'ranking',[(j,sum(success(c,j,i) for i in seeds)) for j in p[:4]])
        metric([success(c,p[0],i)-success(c,p[1],i) for i in seeds],p[0]+' vs '+p[1])
    print('Veil fights with a contact',sum(r['metrics']['veil']['contacts']>0 for r in rows),'of',len(rows)//3)
    Path('_'.join(inputs)+'_score.json').write_text(json.dumps(report,indent=2))

