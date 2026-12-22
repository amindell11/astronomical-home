import json,glob,random
L=lambda p:[json.loads(l) for f in glob.glob(p) for l in open(f)]
A={(r['hands'],r['hp'],r['arm'],r['seed']):r for r in L('turn_score_*.jsonl')}
R={(r['hands'],r['hp'],r['arm'],r['seed']):r for r in L('own_score_*.jsonl')}
n=bad=0
for k,r in R.items():
    if k in A:
        for f in A[k]: n+=1; bad+=A[k][f]!=r[f]
print('rerun compared',n,'different',bad)
seeds=sorted({k[3] for k in R}); H=('typical','best10'); random.seed(3)
def ci(d,div): 
    bs=sorted(sum(random.choices(d,k=len(d)))/div for _ in range(10000)); return f"{sum(d)/div:+.0f} [{bs[250]:.0f}, {bs[9749]:.0f}]"
print({a:sum(R[(h,720,a,s)]['out'] for h in H for s in seeds) for a in('both','own','mute','ownmute','ghost')},'of',2*len(seeds))
for a,b in(('own','both'),('ownmute','mute'),('ownmute','ghost')): print(a,'minus',b,ci([100*sum(R[(h,720,a,s)]['out']-R[(h,720,b,s)]['out'] for h in H) for s in seeds],2*len(seeds)))
for a in('ghost','mute','ownmute','both','own'):
    xs=[R[(h,720,a,s)] for h in H for s in seeds]; g=sum(x['guardT'] for x in xs); b=sum(x['behind'] for x in xs)
    print(f"{a:8} guard time behind the pylon {100*sum(x['guardBehind'] for x in xs)/g:.0f}%  guards behind at once {sum(x['guardBehind'] for x in xs)/b:.2f} of {g/b:.2f}  gap to pilot {sum(x['guardGap'] for x in xs)/g:.1f}  nose on you {100*sum(x['noseOnYou'] for x in xs)/g:.0f}%  shots/s {sum(x['bShots'] for x in xs)/sum(x['t'] for x in xs):.2f}  damage per shot {sum(x['frontDamage'] for x in xs)/sum(x['bShots'] for x in xs):.2f}")
def share(a,s): 
    xs=[R[(h,720,a,s)] for h in H]; return sum(x['guardBehind'] for x in xs)/max(1e-9,sum(x['guardT'] for x in xs))
print('behind share, mute minus ghost, points',ci([100*(share('mute',s)-share('ghost',s)) for s in seeds],len(seeds)))
