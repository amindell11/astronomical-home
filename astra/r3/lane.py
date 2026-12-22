from frozen import *
import warnings
def contrast(a,b,key):
    x,y=a[key],b[key]
    return ((x[1::2]-x[::2])+(y[::2]-y[1::2]))*.5
def sides(a,b,key):
    return np.r_[a[key][1::2],b[key][::2]],np.r_[a[key][::2],b[key][1::2]]
def lane(path):
    a=data(path)
    keys='firstAt exitY dot pilotY near contactTime toHero fromHero exposed closeKills rock died post launches'.split()
    print('variant                 '+' '.join(k[:6].rjust(6) for k in keys)+'   kpm')
    with warnings.catch_warnings():
        warnings.simplefilter('ignore',category=RuntimeWarning)
        for v,r in a.items():
            for d in (1,-1):
                t=r['sign']==d
                print(f'{v:18} {d:+d}  '+' '.join(f'{np.nanmean(r[k][t]):6.2f}' for k in keys)+f' {r["kills"][t].sum()*60/r["t"][t].sum():5.2f}')
def report(path,A,B):
    r=data(path);a,b=r[A],r[B]
    print(path,A,B)
    assert np.array_equal(a['seed'],b['seed'])
    print('Conventional side and opposite side. Paired north vs south actions on each map.')
    for k in 'near contactTime toHero fromHero exposed rock closeKills damage kills died dot firstAt launches'.split():
        near,away=sides(a,b,k)
        print(k,round(np.nanmean(near),2),round(np.nanmean(away),2),interval(contrast(a,b,k)))
    print('first landing on time',np.sum(np.isclose(a['firstAt'],b['firstAt'])))
if __name__=='__main__':
    if len(sys.argv)==2: lane(sys.argv[1])
    else:report(*sys.argv[1:])

