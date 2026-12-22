import json,glob,sys,statistics as st,random
R=[json.loads(l) for f in glob.glob(sys.argv[1]+'_*.jsonl') for l in open(f)];D={(r['hands'],r['arm'],r['seed']):r for r in R};random.seed(6)
A=sorted({r['arm'] for r in R});S=sorted(s for s in {r['seed'] for r in R} if all((h,a,s) in D for h in('best10','typical') for a in A));print(len(S),'maps')
def ci(h,a,b):
    d=[D[h,a,s]['ok']-D[h,b,s]['ok'] for s in S];z=sorted(sum(random.choices(d,k=len(d))) for _ in range(8000));return f"{sum(d):+d} [{z[200]:+d}, {z[7799]:+d}]"
for h in('best10','typical'):
    for a in A:
        v=[D[h,a,s] for s in S];J=[r for r in v if r['atJob']];m=lambda n,i:sum(r['atJob'][n][i] for r in J)/max(1,len(J))
        print(f"{h:8} {a:9} done {sum(r['ok'] for r in v):3} | reached job {len(J):3} at {st.median([r['ringsAt'] for r in J]) if J else 0:.0f} s | Bastion-Veil war {sum(r['warBV'] for r in v):3} | when the job starts: Bastion alive {m('bastion',0):.1f}, Veil alive {m('veil',0):.1f}, anyone within 55 of the ring {sum(m(n,1) for n in('bastion','veil','shoal')):.1f} | died in stage",{q:sum(not r['alive'] and r['stage']==q for r in v) for q in('go','fetch','towto','letgo','pass','throw','hide','rings','out')})
    if len(sys.argv)>2:
        for b in A:
            if b!='glide' and 'glide' in A: print('   glide -',b,ci(h,'glide',b))
