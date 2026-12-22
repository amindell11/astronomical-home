import json,glob,random,sys
R=[json.loads(l) for f in glob.glob(sys.argv[1]+'_*.jsonl') for l in open(f)]
D={(r['who'],r['plan'],r['k'],r['seed']):r for r in R};S=sorted({r['seed'] for r in R});N=len(S);random.seed(4)
assert len(D)==N*4*3*4,(len(D),N)
ok=lambda w,p,k:[D[w,p,k,s]['ok'] for s in S]
def ci(a,b):
    d=[x-y for x,y in zip(a,b)];z=sorted(sum(random.choices(d,k=N)) for _ in range(10000));return f"{sum(d):+d} [{z[250]:+d}, {z[9749]:+d}]"
print(N,'maps')
for w in('plain','firm','wrong','twitchy'):
    a=ok(w,'same',4);print(f"{w:8} same side {[sum(ok(w,'same',k)) for k in(1,2,3,4)]} far side {sum(ok(w,'door',4))} | new side each time {[sum(ok(w,'fresh',k)) for k in(1,2,3,4)]}")
    print('         4th-1st',ci(a,ok(w,'same',1)),'| far-same',ci(ok(w,'door',4),a),'| fresh-same',ci(ok(w,'fresh',4),a),'| fresh 4th-1st',ci(ok(w,'fresh',4),ok(w,'fresh',1)))
    print('         watched while drifting, same side',[round(100*sum(D[w,'same',k,s]['eyed'] or 0 for s in S)/N) for k in(1,2,3,4)],'deaths by gun/rock, out of time',[(sum(D[w,'same',k,s]['how']=='gun' for s in S),sum(D[w,'same',k,s]['how']=='rock' for s in S),sum(not D[w,'same',k,s]['ok'] and not D[w,'same',k,s]['dead'] for s in S)) for k in(1,2,3,4)])
