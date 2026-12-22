from pick import crews,load
from score import metric
from pathlib import Path
from itertools import product
from collections import defaultdict
import json,sys
def bits(r):return ''.join(str(int(r[k])) for k in ('outerOnly','aimNear','retarget','driveHull'))
def analyze(file):
    rows=load(file);D={(r['crew'],bits(r),r['seed']):int(r['result']=='blue')for r in rows}
    seeds=sorted({r['seed'] for r in rows})
    policies=sorted({bits(r)for r in rows})
    assert len(D)==len(rows)==3*len(policies)*len(seeds)
    def score(f,k):return sum(D[f,k,s] for s in seeds)
    raw={k:[score(c,k) for c in crews] for k in policies}
    best={c:max(policies,key=lambda k:score(c,k)) for c in crews}
    best['fixed']=max(policies,key=lambda k:sum(raw[k]))
    print(file,'best',best)
    for k,a in sorted(raw.items(),key=lambda p:-sum(p[1])):print(k,a,sum(a))
    return {'matrix':raw,'best':best}
if __name__=='__main__':
    data={k:analyze(k) for k in sys.argv[1:]}
    frozen=sorted(set(['0000','1111']+[p for a in data.values() for p in a['best'].values()]))
    data['frozen']=frozen;print('held menu',frozen)
    Path('factor_picks.json').write_text(json.dumps(data,indent=2))

