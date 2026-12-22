import json, collections, math
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
R=[json.loads(l) for l in open('pass_fresh.jsonl')]
g=collections.defaultdict(list)
for r in R: g[(r['mode'],r['N'],r['style'],r['dry'])].append(r)
for k,v in sorted(g.items(),key=str): print(k,len(v),'closed last 2s %.2f'%(sum(r['late'] for r in v)/len(v)),'crossed',sum(r['breach'] for r in v),'alive&crossed',sum(r['breach'] and r['alive'] for r in v),'no contact',sum(r['clean'] for r in v),'taken %.0f'%(sum(r['taken'] for r in v)/len(v)))
fig,ax=plt.subplots(1,4,figsize=(16,4.4),facecolor='#0b0e14')
def panel(a,f,t,title):
    d=json.load(open(f)); F=[x for x in d['frames'] if x['t']<=t+1e-6]; mid=d['mid']
    a.set_facecolor('#0b0e14'); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
    for s in a.spines.values(): s.set_color('#223')
    for k in d['rocks']: a.add_patch(plt.Circle((k['x'],k['y']),k['r'],color='#3a4353'))
    for i in range(1,len(d['radii'])):
        P=[x['s'][i] for x in F[-30:] if x['s'][i]]
        if not P: continue
        a.plot([p[0] for p in P],[p[1] for p in P],color='#ffb454',alpha=.35,lw=1.5)
        q=P[-1]; a.add_patch(plt.Circle((q[0],q[1]),d['radii'][i]+d['radii'][0],color='#ff8a5c',alpha=.22)); a.add_patch(plt.Circle((q[0],q[1]),d['radii'][i],color='#ff8a5c' if i>1 else '#ff5d5d'))
    a.set_xlim(mid['x']-20,mid['x']+20); a.set_ylim(mid['y']-11,mid['y']+11); a.set_title(title,color='#c9d3e0',fontsize=12)
    o=F[-1]['opening']; a.text(mid['x'],mid['y']-10,'sealed' if o<=0 else 'widest hole %.1f u'%o,color='#7dffa8' if o<=0 else '#ff9d6b',ha='center',fontsize=12)
panel(ax[0],'../lead/wall-5.json',0,'5 ships, start'); panel(ax[1],'../lead/wall-5.json',4,'5 ships, 4 s')
panel(ax[2],'../lead/wall-5.json',7.9,'5 ships, 8 s'); panel(ax[3],'../lead/wall-4.json',7.9,'4 ships, 8 s')
plt.tight_layout(); plt.savefig('../lead/wall.png',dpi=80,facecolor='#0b0e14')
