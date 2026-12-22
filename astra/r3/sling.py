from frozen import *
def report():
    a=data('sling')
    for name,r in a.items():
        s=r['sign']; y=(r['y3']-r['startY'])*s
        print(name,'with spin, reverse',int(np.sum(r['atV'][::2]>0)),int(np.sum(r['atV'][1::2]<0)),
              'toward',int(np.sum(y>2.4)),'against',int(np.sum(y< -2.4)),
              'touch',int(np.sum(r['rim']>0)),'mean',interval(pair(y)),'mark',interval(pair(s*r['sixty'])))
    x=a['spin'];g=a['ghost'];f=a['fixed']
    for key in ['atV','atA','entry','startX','startY','time']:
        np.testing.assert_array_equal(x[key],g[key])
    for v in [g,f]:
        print('extra throw',interval(pair(signed(x,'y3')-signed(v,'y3'))))
if __name__=='__main__':report()

