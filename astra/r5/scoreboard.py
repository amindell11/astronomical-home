from field import load,ci,np
from rear import compare,intervalFraction
from pathlib import Path

def row(k,v):
    n=len(v['seed'])
    def ratio(a,b,scale=1):
        d=v[b].sum()
        return round(float(scale*v[a].sum()/d),2) if d else None
    print(k,n,'out',int(v['ok'].sum()),'dead',int(v['died'].sum()),'H/min',ratio('hits','t',60),'K/min',ratio('kills','t',60),
        'rear hits',ratio('rearHits','hits',100),'rear fire',ratio('fireBack','fire',100),
        'front fire',ratio('fireFront','fire',100),'median range',round(np.nanmedian(v['range']),1) if v['fire'].sum() else None,
        'seconds',round(v['t'].mean(),1),'damage',round(v['taken'].mean(),1),
        'rear coverage',ratio('rv','ar',100),'with plans',ratio('rg','ar',100))

def main():
    a=load('follow')|load('equalRange')
    bins=[('Table',a),('4 degrees full',load('fullFour')),('18 degrees full',load('fullEighteen'))]
    for name,d in bins:
        print(name)
        for k in ('hunter','flank','mirror','back','front'):
            if k not in d:continue
            v=d[k]
            assert len(v['seed'])==32
            if d is not a:assert np.all(v['gunDamage']==24)
            row(k,v)
        for x,y in [('flank','mirror'),('back','front'),('flank','hunter')]:
            if x in d and y in d:
                print(x,'less',y,'points',ci(100*(d[x]['ok']-d[y]['ok'])),'difference in damage',ci(d[x]['taken']-d[y]['taken']))
    print('Original table, no rear point or with one on the stern or bow')
    b=load('shoulder')
    for k,v in b.items():row(k,v)
    for x,y in [('hunterRear','hunter'),('hunterRear','hunterBow'),('flankRear','flank'),('flankRear','flankBow')]:compare(a|b,x,y)
    for k,v in load('calibrated').items():
        if len(v['seed'])==32:row('Half damage 4 degrees '+k,v)
    if Path('rearRepeat.csv').exists():
        for k,v in load('rearRepeat').items():row(k,v)

def delay():
    import csv,collections
    records=list(csv.DictReader(open('promises.csv')))
    for k in dict.fromkeys(r['variant'] for r in records):
        z=[r for r in records if r['variant']==k and r['end']]
        med=lambda j:np.median([float(r[j])for r in z])
        n=lambda j:sum(int(r[j]) for r in z)
        print(k,'n',len(z),'time',med('duration'),'gap',med('gap'),'possible',n('possible'),'other possible',n('anyPossible'),
            'arrived',n('arrived'),'any arrival',n('anyArrival'),'late',n('later')-n('arrived'),collections.Counter(r['end']for r in z))
if __name__=='__main__':main();delay()

