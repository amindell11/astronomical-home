import json, numpy as np, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
K=['trailer','shoulder','pacer']; D={k:json.load(open(f'out/chase_{k}.json')) for k in K}; R=[r for k in K for r in D[k]['rows']]
y=np.array([K.index(r['arg']) for r in R]); st=np.array([r['style'] for r in R]); sd=np.array([r['seed'] for r in R])
def fit(X,y,Z): m,s=X.mean(0),X.std(0)+.02; X=(X-m)/s; Z=(Z-m)/s; Y=np.eye(3)[y]-1/3; return (Z@np.linalg.solve(X.T@X+.3*len(X)*np.eye(X.shape[1]),X.T@Y)).argmax(1)
def score(X,y,groups): p=np.zeros(len(y),int); [p.__setitem__(groups==g, fit(X[groups!=g],y[groups!=g],X[groups==g])) for g in set(groups)]; return 100*(p==y).mean()
for f,n in [('own',"one ship's own track, nothing about the player"),('rel',"where it sits relative to the player's nose")]:
    X=np.sqrt(np.array([r[f] for r in R])); r=np.random.default_rng(1); print(f'{n}: unseen maps {score(X,y,sd%6):.0f}%  unseen way of running {score(X,y,st):.0f}%  guessing {np.mean([score(X,r.permutation(y),sd%6) for _ in range(10)]):.0f}%  n={len(y)}')
fig,ax=plt.subplots(2,3,figsize=(14,9.4),facecolor='#0b0e14')
for c,k in enumerate(K):
    for r,i in enumerate([1,2]):
        a=ax[r][c]; S=D[k]['show'][i]; a.set_facecolor('#0b0e14'); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([]); H=np.array(S['hero'])[:32]
        for s in a.spines.values(): s.set_color('#223')
        for o in S['rocks']: a.add_patch(plt.Circle((o['x'],o['y']),o['r'],color='#222a38'))
        a.plot(H[:,0],H[:,1],color='#7fd4ff',lw=3)
        for P in S['ships']: P=np.array(P)[:32]; a.plot(P[:,0],P[:,1],color='#ffb454',lw=1.6); a.plot(*P[-1],'o',color='#ffb454',ms=7)
        a.plot(*H[-1],'o',color='#7fd4ff',ms=10); m=(H.max(0)+H.min(0))/2; h=max((H.max(0)-H.min(0)).max()/2+18,45); a.set_xlim(m[0]-h,m[0]+h); a.set_ylim(m[1]-h,m[1]+h)
        a.set_title(['Shoal: the trailer','Bastion: the shoulder','Veil: the pacer'][c]+['  (you weave)','  (you stop and go)'][r],color='#c9d3e0',fontsize=13)
plt.tight_layout(); plt.savefig('../lead/chase.png',dpi=72,facecolor='#0b0e14')
