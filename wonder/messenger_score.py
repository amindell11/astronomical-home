import json

rows = json.load(open('messenger.json'))

def med(v):
    v = sorted(x for x in v if x is not None)
    return v[len(v)//2] if v else None

cap = lambda x: x if x is not None else 35
for ch in ['stay', 'move', 'false', 'block', 'follow']:
    for arm in ['messenger', 'control']:
        r = [x for x in rows if x['choice'] == ch and x['arm'] == arm]
        print(ch, arm, 'n', len(r), 'sorted', sum(x['sorted'] for x in r),
              'leaveT', med([x['leaveT'] for x in r]), 'repAge', med([x['reportAge'] for x in r]),
              'spawnD', med([x['spawnD'] for x in r]),
              'seenCap', med([cap(x['tSeen2']) for x in r]), 'hitCap', med([cap(x['tHit2']) for x in r]),
              'neverHit', sum(1 for x in r if x['tHit2'] is None), 'neverSeen', sum(1 for x in r if x['tSeen2'] is None),
              'blkKill', sum(x['blockKilled'] for x in r), 'heroDead', sum(x['heroDiedBlock'] for x in r),
              'followD', med([x['followDistToExit'] for x in r]), 'aliveEnd', sum(x['heroAlive'] for x in r),
              'repErrEnd', med([x['repErrAtEnd'] for x in r]))
