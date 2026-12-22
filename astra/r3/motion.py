from frozen import *
def show(path='sidestep'):
    a=data(path)
    fields=['toHero','fromHero','exposed','damage','kills','launches','contactTime','near']
    for key,v in a.items():
        print(key,' '.join('%s %.2f/%.2f'%(k,v[k][::2].mean(),v[k][1::2].mean()) for k in fields))
    x=a['hold'];y=a['choose'];z=a['chooseRnd']
    print('recover', interval((x['toHero']-y['toHero'])[1::2]),'vs random',interval((z['toHero']-y['toHero'])[1::2]))
    for v in ['free','always','move']:
        print('regret',v,interval(a[v]['toHero'][1::2]-a[v]['toHero'][::2]))
    for base,follow in [('free','avoid'),('always','move')]:
        for k in ['toHero','fromHero','exposed','damage','kills','near','launches']:
            real=a[base][k]-a[follow][k];sham=a[base+'Rnd'][k]-a[follow+'Rnd'][k]
            print(base,k,'read',interval(pair(real)),'random',interval(pair(sham)),'difference',interval(pair(real-sham)))
if __name__=='__main__':show(*sys.argv[1:])

