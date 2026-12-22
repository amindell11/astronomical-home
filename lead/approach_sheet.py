import json, math, sys
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon
D=json.load(open('approach/frames.json'))
R={(d['faction'],d['arm']):d for d in D}
BG='#0b0e14'; FOE={'shoal':'#ff9f43','bastion':'#e8d27a','veil':'#b48cff'}; ME='#7fd4ff'
fig,ax=plt.subplots(3,4,figsize=(16,12.6),facecolor=BG)
def tri(a,x,y,yaw,c,s=2.3,z=5):
    # petri yaw: heading vector is (-sin, cos)
    fx,fy=-math.sin(yaw),math.cos(yaw); rx,ry=fy,-fx
    a.add_patch(Polygon([(x+fx*s*1.5,y+fy*s*1.5),(x-fx*s+rx*s*.9,y-fy*s+ry*s*.9),(x-fx*s*.5,y-fy*s*.5),(x-fx*s-rx*s*.9,y-fy*s-ry*s*.9)],color=c,zorder=z,lw=0))
def near(d,t): return min(d['frames'],key=lambda f:abs(f['t']-t))
def panel(a,d,t,title,c):
    f=near(d,t); C=d['site']
    a.set_facecolor(BG); a.set_xlim(C['x']-42,C['x']+62); a.set_ylim(C['y']-36,C['y']+62); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
    for sp in a.spines.values(): sp.set_color('#2a3140')
    for x,y,r in d['rocks']: a.add_patch(Circle((x,y),r,color='#2b3242',zorder=1))
    fs=[g for g in d['frames'] if t-3<=g['t']<=t]
    n=len(f['foes'])
    for i in range(n):
        a.plot([g['foes'][i][0] for g in fs if len(g['foes'])==n],[g['foes'][i][1] for g in fs if len(g['foes'])==n],color=c,lw=1.1,alpha=.45,zorder=3)
    a.plot([g['hero'][0] for g in fs],[g['hero'][1] for g in fs],color=ME,lw=1.4,alpha=.6,zorder=3)
    for x,y,yaw,rank in f['foes']:
        tri(a,x,y,yaw,c,2.9 if rank=='rival' else 2.2)
        fx,fy=-math.sin(yaw),math.cos(yaw); a.plot([x+fx*4,x+fx*11],[y+fy*4,y+fy*11],color=c,lw=.9,alpha=.7,zorder=2)
    tri(a,*f['hero'],ME,2.5,6)
    for x,y,vx,vy in f['shots']:
        m=math.hypot(vx,vy) or 1; a.plot([x,x-vx/m*4],[y,y-vy/m*4],color='#ff5d5d',lw=1.8,zorder=4)
    a.text(.03,.965,title,transform=a.transAxes,color='#e6e9ef',fontsize=12.5,va='top',weight='bold')
    a.text(.03,.035,f"{t:.1f} s   you are {f['d']:.0f} u from their work",transform=a.transAxes,color='#9aa4b5',fontsize=10.5)
for r,fa in enumerate(['shoal','bastion','veil']):
    m,o=R[(fa,'mind')],R[(fa,'today')]; c=FOE[fa]
    tm=max(3.0,(m['mind'] or 3)+1.2); ts=(m['shot'] or 10)+.25
    panel(ax[r][0],m,0.6,'Working',c); panel(ax[r][1],m,tm,'They mind',c); panel(ax[r][2],m,ts,'First shot',c); panel(ax[r][3],o,tm,"Today's squad, same moment",c)
    ax[r][0].set_ylabel({'shoal':'Shoal, sorting hulls','bastion':'Bastion, holding a line','veil':'Veil, looking at a rock'}[fa],color='#e6e9ef',fontsize=14)
fig.suptitle('You fly slowly toward their work and never shoot',color='#e6e9ef',fontsize=17,y=.985)
fig.text(.5,.955,'blue: you.  thin line ahead of a ship: where its nose points.  red: shots.',color='#9aa4b5',ha='center',fontsize=11.5)
fig.subplots_adjust(left=.03,right=.995,top=.94,bottom=.01,wspace=.03,hspace=.03)
fig.savefig('approach_sheet.png',dpi=80,facecolor=BG)
