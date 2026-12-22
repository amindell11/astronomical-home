import json, sys

rows = json.load(open(sys.argv[1]))

def med(v):
    v = sorted(x for x in v if x is not None)
    return v[len(v)//2] if v else None

for brain in ['orig', 'habit']:
    for style in ['steady', 'jerk']:
        for tow in [True, False]:
            r = [x for x in rows if x['brain'] == brain and x['style'] == style and x['tow'] == tow]
            print(brain, style, 'tow', tow, 'reached', sum(x['reached'] for x in r), '/', len(r),
                  'veilShotMaps', sum(x['shotsAt'] > 0 for x in r), 'gunHitMaps', sum(x['gunHits'] > 0 for x in r),
                  'medGunHits', med([x['gunHits'] for x in r]), 'medShots', med([x['shotsAt'] for x in r]),
                  'medPeakSeen', med([x['peakDoubtSeen'] for x in r]), 'seenMaps', sum(x['seenSecs'] > 0 for x in r))
print('paired habit tow steady vs jerk (gunHits, shotsAt, peakSeen) | orig steady:')
for seed in sorted({x['seed'] for x in rows}):
    s = [x for x in rows if x['seed'] == seed and x['brain'] == 'habit' and x['style'] == 'steady' and x['tow']][0]
    j = [x for x in rows if x['seed'] == seed and x['brain'] == 'habit' and x['style'] == 'jerk' and x['tow']][0]
    o = [x for x in rows if x['seed'] == seed and x['brain'] == 'orig' and x['style'] == 'steady' and x['tow']][0]
    print(seed, (s['gunHits'], s['shotsAt'], s['peakDoubtSeen']), (j['gunHits'], j['shotsAt'], j['peakDoubtSeen']),
          'origsteady', (o['gunHits'], o['shotsAt'], o['peakDoubtSeen']))
