from frozen import *
def check(path='read'):
    a=data(path)
    for real,random in [('live','rnd'),('late','rndLate'),('trip','rndTrip')]:
        x,y=a[real],a[random]
        print(real,random)
        assert np.array_equal(x['seed'],y['seed']) and np.array_equal(x['action'],y['action'])
        for k in ['firstAt','pilotY','markY','earlyY','earlyA']:
            print('prelaunch mismatch',k,np.sum(~np.isclose(x[k],y[k],equal_nan=True))) if not np.allclose(x[k],y[k],equal_nan=True) else None
        for group in [real,random]+(['lateReset'] if real=='late' else []):
            v=a[group]
            print(group,'launched',int(np.sum(v['launches']>0)), 'launch time',np.nanmedian(v['firstAt']),
                'y of pilot',np.nanmedian(v['pilotY']),'mark',np.nanmean(signed(v,'markY')).round(2),
                'opening',np.nanmean(signed(v,'exitY')).round(2),'deaths',int(v['died'].sum()),
                'kpm',round(60*v['kills'].sum()/v['t'].sum(),2),'post deaths',int((v['post']>0).sum()))
        for k in ('toHero','exposed','contactTime','near','fromHero','died','damage'):
            b=x[k][::2];c=x[k][1::2];d=y[k][::2];e=y[k][1::2]
            print(k, 'away',round(b.mean(),3),'near',round(c.mean(),3),'random A/N',round(d.mean(),3),round(e.mean(),3),
                'benefit',interval(d-b),'regret',interval(c-b),'interaction',interval((c-b)-(e-d)))
        if real=='late':
            r=a['lateReset']
            for k in ['toHero','exposed']:
                R=r[k][1::2]-r[k][::2]
                print('regret after reset',k, interval(R),'less',interval(x[k][1::2]-x[k][::2]-R))
if __name__=='__main__':check(*sys.argv[1:])

