from field import load,ci,np

def report():
    d=load('opening')
    for k,r in d.items():
        print(k,'first ten open, post-move open, crew, heat, shove, motion, vacancy, falls',
              *[round(r[j].mean(),2)for j in ('aperture','afterOpen','afterCover','afterLit','shove','crewTravel','unplug','fallen')])
        if '_' in k:
            print('pass, no contact, past deck, touch, throw, died, mean damage',
                  *[int(sum(r[j]))for j in ('passed','clean','deck','pilot','toss','dead')],round(r['damage'].mean(),2))
    for x,y in [('pull','outside'),('pull','empty'),('pull','off'),('quiet','silentOutside')]:
        print(x,'minus',y,*[k+' '+ci(d[x][k]-d[y][k]) for k in ('afterOpen','afterCover','afterLit','crewTravel')])
    for base in ['both','solo','quick']:
        a=d[base+'_throw']
        for alt in ['fake','burn']:
            b=d[base+'_'+alt]
            print(base,alt,'open, pass, clean, deck, touch, hurt saved',ci(a['aperture']-b['aperture']),
                *[ci(100*(a[j]-b[j])) for j in ('passed','clean','deck','pilot')],ci(b['damage']-a['damage']))
            good=(a['passed']>0)&(b['passed']>0)
            print('among common arrivals',int(good.sum()),'saved at crossing',ci(b['hitCost'][good]-a['hitCost'][good]))
    for k in ['passed','clean','deck','pilot','aperture','damage']:
        for sham in ['fake','burn']:
            effect=lambda base:d[base+'_throw'][k]-d[base+'_'+sham][k]
            print('both less solo',sham,k,ci(effect('both')-effect('solo')))
if __name__=='__main__':report()

