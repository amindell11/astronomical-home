import json,glob,matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from matplotlib.colors import LinearSegmentedColormap; from matplotlib.patches import FancyBboxPatch
plt.rcParams['font.family']='Segoe UI'; INK,SUB,BG='#191919','#666666','#ffffff'
cm=LinearSegmentedColormap.from_list('b',['#eef4fc','#cde2fb','#86b6ef','#3987e5','#1c5cab','#0d366b'])
P=[('behind','Mid range,\nshoot nearest'),('backoff','Back off\nand fight'),('shoot','Shoot on\nthe way'),('burn','Just go\nfast'),('throw','Go fast,\nthrow wrecks'),('noseaway','Go in with\nnose away'),('coast','Cut engines\nwhen watched'),('missile','The same, plus\na wasted missile')]
F=[('bastion','Bastion'),('shoal','Shoal'),('veil','Veil')]
def load(tag,kind):
    D={}
    for f in glob.glob(f'table/{tag}_*.jsonl'):
        for l in open(f):
            r=json.loads(l)
            if r['kind']==kind: D.setdefault((r['f'],r['p']),[]).append(r['ok'])
    return D
fig,ax=plt.subplots(figsize=(11.6,7.0),dpi=130); fig.patch.set_facecolor(BG); ax.set_xlim(-1.25,8.05); ax.set_ylim(8.75,-1.55); ax.axis('off')
for y0,(tag,kind,title) in ((0,('realtoday','today','Today: one tactic is the best answer to all three')),(4.75,('real','new','The new three: a different best answer each'))):
    D=load(tag,kind); n=len(D['veil','burn']); ax.text(-1.2,y0-.42,title,fontsize=14,weight='bold',color=INK,va='center'); ax.text(7.95,y0-.42,f'{n} maps each',fontsize=9.5,color=SUB,va='center',ha='right')
    for i,(f,name) in enumerate(F):
        ax.text(-.12,y0+i+.5,name,fontsize=12,color=INK,ha='right',va='center'); v=[100*sum(D[f,p])/len(D[f,p]) for p,_ in P]; top=max(v)
        for j,x in enumerate(v):
            ax.add_patch(FancyBboxPatch((j+.04,y0+i+.05),.92,.9,boxstyle='round,pad=0,rounding_size=.06',fc=cm(x/100),ec='none'))
            if x==top: ax.add_patch(FancyBboxPatch((j+.04,y0+i+.05),.92,.9,boxstyle='round,pad=0,rounding_size=.06',fc='none',ec=INK,lw=2.6))
            ax.text(j+.5,y0+i+.5,f'{x:.0f}%',fontsize=13 if x==top else 11.5,weight='bold' if x==top else 'normal',color='#ffffff' if x>52 else INK,ha='center',va='center')
for j,(p,l) in enumerate(P): ax.text(j+.5,3.55,l,fontsize=9.5,color=SUB,ha='center',va='center',linespacing=1.15)
ax.text(-1.2,-1.28,'How often a simulated pilot does the job and gets out alive',fontsize=11,color=SUB,va='center')
ax.text(-1.2,8.2,'The job: stop at three places around their work for 3 s each, then leave. Outline marks the best in each row. Same ships, same pilots, same new squads landing.\nTwo close calls: Bastion is 100 against 92 to 94 for the fast pilots, Shoal is 53 against 39. Against the Veil, the mid-range pilot has to kill about eight of them.',fontsize=9,color=SUB,va='center',linespacing=1.4)
fig.subplots_adjust(0.01,0.01,0.99,0.99); fig.savefig('table_chart.png',facecolor=BG)
