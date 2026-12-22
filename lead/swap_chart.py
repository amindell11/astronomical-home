import json,glob,numpy as np, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
plt.rcParams['font.family']=['Segoe UI','DejaVu Sans']; F=['bastion','shoal','veil']; rng=np.random.default_rng(3)
def ci(d): return 100*np.array([d.mean(),*np.percentile([d[rng.integers(0,len(d),len(d))].mean() for _ in range(6000)],[2.5,97.5])])
A={}
for arm in ('links','vanish'):
    R=[json.loads(l) for l in open(f'../astra/r2/{arm}_pace.jsonl') if l.strip()]; W={(r['crew'],r['factorPace'],r['driveHull'],r['seed']):float(r['result']=='blue') for r in R}; S=sorted({r['seed'] for r in R})
    for p in (8,9):
        D=[np.array([W[f,p,True,s]-W[f,p,False,s] for s in S]) for f in F]; A[arm,p]=[ci(d) for d in D]
        print(arm,p,[f'{f} {sum(W[f,p,False,s] for s in S):.0f}->{sum(W[f,p,True,s] for s in S):.0f} {ci(d).round(1)}' for f,d in zip(F,D)],'swap',ci((D[0]+D[2])/2-D[1]).round(1))
def L(f,p):
    d={r[0]:r[1] for g in glob.glob(f'matrix/{f}_{p}_22*.json') for r in json.load(open(g))[p]['rows']}; return np.array([d[k] for k in sorted(d)],float)
B=[ci(L(f,'guardshoot')-L(f,'attackcarrier')) for f in F]
ink,sec,grid='#191919','#666666','#e4e4e4'; c1,c2='#257de0','#e8743b'
fig,ax=plt.subplots(figsize=(10.4,4.7),facecolor='#ffffff'); ax.axvline(0,color='#9c9c9c',lw=1.2,zorder=1)
for i,f in enumerate(F):
    for d,off,c,m in ((A['links',8][i],-.17,c1,'o'),(B[i],.17,c2,'s')):
        ax.plot(d[1:],[i+off]*2,color=c,lw=2,zorder=2,solid_capstyle='round'); ax.plot(d[0],i+off,m,color=c,ms=10,mec='#ffffff',mew=2,zorder=3); ax.text(d[2]+1.2,i+off,f'{d[0]:+.0f}',va='center',fontsize=12,color=ink)
ax.set_yticks(range(3),['Bastion','Shoal','Veil'],fontsize=14,color=ink); ax.set_ylim(2.55,-.55); ax.set_xlim(-42,42); ax.xaxis.grid(True,color=grid,lw=.8); ax.set_axisbelow(True); ax.tick_params(length=0,colors=sec); ax.spines[:].set_visible(False)
ax.set_xticks([-40,-20,0,20,40],['-40','-20','0','+20','+40 points'],fontsize=10.5)
ax.text(-41.5,-.64,'◀  better to fly at the ship',fontsize=11.5,color=sec,va='bottom'); ax.text(41.5,-.64,'better to fly to the prize  ▶',fontsize=11.5,color=sec,ha='right',va='bottom')
ax.plot([],[],'o-',color=c1,ms=9,lw=2,label='Astra: same ships, same prize, 256 maps'); ax.plot([],[],'s-',color=c2,ms=9,lw=2,label='Lead: own ships, own prize, 128 maps')
ax.legend(loc='upper left',bbox_to_anchor=(-.01,-.09),ncol=2,frameon=False,fontsize=11,labelcolor=sec)
fig.suptitle('Against Shoal, chase the tug. Against Bastion and Veil, get to the thing.',x=.02,ha='left',fontsize=15,fontweight='bold',color=ink,y=.975)
fig.text(.02,.875,'Same target, same shooting. Only where you fly changes. Lines show the 95% range. Simulated, not the game.',fontsize=10.5,color=sec)
fig.subplots_adjust(left=.1,right=.98,top=.77,bottom=.17); fig.savefig('swap_chart.png',dpi=130)
