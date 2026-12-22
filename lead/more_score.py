import json,glob,numpy as np
F=['bastion','shoal','veil']; P=['rush','circle','slash','kite','kite49','attackcarrier','guardthing','guardshoot','flank']; D={}
for f in F:
    for p in P:
        for g in glob.glob(f'matrix_more/{f}_{p}_*.json'):
            for r in json.load(open(g))[p]['rows']: D[f,p,r[0]]=[r[1],90. if r[1] else r[5],r[2],r[3]]
A,B=range(25001,25065),range(26001,26129); S=lambda f,p,X,i=1: np.array([D[f,p,s][i] for s in X],float); rng=np.random.default_rng(1)
def ci(d): return d.mean(),*np.percentile([d[rng.integers(0,len(d),len(d))].mean() for _ in range(5000)],[2.5,97.5])
for i,n,u in ((1,'SECONDS KEPT FROM THEM',1),(0,'NEVER GOT IT, AND YOU LIVED (%)',100),(3,'YOU DIED (%)',100)):
    print('\n'+n); [print(p.ljust(15)+''.join(f'{u*S(f,p,A,i).mean():8.0f} /{u*S(f,p,B,i).mean():4.0f}' for f in F)+f'{u*np.mean([S(f,p,B,i).mean() for f in F]):9.0f}') for p in P]
    if i==3: continue
    pick={f:max(P,key=lambda p:S(f,p,A,i).mean()) for f in F}; fx=max(P,key=lambda p:sum(S(f,p,A,i).mean() for f in F)); best=max(P,key=lambda p:sum(S(f,p,B,i).mean() for f in F))
    print('picked',pick,'| one for all',fx,'| best with hindsight',best)
    for n2,q in (('vs one for all',fx),('vs hindsight',best)): print(n2,'%.1f [%.1f, %.1f]'%tuple(u*np.array(ci(np.mean([S(f,pick[f],B,i)-S(f,q,B,i) for f in F],0)))))
    d=[S(f,'guardshoot',B,i)-S(f,'attackcarrier',B,i) for f in F]; [print('fly to prize minus fly at ship',f,'%.1f [%.1f, %.1f]'%tuple(u*np.array(ci(x)))) for f,x in zip(F,d)]; print('swap','%.1f [%.1f, %.1f]'%tuple(u*np.array(ci((d[0]+d[2])/2-d[1]))))
