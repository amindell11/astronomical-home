"""Five clocks, no ships. Does hearing each other's shots lock them, and can a player's shots set the beat?
A shot you hear nudges your clock toward 'now is the top'. Nobody reads anybody's clock."""
import numpy as np, sys
DT=.02
def run(seed,K,Kp=None,player=None,T=60,n=5,burst=3,spread=.12,base=2.0,latency=.0):
    r=np.random.default_rng(seed); per=base*(1+spread*(r.random(n)*2-1)); ph=r.random(n)*2*np.pi; Kp=K if Kp is None else Kp
    shots=[]; last=np.full(n,-9.0); P=[]; pt=list(player or []); 
    for k in range(int(T/DT)):
        t=k*DT; ph=ph+2*np.pi*DT/per; d=np.zeros(n)
        up=np.cos(ph)>np.cos(2*np.pi*.125)   # open a quarter of the time
        for i in range(n):
            if up[i] and t-last[i]>=.16: last[i]=t; shots.append((t,i+1)); d+=np.where(np.arange(n)!=i,K*np.sin(-ph),0)
        while pt and pt[0]<=t: pt.pop(0); shots.append((t,0)); d+=Kp*np.sin(-ph)
        ph=ph+d; P.append(ph.copy())
    return shots,np.array(P),per
def R(P): return np.abs(np.exp(1j*P).mean(1))
if __name__=='__main__':
    S=range(200)
    for K in (0,.02,.05,.1,.2):
        L=[]; 
        for s in S: 
            q=R(run(s,K)[1]); L.append(q[-500:].mean())
        print(f'K={K}: togetherness in the last 10 s, median {np.median(L):.2f}, 10th pct {np.percentile(L,10):.2f}')
    K=.05; print('\nplayer fires for 20 s from t=20, then stops. Share of 200 where the crew sits on the player beat at 38-40 s, and 5 and 10 s after stopping')
    for tempo in (1.0,1.4,1.7,2.0,2.3,2.6,3.0):
        for kind in ('rhythm','random'):
            res=[]
            for s in S:
                r=np.random.default_rng(9000+s); n=int(20/tempo)*3
                pl=sorted([20+i*tempo+j*.16 for i in range(int(20/tempo)) for j in range(3)] if kind=='rhythm' else list(20+20*r.random(n)))
                P=run(s,K,player=pl,T=55)[1]; ref=lambda t:2*np.pi*(t-20.16)/tempo
                def on(t0): 
                    ks=np.arange(int(t0/DT),int((t0+2)/DT)); return np.cos(P[ks]-ref(ks*DT)[:,None]).mean()>.7
                res.append([on(38),on(45),on(50)])
            print(f'  every {tempo} s {kind:7}', (np.mean(res,0)*100).round().astype(int))
