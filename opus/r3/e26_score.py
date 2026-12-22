import json, glob, random
R = random.Random(26)
for f in sorted(glob.glob('e26_held_*.jsonl')):
    D = {}
    for l in open(f): r = json.loads(l); D[r['rule'], r['site'], r['seed']] = r['work']
    S = [s for s in sorted({k[2] for k in D}) if all((a, b, s) in D for a in ('seen', 'today') for b in ('far', 'here'))]
    def m(a, b, I): v = [x for s in I for x in D[a, b, s]]; return sum(v) / max(1, len(v))
    def ci(g): v = sorted(g([R.choice(S) for _ in S]) for _ in range(4000)); return f'{g(S):+.1f} s [{v[100]:+.1f}, {v[3899]:+.1f}]'
    print(f, len(S), 'maps', S[0], 'to', S[-1])
    for a in ('seen', 'today'):
        for b in ('far', 'here'): v = sorted(x for s in S for x in D[a, b, s]); print(f"   {a:6}{b:5} undisturbed work per gap: mean {sum(v)/len(v):4.1f} s   median {v[len(v)//2]:4.1f}   at least 10 s in {100*sum(x >= 10 for x in v)/len(v):3.0f}% of {len(v)} gaps")
    print('   far, seen minus today', ci(lambda I: m('seen', 'far', I) - m('today', 'far', I)), '  minus the same when you stay', ci(lambda I: m('seen', 'far', I) - m('today', 'far', I) - m('seen', 'here', I) + m('today', 'here', I)))
