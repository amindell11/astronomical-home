from field import load,ci,count,np

def paired(x,y,k):
    np.testing.assert_array_equal(x['seed'],y['seed'])
    return ci(x[k]-y[k])

def status():
    a=load('wreck')
    print('Durable hull    first and end counts in shade / pile / lost / neither order')
    for k,r in a.items():
        t=r['at'];ok=t>=0
        print(k,len(t),count(r['first']),count(r['end']),count(r['end90']),
          'claim median',np.round(np.median(t[ok]),2) if ok.any() else None,
          'first dead',r['killsAt'][ok].mean().round(2) if ok.any() else None,
          'all dead',r['dead'].mean().round(2),'changes',int(r['swaps'].sum()),int(r['swaps90'].sum()),
          'still',int(r['still'].sum()),int(r['still90'].sum()),
          'visits',round(r['visits'].mean(),2),'distance in final 10',np.median(r['lastTen']).round(2))
    print('Combat control',paired(a['both'],a['war'],'travel'))
    h=load('heavy');orig=load('rivals')
    for k,r in h.items():
        visible=(orig[k]['at']>=0)
        np.testing.assert_allclose(r['at'][visible],orig[k]['at'][visible],atol=.000001)
        print('same maps with 1M HP',k,count(r['end']),int(sum(r['swaps'])))
    tr=load('turn')
    for k,r in tr.items():
        print(k,*[int(sum(r[j]))for j in ('got35','alive35','got','shade35','win','hooked','tossed')])
    for k in ('both','shoal','bastion'):
        for i,j in [('hold','noHold'),('cast','noCast')]:
            print(k,i,paired(tr[k+'_'+i],tr[k+'_'+j],'got35'))
def escape():
    a=load('escape')
    for k,r in a.items():
        print(k,len(r['seed']),*[int(sum(r[j]))for j in ('success','untouched','sent','hooked','haul')],
          round(np.mean(r['took']),2),round(np.nanmedian(r['exitAt']),2))
    for team in ['both','bastion','shoal','neither']:
        x=a[team+'_throw'];y=a[team+'_fake'];b=a[team+'_burn']
        print(team,'damage saved vs fake',paired(y,x,'took'),'vs burn',paired(b,x,'took'),'success',paired(x,b,'success'))
        if team!='both':
            joint=a['both_fake']['took']-a['both_throw']['took']
            print('both less this crew',ci(joint-(y['took']-x['took'])),'carry',paired(a['both_tow'],a[team+'_tow'],'haul'))
if __name__=='__main__':status();escape()

