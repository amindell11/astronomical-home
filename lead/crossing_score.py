import json,glob,collections,statistics as st
for f in sorted(glob.glob('crossing/*.jsonl')):
    V=collections.OrderedDict()
    for l in open(f): r=json.loads(l); V.setdefault(r['v'],[]).append(r)
    for v,R in V.items():
        n=len(R); t=[r['rest'] for r in R if r['rest']>=0]
        print(f"{v:18} n {n} dock {sum(r['finish'] for r in R):3} still there {sum(r['stay'] for r in R):3} | ends under right {sum(r['endSide'] for r in R):3} left {sum(r['nearSide'] for r in R):3} | died {sum(r['died'] for r in R)} lost {sum(r['lost'] for r in R)} arrivals {sum(r['arrivals'] for r in R)/n:.1f} | dmg {st.median(r['damage'] for r in R):.0f} pod dmg {st.median(r['podDamage'] for r in R):.0f} | dock at {st.median(t) if t else 0:.0f} s, let go x {st.median(r['rx'] for r in R if r['rx'] is not None):.1f} end x {st.median(r['x'] for r in R):.1f}")
