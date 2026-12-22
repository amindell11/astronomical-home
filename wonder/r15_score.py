import json, sys, collections, statistics as st

D = collections.defaultdict(list)
for fn in sys.argv[1:]:
    for l in open(fn):
        r = json.loads(l)
        if 'err' in r:
            print('ERR', r); continue
        D[r['f'], r['brain'], r['pilot']].append(r)

for f in ['bastion', 'shoal', 'veil']:
    print('==', f)
    for b in ['ctrl', 'variant', 'ctrlN', 'variantN', 'today', 'newauth']:
        cells = []
        for p in ['behind', 'behind10', 'burn', 'noseaway', 'throw', 'missile']:
            v = D[f, b, p]
            if not v:
                cells.append(f"{p}: -"); continue
            ok = 100 * sum(r['ok'] for r in v) / len(v)
            cells.append(f"{p}: {ok:.0f}%/{len(v)}")
        print(' ', b.ljust(8), '  '.join(cells))
    # firing geometry for behind rows
    for b in ['ctrl', 'variant', 'ctrlN', 'variantN', 'newauth']:
        for p in ['behind', 'behind10']:
            v = [r for r in D[f, b, p] if r.get('fireN')]
            if v:
                print('   where', b, p, 'front%', round(st.median(r['fireFrontPct'] for r in v)),
                      'rear%', round(st.median(r['fireRearPct'] for r in v)),
                      'rangeMed', round(st.median(r['fireRangeMed'] for r in v)),
                      'hits f/s/b med', round(st.median(r['hf'] for r in v)), round(st.median(r['hs'] for r in v)), round(st.median(r['hb'] for r in v)),
                      'kt', st.median(r['kt'] for r in v))
