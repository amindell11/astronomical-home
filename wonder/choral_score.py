# Choral scorer: python choral_score.py tag1,tag2 [--kind q12|q34]
import json, sys, glob, math, random
from statistics import median

tags = sys.argv[1].split(',')
rows = []
for tag in tags:
    for f in sorted(glob.glob(f'choral/{tag}_*.jsonl')):
        if 'shots_' in f: continue
        rows += [json.loads(l) for l in open(f) if l.strip()]
by = {}
for r in rows: by.setdefault(r['arm'], {})[r['seed']] = r

def R_of(times, period, anchor=0.0):
    if len(times) < 4: return None
    sx = sum(math.cos(2*math.pi*((t-anchor)/period % 1)) for t in times)
    sy = sum(math.sin(2*math.pi*((t-anchor)/period % 1)) for t in times)
    return math.hypot(sx, sy)/len(times)

def best_R(times, lo=1.5, hi=2.6):
    if len(times) < 6: return (None, None)
    best = (0, None)
    p = lo
    while p <= hi:
        v = R_of(times, p)
        if v and v > best[0]: best = (v, p)
        p += 0.02
    return best

def windows_R(times, t_end, win=10):
    out = []
    t0 = 0
    while t0 + win <= max(t_end, win):
        seg = [t for t in times if t0 <= t < t0+win]
        v, p = best_R(seg)
        out.append((t0, v, p, len(seg)))
        t0 += win
    return out

def lock_time(r):
    ws = windows_R(r['enemyShots'], r['t'])
    for i, (t0, v, p, n) in enumerate(ws):
        if v and v >= 0.7 and all((w[1] or 0) >= 0.6 for w in ws[i:]):
            return t0
    return None

def boot_ci(diffs, n=2000, seed=1):
    if len(diffs) < 3: return (None, None)
    rnd = random.Random(seed); ms = []
    for _ in range(n):
        s = [diffs[rnd.randrange(len(diffs))] for _ in diffs]
        ms.append(sum(s)/len(s))
    ms.sort(); return (ms[int(.025*n)], ms[int(.975*n)])

def paired(a, b, key, label):
    A, B = by.get(a, {}), by.get(b, {})
    seeds = sorted(set(A) & set(B))
    if not seeds: print(f'{label}: no paired seeds'); return
    ds = [ (A[s][key] if not callable(key) else key(A[s])) - (B[s][key] if not callable(key) else key(B[s])) for s in seeds]
    lo, hi = boot_ci(ds)
    print(f'{label}: n={len(seeds)} median diff {median(ds):+.2f} mean {sum(ds)/len(ds):+.2f} CI [{lo:+.2f},{hi:+.2f}]' if lo is not None else f'{label}: n={len(seeds)} median diff {median(ds):+.2f}')

print(f'{len(rows)} rows, arms: {sorted(by)}')
for arm in sorted(by):
    rs = list(by[arm].values())
    lastR = [best_R([t for t in r['enemyShots'] if t >= r['t']*2/3])[0] for r in rs]
    lastR = [v for v in lastR if v]
    locks = [lock_time(r) for r in rs]
    print(f"{arm}: n={len(rs)} alive {sum(r['alive'] for r in rs)} t med {median([r['t'] for r in rs]):.0f} "
          f"taken med {median([r['taken'] for r in rs]):.0f} kills med {median([r['kills'] for r in rs]):.0f} "
          f"rockKills tot {sum(r['rockKills'] for r in rs)}/{sum(r['enemies'] for r in rs)} "
          f"eShots med {median([r['nEnemyShots'] for r in rs]):.0f} hShots med {median([r['nHeroShots'] for r in rs]):.0f} "
          f"R_lastThird med {median(lastR):.2f} lockT {[l for l in locks if l is not None] and median([l for l in locks if l is not None])} locked {sum(l is not None for l in locks)}/{len(rs)}")

# Q2 conducting detail
for arm in sorted(by):
    rs = list(by[arm].values())
    if not rs or not rs[0].get('Tc'): continue
    Tc = rs[0]['Tc']
    during = [R_of([t for t in r['enemyShots'] if 8 <= t < 28], Tc) for r in rs]
    after = [best_R([t for t in r['enemyShots'] if 28 <= t < 38]) for r in rs]
    late = [best_R([t for t in r['enemyShots'] if 38 <= t < 55]) for r in rs]
    d = [v for v in during if v]
    a_ok = [p for v, p in after if v and v >= 0.5]
    print(f"{arm} Tc={Tc}: R@Tc during med {median(d):.2f} | 28-38s best period med "
          f"{median(a_ok) if a_ok else None} (R>=.5 in {len(a_ok)}/{len(rs)}) | 38-55s periods {[p for v,p in late if v and v>=0.5][:8]}")

paired('choral-fight', 'deaf-fight', 'nEnemyShots', 'Q1 shots choral-deaf')
for lv in ('best10', 'typical'):
    paired(f'choral-listen-{lv}', f'choral-shift-{lv}', 'taken', f'Q3 taken listen-shift {lv}')
    paired(f'choral-listen-{lv}', f'choral-shift-{lv}', 'kills', f'Q3 kills listen-shift {lv}')
    paired(f'choral-conductuse-{lv}', f'choral-listen-{lv}', 'taken', f'Q4 taken conductuse-listen {lv}')
