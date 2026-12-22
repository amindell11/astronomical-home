import json, glob, sys, random, statistics as st
random.seed(2)
D = {}
for tag in sys.argv[1].split(','):
    for f in glob.glob(f'job19/{tag}_*.jsonl'):
        for l in open(f):
            r = json.loads(l); D[r['hands'], r['arm'], r['seed']] = r
hands_list = sorted({k[0] for k in D}); arms = sorted({k[1] for k in D})
print('arms:', ', '.join(arms))
for hd in hands_list:
    S = sorted({s for (h, a, s) in D if h == hd and all((hd, q, s) in D for q in arms)})
    print(f"\n== {hd}: {len(S)} full maps")
    print(f"{'arm':10s} {'ok':>4s} {'alive':>5s} {'reachedRings':>12s} {'veilRing':>8s} {'medTaken':>8s} {'medDoneT':>8s} {'warBV':>5s}")
    for a in arms:
        v = [D[hd, a, s] for s in S]
        okT = [r['doneT'] for r in v if r['ok']]
        print(f"{a:10s} {sum(r['ok'] for r in v):4d} {sum(r['alive'] for r in v):5d} {sum(r['ringsAt'] is not None for r in v):12d} "
              f"{sum(r['ringGot'].get('veil',0)>=3 for r in v):8d} {st.median(r['taken'] for r in v):8.0f} "
              f"{(st.median(okT) if okT else float('nan')):8.0f} {sum(r['warBV'] for r in v):5d}")
    def ci(a, b, f):
        d = [f(D[hd, a, s]) - f(D[hd, b, s]) for s in S]
        q = sorted(sum(random.choice(d) for _ in d) / len(d) for _ in range(4000))
        return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
    for a, b in [('warfirst', 'job'), ('warfirst', 'tripwait'), ('job', 'tripwait')]:
        if a in arms and b in arms:
            print(f"  {a} - {b}: ok {ci(a,b,lambda r: r['ok'])}  alive {ci(a,b,lambda r: r['alive'])}")
    for a in arms:
        v = [D[hd,a,s] for s in S if D[hd,a,s].get('atRings')]
        if v:
            ba = [r['atRings']['bastionAlive'] for r in v]; bw = [r['atRings']['bastionAway'] for r in v if r['atRings']['bastionAway'] is not None]
            va = [r['atRings']['veilAlive'] for r in v]; vw = [r['atRings']['veilAway'] for r in v if r['atRings']['veilAway'] is not None]
            print(f"  {a} at rings-start: Bastion alive median {st.median(ba):.0f}/4, away-from-home median {(st.median(bw) if bw else float('nan')):.0f}u | Veil alive {st.median(va):.0f}/4, away {(st.median(vw) if vw else float('nan')):.0f}u  (n={len(v)} reached rings)")
    wf = [D[hd,'warfirst',s] for s in S] if 'warfirst' in arms else []
    if wf:
        print(f"  warfirst: died before rings {sum(r['ringsAt'] is None and not r['alive'] for r in wf)}/{len(S)}, war started {sum(r['warBV'] for r in wf)}, ok given war {sum(r['ok'] and r['warBV'] for r in wf)}/{max(1,sum(r['warBV'] for r in wf))}")
        for a in arms:
            v = [D[hd,a,s] for s in S]
            rt = [r['ringTaken'].get('veil') for r in v if r['ringTaken'].get('veil') is not None]
            if rt: print(f"  {a}: veil-ring damage median {st.median(rt):.0f} (n={len(rt)} completed rings)")
