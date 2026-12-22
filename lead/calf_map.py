import json, numpy as np
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
fig,ax=plt.subplots(1,2,figsize=(10,5.4),facecolor='#0b0e14'); M=[]
for f in ['out/map0.json','out/map1.json']:
    P=np.array(json.load(open(f))); P=P[(P[:,2]>8)]; x=P[:,0]/P[:,2]; y=P[:,1]/P[:,2]          # scaled so the wounded ship sits at (0,1)
    H,_,_=np.histogram2d(y,x,bins=36,range=[[-1,2.5],[-1.75,1.75]]); M.append(H/len(P)*100)
v=max(m.max() for m in M)
for a,m,t in zip(ax,M,['Without the term','With the term']):
    a.set_facecolor('#0b0e14'); a.imshow(m,origin='lower',extent=[-1.75,1.75,-1,2.5],cmap='inferno',vmin=0,vmax=v,interpolation='bilinear')
    a.plot([0,0],[0,1],color='#7fd4ff',lw=1,ls=':'); a.plot(0,0,marker='^',color='#7fd4ff',ms=13); a.plot(0,1,marker='v',color='#ff5d5d',ms=13,mec='w'); a.set_xticks([]); a.set_yticks([]); a.set_title(t,color='#c9d3e0',fontsize=13)
    a.text(.1,-.12,'you',color='#7fd4ff',fontsize=12); a.text(.1,1.05,'the one you hurt',color='#ffb0b0',fontsize=12)
plt.tight_layout(); plt.savefig('../lead/calf.png',dpi=80,facecolor='#0b0e14')
near=[float(sum(m[i,j] for i in range(36) for j in range(36) if abs(-1.75+3.5*(j+.5)/36)<.3 and 0<-1+3.5*(i+.5)/36<1.2)) for m in M]; print('share of mates in the corridor between you and the wounded:',near)
