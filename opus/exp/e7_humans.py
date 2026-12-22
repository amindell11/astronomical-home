# E7. Real people strafing under fire (Atari-HEAD: Demon Attack, Phoenix). How learnable is WHERE they go next?
import sys,glob,os,numpy as np
np.random.seed(0)
L={4,12,7,9,15,17};R={3,11,6,8,14,16};F={1,10,11,12,13,14,15,16,17}
def load(p):
    a=[];d=[];e=[]
    with open(p) as f:
        next(f)
        for l in f:
            q=l.split(',',6)
            try: a.append(int(q[5]));d.append(int(q[3]));e.append(q[1])
            except ValueError: a.append(0);d.append(50);e.append(q[1] if len(q)>1 else '')
    a=np.array(a);x=np.where(np.isin(a,list(L)),-1,np.where(np.isin(a,list(R)),1,0));return x,np.isin(a,list(F)),np.array(d)
def runs(x):  # moves: (direction, length), rests removed but their length kept
    i=np.flatnonzero(np.diff(x))+1;s=np.r_[0,i];n=np.diff(np.r_[s,len(x)]);return x[s],n,s
root=sys.argv[1]
for g in ('demon_attack','phoenix'):
    T=[(os.path.basename(p).split('_')[1],)+load(p) for p in sorted(glob.glob(f'{root}/atari_{g}/*.txt'))]
    hz=1000/np.median(np.concatenate([t[3] for t in T]));print(f'\n{g}: {len(T)} trials, players {sorted(set(t[0] for t in T))}, {sum(len(t[1]) for t in T)} steps, median rate {hz:.0f}/s')
    # 1. which way is the next move? online counts over the last 1..3 moves, against always-alternate / always-repeat
    acc={k:[] for k in ('repeat','order1','order2','order3','order3 with lengths')};bits=[]
    seqs=[]
    for who,x,f,d in T:
        v,n,s=runs(x);m=v!=0;v=v[m];n=n[m];seqs.append((who,v,n))
        for name,k,useN in (('order1',1,0),('order2',2,0),('order3',3,0),('order3 with lengths',3,1)):
            C={};ok=[];b=[]
            for i in range(k,len(v)):
                c=tuple(v[i-k:i])+((int(np.log2(n[i-1])),) if useN else ());q=C.setdefault(c,[0.5,0.5]);p=q[1]/(q[0]+q[1]);y=v[i]>0
                if i>60: ok.append((p>0.5)==y);b.append(1+np.log2(p if y else 1-p))
                for z in (0,1): q[z]*=0.99
                q[int(y)]+=1
            acc[name].append(np.mean(ok)); 
            if name=='order2': bits.append(np.mean(b))
        acc['repeat'].append(np.mean(v[1:]==v[:-1]))
    print(' next move left/right, accuracy (0.50 = coin):','  '.join(f'{k} {np.mean(a):.3f}' for k,a in acc.items()),f' | order2 bits per move {np.mean(bits):.3f}')
    # 2. displacement over a horizon, in seconds of full strafe: hold the current input, stand still, or a table learned from the past of this player
    for H in (0.25,0.5,1.0,2.0):
        h=int(H*hz);E={k:[] for k in ('still','hold','own habit','stranger')}
        def feats(x):
            v,n,s=runs(x);age=np.arange(len(x))-np.repeat(s,n);prev=np.repeat(np.r_[0,v[:-1]],n);c=(x+1)*3*6+(prev+1)*6+np.minimum(5,np.log2(age+1)).astype(int);cs=np.r_[0,np.cumsum(x)];y=(cs[np.arange(len(x)-h)+h]-cs[:len(x)-h])/hz;return c[:len(y)],y,x[:len(y)]
        D=[feats(t[1]) for t in T];Q=[]
        for c,y,x in D: Q.append((np.bincount(c,y,54),np.bincount(c,minlength=54)))
        for i,(c,y,x) in enumerate(D):
            k=len(y)//2;a=np.bincount(c[:k],y[:k],54);b=np.bincount(c[:k],minlength=54);own=a/np.maximum(b,1)
            j=[t for t in range(len(T)) if T[t][0]!=T[i][0]]; j=j or [t for t in range(len(T)) if t!=i]; j=j[np.random.randint(len(j))];st=Q[j][0]/np.maximum(Q[j][1],1)
            yy=y[k:];E['still'].append(np.abs(yy).mean());E['hold'].append(np.abs(yy-x[k:]*H).mean());E['own habit'].append(np.abs(yy-own[c[k:]]).mean());E['stranger'].append(np.abs(yy-st[c[k:]]).mean())
        print(f'  {H:4.2f} s ahead, mean miss as share of full reach:','  '.join(f'{k} {np.mean(v)/H:.2f}' for k,v in E.items()))
    # 3. how rhythmic are they? CV of run lengths, 1 = memoryless
    print('  move length s median',round(float(np.median(np.concatenate([n for _,v,n in seqs]))/hz),2),' CV',round(float(np.mean([n.std()/n.mean() for _,v,n in seqs])),2))
