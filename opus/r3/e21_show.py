"""python e21_show.py <files...> : plain table per world and pilot"""
import json, sys, collections, glob
D = collections.defaultdict(list)
for a in sys.argv[1:]:
    for f in glob.glob(a):
        for l in open(f): r = json.loads(l); D[r['world'], r['pilot']].append(r)
m = lambda R, k: sum(r[k] for r in R) / len(R)
for (w, p), R in sorted(D.items()): t = sorted(r['t'] for r in R); print(f"{w:14}{p:9} n {len(R):3}  out alive {100*m(R,'ok'):4.0f}%  dead {100*m(R,'dead'):4.0f}%  unfinished {100*sum(not r['ok'] and not r['dead'] for r in R)/len(R):3.0f}%  stops {m(R,'stops'):.1f}  hit for {m(R,'taken'):4.0f}  rock {m(R,'rock'):3.0f}  time {t[len(t)//2]:4.0f} s  engines on {100*m(R,'burn'):3.0f}%  nobody within 60 u {100*m(R,'far'):3.0f}%  kills {m(R,'kills'):.1f}")
