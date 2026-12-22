"""python pick.py <burn> <coast> <rack>: for each, the moments that show it, by rule. burn: burning for 1 s and most noses within 25 degrees of you. coast: drifting 2 s, unhit, somebody within 45 u, fewest noses on you. rack: a missile 0.6 s or more in flight, most noses on it and fewest on you."""
import json, sys, math
def off(s, p): a = math.atan2(-(p[0] - s[1]), p[1] - s[2]) - s[3]; return abs((a + math.pi) % (2 * math.pi) - math.pi)
for kind, path in zip(('burn', 'coast', 'rack'), sys.argv[1:]):
    F = json.load(open(path))['fr']; best = []
    for i, f in enumerate(F):
        if i < 20 or len(f['s']) < 3 or min(math.dist(s[1:3], f['h'][:2]) for s in f['s']) > 45: continue
        on = sum(off(s, f['h']) < .44 for s in f['s']) / len(f['s']); H = [g['h'][3] for g in F[i - 20:i + 1]]
        if kind == 'burn' and sum(H[10:]) >= 9: best.append((on, f['t']))
        if kind == 'coast' and sum(H) == 0: best.append((-on, f['t']))
        if kind == 'rack' and f['m'] and len(F[i - 6]['m']): m = f['m'][-1]; best.append((sum(off(s, m) < .44 for s in f['s']) / len(f['s']) - on, f['t']))
    print(kind, [(round(a, 2), round(t, 1)) for a, t in sorted(best, reverse=True)[:4]])
