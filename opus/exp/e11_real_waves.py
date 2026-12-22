"""E11. Is 'no time to be ignorant' true of the real game or only of Petri? Reads the game's own run log, prints aggregates only.
usage: python e11_real_waves.py <run-records.jsonl>
Squad = ships arriving within 1 s of each other. Survival times count ships and squads still alive when the run ended as 'at least this long' (Kaplan-Meier), so long fights are not dropped.
Runs under 45 s or with no recorded enemies are left out. Owner flights and agent test runs cannot be told apart in this log."""
import json, sys, collections, bisect
runs = [json.loads(l) for l in open(sys.argv[1], encoding='utf8') if l.strip()]
def pct(a, ps=(.1, .25, .5, .75, .9)):
    a = sorted(a); return ' / '.join(f'{a[min(len(a)-1, int(p*len(a)))]:.0f}' for p in ps) + f'  (n {len(a)})' if a else 'none'
def km(T, ps=(.1, .25, .5, .75, .9)):
    T = sorted(T); n = len(T); s = 1.0; out = {}; i = 0
    while i < len(T):
        t = T[i][0]; d = c = 0
        while i < len(T) and T[i][0] == t: d += T[i][1]; c += 1; i += 1
        s *= 1 - d / n; n -= c
        for p in ps:
            if 1 - s >= p and p not in out: out[p] = t
    return ' / '.join(f'{out[p]:.0f}' if p in out else 'longer' for p in ps) + f'  (n {len(T)}, {sum(e for _, e in T)} ended)'
def look(R, name):
    ships, squads_t, inside, between, arrive_empty, arrivals, sizes = [], [], [], [], 0, 0, []; n = kills = 0; busy = total = 0; at = collections.Counter(); outlive = 0
    for r in R:
        end = r.get('secondsSurvived') or 0
        S = sorted((s['spawnSeconds'], s['spawnSeconds'] + s['aliveSeconds'], bool(s.get('killedByPlayer')), bool(s.get('elite'))) for s in r.get('spawns') or [] if s['spawnSeconds'] >= 0)
        if not S or end < 45: continue
        n += 1; total += end; edges = []; c = 0
        for x in r.get('sectors') or []: c += x['seconds']; edges.append(c)
        dead = lambda s: s[1] < end - 0.5 and not any(abs(s[1] - e) < 0.5 for e in edges)
        squads = [[S[0]]]
        for s in S[1:]: (squads[-1].append(s) if s[0] - squads[-1][-1][0] <= 1 else squads.append([s]))
        for s in S: ships.append((s[1] - s[0], int(dead(s)))) if not s[3] else None; kills += s[2]
        ev = sorted([(s[0], 1) for s in S] + [(min(s[1], end), -1) for s in S]); alive = 0; t0 = 0
        for t, d in ev:
            at[min(alive, 8)] += max(0, t - t0); busy += (t - t0) if alive else 0; t0 = max(t, t0); alive += d
        for i, g in enumerate(squads):
            sizes.append(len(g)); a = g[0][0]
            if not any(s[3] for s in g): squads_t.append((max(s[1] for s in g) - a, int(all(dead(s) for s in g))))
            if i == 0: continue
            prev = [s for h in squads[:i] for s in h]; last = max(s[1] for s in prev); arrivals += 1
            if last <= a:
                arrive_empty += 1; k = bisect.bisect(edges, last - 1); (between if k < len(edges) and edges[k] <= a + 1 else inside).append(a - last)
    print(f'\n== {name}: {n} runs, {arrivals + n} arrivals'); print('percentiles 10 / 25 / 50 / 75 / 90, seconds')
    print('one ship lives                              ', km(ships)); print('a squad lives, arrival to its last ship gone', km(squads_t))
    print(f'arrivals into an empty field                 {100*arrive_empty/arrivals:.0f}% of {arrivals}')
    print('empty field, same sector                    ', pct(inside), f'| 6 to 12 s: {100*sum(5.5<=x<=12.5 for x in inside)/max(1,len(inside)):.0f}%, lull of about 16 s: {100*sum(12.5<x<=22 for x in inside)/max(1,len(inside)):.0f}%, under 5.5: {100*sum(x<5.5 for x in inside)/max(1,len(inside)):.0f}%')
    print('ships shot down per minute with enemies about', f'{60*kills/busy:.1f}'); T = sum(at.values()); print('enemies alive, share of time                ', '  '.join(f'{k}{"+" if k==8 else ""}: {100*at[k]/T:.0f}%' for k in range(9))); print('ships per arrival                           ', '  '.join(f'{k}: {100*sum(x==k for x in sizes)/len(sizes):.0f}%' for k in range(1, 7)))
look(runs, 'all recorded runs'); look([r for r in runs if (r.get('buildIdentity') or {}).get('playtest')], 'builds marked as playtests'); look([r for r in runs if r['endedUtc'] >= '2026-12-10'], 'since 10 December')
