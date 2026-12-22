import csv
import numpy as np
from collections import Counter
def read(name):
    with open(name+'.csv') as src:
        rows=list(csv.DictReader(src))
    return {k:np.array([r[k] if k in ('variant','end')else float(r[k]) if r[k] else np.nan for r in rows])for k in rows[0]}
def part(d,m):return {k:v[m]for k,v in d.items()}
def med(r,k):return round(float(np.nanmedian(r[k])),3)
def total(r,k):return int(np.nansum(r[k]))
def report():
    a,b,c=map(read,['lateTrials','posts','shotWindows'])
    for arm in ['all','typical','best10']:
        get=lambda d: d if arm=='all' else part(d,np.char.startswith(d['variant'],arm))
        x,p,s=map(get,[a,b,c])
        print(arm,len(x['seed']),'runs',len(p['seed']),'posts',len(s['seed']),'shots')
        print('medians',*[f'{k}={med(x,k)}' for k in ['cross','destroy','remaining','raw','estimated','plan','chosen','firstRear']])
        print('trials reaching rear/first station, trials without plan/choice',total(x,'atRear'),total(x,'inTime'),np.isnan(x['plan']).sum(),np.isnan(x['chosen']).sum())
        print('decisions',*[f'{k}={total(x,k)}'for k in ['decisions','noLine','idle','pushRear','pushFront','front','self','blocked','through','occupied','atRim']])
        print('runs of rear plans',*[f'{k}={med(p,k)}'for k in ['held','bestTime','initial']],*[f'{k}={total(p,k)}'for k in ['short','reached','blocked','through','occupied']],Counter(p['end']))
        for key in [None,'first','last','room']:
            t=s if not key else part(s,s[key]==1)
            print(key,len(t['seed']),total(t,'room'),total(t,'proposed'),med(t,'range'),med(t,'flight'),
                *[f'{k} {med(t,k)}s {(t[k]>0).sum()} late'for k in ['fromCross','fromSample','fromPlan','fromChoice']])
if __name__=='__main__':report()
