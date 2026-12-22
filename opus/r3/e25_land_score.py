"""Rule (r): missile pilot, squads land where the picture is worst minus where you are. Out alive, bootstrapped over maps."""
import json, glob, random
R = random.Random(25); D = {}
for f in glob.glob('e25_land_*.jsonl'):
    for l in open(f): r = json.loads(l); D[r['world'], r['seed']] = r
W = sorted({k[0] for k in D}); S = sorted({k[1] for k in D}); print(len(S), 'maps', S[0], 'to', S[-1], W)
for w in W: v = [D[w, s] for s in S]; print(f"{w:10s} out alive {100*sum(r['ok'] for r in v)/len(v):3.0f}%  dead {100*sum(r['dead'] for r in v)/len(v):3.0f}%  hit for {sum(r['taken'] for r in v)/len(v):.0f}  squads landed {sum(r['lands'] for r in v)/len(v):.1f}, median {sorted(o for r in v for o in r['off'])[sum(len(r['off']) for r in v)//2]} u from you")
f = lambda I: 100 * sum(D['veil', s]['ok'] - D['veil-you', s]['ok'] for s in I) / len(I); v = sorted(f([R.choice(S) for _ in S]) for _ in range(4000)); print(f'(r) worst minus you {f(S):+.0f} points [{v[100]:+.0f}, {v[3899]:+.0f}]')
