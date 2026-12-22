import json,glob,re,numpy as np
F=['bastion','shoal','veil']; P=['rush','circle','slash','kite','kite49','attackcarrier','guardthing','guardshoot','flank']; D={}
for f in F:
    for p in P:
        for g in glob.glob(f'matrix/{f}_{p}_*.json'):
            for r in json.load(open(g))[p]['rows']: D[f,p,r[0]]=r[1:]
A=range(21001,21065); B=range(22001,22129); S=lambda f,p,X,i=0: np.array([D[f,p,s][i] for s in X])
for name,i in (('denied them and lived',0),('cleared the squad',3)):
    print('\n'+name.upper()); print('policy'.ljust(15)+''.join(f'{f:>16}' for f in F)+'       all (pick maps / held-out maps, %)')
    for p in P: print(p.ljust(15)+''.join(f'{100*S(f,p,A,i).mean():9.0f} /{100*S(f,p,B,i).mean():4.0f}' for f in F)+f'{100*np.mean([S(f,p,A,i).mean() for f in F]):11.0f} /{100*np.mean([S(f,p,B,i).mean() for f in F]):4.0f}')
    pick={f:max(P,key=lambda p:S(f,p,A,i).mean()) for f in F}; fixed=max(P,key=lambda p:sum(S(f,p,A,i).mean() for f in F))
    d=np.array([S(f,pick[f],B,i)-S(f,fixed,B,i) for f in F]); rng=np.random.default_rng(1); b=[d[:,rng.integers(0,d.shape[1],d.shape[1])].mean()*100 for _ in range(5000)]
    print('picked per faction',pick,'| one for all:',fixed); print(f'held out: picked {sum(S(f,pick[f],B,i).sum() for f in F)} vs one for all {sum(S(f,fixed,B,i).sum() for f in F)} of {3*len(B)}, difference {d.mean()*100:+.1f} points [{np.percentile(b,2.5):+.1f}, {np.percentile(b,97.5):+.1f}]')
    best=max(P,key=lambda p:sum(S(f,p,B,i).mean() for f in F)); d=np.array([S(f,pick[f],B,i)-S(f,best,B,i) for f in F]); b=[d[:,rng.integers(0,d.shape[1],d.shape[1])].mean()*100 for _ in range(5000)]; print(f'against the best single policy chosen WITH hindsight on the held-out maps ({best}): {d.mean()*100:+.1f} [{np.percentile(b,2.5):+.1f}, {np.percentile(b,97.5):+.1f}]')
