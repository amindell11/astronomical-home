import json, glob
D = {}
for f in glob.glob('e25_loose_*.jsonl'):
    for l in open(f): r = json.loads(l); D.setdefault((r['pilot'], r['what']), []).append(r)
for (p, w), v in D.items(): n = len(v); print(f"{p:5s} {w:18s} out alive {100*sum(r['ok'] for r in v)/n:3.0f}% of {n}   dead {100*sum(r['dead'] for r in v)/n:3.0f}%   hit for {sum(r['taken'] for r in v)/n:4.0f}   missiles {sum(r['used'] for r in v)/n:.1f}")
