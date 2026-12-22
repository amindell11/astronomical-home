import json, glob, sys, random, statistics as st
random.seed(2)
D = {}
for tag in sys.argv[1].split(','):
    for f in glob.glob(f'delivery/{tag}_*.jsonl'):
        for l in open(f):
            r = json.loads(l); D[r['arm'], r['seed']] = r
arms = sorted({a for a, s in D})
S = sorted({s for a, s in D if all((q, s) in D for q in arms)})
print(len(S), 'full maps')
def phase(r, *names):
    return sum(v for k, v in r['phaseTaken'].items() if any(nm in k for nm in names))
for a in arms:
    v = [D[a, s] for s in S]
    print(f"\n{a}: alive {sum(r['alive'] for r in v)}/{len(S)}  exited {sum(r['exitT'] is not None and r['alive'] for r in v)}  medTaken {st.median(r['taken'] for r in v):.0f}")
    print(f"   phase damage medians: towIn {st.median(phase(r,'towto:gift','fetch:gift') for r in v):.0f}  exit/go {st.median(phase(r,':go') for r in v):.0f}  stealTow {st.median(phase(r,'steal') for r in v):.0f}  cross {st.median(r['crossTaken'] or 0 for r in v):.0f}")
    p20 = [r['giftInPileAt']['p20'] for r in v if r['giftInPileAt'].get('p20')]
    if p20: print(f"   gift at +20s: inPile {sum(x['inPile'] for x in p20)}/{len(p20)}  giftHome med {st.median(x['giftHome'] for x in p20):.0f}  nearGift med {st.median(x['nearGift'] for x in p20):.0f}")
    sc = [r['settleCensus'] for r in v if r['settleCensus']]
    if sc: print(f"   settle: guards<=10u per hatch med {[st.median(x['perHatch'][i] for x in sc) for i in range(3)]}  nearestGuard med {[st.median(x.get('nearestGuard', [999,999,999])[i] for x in sc) for i in range(3)]}  giftDrift med {st.median(x['giftDrift'] for x in sc):.0f}u (n={len(sc)})")
    if any(r['stealWakeMax'] for r in v): print(f"   steal wake: ship-sec med {st.median(r['stealWakeSec'] for r in v):.1f}  maxShips med {st.median(r['stealWakeMax'] for r in v):.0f}")
def ci(a, b, f, scale=100):
    d = [f(D[a, s]) - f(D[b, s]) for s in S]
    q = sorted(sum(random.choice(d) for _ in d) / len(d) for _ in range(4000))
    return f"{scale*sum(d)/len(d):+.0f} [{scale*q[100]:+.0f}, {scale*q[3899]:+.0f}]" if scale == 100 else f"{sum(d)/len(d):+.1f} [{q[100]:+.1f}, {q[3899]:+.1f}]"
pairs = [('shoal-deliver', 'shoal-deliver-dull'), ('shoal-deliver', 'shoal-empty'), ('shoal-stealback', 'shoal-steal'),
         ('bastion-gift', 'bastion-giftoff'), ('bastion-gift', 'bastion-empty')]
for a, b in pairs:
    if a in arms and b in arms:
        print(f"{a} - {b}: alive&exited {ci(a,b,lambda r: r['alive'] and r['exitT'] is not None)}  taken {ci(a,b,lambda r: r['taken'],1)}")
if 'shoal-stealback' in arms and 'shoal-steal' in arms:
    print('stealback - steal: stealWakeSec', ci('shoal-stealback', 'shoal-steal', lambda r: r['stealWakeSec'], 1))
if 'bastion-gift' in arms and 'bastion-giftoff' in arms:
    print('gift - giftoff: crossTaken', ci('bastion-gift', 'bastion-giftoff', lambda r: r['crossTaken'] or 0, 1),
          ' midHatchNearestGuard', ci('bastion-gift', 'bastion-giftoff', lambda r: ((r['settleCensus'] or {}).get('nearestGuard') or [0, 999, 0])[1], 1))
