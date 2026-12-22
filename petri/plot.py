"""python plot.py out.png a.json b.json ... [--window 12] [--blind]: trails of recorded fights, one row per fight, one panel per time slice."""
import json, sys
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
args=[a for a in sys.argv[1:] if not a.startswith('--')]; blind='--blind' in sys.argv
win=float(sys.argv[sys.argv.index('--window')+1]) if '--window' in sys.argv else 6
args=[a for a in args if not a.replace('.','').isdigit()]
out,files=args[0],args[1:]; cols=4
fig,ax=plt.subplots(len(files),cols,figsize=(4*cols,4*len(files)),squeeze=False,facecolor='#0b0e14')
for r,f in enumerate(files):
    d=json.load(open(f)); F=d['frames']
    for c in range(cols):
        a=ax[r][c]; a.set_facecolor('#0b0e14'); a.set_aspect('equal'); a.tick_params(colors='#556',labelsize=6)
        for s in a.spines.values(): s.set_color('#223')
        G=[x for x in F if c*win<=x['t']<(c+1)*win]
        if not G: a.set_title('over',color='#667',fontsize=8); continue
        hx=[g['s'][0] for g in G if g['s'][0]]
        if not hx: continue
        cx=sum(p[0] for p in hx)/len(hx); cy=sum(p[1] for p in hx)/len(hx); R=45
        for k in d['rocks']:
            if abs(k['x']-cx)<R+6 and abs(k['y']-cy)<R+6: a.add_patch(plt.Circle((k['x'],k['y']),k['r'],color='#2a3140'))
        n=len(G[0]['s'])
        for i in range(n):
            P=[g['s'][i] for g in G if g['s'][i]]
            if not P: continue
            col='#7fd4ff' if i==0 else ('#ffb454' if blind else ('#ff5d5d' if d['ranks'][i]=='rival' else '#ffb454'))
            for j in range(1,len(P)): a.plot([P[j-1][0],P[j][0]],[P[j-1][1],P[j][1]],color=col,alpha=0.15+0.85*j/len(P),lw=2 if i==0 else 1.2)
            q=P[-1]; import math
            a.arrow(q[0],q[1],-3*math.sin(q[2]),3*math.cos(q[2]),color=col,width=0.25,head_width=1.8)
        a.set_xlim(cx-R,cx+R); a.set_ylim(cy-R,cy+R)
        a.set_title(('' if blind else f"{d['brain']} vs {d['bot']}  ")+f"{c*win:.0f}-{(c+1)*win:.0f}s",color='#99a',fontsize=8)
plt.tight_layout(); plt.savefig(out,dpi=75,facecolor='#0b0e14')
