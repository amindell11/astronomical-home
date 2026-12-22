import json,glob,math,random,collections
random.seed(4)
def wil(k,n,z=1.96):
    p=k/n; d=1+z*z/n; c=(p+z*z/2/n)/d; h=z*math.sqrt(p*(1-p)/n+z*z/4/n/n)/d; return p,c-h,c+h
def diff(a,b,n):
    p,l,u=wil(a,n); q,m,v=wil(b,n); return f"{100*(p-q):+.0f} [{100*(p-q-math.hypot(p-l,v-q)):+.0f}, {100*(p-q+math.hypot(u-p,q-m)):+.0f}]"
B=collections.defaultdict(list)
for f in glob.glob('out/boss_*.json'):
    r=json.load(open(f)); B[r['mode'],r['escorts']].append(r)
av=lambda R,k: sum(r[k]*r['n'] for r in R)/sum(r['n'] for r in R)
W={}
print('BOSS, 48 maps')
for k in sorted(B,key=lambda k:(k[1],k[0])):
    R=B[k]; W[k]=sum(r['won'] for r in R); print(f"  escorts {k[1]} {k[0]:22} n={sum(r['n'] for r in R)} won {W[k]:2} alive% {av(R,'alivePct'):.0f} dmg {av(R,'dmg'):.0f} t {av(R,'t'):.0f} rips {av(R,'rips'):.1f} throws {av(R,'throws'):.1f} hits/min {av(R,'hitsPerMin'):.1f} kills/min {av(R,'killsPerMin'):.2f}")
for h in ('best10','typical'):
    for e in (0,2):
        g=lambda m:W.get((f'{h}_{m}',e))
        for m in ('guns','sling_boss'):
            if g(m) is not None: print(f"  {h} escorts {e} rip - {m}",diff(g('rip_plate'),g(m),48))
J=collections.defaultdict(list)
for f in glob.glob('out/sit_*.json'): r=json.load(open(f)); J[r['pil']].append(r)
print('SIT, 48 maps'); O={}
for k,R in J.items(): O[k]=sum(r['ok'] for r in R); print(f"  {k:11} n={sum(r['n'] for r in R)} ok {O[k]} dead {sum(r['dead'] for r in R)} dmg {av(R,'dmg'):.0f} s {av(R,'sec'):.0f}")
print('  throw - burn',diff(O['throw'],O['burn'],48),'| throw - rocks',diff(O['throw'],O['throw_rock'],48),'| rocks - burn',diff(O['throw_rock'],O['burn'],48))
P=collections.defaultdict(dict)
for f in glob.glob('out/stare_*.jsonl'):
    for l in open(f): r=json.loads(l); P[r['v'],r['hold']][r['seed']]=r
print('STARE')
def ci(d): q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
for k,D in P.items(): print(' ',k,len(D),*[f"{x} {sum(r[x] for r in D.values())}" for x in ('openOne','openFirst','openSecond','openBoth','endBack','clearReturn','alive')],'dmg %.0f'%(sum(r['hpLost'] for r in D.values())/len(D)))
for h in (2.5,5):
    for c in ('usual','backwards'): print('  hold',h,'priced -',c,ci([P['priced',h][s]['openOne']-P[c,h][s]['openOne'] for s in P['priced',h]]))
