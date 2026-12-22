import json,glob,random
R={(r['old'],r['hand'],r['mode'],r['seed']):r for f in glob.glob('rip1_score_*.jsonl') for r in map(json.loads,open(f))}
S=sorted({k[3] for k in R});random.seed(3);print(len(R),len(S))
for old in(True,False):
    for h in('best10','typical'):
        g=lambda m:[R[(old,h,m,s)] for s in S]
        for m in('guns','spin','rip'):
            x=g(m);n=len(x);av=lambda k:sum(r[k] for r in x)/n
            print('round6' if old else 'new   ',f"{h:8}{m:5} alive {sum(r['alive90'] for r in x):2} kills {av('kills'):.1f} hits/min {av('hm'):.1f} kills/min {av('km'):.1f} wore1 {sum(r['maxW90']>=1 for r in x)} wore2 {sum(r['maxW90']>=2 for r in x)} wore3 {sum(r['maxW90']>=3 for r in x)} rips {av('rips'):.1f} hooks {av('hooksFired'):.1f} missed {100*sum(r['hookMisses'] for r in x)/max(1,sum(r['hooksFired'] for r in x)):.0f}%")
        for a,b in(('rip','guns'),('rip','spin')):
            d=[p['alive90']-q['alive90'] for p,q in zip(g(a),g(b))]
            bs=sorted(sum(random.choices(d,k=len(d))) for _ in range(10000));print('     ',a,'minus',b,sum(d),'of 48',f'[{bs[250]}, {bs[9749]}]')
