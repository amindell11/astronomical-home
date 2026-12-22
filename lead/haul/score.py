# python score.py <wonderGlob> <leadGlob>
import json,glob,sys,random,statistics as st
rows=[json.loads(l) for g in sys.argv[1:] for f in glob.glob(g) for l in open(f)]
by={}
for r in rows: by.setdefault(r['arm'],{})[r['seed']]=r
out=lambda r:r['outcome']=='exited'
print(f"{'arm':22} n  out stripped killed timeout | hooked rope(med) longest hooks dmg(med) t(med)")
for a,d in sorted(by.items()):
    v=list(d.values()); c=lambda o:sum(r['outcome']==o for r in v); h=[r for r in v if r['firstHook'] is not None]
    m=lambda k,x=h:round(st.median([r[k] for r in x]),1) if x else '-'
    dm=[r['taken']-(9999 if r['outcome']=='stripped' else 0) for r in v]
    print(f"{a:22} {len(v)} {c('exited'):3} {c('stripped'):6} {c('killed'):7} {c('timeout'):6}  | {len(h):4} {m('ropeSec'):>6} {m('ropeStretch'):>7} {m('hooks'):>4} {st.median(dm):7} {m('t',v):>6}")
random.seed(7)
def diff(a,b):
    if a not in by or b not in by: return None
    s=sorted(set(by[a])&set(by[b])); d=[out(by[a][x])-out(by[b][x]) for x in s]
    bs=sorted(sum(random.choices(d,k=len(d))) for _ in range(10000)); return sum(d),bs[250],bs[9749],len(d)
for b in ['kidnap-passive','kidnap-fly','kidnap-baitdull','shootonly-bait']:
    print('bait minus',b,diff('kidnap-bait',b))
print('fly minus passive',diff('kidnap-fly','kidnap-passive'),' shootonly-passive minus fly',diff('shootonly-passive','kidnap-fly'))
B=by.get('kidnap-bait',{}).values(); e=[r for r in B if out(r)]
tk=[r for r in e if r['baitTakenBy'] is not None and r['baitThrown'] is not None and r['baitTakenBy']>=r['baitThrown']]
print('bait escapes',len(e),'with a Shoal taking the bait after the throw',len(tk),'thrown at all',sum(r['baitThrown'] is not None for r in B))
d1,d2=diff('kidnap-bait','kidnap-fly'),diff('kidnap-bait','kidnap-baitdull')
if d1 and d2: print('RULE', 'PASS' if d1[0]>=12 and d2[0]>=12 and d1[1]>0 and d2[1]>0 and len(tk)*2>=len(e) else 'FAIL')
