import json, collections

for brain in ['orig', 'habit']:
    rows = [json.loads(l) for l in open(f'carry_habit_out/{brain}_690601.jsonl')]
    print('==', brain, len(rows), 'rows')
    for arm in ['carry', 'empty', 'sit']:
        v = [r for r in rows if r['arm'] == arm]
        if not v: continue
        print(' ', arm.ljust(6), 'crews fight', sum(r['first'] is not None for r in v), '/', len(v),
              dict(collections.Counter(r['first']['who'] for r in v if r['first'])),
              'firstT med', sorted(r['first']['t'] for r in v if r['first'])[len([r for r in v if r['first']])//2] if any(r['first'] for r in v) else None,
              'you alive', sum(r['alive'] for r in v), 'meanTaken', round(sum(r['taken'] for r in v) / len(v)),
              'hitsOnYou', sum(r['you'] for r in v), 'shipsLost', [sum(r['lost'][i] for r in v) for i in range(3)],
              'leftMid', sum(bool(r['left']) and abs(r['left']['x'] + 36) < 25 and abs(r['left']['y'] - 14) < 25 for r in v))
