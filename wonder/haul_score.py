import json, glob, sys, random, statistics as st, collections as c
random.seed(2)
D = {}
for tag in sys.argv[1].split(','):
    for f in glob.glob(f'haul/{tag}_*.jsonl'):
        for l in open(f):
            r = json.loads(l); D[r['arm'], r['seed']] = r
arms = sorted({a for a, s in D})
S = sorted({s for a, s in D if all((q, s) in D for q in arms)})
print(len(S), 'full maps')
for a in arms:
    v = [D[a, s] for s in S]
    oc = c.Counter(r['outcome'] for r in v)
    print(f"{a:22s} {dict(oc)}  hooked {sum(r['firstHook'] is not None for r in v)}/{len(S)}  ropeSec med {st.median(r['ropeSec'] for r in v):.1f}  stretch med {st.median(r['ropeStretch'] for r in v):.1f}  steer med {st.median([r['steer'] for r in v if r['steer'] is not None] or [0]):+.2f}  taken med {st.median(min(r['taken'],400) for r in v):.0f}")
def ci(a, b, f):
    d = [f(D[a, s]) - f(D[b, s]) for s in S]
    q = sorted(sum(random.choice(d) for _ in d) / len(d) for _ in range(4000))
    return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
esc = lambda r: r['outcome'] == 'exited'
for p in ('shoot', 'rock', 'drag', 'bait'):
    a = 'kidnap-' + p
    if a in arms: print(f"{a} - kidnap-passive: exited {ci(a,'kidnap-passive',esc)}  stripped {ci(a,'kidnap-passive',lambda r: r['outcome']=='stripped')}")
for a, b in [('kidnap-passive', 'shootonly-passive'), ('kidnap-passive', 'hooknowant-passive'), ('kidnap-bait', 'hooknowant-bait')]:
    if a in arms and b in arms: print(f"{a} - {b}: exited {ci(a,b,esc)}  hooked {ci(a,b,lambda r: r['firstHook'] is not None)}")
best = max((D[a, s] for a in arms for s in S if a == 'kidnap-passive'), key=lambda r: r['ropeStretch'], default=None)
if best: print('strip seed suggestion (longest passive stretch):', best['seed'], 'firstHook', best['firstHook'], 'stretch', best['ropeStretch'], best['outcome'])
