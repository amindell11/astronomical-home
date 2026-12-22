from summary import data,signed,brief
from pathlib import Path
import numpy as np,sys

def pair(x):
    return np.asarray(x).reshape(-1,2).mean(1)
def interval(x,seed=2571,n=10000,dec=2):
    a=np.asarray(x,float)
    a=a[np.isfinite(a)]
    if not len(a):return 'n/a'
    rng=np.random.default_rng(seed)
    y=a[rng.integers(0,len(a),(n,len(a)))].mean(axis=1)
    low,high=np.quantile(y,[.025,.975])
    return ('%.*f [%.*f, %.*f]'%(dec,a.mean(),dec,low,dec,high))
def describe(path):
    a=data(path)
    ref=a['keep'];e=pair(signed(ref))
    print(path, len(e),'map pairs')
    for key,r in a.items():
        assert np.all(r['sign'][::2]==1) and np.all(r['sign'][1::2]==-1)
        assert np.array_equal(r['seed'],ref['seed'])
        if r['died'].any():
            print(key,'survived',int(sum(r['died']==0)), 'of',len(r['died']), 'median time',np.median(r['t']), 'joint success',int(sum((r['died']==0)&(signed(r)>11.4*np.cos(np.pi/6)))))
            continue
        response=pair(signed(r))
        print(key,'north/south',round(r['y'][::2].mean(),2),round(r['y'][1::2].mean(),2),
              'response',interval(response),'keep less this',interval(e-response),
              'in requested 60deg arc',int((signed(r)>11.4*np.cos(np.pi/6)).sum()),
              'wrong',int((signed(r)<-11.4*np.cos(np.pi/6)).sum()),'time',round(r['toward'].mean(),2),
              'deaths',int((r['post']>0).sum()),'resets',int((r['resets']>0).sum()),
              'clears',int(r['clears'].sum()), 'turning',round(r['turned'].mean(),2),
              'rim hits',round(r['returned'].mean(),2), 'kills/min',round(r['kills'].sum()*60/r['t'].sum(),2))
    if 'name' in a:
        for key in 'a v kills damage heroBumps postBumps postBolts returned incoming deadSquads'.split():
            if key in ref: np.testing.assert_array_equal(ref[key],a['name'][key])
    for key in ['release','freeRelease','shoveA','shoveCoast','earlyA','earlyCoast','earlyY','ten','thirty','sixty','mean','restore']:
        print('keep',key,interval(pair(ref[key] if key=='mean' else signed(ref,key))))
    for key in ['postBumps','postBolts','pressure','out','first','aligned','turned','added','damage','startR','flip','heroBumps']:
        print('keep',key,'mean',round(ref[key].mean(),2),'nonzero',int((ref[key]>0).sum()),'quartiles',np.quantile(ref[key],[.25,.5,.75]).round(2))
    if 'cohort' in a:
        both=(ref['post']>0)&(a['cohort']['post']>0)
        print('common deaths',int(both.sum()),'mean difference',round((signed(ref)[both]-signed(a['cohort'])[both]).mean(),3))
        print('both post clear',int(sum((ref['clears']>0)&(a['cohort']['clears']>0))))
if __name__=='__main__':describe(sys.argv[1] if len(sys.argv)>1 else 'locked')

