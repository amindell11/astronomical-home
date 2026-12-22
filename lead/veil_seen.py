# Same frozen moments as opus/r3/point.mjs, but with you drawn in (blue). The question is only: are they looking at you?
import json,math,sys
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
P=json.load(open(sys.argv[1])); BG='#0b0e14'; fig,ax=plt.subplots(4,6,figsize=(17,11.6),facecolor=BG)
for i,(a,p) in enumerate(zip(ax.flat,P)):
    X=[s[1] for s in p['s']]+[p['h'][0]]; Y=[s[2] for s in p['s']]+[p['h'][1]]; cx,cy=(min(X)+max(X))/2,(min(Y)+max(Y))/2; R=max(48,max(max(X)-min(X),max(Y)-min(Y))/2+8)
    a.set_facecolor(BG); a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal'); a.set_xlim(cx-R,cx+R); a.set_ylim(cy-R,cy+R)
    for x,y,r in p['rocks']: a.add_patch(plt.Circle((x,y),r,color='#242c3a'))
    for s in p['s']:
        tr=[q for g in p['hist'] for q in g if q[0]==s[0]]; a.plot([q[1] for q in tr],[q[2] for q in tr],color='#7dffa8',lw=1,alpha=.5)
        k=R/60; a.arrow(s[1],s[2],-7*k*math.sin(s[3]),7*k*math.cos(s[3]),color='#7dffa8',width=1.4*k,head_width=6*k)
    a.plot(*p['h'],'o',color='#4fc3ff',ms=8); a.text(.03,.96,str(i+1),transform=a.transAxes,color='#ffd166',fontsize=13,va='top')
fig.subplots_adjust(left=.003,right=.997,top=.997,bottom=.003,wspace=.02,hspace=.02); fig.savefig(sys.argv[2],dpi=72,facecolor=BG)
