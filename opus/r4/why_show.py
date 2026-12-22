import json, sys, glob
D = {}
for g in sys.argv[1:]:
    for f in glob.glob(g):
        for l in open(f): r = json.loads(l); D.setdefault((r['f'] + ' ' + r['kind'], r['probe']), []).append(r)
S = lambda R, k: sum(r[k] for r in R); med = lambda v: sorted(v)[len(v) // 2]
last = None
for (f, p), R in sorted(D.items(), key=lambda x: x[0][0]):
    if f != last: print(f); last = f
    n = len(R); H = max(1, S(R, 'hits')); m = lambda k: sum(r[k] * r['con'] for r in R) / max(1, S(R, 'con'))
    print(f"  {p:8s} n {n:3d} out {100*S(R,'ok')/n:3.0f}% dead {100*S(R,'dead')/n:3.0f}% unfin {100*sum(not r['ok'] and not r['dead'] for r in R)/n:2.0f}% | hit for {S(R,'taken')/n:4.0f}, a kill costs {S(R,'taken')/max(1,S(R,'kills')):5.1f} | kills {S(R,'kills')/n:4.1f} in {S(R,'t')/n:3.0f} s, hits/min {60*S(R,'hits')/S(R,'t'):3.0f} | your hits front/side/back {100*S(R,'hf')/H:2.0f}/{100*S(R,'hs')/H:2.0f}/{100*S(R,'hb')/H:2.0f} at {med([r['at'] for r in R])} u, first hit to dead {med([r['kt'] for r in R]):.1f} s | alive {m('alive'):.1f} near {m('near'):.1f} nose {m('nose'):.1f} line {m('line'):.1f} reach {m('inrange'):.1f} all three {m('able'):.2f} | you're in its rear {100*m('rear'):2.0f}% front {100*m('frontT'):2.0f}% | healed {S(R,'heal')/n:3.0f} regen {S(R,'regen')/n:3.0f} | {S(R,'shots')/n:4.0f} shots at you")
