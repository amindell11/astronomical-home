import json, random, statistics as st, glob
R=[json.loads(l) for f in glob.glob('e42_held_534001_*.jsonl') for l in open(f)]
D={(r['calm'],r['last'],r['probe'],r['seed']):r for r in R}; S=sorted({r['seed'] for r in R}); rnd=random.Random(1)
def rate(c,l,p): a=[D[c,l,p,s] for s in S if (c,l,p,s) in D]; return a
def diff(a,b):
    d=[D[(*a,s)]['ok']-D[(*b,s)]['ok'] for s in S if (*a,s) in D and (*b,s) in D]; m=100*sum(d)/len(d); B=sorted(100*sum(rnd.choices(d,k=len(d)))/len(d) for _ in range(4000)); return f'{m:+.0f} [{B[100]:+.0f}, {B[3899]:+.0f}] n{len(d)}'
for c,l in [(4,'false'),(16,'false'),(4,'all'),(16,'all'),(16,'true')]:
    for p in ['best10+','typical+','quiet5']:
        a=rate(c,l,p)
        if a: n=len(a); T=sum(r['t'] for r in a)/60; print(f"calm {c} last {l:6}{p:9} out {100*sum(r['ok'] for r in a)/n:3.0f}% of {n} | dead: gun {sum(r['how']=='gun' for r in a)} rock {sum(r['how']=='rock' for r in a)} other {sum(r['dead'] and r['how'] not in ('gun','rock') for r in a)}, clock {sum(not r['ok'] and not r['dead'] for r in a)} | kills/min {sum(r['theirs']['you'] for r in a)/T:.1f}, taken {st.median(r['taken'] for r in a):.0f}, t {st.median(r['t'] for r in a):.0f}")
print()
for n,a,b in [('(a) 16 - 4, best10',(16,'false','best10+'),(4,'false','best10+')),('(a) 16 - 4, middling',(16,'false','typical+'),(4,'false','typical+')),('(b) 16 - 4, quiet5',(16,'false','quiet5'),(4,'false','quiet5')),("(c) 16 all - 16, best10",(16,'all','best10+'),(16,'false','best10+')),("    16 true - 16, best10",(16,'true','best10+'),(16,'false','best10+')),("    4 all - 4, best10",(4,'all','best10+'),(4,'false','best10+')),("(d) 16 all: best10 - quiet5",(16,'all','best10+'),(16,'all','quiet5')),("(d) 16 all: middling - quiet5",(16,'all','typical+'),(16,'all','quiet5')),("    16 all - 16, quiet5",(16,'all','quiet5'),(16,'false','quiet5')),("    16 true - 16, quiet5",(16,'true','quiet5'),(16,'false','quiet5')),("    16 all - 4 (both), best10",(16,'all','best10+'),(4,'false','best10+')),("    16 all - 4 (both), quiet5",(16,'all','quiet5'),(4,'false','quiet5'))]:
    try: print(n.ljust(32),diff(a,b))
    except Exception as e: print(n,'not yet')
