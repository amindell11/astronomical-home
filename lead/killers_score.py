import json,glob,collections as c,random,sys
random.seed(2)
for tag in sys.argv[1:]:
    R=[json.loads(l) for f in sorted(glob.glob(f'killers{tag}/*.jsonl')) for l in open(f)]; D={(r['arm'],r['seed']):r for r in R}
    S=sorted({r['seed'] for r in R if ('sit',r['seed']) in D}); print('\n#####',tag or 'old rules',len(S),'maps')
    for arm in ('carry','empty','sit'):
        A=[D[arm,s] for s in S if (arm,s) in D]
        if not A: continue
        print('==',arm,'| crews fight',sum(r['first'] is not None for r in A),'| you alive',sum(r['alive'] for r in A),'| who first',dict(c.Counter(r['first']['who'] for r in A if r['first'])))
        for who in ('shoal','veil','bastion'):
            K=[k for r in A for k in r['K'] if k['who']==who]; dead=[k for k in K if k['dead']]; last=c.Counter(k['last'].split(':')[0] if k['last'] else '-' for k in dead)
            print(f"   {who:8} {len(dead)}/{len(K)} dead, last blow {dict(last)}")
    if ('empty',S[0]) in D:
        for b in ('empty','sit'):
            d=[(D['carry',s]['first'] is not None)-(D[b,s]['first'] is not None) for s in S]; q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); print('carry -',b,f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]")
