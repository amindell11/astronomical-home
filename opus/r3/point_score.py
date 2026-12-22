import json, sys, math, random
P = json.load(open(sys.argv[1])); G = json.load(open(sys.argv[2])); X0 = [8, 188, 368, 549, 729, 909]; miss = []; tab = {}
for i, p in enumerate(P):
    n = str(i + 1); hot = n in G['hot']; tab.setdefault(p['kind'], [0, 0]); tab[p['kind']][0] += hot; tab[p['kind']][1] += 1
    cx = sum(s[1] for s in p['s']) / len(p['s']); cy = sum(s[2] for s in p['s']) / len(p['s']); line = f"{n:>2} {p['kind']:5} I said {'hot ' if hot else 'calm'}"
    if hot:
        gx, gy = G['hot'][n]; c, r = i % 6, i // 6; x = cx + (gx - X0[c]) / 172 * 120 - 60; y = cy + 60 - (gy - (14 + 186.3 * r)) / 172 * 120
        T = {'you': p['h'], **({'burst': p['f']} if p['f'] else {})}
        for k, t in T.items(): a = abs(math.degrees((math.atan2(t[1]-cy, t[0]-cx) - math.atan2(y-cy, x-cx) + math.pi) % (2*math.pi) - math.pi)); line += f"   {k}: {a:.0f} degrees off, {math.hypot(t[0]-x, t[1]-y):.0f} u"; (p['kind'] == 'hot' and k == 'you') and miss.append(a)
    print(line)
print({k: f'{v[0]} of {v[1]} called hot' for k, v in tab.items()}); print('really hot, called hot: average miss', round(sum(miss)/max(1, len(miss))), 'degrees, n', len(miss), '(guessing is 90)')
