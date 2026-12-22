import json,sys,math
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from matplotlib.patches import Polygon,Circle
plt.rcParams['font.family']='Segoe UI'
src,out=sys.argv[1:3]; T=[float(x) for x in sys.argv[3].split(',')]; cap=sys.argv[4].split('|')
D=json.load(open(src)); F=D['F']; COL={0:'#7fd4ff',1:'#7dffa8',3:'#ff9d5c',4:'#ff8fd0',2:'#9aa7b8'}
x0,x1,y0,y1=-165,55,-125,125; n=len(T); fig,ax=plt.subplots(2,(n+1)//2,figsize=(13.2,10.6),dpi=110); fig.patch.set_facecolor('#0b0e14')
for a,t,c in zip(ax.flat,T,cap):
    i=min(range(len(F)),key=lambda k:abs(F[k]['t']-t)); f=F[i]; a.set_facecolor('#0b0e14'); a.set_xlim(x0,x1); a.set_ylim(y0,y1); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
    for s in a.spines.values(): s.set_color('#2a3342')
    for k in D['rocks']: a.add_patch(Circle((k['x'],k['y']),k['r'],color='#222b3a',lw=0))
    for s in f['s']:
        if s[1] not in COL: continue
        tr=[q['s'][s[0]] if s[0]<len(q['s']) else None for q in F[max(0,i-40):i+1]]; 
        if s[5]: a.plot([q[2] for q in tr if q],[q[3] for q in tr if q],color=COL[s[1]],lw=1.1,alpha=.45)
    for q in f['ropes']: a.plot([q[0],q[2]],[q[1],q[3]],color='#ffd27f',lw=1.3)
    for q in f['shots']: a.plot([q[0],q[0]-q[2]*.04],[q[1],q[1]-q[3]*.04],color='#ffffff',lw=1.2)
    for s in f['s']:
        _,side,x,y,yaw,al,th=s
        if side not in COL: continue
        z=4.6 if side==0 else 3.9; fx,fy=-math.sin(yaw),math.cos(yaw); P=lambda u,v:(x+fx*u*z+fy*v*z,y+fy*u*z-fx*v*z)
        if not al: a.plot(x,y,'x',color=COL[side],ms=7,mew=2,alpha=.8); continue
        if side==2: a.add_patch(Polygon([P(.8,0),P(.2,.7),P(-.8,.5),P(-.8,-.5),P(.2,-.7)],color=COL[2])); 
        else: a.add_patch(Polygon([P(1.1,0),P(-.8,.75),P(-.4,0),P(-.8,-.75)],color=COL[side]))
        if s[0]==D['c']: a.add_patch(Circle((x,y),6.5,fill=False,ec='#ffd27f',lw=1.4))
    a.set_title(f'{t:.0f} s   {c}',color='#dfe5ee',fontsize=12.5,loc='left',pad=7)
for t,x,c in (('You',.02,COL[0]),('Dead hulls (yours is ringed)',.07,COL[2]),('Shoal',.25,COL[4]),('Veil',.31,COL[1]),('x  dead',.36,'#dfe5ee')): fig.text(x,.985,t,color=c,fontsize=12.5,va='top',weight='bold')
fig.subplots_adjust(.01,.01,.99,.925,.03,.1); fig.savefig(out,facecolor='#0b0e14')
