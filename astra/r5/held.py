from stats import data,ci
import numpy as np

def summarize():
    a=data('direct')
    print('SINGLE HATCH. Reverse gain is paired by map. First pass is 1.5 s after the unopposed center crossing.')
    for k,r in a.items():
        assert np.all(r['seed'][::2]==r['seed'][1::2])
        assert np.all(r['reverse'][::2]==0) and np.all(r['reverse'][1::2]==1)
        print(k)
        def measure(a):
            b,c=a[::2]*1.,a[1::2]*1.
            return (int(b.sum()),int(c.sum()),ci(100*(c-b)))
        speed={'slow':12,'fast':24}.get(k,20)
        print('launch',np.nanmedian(r['idealSpeed'][::2]),np.nanmedian(r['idealSpeed'][1::2]))
        print('touch',measure(r['closest']<=1.2),'reach',measure(r['entered']),'stay',measure(r['worked']))
        print('first',measure((r['reach']>=0)&(r['reach']<=87/speed+1.5)),'bounce',measure(r['bounce']),'bump',measure(r['ahead']))
    for field in ['worked','closest','entered','bounce']:
        def directed(k):
            u=a[k][field]
            if field=='closest':u=(u<=1.2)*1.
            return u[1::2]-u[::2]
        print(field,'versus original',ci(100*(directed('lens')-directed('old'))),
              'versus velocity',ci(100*(directed('lens')-directed('blind'))))
    for name in ['circuit','ferry']:
        print(name)
        for k,r in data(name).items():
            print(k,'n',len(r['seed']),*[f'{j}={r[j].mean():.3f}' for j in 'done died t bumps bounces fire damage finish stay alive'.split() if j in r])
    p=data('circuit')
    for x,y in [('burn','away'),('oldBurn','oldAway'),('blind','blindAway'),('quiet','quietAway')]:
        print(x,y,'success gap',ci(100*(p[y]['done']-p[x]['done'])),'damage saving',ci(p[x]['damage']-p[y]['damage']))
    q=data('ferry')
    for a,b in [('new','old'),('new','noPush')]:
        print(a,b,'settled',ci(100*(q[a]['finish']-q[b]['finish'])))
if __name__=='__main__':summarize()

