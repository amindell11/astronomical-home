# Written before the held-out run. python table_verdict.py <tag> [today|new]
# 1. Costumes? For each pilot: how far behind the best pilot is it in each row, bootstrapped over maps. If some pilot's gap could be zero in all three rows, we have built costumes.
# 2. What is it worth to know who you're facing? Pick the best pilot per faction, and the best single pilot, on the first half of the maps. Score both on the second half.
# Two measures, both run every time: 'out' = finished the job and got out alive. 'hull' = the same, times the share of 150 damage you didn't take (added after practice, before the real run, because every fast pilot survives Bastion).
import json,glob,sys,random,collections
random.seed(7); tag=sys.argv[1]; kind=sys.argv[2] if len(sys.argv)>2 else 'new'; measure=sys.argv[3] if len(sys.argv)>3 else 'out'; F=['bastion','shoal','veil']
D=collections.defaultdict(dict)
for f in glob.glob(f'table/{tag}_*.jsonl'):
    for l in open(f):
        r=json.loads(l)
        if r['kind']==kind: D[r['f'],r['p']][r['seed']]=r['ok'] if measure=='out' else r['ok']*max(0,1-r['taken']/150)
P=sorted({p for _,p in D}); S=sorted(set.intersection(*[set(v) for v in D.values()])); n=len(S); print(kind,measure,n,'maps',S[0],S[-1])
rate=lambda f,p,ss:sum(D[f,p][s] for s in ss)/len(ss)
quiet=[p for p in P if p not in('shoot','backoff','behind')]
def costumes(Q,name):
    print('--',name); gaps={p:{f:[] for f in F} for p in Q}
    for _ in range(3000):
        ss=[random.choice(S) for _ in S]
        for f in F:
            R={p:rate(f,p,ss) for p in Q}
            for p in Q: gaps[p][f].append(R[p]-max(R[q] for q in Q if q!=p))
    for p in Q:
        c=[]
        for f in F:
            g=sorted(gaps[p][f]); m=rate(f,p,S)-max(rate(f,q,S) for q in Q if q!=p); c.append((m,g[75],g[2924]))
        print(p.ljust(9),'  '.join(f"{f} {100*rate(f,p,S):3.0f}% gap {100*a:+.0f} [{100*b:+.0f},{100*d:+.0f}]" for f,(a,b,d) in zip(F,c)),'  << could be best everywhere' if all(d>=0 for _,_,d in c) else '')
costumes(P,'all pilots'); costumes(quiet,'pilots that never shoot')
A,B=S[:n//2],S[n//2:]
for Q,name in((P,'all'),(quiet,'never shoot')):
    own={f:max(Q,key=lambda p:rate(f,p,A)) for f in F}; one=max(Q,key=lambda p:sum(rate(f,p,A) for f in F))
    d=[sum(D[f,own[f]][s]-D[f,one][s] for f in F)/3 for s in B]; bs=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(5000))
    print(name,'pick per faction',own,'one pick',one,'| second half:',f"{100*sum(rate(f,own[f],B) for f in F)/3:.0f}% vs {100*sum(rate(f,one,B) for f in F)/3:.0f}%, {100*sum(d)/len(d):+.0f} [{100*bs[125]:+.0f},{100*bs[4874]:+.0f}]")
