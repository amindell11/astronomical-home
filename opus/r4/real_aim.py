"""How often do real shots land? Reads the game's own run log, prints totals only. usage: python real_aim.py <run-records.jsonl>
Only runs with the Lasers gun (the one Petri's pilots carry). A minute counts when at least one enemy was alive. The log has hits, not shots, so this is hits a minute, not accuracy.
Owner flights and agent test runs cannot be told apart in this log."""
import json, sys
R = [json.loads(l) for l in open(sys.argv[1], encoding='utf8') if l.strip()]; q = lambda a, p: sorted(a)[int(p * (len(a) - 1))]
for name, keep in (('all', lambda r: True), ('builds marked as playtests', lambda r: 'playtest' in json.dumps(r.get('buildIdentity') or '').lower()), ('no weapon mods', lambda r: not r.get('mods'))):
    v = []; H = M = KK = DM = 0
    for r in R:
        if (r.get('player') or {}).get('primary') != 'Lasers' or not keep(r): continue
        end = r.get('secondsSurvived') or 0; S = sorted((s['spawnSeconds'], min(end, s['spawnSeconds'] + s['aliveSeconds'])) for s in r.get('spawns') or [] if s['spawnSeconds'] >= 0)
        busy = 0; e = 0
        for a, b in S: busy += max(0, b - max(a, e)); e = max(e, b)
        if busy < 45: continue
        h = sum(d['hits'] for d in r.get('dealt') or [] if d['kind'] == 'Laser'); dm = sum(d['total'] for d in r.get('dealt') or [] if d['kind'] == 'Laser'); H += h; M += busy / 60; DM += dm; KK += sum(bool(s.get('killedByPlayer')) for s in r['spawns']); v.append(60 * h / busy)
    if v: print(f'{name:28s} {len(v):3d} runs, {M:4.0f} minutes with an enemy alive: laser hits a minute {H/M:4.1f} overall, by run {q(v,.1):.0f} / {q(v,.25):.0f} / {q(v,.5):.0f} / {q(v,.75):.0f} / {q(v,.9):.0f} (10, 25, 50, 75, 90%), damage a hit {DM/max(1,H):.1f}, kills a minute {KK/M:.1f}')
