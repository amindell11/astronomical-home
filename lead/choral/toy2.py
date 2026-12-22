from toy import *
S=range(120); K=.1
def share(n,Kp,tempo,kind):
    res=[]
    for s in S:
        r=np.random.default_rng(9000+s); m=int(20/tempo)*3
        pl=sorted([20+i*tempo+j*.16 for i in range(int(20/tempo)) for j in range(3)] if kind=='rhythm' else list(20+20*r.random(m)))
        P=run(s,K,Kp=Kp,player=pl,T=52,n=n)[1]; f=lambda t0:np.cos(P[int(t0/DT):int((t0+2)/DT)]-(2*np.pi*(np.arange(int(t0/DT),int((t0+2)/DT))*DT-20.16)/tempo)[:,None]).mean()>.7
        res.append([f(38),f(45),f(50)])
    return (np.mean(res,0)*100).round().astype(int)
print('on the player beat: at the end of 20 s of firing, 5 s later, 10 s later (percent). random = same shots, random times')
for n in (1,2,5):
    for Kp in (.1,.2,.4):
        for tempo in (1.7,2.0,2.3,2.6):
            print(f'{n} ships, player {Kp/K:.0f}x as loud, every {tempo} s: rhythm {share(n,Kp,tempo,"rhythm")}  random {share(n,Kp,tempo,"random")}',flush=True)
