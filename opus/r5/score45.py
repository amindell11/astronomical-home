import json, random, statistics as st, sys
R=[json.loads(l) for l in open(sys.argv[1] if len(sys.argv)>1 else 'e45_held_535001.jsonl')]; rnd=random.Random(1); S=sorted({r['seed'] for r in R}); D={(r['f'],r['hands'],r['see'],r['seed']):r for r in R}; FS=['shoal','bastion','veil']
print(len(S),'maps')
for h in ['perfect','best10','typical']:
    for f in FS+['all']:
        row=[]
        for v in ['all','screen']:
            A=[D[g,h,v,s] for s in S for g in (FS if f=='all' else [f]) if (g,h,v,s) in D]; n=len(A); T=sum(r['t'] for r in A)/60
            row.append(f"{v:7}cleared {100*sum(r['clear'] for r in A)/n:3.0f}%, dead {100*sum(r['dead'] for r in A)/n:3.0f}% (gun {sum(r['how']=='gun' for r in A)} rock {sum(r['how']=='rock' for r in A)}), kills/min {sum(r['kills'] for r in A)/T:4.1f}, {st.median(r['t'] for r in A):3.0f} s, hits off screen {100*sum(r['blind'] for r in A)/max(1,sum(r['hits'] for r in A)):2.0f}%")
        d=[st.mean(D[g,h,'screen',s]['clear']-D[g,h,'all',s]['clear'] for g in (FS if f=='all' else [f])) for s in S]; B=sorted(100*st.mean(rnd.choices(d,k=len(d))) for _ in range(4000))
        print(f"{h:8}{f:8}"+' | '.join(row)+f" | screen minus all {100*st.mean(d):+.0f} [{B[100]:+.0f}, {B[3899]:+.0f}]")
