from frozen import *
a=data('berth')
for name,r in a.items():
    print(name)
    for k in ['carried','damageToIt','launches','toCargo','pairHit','kills','damage','died','survived']:
        x=r[k][::2];y=r[k][1::2]
        print(k,round(x.mean(),2),round(y.mean(),2),interval(y-x))
    print('still within 5',*(int((r['carried'][s::2]<5).sum()) for s in [0,1]))
    print('shifted >20',*(int((r['carried'][s::2]>20).sum()) for s in [0,1]))
    print('rate',60*r['kills'].sum()/r['t'].sum())
for key in ['carried','toCargo','damageToIt']:
    x=a['gold'][key]-a['random'][key]
    print('less random',key,interval(x[1::2]-x[::2]))

