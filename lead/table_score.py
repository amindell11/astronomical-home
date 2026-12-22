import json,glob,sys,collections,statistics as st
tag=sys.argv[1]; D=collections.defaultdict(list)
for f in glob.glob(f'table/{tag}_*.jsonl'):
    for l in open(f): r=json.loads(l); D[r['kind'],r['f'],r['p']].append(r)
P=['burn','coast','missile','throw','noseaway','shoot','backoff','behind']
for k in ['new','today']:
    print(k.ljust(9),''.join(p.rjust(10) for p in P))
    for f in ['bastion','shoal','veil']:
        print(f.ljust(9),''.join((f"{100*sum(r['ok'] for r in D[k,f,p])/len(D[k,f,p]):.0f}%" if D[k,f,p] else '-').rjust(10) for p in P),' n',len(D[k,f,'burn']))
        if len(sys.argv)>2: print(' '*9,''.join((f"{st.median(r['t'] for r in D[k,f,p]):.0f}s {sum(r['taken'] for r in D[k,f,p])/len(D[k,f,p]):.0f}d" if D[k,f,p] else '-').rjust(10) for p in P))
