import json,glob,math,random
R=random.Random(4)
for f in ['bastion','shoal','veil']:
    d={(r['rule'],r['way'],r['seed']):r for g in glob.glob(f'arrive/{f}_*.jsonl') for r in map(json.loads,open(g))}
    S=[s for s in sorted({k[2] for k in d}) if sum(k[2]==s for k in d)==9]
    if not S: continue
    L=lambda r,p,I,k='taken': math.log((1+sum(d[r,p,s][k] for s in I))/(.5+sum(d[r,p,s]['kills'] for s in I)))
    def ci(g):
        v=sorted(g([R.choice(S) for _ in S]) for _ in range(2000)); return f'{g(S):+.2f} [{v[50]:+.2f}, {v[1949]:+.2f}]'
    print(f, len(S),'seeds, unfinished',sum(not d[k]['done'] for k in d))
    for r in ['today','seen','full']:
        print('  ',r.ljust(6),' '.join(f"{p}: {math.exp(L(r,p,S)):.0f}/kill, {sum(sum(d[r,p,s]['errs']) for s in S)/max(1,sum(len(d[r,p,s]['errs']) for s in S)):.0f} u off, {sum(d[r,p,s]['quiet'] for s in S)/len(S):.0f} s quiet |" for p in ['stay','back','on']))
    for r in ['seen','full']:
        for p in ['back','on']:
            for k in ['taken','hull']: print('   ',r,p,k,'move pays, over today:',ci(lambda I:(L(r,'stay',I,k)-L(r,p,I,k))-(L('today','stay',I,k)-L('today',p,I,k))),' on its own:',ci(lambda I:L(r,'stay',I,k)-L(r,p,I,k)))
    print('    full, back against on:',ci(lambda I:L('full','on',I)-L('full','back',I)))
