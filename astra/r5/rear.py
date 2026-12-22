from field import load,ci,np
from pathlib import Path

def summarized(a):
    print('mode   n   out   dead   damage  stops  kills  seconds    front   rear   range    launched rear   actual hit rear    overrun  on-way    enemy shots')
    for k,v in a.items():
        rate=lambda n,d:v[n].sum()/v[d].sum() if v[d].sum() else np.nan
        print(k,len(v['seed']),int(v['ok'].sum()),int(v['died'].sum()),*[round(v[j].mean(),2)for j in ('taken','got','kills','t')],
           round(rate('fireFront','fire'),3),round(rate('fireBack','fire'),3),np.nanmedian(v['range']).round(2) if np.isfinite(v['range']).any() else None,
           round(rate('armedBack','armed'),3),round(rate('rearHits','hits'),3),round(rate('rv','ar'),3),round(rate('rg','ar'),3),round(v['guns'].mean(),1))

def intervalFraction(a,b,n='rv',d='ar'):
    p=np.random.default_rng(11117).integers(0,len(a[n]),(10000,len(a[n])))
    def f(x):return x[n][p].sum(axis=1)/x[d][p].sum(axis=1)
    x=a[n].sum()/a[d].sum()-b[n].sum()/b[d].sum()
    return np.round(100*np.r_[x,np.nanquantile(f(a)-f(b),[.025,.975])],1)

def compare(a,x,y):
    np.testing.assert_array_equal(a[x]['seed'],a[y]['seed'])
    print(x,'less',y,'success points',ci(100*(a[x]['ok']-a[y]['ok'])),'damage',ci(a[x]['taken']-a[y]['taken']),
        'rear cover points',intervalFraction(a[x],a[y]),'including plans',intervalFraction(a[x],a[y],'rg','ar'))
def report():
    a=load('follow')|load('shoulder')
    if Path('isolate.csv').exists():a.update(load('isolate'))
    summarized(a)
    for i,j in [('flank','hunter'),('flank','mirror'),('hunterRear','hunter'),('hunterRear','hunterBow'),('flankRear','flank'),('flankRear','flankBow'),('move','hunter'),('trigger','hunter')]:
        if i in a:compare(a,i,j)
if __name__=='__main__':report()

