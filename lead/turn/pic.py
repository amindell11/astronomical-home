import json,matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
D={(o['arm'],o['s']):o for o in json.load(open('pic_frames.json'))}
seeds=sorted({s for _,s in D}); INK='#191919'; SUB='#666666'; BLUE='#257de0'; T=10
def at(o): return next((f for f in o['frames'] if abs(f['t']-T)<.011),None)
ok=[s for s in seeds if all((f:=at(D[(a,s)])) and any(q[0]==0 for q in f['s']) and f['s'] and any(q[5]==4.5 for q in f['s']) for a in('ghost','mute'))]
fig,ax=plt.subplots(1,2,figsize=(11,6.6),sharey=True,facecolor='white')
for a,arm,title in zip(ax,('ghost','mute'),("Nobody noticed behind them","They've noticed the Veil behind them")):
    G=[];P=[]
    for s in ok:
        o=D[(arm,s)];k=o['side']
        for q in at(o)['s']:
            if q[1]==1: G.append((q[2]*k,q[3]))
            if q[0]==0: P.append((q[2]*k,q[3]))
    a.add_patch(plt.Circle((0,-4.5),4.5,color='#d9d9d9',zorder=1)); a.text(0,-4.5,'pylon',ha='center',va='center',color=SUB,fontsize=10,zorder=2)
    a.scatter(*zip(*G),s=46,color=BLUE,edgecolor='white',linewidth=1.2,zorder=3)
    a.scatter(*zip(*P),s=60,marker='^',color=INK,edgecolor='white',linewidth=1.2,zorder=4)
    n=sum(y<-4.5 for _,y in G); out=sum(D[(arm,s)]['out'] for s in seeds)
    a.set_title(title,loc='left',color=INK,fontsize=13,fontweight='bold',pad=26)
    a.text(0,1.02,f"{n} of {len(G)} guards are on the back side. You get out {out} times of {len(seeds)}.",transform=a.transAxes,color=SUB,fontsize=10)
    a.axhline(-4.5,color='#cfcfcf',lw=1,ls=(0,(4,4)),zorder=0)
    a.set_xlim(-15,15);a.set_ylim(-19,11);a.set_aspect('equal');a.set_xticks([]);a.set_yticks([])
    for v in a.spines.values(): v.set_visible(False)
    print(arm,len(ok),len(G),n,out,'outside',sum(not(-15<x<15 and -19<y<11) for x,y in G+P))
ax[0].text(-14.8,-3.9,'front',color=SUB,fontsize=9);ax[0].text(-14.8,-5.7,'back',color=SUB,fontsize=9)
h=[plt.Line2D([],[],marker='o',ls='',color=BLUE,ms=7,label='Bastion guard'),plt.Line2D([],[],marker='^',ls='',color=INK,ms=8,label='You')]
fig.legend(handles=h,loc='lower center',ncol=2,frameon=False,fontsize=10,labelcolor=SUB)
fig.text(.5,.055,f"{len(ok)} maps laid on top of each other, 10 s in. The Veil never fire in either picture. 720-health pylon, three times the game's.",ha='center',color=SUB,fontsize=9)
fig.subplots_adjust(left=.03,right=.97,top=.86,bottom=.1,wspace=.05)
fig.savefig('turn.png',dpi=130)
