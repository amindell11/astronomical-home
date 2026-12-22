import json, glob, sys, random, collections as c, statistics as st
random.seed(2)
D = {}
for tag in sys.argv[1].split(','):
 for f in glob.glob(f'{tag}_*.jsonl'):
    for l in open(f):
        r = json.loads(l); D[r['arm'], r['seed']] = r
arms = sorted({a for a, s in D})
S = sorted({s for a, s in D if all((q, s) in D for q in arms)})
print(len(S), 'full maps; arms:', ', '.join(arms))
def hits(r, p):
    return r['pair'][p[0]] + r['pair'][p[1]]
def both(r, p):
    return r['pair'][p[0]] > 0 and r['pair'][p[1]] > 0
P = {'BS': ('bs', 'sb'), 'BV': ('bv', 'vb'), 'SV': ('sv', 'vs')}
hdr = f"{'arm':20s} {'BSwar':>5s} {'BS2w':>5s} {'BShit':>6s} {'BVwar':>5s} {'BV2w':>5s} {'BVhit':>6s} {'SVwar':>5s} {'alive':>5s} {'lostB':>5s} {'lostS':>5s} {'lostV':>5s} {'bExc':>5s} {'hook':>4s}"
print(hdr)
for a in arms:
    v = [D[a, s] for s in S]
    if not v: continue
    print(f"{a:20s} {sum(hits(r,P['BS'])>0 for r in v):5d} {sum(both(r,P['BS']) for r in v):5d} "
          f"{st.mean(hits(r,P['BS']) for r in v):6.1f} {sum(hits(r,P['BV'])>0 for r in v):5d} {sum(both(r,P['BV']) for r in v):5d} "
          f"{st.mean(hits(r,P['BV']) for r in v):6.1f} {sum(hits(r,P['SV'])>0 for r in v):5d} {sum(r['alive'] for r in v):5d} "
          f"{st.mean(r['lost']['bastion'] for r in v):5.1f} {st.mean(r['lost']['shoal'] for r in v):5.1f} {st.mean(r['lost']['veil'] for r in v):5.1f} "
          f"{st.mean(r['bExc'] for r in v):5.0f} {sum(r['hooked'] is not None for r in v):4d}")
def ci(a, b, f):
    d = [f(D[a, s]) - f(D[b, s]) for s in S]
    q = sorted(sum(random.choice(d) for _ in d) / len(d) for _ in range(4000))
    return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
pairs = [('blanketshoal', 'blanketshoaldull', 'BS'), ('blanketveil', 'blanketveildull', 'BV'), ('deckdinner', 'deckempty', 'BS'), ('blanketshoal', 'blanketshoalempty', 'BS'),
         ('blanketveil', 'blanketveilempty', 'BV'), ('flaredeck', 'flareempty', 'BV'),
         ('deckdinner', 'sit', 'BS'), ('blanketshoal', 'sit', 'BS'), ('blanketveil', 'sit', 'BV'), ('flaredeck', 'sit', 'BV')]
for a, b, p in pairs:
    if a in arms and b in arms:
        print(f"{a} - {b}: {p} war {ci(a, b, lambda r: hits(r, P[p]) > 0)}  both-ways {ci(a, b, lambda r: both(r, P[p]))}  alive {ci(a, b, lambda r: r['alive'])}")
for a in arms:
    v = [D[a, s] for s in S]
    bs_first = [r['first'].get('BS') for r in v if 'BS' in r['first']]
    bv_first = [r['first'].get('BV') for r in v if 'BV' in r['first']]
    if bs_first: print(a, 'BS first-hit median', st.median(bs_first))
    if bv_first: print(a, 'BV first-hit median', st.median(bv_first))
for a, p in [('deckdinner','BS'), ('blanketshoal','BS'), ('blanketveil','BV'), ('borrowveil','BV'), ('borrowguard','BS')]:
    if a not in arms: continue
    d = [D[a,s]['first'][p] - D[a,s]['droppedAt'] for s in S if p in D[a,s]['first'] and D[a,s]['droppedAt'] is not None]
    bothN = sum(1 for s in S if both(D[a,s], P[p]))
    if d: print(f"{a}: drop->first {p} hit median {st.median(d):.1f}s (n={len(d)}, before-drop {sum(x<0 for x in d)}, within5 {sum(0<=x<=5 for x in d)}), both-ways {bothN}/{len(S)}")
print('killed-by (dead pilots):')
for a in arms:
    cc = c.Counter()
    for s in S:
        r = D[a, s]
        if not r['alive'] and r['bill']:
            cc[max(r['bill'], key=r['bill'].get)] += 1
    if cc: print(' ', a, dict(cc))
