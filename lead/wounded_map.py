import json, numpy as np
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
A=[('none-shoal','Today'),('shield-shoal','Shield'),('bait-shoal','Bait'),('hide-shoal','Hide')]
fig,ax=plt.subplots(1,4,figsize=(16,4.6),facecolor='#0b0e14'); M=[]
for f,_ in A:
    P=np.array(json.load(open(f'out/w_{f}.json'))); H,_,_=np.histogram2d(P[:,1],P[:,0],bins=40,range=[[-1.6,2.4],[-2,2]]); M.append(H/len(P)*100)
    y,x=P[:,1],P[:,0]; print(f,'between %.0f%%'%(100*np.mean((abs(x)<.35)&(y>0)&(y<1))),'behind you %.0f%%'%(100*np.mean(y<0)),'beyond the wounded %.0f%%'%(100*np.mean(y>1)))
v=np.percentile(np.concatenate([m.ravel() for m in M]),99.8)
for a,m,(f,t) in zip(ax,M,A):
    a.imshow(m,origin='lower',extent=[-2,2,-1.6,2.4],cmap='inferno',vmin=0,vmax=v,interpolation='bilinear'); a.plot([0,0],[0,1],color='#7fd4ff',lw=1,ls=':'); a.plot(0,0,marker='^',color='#7fd4ff',ms=12); a.plot(0,1,marker='v',color='#ff5d5d',ms=12,mec='w'); a.set_xticks([]); a.set_yticks([]); a.set_title(t,color='#c9d3e0',fontsize=14)
    a.text(.14,-.1,'you',color='#7fd4ff',fontsize=12); a.text(.14,1.05,'the one you hurt',color='#ffb0b0',fontsize=11)
plt.tight_layout(); plt.savefig('../lead/wounded.png',dpi=80,facecolor='#0b0e14')
