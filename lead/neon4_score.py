import json,glob,numpy as np
L=lambda m,a,p:np.array([r for g in sorted(glob.glob(f'neon4/{m}_{a}_{p}_*.json')) for r in json.load(open(g))],dtype=object); P=['kite49','kite38','deny_tow','strip_flank','flank_behind','rush','circle','orbit14lag']; rng=np.random.default_rng(1)
print('clears / dies %'.ljust(16)+''.join(a.rjust(15) for a in ['race','race_weakgun','weld','combat']))
for p in P: print(p.ljust(16)+''.join(f"{100*np.mean(L('race',a,p)[:,1]==1):9.0f} /{100*np.mean(L('race',a,p)[:,1]==0):4.0f}" for a in ['race','race_weakgun','weld','combat']))
for p in ['kite49','kite38']:
    for q in ['race_weakgun','weld']:
        for v,n in ((0,'dies'),(1,'clears')):
            d=(L('race','race',p)[:,1]==v).astype(float)-(L('race',q,p)[:,1]==v).astype(float); b=[d[rng.integers(0,len(d),len(d))].mean()*100 for _ in range(5000)]; print(p,'race minus',q,n,round(100*d.mean(),1),np.percentile(b,[2.5,97.5]).round(1),'n',len(d))
for p in P: print(p,'got your wreck',round(100*np.mean(L('race','race',p)[:,6]==1)))
for p in ['kite49','kite38','circle','orbit14lag','flank_behind']:
    R=L('endless','weld',p); t=[r[5]-r[4] for r in R if r[5] is not None]; print('endless',p,'n',len(R),'three-hull by 90 s',round(100*np.mean([r[5] is not None and r[5]<=90 for r in R])),'by 180 s',round(100*np.mean([r[5] is not None for r in R])),'alive',round(100*np.mean(R[:,1]==1)),'first weld to third, median s',np.median(t).round(0) if t else None)
