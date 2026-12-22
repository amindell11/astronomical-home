import json, numpy as np, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
D=json.load(open('graft_trace.json')); F=D['F']; T=np.array([f['t'] for f in F]); w=D['ev'][0]
rope=[i for i,f in enumerate(F) if f['ropes'] and f['t']<=w]; i1=rope[max(0,len(rope)//2)]; i2=int(np.argmin(abs(T-(w+.1)))); i3=len(F)-1
fig,ax=plt.subplots(1,3,figsize=(13.2,5),facecolor='#0a101c')
for a,i,h,sub in zip(ax,[i1,i2,i3],['A ship ropes its dead wingmate','It drags it clear and welds it on','It comes back for you'],['You backed off, so nobody stops it.','Bigger hull, second gun, more speed.','The player who backed off dies here.']):
    f=F[i]; h0=f['ships'][0]; pts=[h0[:2]]+[s[:2] for s in f['ships'][1:] if s[3]]+f['dead']; near=[p for p in pts if np.hypot(p[0]-h0[0],p[1]-h0[1])<75]; c=np.mean([np.min(near,0),np.max(near,0)],0); R=max(26,np.max(np.ptp(np.array(near),axis=0))/2+9)
    a.set_facecolor('#111b2a'); a.set_xlim(c[0]-R,c[0]+R); a.set_ylim(c[1]-R,c[1]+R); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([]); [s.set_visible(False) for s in a.spines.values()]
    for x,y,r in D['rocks']:
        if abs(x-c[0])<R+r and abs(y-c[1])<R+r: a.add_patch(plt.Circle((x,y),r,color='#27354a'))
    k=R/26
    for j,s in enumerate(f['ships']):
        if not s[3] and not (j==0): continue
        tr=np.array([g['ships'][j][:2] for g in F[max(0,i-45):i+1]]); col='#79dcff' if j==0 else ('#ff6bcb' if s[4] else '#ffb454')
        a.plot(tr[:,0],tr[:,1],color=col,lw=1.6,alpha=.5); a.add_patch(plt.Circle(s[:2],1.0*k,color=col,zorder=4))
        if s[4]: a.add_patch(plt.Circle(s[:2],1.9*k,fill=False,ec=col,lw=2.2,zorder=4))
    for d in f['dead']: a.add_patch(plt.Circle(d,1.0*k,color='#c9a3ff',zorder=3))
    for r in f['ropes']: a.plot([r[0],r[2]],[r[1],r[3]],color='#7ee787',lw=2.2,zorder=3)
    a.set_title(h,color='#f2f6fc',fontsize=14,loc='left',pad=26,weight='bold'); a.text(0,1.025,sub+f"  {f['t']:.1f} s",transform=a.transAxes,color='#a9b8cc',fontsize=10.5)
fig.text(.012,.03,'Blue: you.  Orange: Shoal.  Purple: dead Shoal ship.  Green: tow rope.  Pink ring: welded ship.  Petri seed %d, one simulated fight.'%D['seed'],color='#a9b8cc',fontsize=10.5)
plt.subplots_adjust(left=.012,right=.988,top=.86,bottom=.08,wspace=.03); plt.savefig('graft_strip.png',dpi=110,facecolor=fig.get_facecolor())
