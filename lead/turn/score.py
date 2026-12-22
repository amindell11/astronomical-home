import json,glob,random,sys
rows=[json.loads(l) for f in glob.glob('turn_score_*.jsonl') for l in open(f)]
seeds=sorted({r['seed'] for r in rows}); print(len(rows),len(seeds),seeds[0],seeds[-1])
R={(r['hands'],r['hp'],r['arm'],r['seed']):r for r in rows}
random.seed(3)
def diff(a,b,hp,R=R):
    d=[sum(R[(h,hp,a,s)]['out']-R[(h,hp,b,s)]['out'] for h in('typical','best10')) for s in seeds]
    bs=sorted(100*sum(random.choices(d,k=len(d)))/(2*len(d)) for _ in range(10000))
    return f"{100*sum(d)/(2*len(d)):+.0f} [{bs[250]:.0f}, {bs[9749]:.0f}]"
for hp in(480,720):
    print(hp,{a:sum(R[(h,hp,a,s)]['out'] for h in('typical','best10') for s in seeds) for a in('alone','both','truce','mute','ghost')},'of',2*len(seeds))
    for a,b in(('mute','ghost'),('truce','both'),('ghost','alone'),('both','alone'),('both','mute')): print('  ',a,'minus',b,diff(a,b,hp))
