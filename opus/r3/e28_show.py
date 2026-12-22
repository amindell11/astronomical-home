import json, sys, glob, random
R = random.Random(28); D = {}
for f in glob.glob(sys.argv[1]):
    for l in open(f): r = json.loads(l); D[r['world'], r['pilot'], r['seed']] = r
A = list(dict.fromkeys(k[:2] for k in D)); S = sorted({k[2] for k in D}); S = [s for s in S if all((*a, s) in D for a in A)]; print(len(S), 'maps', S[0], 'to', S[-1]); med = lambda v: sorted(v)[len(v) // 2]
for a in A:
    v = [D[*a, s] for s in S]; n = len(v); q = lambda f: sum(f(r) for r in v) / n
    print(f"{a[0]:6s}{a[1]:6s} out alive {100*q(lambda r: r['ok']):3.0f}%  dead {100*q(lambda r: r['dead']):3.0f}%  unfinished {100*q(lambda r: not r['ok'] and not r['dead']):3.0f}%  hit for {q(lambda r: r['taken']):4.0f}  {med([r['t'] for r in v]):4.0f} s  nobody within 60 u {100*q(lambda r: r['far']):3.0f}%  missiles {med([r['used'] for r in v])} (max {max(r['used'] for r in v)})  squads landed {q(lambda r: r['lands']):.1f}  most alive {q(lambda r: r['most']):.1f}")
def ci(a, b): f = lambda I: 100 * sum(D[*a, s]['ok'] - D[*b, s]['ok'] for s in I) / len(I); v = sorted(f([R.choice(S) for _ in S]) for _ in range(4000)); return f'{f(S):+4.0f} points [{v[100]:+.0f}, {v[3899]:+.0f}]'
print('(a) rack, noticed minus cannot notice', ci(('veil', 'rack'), ('deaf', 'rack'))); print('(b) rack, land at worst minus on you ', ci(('veil', 'rack'), ('onyou', 'rack'))); print('    rack minus coast                 ', ci(('veil', 'rack'), ('veil', 'coast'))); print('    burn, today minus veil           ', ci(('today', 'burn'), ('veil', 'burn')))
