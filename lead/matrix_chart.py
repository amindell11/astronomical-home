import json,glob,numpy as np, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from matplotlib.colors import LinearSegmentedColormap
plt.rcParams['font.family']=['Segoe UI','DejaVu Sans']
F=['bastion','shoal','veil']
R=[('flank','flank_behind','Hold 26 u, keep the rest off you'),('kite49','kite49','Back off to 49 u'),('kite','kite38','Back off to 38 u'),('rush','rush','Rush the weakest'),('slash','slash','Slash through and out'),('circle','circle','Circle one ship'),('attackcarrier',None,'Shoot whoever is doing the job'),('guardshoot',None,'Guard the prize, shoot the job-doer'),('guardthing',None,'Guard the prize, shoot the nearest')]
A=np.full((9,3),np.nan); B=A.copy()
for i,(p,q,_) in enumerate(R):
    for j,f in enumerate(F):
        if q: r=json.load(open(f'neon3/today-{f}_{q}_23101.json')); A[i,j]=100*np.mean([x[1]==1 for x in r])
        r=[x for g in glob.glob(f'matrix/{f}_{p}_22*.json') for x in json.load(open(g))[p]['rows']]; assert len(r)==128; B[i,j]=100*np.mean([x[1] for x in r])
cm=LinearSegmentedColormap.from_list('b',['#cce3fd','#84b9f3','#338ced','#1b64be','#0e3d7e'])
fig,ax=plt.subplots(1,2,figsize=(11.2,6.0),facecolor='#ffffff'); ink,sec='#191919','#666666'
for a,M,t,s in ((ax[0],A,'Today','You live and clear the squad. 48 fights each'),(ax[1],B,'Each with its own prize','You live and they don\'t get it. 128 fights each')):
    a.set_facecolor('#ffffff'); best=np.nanmax(M,axis=0)
    for i in range(9):
        for j in range(3):
            v=M[i,j]
            if np.isnan(v): continue
            a.add_patch(plt.Rectangle((j+.02,i+.03),.96,.94,color=cm(v/100),lw=0)); top=v>=best[j]-.01
            a.text(j+.5,i+.5,f'{v:.0f}%',ha='center',va='center',fontsize=13,color='#ffffff' if v>42 else ink,fontweight='bold' if top else 'normal')
            if top: a.add_patch(plt.Rectangle((j+.045,i+.065),.91,.87,fill=False,ec='#ffffff',lw=1.8))
    a.set_xlim(0,3); a.set_ylim(9,0); a.set_xticks([.5,1.5,2.5],['Bastion','Shoal','Veil'],fontsize=12,color=ink); a.xaxis.tick_top(); a.tick_params(length=0); a.spines[:].set_visible(False)
    a.set_title(t,loc='left',fontsize=14,fontweight='bold',color=ink,pad=44); a.text(0,1.085,s,transform=a.transAxes,fontsize=10.5,color=sec)
ax[0].text(1.5,7.5,'There is no prize\nto go for today',ha='center',va='center',fontsize=11,color=sec)
ax[0].set_yticks(np.arange(9)+.5,[r[2] for r in R],fontsize=11.5,color=ink); ax[1].set_yticks([])
fig.suptitle('Today, backing off or keeping your distance beats everyone. With prizes, nothing does.',x=.02,ha='left',fontsize=15.5,fontweight='bold',color=ink,y=.985)
fig.text(.02,.015,'White outline: best tactic against that faction. Simulated fights in Petri, not the game. The two halves measure winning differently.',fontsize=10,color=sec)
fig.subplots_adjust(left=.255,right=.985,top=.79,bottom=.06,wspace=.06); fig.savefig('matrix_chart.png',dpi=130); print(np.round(A),np.round(B),np.nanmean(A,1),B.mean(1))
