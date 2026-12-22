import json,glob
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
R=[json.loads(l) for f in glob.glob('score_*.jsonl') for l in open(f)]
n=lambda w,p,k:sum(r['ok'] for r in R if r['who']==w and r['plan']==p and r['k']==k)
B,O,T,M='#257de0','#f47230','#191919','#666666'
plt.rcParams['font.family']='Segoe UI'
fig,ax=plt.subplots(1,3,figsize=(11,4.1),sharey=True,facecolor='white')
for a,(w,t) in zip(ax,[('plain',"Last round's Veil"),('firm','Veil that learn your way in'),('twitchy','Veil that only get warier with time')]):
    s=[n(w,'same',k) for k in(1,2,3,4)];f=[n(w,'fresh',k) for k in(1,2,3,4)]
    a.plot([1,2,3,4],f,color=O,lw=2,marker='o',ms=8,mec='white',mew=2,zorder=3,label='A new side every time');a.plot([1,2,3,4],s,color=B,lw=2,marker='o',ms=8,mec='white',mew=2,zorder=3,label='The same side every time')
    a.set_title(t,loc='left',fontsize=12,color=T,weight='semibold',pad=12);a.set_ylim(0,53);a.set_xlim(.75,4.6);a.set_xticks([1,2,3,4],['1st','2nd','3rd','4th visit']);a.set_yticks([0,12,24,36,48])
    a.grid(axis='y',color='#e6e6e6',lw=1);a.set_axisbelow(True);[q.set_visible(False) for q in a.spines.values()];a.tick_params(length=0,colors=M,labelsize=10)
    up=2.4 if s[3]>=f[3] else -2.4
    a.text(4.14,s[3]+(up if abs(s[3]-f[3])<5 else 0),str(s[3]),va='center',color=T,fontsize=11);a.text(4.14,f[3]-(up if abs(s[3]-f[3])<5 else 0),str(f[3]),va='center',color=T,fontsize=11)
ax[0].set_ylabel('Got out alive, of 48',color=M,fontsize=10)
h,l=ax[0].get_legend_handles_labels();fig.legend(h[::-1],l[::-1],loc='upper left',bbox_to_anchor=(.052,.995),ncol=2,frameon=False,fontsize=10.5,labelcolor=T)
plt.subplots_adjust(left=.06,right=.99,top=.8,bottom=.09,wspace=.08);plt.savefig('learn.png',dpi=150)
