"""Model the yard steelwork that replaces the stretched boxes and cut-out pictures.
View frame: x right, y down the screen, h toward the player. One call = one painted part."""
import numpy as np,sys
class Kit:
    def __init__(s):s.v=[];s.f=[];s.p=[];s.fam=[];s.n=0;s.bend=None
    def raw(s,V,F,fam):
        V=np.asarray(V,float);F=np.asarray(F)
        c=V[F];nn=np.cross(c[:,1]-c[:,0],c[:,2]-c[:,0])
        if ((c.mean(1)-V.mean(0))*nn).sum()<0:F=F[:,::-1]
        s.v.append(V);s.f.append(F+s.n);s.n+=len(V);s.p.append(np.full(len(F),len(s.fam)));s.fam.append(fam)
    def poly(s,pts,h0,h1,fam,ch=0):
        pts=np.asarray(pts,float);m=len(pts);c=pts.mean(0);rings=[(pts,h0),(pts,h1-ch if ch else h1)]
        if ch:
            a=np.roll(pts,1,0)-pts;b=np.roll(pts,-1,0)-pts;a/=np.linalg.norm(a,axis=1,keepdims=True);b/=np.linalg.norm(b,axis=1,keepdims=True);sn=np.abs(a[:,0]*b[:,1]-a[:,1]*b[:,0])[:,None]
            q=pts+(a+b)*ch/np.maximum(sn,.3);rings.append((q,h1))
        V=np.concatenate([np.c_[r,np.full(m,h)] for r,h in rings]);F=[]
        for k in range(len(rings)-1):
            for i in range(m):j=(i+1)%m;F+=[[k*m+i,k*m+j,k*m+m+j],[k*m+i,k*m+m+j,k*m+m+i]]
        t=ear(rings[-1][0]);o=(len(rings)-1)*m;F+=[[o+a,o+b,o+c_] for a,b,c_ in t]+[[a,c_,b] for a,b,c_ in ear(pts)]
        # winding from the outline's own turn, so concave outlines stay right side out
        ar=np.sum(pts[:,0]*np.roll(pts[:,1],-1)-np.roll(pts[:,0],-1)*pts[:,1]);F=np.array(F)
        if ar<0:F[:len(F)-2*len(t)]=F[:len(F)-2*len(t),::-1]
        V=np.asarray(V);s.v.append(V);s.f.append(F+s.n);s.n+=len(V);s.p.append(np.full(len(F),len(s.fam)));s.fam.append(fam)
    def box(s,x,y,h0,h1,L,W,fam,a=0,ch=0):
        c,d=np.cos(a),np.sin(a);p=np.array([[-L/2,-W/2],[L/2,-W/2],[L/2,W/2],[-L/2,W/2]]);s.poly(p@np.array([[c,d],[-d,c]])+[x,y],h0,h1,fam,ch)
    def bar(s,p,q,w,h0,h1,fam,ext=0,ch=0):
        p,q=np.asarray(p,float),np.asarray(q,float);d=q-p;L=np.linalg.norm(d);m=(p+q)/2;s.box(m[0],m[1],h0,h1,L+2*ext,w,fam,np.arctan2(d[1],d[0]),ch)
    def disc(s,x,y,h0,h1,r,fam,n=20,ch=0,a0=0):
        t=np.arange(n)*2*np.pi/n+a0;s.poly(np.c_[x+r*np.cos(t),y+r*np.sin(t)],h0,h1,fam,ch)
    def tube(s,path,r,fam,n=8):
        P=np.asarray(path,float);V=[];F=[];m=len(P)
        for i,p in enumerate(P):
            t=P[min(i+1,m-1)]-P[max(i-1,0)];t/=np.linalg.norm(t);a=np.cross(t,[0,0,1.]);
            if np.linalg.norm(a)<.1:a=np.array([1.,0,0])
            a/=np.linalg.norm(a);b=np.cross(a,t);rr=r[i] if np.ndim(r) else r
            for k in range(n):q=2*np.pi*(k+.5)/n;V.append(p+rr*(np.cos(q)*a+np.sin(q)*b))
        for i in range(m-1):
            for k in range(n):a,b=i*n+k,i*n+(k+1)%n;F+=[[a,a+n,b],[b,a+n,b+n]]
        F+=[[0,k,k+1] for k in range(1,n-1)];o=(m-1)*n;F+=[[o,o+k+1,o+k] for k in range(1,n-1)];F=np.array(F);V=np.array(V)
        # orient by the first ring
        a,b,c=V[F[0]];nn=np.cross(b-a,c-a)
        if nn@((a+b+c)/3-(P[0]+P[1])/2)<0:F=F[:,::-1]
        s.v.append(V);s.f.append(F+s.n);s.n+=len(V);s.p.append(np.full(len(F),len(s.fam)));s.fam.append(fam)
    def tank(s,p,q,r,fam,n=16):
        p,q=np.asarray(p,float),np.asarray(q,float);u=(q-p)/np.linalg.norm(q-p);k=[(0,.55),(.12,.82),(.32,1)];path=[p+u*r*a for a,_ in k]+[q-u*r*a for a,_ in k[::-1]];s.tube(path,[r*b for _,b in k]+[r*b for _,b in k[::-1]],fam,n)
    def drum(s,p,q,r,pitch=.16,n=18):
        p,q=np.asarray(p,float),np.asarray(q,float);k=2*int(np.linalg.norm(q-p)/pitch)+1;t=np.linspace(0,1,k);s.tube([p+(q-p)*a for a in t],np.where(np.arange(k)%2,r,r-pitch*.3),'wire',n)
    def bolts(s,pts,h,r=.07,fam='dark'):
        for x,y in pts:s.disc(x,y,h-.02,h+.06,r,fam,6)
    def save(s,name,coat=None):
        V=np.concatenate(s.v);F=np.concatenate(s.f);P=np.concatenate(s.p)
        if s.bend:V=s.bend(V)
        M=np.c_[-V[:,0],V[:,2],-V[:,1]]          # sx=-1, sy=1, side=1
        c=M[F];n=np.cross(c[:,1]-c[:,0],c[:,2]-c[:,0]);cv=V[F];nv=np.cross(cv[:,1]-cv[:,0],cv[:,2]-cv[:,0])
        # (x,y,h) with y down is left-handed, so is the model map: winding carries over
        A=np.linalg.norm(n,axis=1)/2;ok=A>1e-7;F,P,n,A=F[ok],P[ok],n[ok],A[ok];n/=2*A[:,None]
        u,inv=np.unique(P,return_inverse=True);assert len(u)==len(s.fam)
        np.savez(name+'.npz',V=M.astype('f'),F=F,P=P,UV=np.stack([-M[F][...,0],M[F][...,2]],-1).astype('f')*.01,N=n.astype('f'),A=A.astype('f'),tile=n[:,1]<.3,col=np.zeros((len(F),3),np.uint8),fam=np.array(s.fam))
        print(name,'tris',len(F),'parts',len(s.fam),'size',np.ptp(V,0).round(1),'x',V[:,0].min().round(2),V[:,0].max().round(2),'y',V[:,1].min().round(2),V[:,1].max().round(2),'h',V[:,2].min().round(2),V[:,2].max().round(2))
def ear(p):
    p=np.asarray(p);n=len(p);idx=list(range(n));s=np.sign(np.sum(p[:,0]*np.roll(p[:,1],-1)-np.roll(p[:,0],-1)*p[:,1]));T=[];cr=lambda a,b,c:(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]);g=0
    while len(idx)>3 and g<9999:
        g+=1
        for i in range(len(idx)):
            a,b,c=idx[i-1],idx[i],idx[(i+1)%len(idx)]
            if s*cr(p[a],p[b],p[c])<=1e-12:continue
            if any(s*cr(p[a],p[b],p[k])>=-1e-12 and s*cr(p[b],p[c],p[k])>=-1e-12 and s*cr(p[c],p[a],p[k])>=-1e-12 for k in idx if k not in(a,b,c)):continue
            T.append((a,b,c) if s>0 else (c,b,a));idx.pop(i);break
        else:break
    T.append(tuple(idx) if s>0 else tuple(idx[::-1]));return T
def jag(rng,x,w,n=6,d=.5):
    return [(x+rng.uniform(-d,d),y) for y in np.linspace(-w/2,w/2,n)]
def handrail(k,x0,x1,y,h,step=1.4):
    for x in np.arange(x0+.1,x1,step):k.box(x,y,h-.1,h+.42,.09,.09,'brown')
    k.bar((x0,y),(x1,y),.075,h+.42,h+.5,'cream')
def walkway(k,x0,x1,y,w,h,gap=.24):
    for s in(-1,1):k.bar((x0,y+s*w/2),(x1,y+s*w/2),.09,h-.12,h+.05,'brown')
    k.bar((x0,y),(x1,y),w-.06,h-.34,h-.26,'dark')
    for x in np.arange(x0+gap/2,x1,gap):k.box(x,y,h-.08,h,.10,w-.08,'brown')
def boom(name,seed,flip=1,torn=False,L=12.2,box=0):
    k=Kit();r=np.random.default_rng(seed);W=5.0;t=W/2-.28;x0,x1=-L/2,L/2;n=4;st=np.linspace(x0+.35,x1-.35,n+1);f=flip
    end=(lambda:r.uniform(-1.9,-.1)) if torn else (lambda:0)
    for s in(-1,1):k.bar((x0+.15,s*(t-.25)),(x1-.15+end(),s*(t-.25)),.34,-2.3,-1.95,'dark')
    for i in range(n):
        a,b=st[i],st[i+1]
        if torn and i==n-1:break
        k.bar((a,-t+.25),(b,t-.25),.17,-2.25,-2.1,'brown');k.bar((a,t-.25),(b,-t+.25),.17,-2.28,-2.12,'dark')
    for s in(-1,1):k.bar((x0,s*t),(x1+end(),s*t),.52,-.42,0,'teal',ch=.06)
    for i,x in enumerate(st):
        if torn and i==n:
            k.bar((x-.3,-t),(x-.7,-.5),.26,-.36,-.08,'brown');continue
        for s in(-1,1):k.box(x,s*(t-.05),-2.2,-.38,.22,.22,'dark')
        k.bar((x,-t),(x,t),.34,-.40,-.05,'cream' if i==2 and not torn else 'brown')
        for s in(-1,1):k.box(x,s*t,-.02,.07,1.0,.62,'rust' if (i+seed)%4==1 else 'cream' if (i+seed)%4==3 else 'teal',ch=.03);k.bolts([(x+a,s*t+b) for a in(-.33,0,.33) for b in(-.18,.18)],.07,.045)
    for i in range(n):
        a,b=st[i]+.18,st[i+1]-.18;s=1 if i%2 else -1
        if torn and i==n-1:k.bar((a,s*t),(a+1.7,s*t*.1),.24,-.34,-.10,'rust');continue
        k.bar((a,s*(t-.2)),(b,-s*(t-.2)),.26,-.36,-.10,'brown')
        k.poly([(a-.1,s*(t-.1)),(a+.75,s*(t-.1)),(a-.1,s*(t-.9))],-.12,-.03,'rust' if i==0 else 'brown')
    xe=x1-.2 if not torn else st[-2]-.2
    walkway(k,x0+.1,xe,f*(t-1.02),.92,.12);handrail(k,x0+.1,xe,f*(t-.5),.12)
    y=-f*(t-.95);k.bar((x0+.05,y),(xe+(1.1 if torn else .1),y),.62,-.16,-.06,'deep')
    for j,dy in enumerate((-.18,.02,.2)):
        q=[(x,y+dy+.03*np.sin(x*1.7+j*2),.0) for x in np.linspace(x0+.05,xe+(r.uniform(.3,1.6) if torn else .1),14)];k.tube(q,.075,'wire' if j==1 else 'dark',6)
    for x in np.arange(x0+1.1,xe,2.1):k.box(x,y,-.1,.13,.16,.78,'brown')
    if not torn:
        for s in(-1,1):k.tube([(x0,s*.22,.16),(x1,s*.22,.16)],.055,'wire',6)
        for x in(x0+3.1,x1-3.1):k.box(x,0,-.2,.10,.32,.9,'dark');[k.tube([(x-.16,s*.22,.18),(x+.16,s*.22,.18)],.17,'cream',10) for s in(-1,1)]
    if box==1:
        k.box(st[1]+1.45,y+.05*f,.0,.62,1.5,1.05,'teal',ch=.1);k.box(st[1]+1.45,y,.62,.70,.8,.55,'cream',ch=.03);k.box(st[1]+2.35,y,-.1,.34,.32,.5,'rust')
    if box==2:
        x=st[2]+1.4;k.box(x,-f*.95,-.1,.04,2.2,1.7,'deep');k.drum((x-.62,-f*.95,.5),(x+.62,-f*.95,.5),.55);[k.box(x+s*.72,-f*.95,.0,1.05,.14,1.25,'rust') for s in(-1,1)];k.box(x+1.05,-f*.95,.05,.62,.42,.7,'teal',ch=.06)
    k.box(st[-3]+.35,f*(t-1.02)-f*.72,-.05,.32,.26,.26,'dark');k.disc(st[-3]+.35,f*(t-1.02)-f*.72,.32,.40,.10,'lamp',8)
    if torn:
        def bend(V):
            V=V.copy();x=V[:,0];d=np.clip((x-.6)/2.2,0,1);a=np.radians(17)*d;px=x-.6;X=.6+px*np.cos(a)-V[:,1]*np.sin(a)*(x>.6);Y=px*np.sin(a)*(x>.6)+V[:,1]*np.cos(a);m=x>.6;V[m,0]=X[m];V[m,1]=Y[m];return V
        k.bend=bend
    k.save(name)
def house():
    k=Kit()
    k.disc(-.6,0,-3.0,-2.2,5.1,'deep',28,ch=.12);k.disc(-.6,0,-2.25,-1.95,4.75,'brown',28);k.disc(-.6,0,-2.0,-1.5,4.25,'dark',28)
    k.bolts([(-.6+4.92*np.cos(a),4.92*np.sin(a)) for a in np.arange(28)*2*np.pi/28],-2.14,.10)
    # slewing platform: two main girders and a decked frame between them
    for s in(-1,1):k.bar((-6.4,s*2.45),(6.2,s*2.45),.7,-1.5,-.35,'teal',ch=.07)
    for x in(-6.1,-3.4,-.6,2.2,4.9):k.bar((x,-3.9 if abs(x)<4 else -2.4),(x,3.9 if abs(x)<4 else 2.4),.4,-1.45,-.5,'brown')
    k.poly([(-5.2,-3.9),(3.6,-3.9),(4.4,-3.1),(4.4,3.1),(3.6,3.9),(-5.2,3.9)],-.62,-.42,'deep')
    for s in(-1,1):walkway(k,-5.1,3.4,s*3.45,.85,-.18);handrail(k,-5.1,3.4,s*3.92,-.18)
    # counterweight slabs
    for i,x in enumerate((-7.35,-6.55,-5.75)):k.box(x,0,-1.3,.30-.12*(i==0),.72,5.4,('brown','brown','rust')[i],ch=.08)
    k.bar((-7.8,-1.3),(-5.3,-1.3),.26,.24,.40,'dark');k.bar((-7.8,1.3),(-5.3,1.3),.26,.24,.40,'dark')
    # machinery house: three fitted roof bays with lids, fans and a stack
    k.box(-2.75,-.15,-.42,1.30,4.7,5.3,'deep',ch=.10)
    for i,x in enumerate((-4.28,-2.75,-1.22)):k.box(x,-.15,1.28,1.46,1.46,5.1,'teal',ch=.06)
    for x in(-3.51,-1.98):k.box(x,-.15,1.44,1.56,.16,5.2,'brown')
    k.box(-4.28,1.05,1.46,1.72,1.0,1.5,'cream',ch=.07);k.box(-4.28,1.05,1.72,1.78,.6,.12,'dark')
    for y in(-1.55,.15):k.disc(-2.75,y,1.44,1.78,.60,'brown',18,ch=.04);k.disc(-2.75,y,1.62,1.72,.50,'dark',18);[k.box(-2.75,y,1.74,1.83,1.02,.07,'cream',a) for a in(0,np.pi/3,2*np.pi/3)];k.disc(-2.75,y,1.8,1.9,.14,'rust',8)
    k.box(-1.22,-1.35,1.46,1.60,1.05,1.7,'dark');[k.box(-1.22,-2.05+.2*i,1.58,1.70,1.0,.09,'cream') for i in range(8)]
    k.box(-1.22,1.25,1.46,1.62,.9,1.2,'rust',ch=.05);k.tube([(-3.9,-1.9,1.5),(-3.9,-1.9,2.3)],.26,'dark',12);k.tube([(-4.6,-1.9,1.5),(-4.6,-1.9,2.2)],.20,'dark',12)
    # hoist drums between house and boom foot
    for x,q in((.75,1.5),(2.45,1.15)):
        k.box(x,-.15,-.42,-.25,1.5,3.9,'dark')
        k.drum((x,-q,.45),(x,q*.8,.45),.68);[k.box(x,y,-.3,1.22,1.5,.14,'rust',ch=.04) for y in(-q-.08,q*.8+.08)];k.box(x,q*.8+.62,-.3,.75,.95,.85,'teal',ch=.08);k.box(x,-q-.3,-.3,.6,.6,.28,'brown')
    for y in(-.4,.35):k.tube([(1.1,y,1.05),(3.6,y*.8,.75),(7.2,y*.6,.2)],.055,'wire',6)
    # boom foot: cheeks, pin and hinge
    for s in(-1,1):
        k.poly([(3.9,s*2.95),(6.1,s*2.75),(7.0,s*2.5),(7.0,s*2.0),(6.1,s*1.8),(3.9,s*1.95)],-.75,.12,'cream' if s<0 else 'teal',ch=.06);k.disc(6.35,s*2.27,.1,.30,.30,'brown',14);k.disc(6.35,s*2.27,.28,.38,.15,'cream',10)
    k.tube([(6.35,-2.6,-.2),(6.35,2.6,-.2)],.22,'dark',12)
    # driver's cab, hung clear of the drums so it sees the hook
    k.box(3.75,-4.35,-.62,.85,2.3,1.75,'cream',ch=.12);k.box(3.45,-4.35,.84,.95,1.3,1.35,'teal',ch=.05);k.box(4.62,-4.35,.80,.90,.42,1.35,'dark')
    for y in(-4.78,-4.35,-3.92):k.box(4.62,y,.89,.94,.30,.34,'lamp')
    k.box(2.35,-4.3,-.6,-.35,.7,1.2,'brown');k.box(4.95,-3.3,-.3,.15,.3,.3,'dark');k.disc(4.95,-3.3,.15,.24,.12,'lamp',8)
    k.tube([(-1.0,2.6,.4),(-.2,3.0,.0),(1.2,3.0,-.1),(1.6,2.4,.1),(1.6,1.8,.3)],.10,'dark',8)
    k.box(-4.4,3.0,-.4,.35,1.1,.55,'rust',ch=.05);k.box(.3,3.15,-.42,.15,1.2,.45,'cream',ch=.04)
    k.save('Gantry House')
def head():
    k=Kit();t=2.22
    for s in(-1,1):
        k.bar((-4.6,s*t),(-1.0,s*t),.52,-.42,0,'teal',ch=.06);k.bar((-1.1,s*t),(1.9,s*.95),.50,-.42,-.01,'teal',ch=.06);k.box(-1.0,s*(t-.03),-.02,.08,1.0,.7,'rust' if s>0 else 'cream',s*-.2,ch=.03)
        k.bar((-4.4,s*(t-.25)),(1.0,s*.9),.30,-2.2,-1.9,'dark')
    for x in(-4.3,-1.2):k.bar((x,-t),(x,t),.34,-.40,-.05,'brown')
    k.bar((-4.1,-t+.2),(-1.4,t-.2),.26,-.36,-.1,'brown');k.bar((-4.1,t-.2),(-1.4,-t+.2),.24,-.40,-.16,'brown')
    k.bar((-1.0,1.6),(1.5,-.6),.22,-.38,-.14,'brown')
    # end frame with the sheaves turning in it
    k.box(2.1,0,-.55,-.1,1.9,2.6,'deep',ch=.06)
    for y in(-1.18,1.18):k.box(2.2,y,-.5,.62,2.3,.18,'cream',ch=.04)
    for i,y in enumerate((-.72,-.24,.24,.72)):k.tube([(2.2,y-.13,.12),(2.2,y-.05,.12),(2.2,y+.05,.12),(2.2,y+.13,.12)],[.66,.58,.58,.66],'brown' if i%2 else 'rust',20)
    k.tube([(2.2,-1.45,.12),(2.2,1.45,.12)],.16,'cream',10)
    k.poly([(3.1,-1.3),(3.6,-1.0),(3.6,1.0),(3.1,1.3)],-.5,.05,'rust',ch=.05)
    walkway(k,-4.4,-1.3,1.25,.9,.12);handrail(k,-4.4,-1.3,1.72,.12)
    for y in(-.72,-.24,.24,.72):k.tube([(-4.6,y*.4,.16),(1.7,y,.72)],.05,'wire',6)
    # the falls run out to a hook block lying clear of the head
    for y in(-.72,-.24,.24,.72):k.tube([(2.7,y,.55),(6.1,y*.75,.1)],.05,'wire',6)
    k.poly([(5.9,-.95),(7.5,-.95),(8.0,-.45),(8.0,.45),(7.5,.95),(5.9,.95)],-.45,.12,'teal',ch=.08)
    k.box(6.55,0,.1,.20,.75,1.55,'dark');[k.tube([(6.55,y-.12,.12),(6.55,y+.12,.12)],.42,'rust',16) for y in(-.5,0,.5)];k.box(7.4,0,.1,.20,.34,1.2,'cream',ch=.03)
    k.disc(8.1,0,.0,.24,.36,'rust',14);k.box(8.75,0,-.2,.12,1.3,.40,'dark',ch=.05);k.box(8.75,0,.10,.20,.34,.62,'brown',ch=.03)
    # shank, then a deep throat that opens to one side
    a=np.radians(np.linspace(200,-75,20));t=np.interp(np.linspace(0,1,20),[0,.5,.8,1],[.40,.62,.44,.08]);R=.88;c=np.c_[10.15+R*np.cos(a),.30+R*np.sin(a)*1.08];d=np.c_[np.cos(a),np.sin(a)];k.poly(np.r_[c+d*t[:,None]*.5,(c-d*t[:,None]*.5)[::-1]],-.24,.10,'rust')
    k.bar((9.55,-.12),(10.35,-.62),.12,-.02,.16,'dark')
    k.box(-3.0,-1.25,-.1,.5,1.5,1.1,'teal',ch=.09);k.box(-3.0,-1.25,.5,.58,.8,.5,'cream',ch=.03);k.box(.6,-.1,-.2,.35,.3,.3,'dark');k.disc(.6,-.1,.35,.44,.12,'lamp',8)
    k.save('Hoist Head')
def slip(name,L,seed,flip=False):
    """Origin on the rail. The berth side is -y; the lattice and outer chord sit at +y."""
    k=Kit();r=np.random.default_rng(seed);x0,x1=-L/2,L/2;yo=2.75
    n=int(round(L/5.4));J=np.linspace(x0,x1,n+1)
    k.bar((x0,yo),(x1,yo),.62,-.9,-.35,'brown',ch=.06);k.bar((x0,yo+.17),(x1,yo+.17),.14,-.36,-.26,'cream')
    k.bar((x0+.1,.1),(x1-.1,.1),1.3,-1.5,-.5,'dark')
    m=int(round(L/3.35));S=np.linspace(x0+.5,x1-.5,m+1)
    for i in range(m):
        s=i%2;k.bar((S[i],.55 if s else yo-.2),(S[i+1],yo-.2 if s else .55),.30,-.82,-.52,'brown')
    for i,x in enumerate(S):
        k.bar((x,.4),(x,yo+.1),.26 if i%2 else .38,-.88,-.46,'brown' if i%3 else 'rust')
        if i%2==0:k.poly([(x-.55,yo-.25),(x+.55,yo-.25),(x+.25,yo-.75),(x-.25,yo-.75)],-.50,-.36,'brown')
    c=[r.choice(['teal','teal','teal','cream','rust'],p=[.3,.3,.18,.14,.08]) for _ in range(n)]
    for i in range(n):k.bar((J[i]+.03,0),(J[i+1]-.03,0),1.16,-.55,0,c[i],ch=.05)
    for x in J[1:-1]:k.box(x,0,-.1,.08,.72,1.26,'brown',ch=.03);k.bolts([(x+a,y) for a in(-.22,.22) for y in(-.42,.0,.42)],.08,.05)
    k.bar((x0+.1,-.34),(x1-.1,-.34),.20,-.02,.15,'cream')
    for x in np.arange(x0+1.2,x1-.6,1.35):k.box(x,-.34,-.02,.07,.16,.52,'dark')
    a=J[1]+.4;b=J[min(4,n-1)]-.4;walkway(k,a,b,1.45,.95,-.18);handrail(k,a,b,1.95,-.18)
    for x in J[[n//2+1,n-1]]:k.disc(x-1.6,.34,-.02,.34,.17,'dark',12);k.disc(x-1.2,.34,-.02,.34,.17,'dark',12);k.box(x-1.4,.34,-.02,.08,.95,.44,'rust',ch=.02)
    y=yo-.62;q=[(x,y+.05*np.sin(x*.9),-.30) for x in np.linspace(x0+.4,x1-3.0,34)];k.tube(q,.09,'dark',6);k.tube([(p[0],p[1]-.24-.03*np.sin(p[0]*1.6),-.32) for p in q],.07,'wire',6)
    for x in S[1:-1:2]:k.box(x,y-.12,-.45,-.17,.18,.62,'brown')
    for x in(J[2]+1.3,J[n-2]+1.1):k.box(x,yo-.05,-.4,.10,1.1,.75,'teal',ch=.07);k.box(x,yo-.05,.10,.16,.55,.36,'cream',ch=.02);k.box(x+.85,yo-.1,-.4,-.05,.26,.26,'dark');k.disc(x+.85,yo-.1,-.05,.03,.11,'lamp',8)
    # end stop and landing plate
    k.box(x1-.35,0,-.05,.62,.55,1.5,'rust',ch=.06);[k.tube([(x1-.65,s*.4,.28),(x1-1.15,s*.4,.28)],.17,'cream',10) for s in(-1,1)];k.poly([(x1-.6,.6),(x1+.05,.6),(x1+.05,yo+.35),(x1-.6,yo+.35)],-.7,-.2,'deep',ch=.04)
    k.poly([(x0-.35,-.85),(x0+.9,-.85),(x0+.9,yo+.4),(x0-.35,yo+.4)],-.75,-.12,'deep',ch=.05);k.bolts([(x0+.0,y_) for y_ in(-.5,.4,1.3,2.2,2.9)],-.12,.08)
    if flip:k.bend=lambda V:V*[1,-1,1];k.f=[f[:,::-1] for f in k.f]
    k.save(name)
def carriage():
    """Straddles a slipway girder, arms toward the berth (-y)."""
    k=Kit()
    for y in(-.34,2.75):k.bar((-4.6,y),(4.6,y),.66,.16,.72,'brown',ch=.07)
    for x in(-3.9,-2.7,2.7,3.9):
        for y in(-.34,2.75):k.tube([(x,y-.45,.32),(x,y+.45,.32)],.36,'dark',14)
    for x in(-3.3,3.3):
        for y in(-.34,2.75):k.box(x,y,.62,.92,2.1,.86,'teal',ch=.08);k.box(x,y,.92,1.0,1.3,.34,'brown',ch=.02)
    for x in(-4.2,-1.5,1.5,4.2):k.bar((x,-.6),(x,3.1),.46,.55,.95,'brown',ch=.04)
    k.poly([(-1.9,-.9),(4.1,-.9),(4.1,3.0),(-1.9,3.0)],.92,1.06,'deep');k.poly([(-4.4,.25),(-2.0,.25),(-2.0,2.2),(-4.4,2.2)],.92,1.04,'dark')
    # three jacking arms with pads that bear on a hull in the berth
    for i,x in enumerate((-3.2,.1,3.3)):
        k.box(x,-.35,.95,1.55,1.05,2.1,'teal' if i!=1 else 'cream',ch=.10);k.box(x,.45,1.5,1.62,.6,.3,'dark',ch=.02);e=(-2.7,-3.25,-2.45)[i]
        k.tube([(x,-1.2,1.15),(x,-1.75,1.15)],.36,'brown',14);k.tube([(x,-1.7,1.15),(x,e+.2,1.15)],.22,'cream',12);k.box(x,e,.75,1.52,1.7,.36,'rust',ch=.06);k.box(x,e-.28,.70,1.45,1.9,.26,'dark',ch=.05)
        for s in(-1,1):k.tube([(x+s*.55,.3,1.1),(x+s*.62,e+.2,1.05)],.08,'wire',6)
    # traversing winch, pump house and operator's stand
    k.drum((-.9,1.0,1.75),(-.9,2.6,1.75),.62);[k.box(-.9,y,1.0,2.35,1.4,.14,'rust',ch=.04) for y in(.92,2.68)];k.box(.25,2.1,1.05,1.75,.85,.95,'brown',ch=.08)
    k.box(2.5,1.85,1.05,1.95,2.6,1.75,'teal',ch=.13);k.box(2.1,1.85,1.94,2.05,1.1,1.2,'cream',ch=.05);k.disc(3.2,1.85,1.93,2.12,.42,'brown',16,ch=.03);k.disc(3.2,1.85,2.02,2.14,.32,'dark',16);[k.box(3.2,1.85,2.12,2.18,.66,.06,'cream',a) for a in(0,np.pi/3,2*np.pi/3)]
    k.tube([(1.2,1.3,1.3),(.7,.7,1.25),(-.8,.45,1.3),(-2.4,.35,1.35),(-3.2,.4,1.55)],.09,'dark',7);k.tube([(1.2,1.5,1.3),(.9,.6,1.35),(2.2,.55,1.3),(3.3,.5,1.55)],.09,'dark',7)
    k.box(-3.2,1.55,1.04,1.5,1.2,.7,'cream',ch=.07);k.box(-3.2,1.62,1.5,1.56,.8,.3,'dark');[k.box(-3.42+.22*i,1.62,1.55,1.59,.12,.14,'lamp') for i in range(3)]
    for x,y in((-4.35,.3),(-4.35,2.15),(-2.05,2.15)):k.box(x,y,1.0,1.75,.08,.08,'brown')
    k.bar((-4.35,.3),(-4.35,2.15),.075,1.7,1.78,'cream');k.bar((-4.35,2.15),(-2.05,2.15),.075,1.7,1.78,'cream')
    k.box(4.4,.9,1.0,1.4,.3,.3,'dark');k.disc(4.4,.9,1.4,1.5,.13,'lamp',8)
    k.save('Slipway Carriage')
def clamp():
    k=Kit();k.poly([(-1.15,.0),(1.15,.0),(1.15,1.5),(.7,1.95),(-.7,1.95),(-1.15,1.5)],-.1,.14,'deep',ch=.04);k.bolts([(s*.92,y) for s in(-1,1) for y in(.25,1.35)],.14,.08)
    k.box(0,.95,.14,.85,1.05,1.45,'teal',ch=.10);k.box(0,1.25,.85,.94,.55,.45,'cream',ch=.03);k.box(0,.35,.8,.96,1.2,.22,'brown',ch=.02)
    k.tube([(0,.25,.48),(0,-.05,.48)],.34,'brown',14);k.tube([(0,.0,.48),(0,-1.0,.48)],.21,'cream',12)
    for s in(-1,1):k.tube([(s*.78,1.0,.35),(s*.78,-1.05,.35)],.10,'brown',8);k.box(s*.78,.55,.12,.58,.34,.5,'rust',ch=.04)
    a=np.radians(np.linspace(-26,26,9));R=3.9;o=np.c_[R*np.sin(a),-1.45+R*(1-np.cos(a))*.9];p=o+[0,.36];q=o-[0,.24]
    k.poly(np.r_[o,p[::-1]],.05,.86,'rust',ch=.03);k.poly(np.r_[q,o[::-1]],.0,.80,'dark')
    k.tube([(.35,1.7,.5),(.9,2.1,.3),(.6,2.5,.1)],.07,'dark',6);k.save('Keel Clamp')
def power():
    k=Kit()
    for y in(-1.45,1.45):k.bar((-2.75,y),(2.75,y),.34,-.3,.05,'brown',ch=.04)
    for x in(-2.4,-.8,.8,2.4):k.bar((x,-1.6),(x,1.6),.28,-.28,0,'brown')
    k.box(0,0,-.05,.08,5.2,2.7,'deep')
    k.tank((-2.4,-.85,.68),(.5,-.85,.68),.60,'cream');k.tank((-2.4,.42,.62),(-.1,.42,.62),.52,'teal')
    for x in(-1.8,-.2):k.box(x,-.85,.05,1.33,.18,1.32,'brown')
    for x in(-1.9,-.7):k.box(x,.42,.05,1.19,.16,1.14,'rust')
    k.box(1.75,-.55,.08,1.15,1.6,1.7,'teal',ch=.12);k.box(1.55,-.55,1.14,1.24,.8,1.1,'cream',ch=.04);k.disc(2.2,-.55,1.13,1.22,.22,'dark',12)
    k.box(1.3,.95,.08,.92,2.5,.85,'dark',ch=.04);[k.box(.22+.2*i,.95,.90,1.02,.10,.82,'cream') for i in range(12)]
    k.tube([(.5,-.85,.75),(.85,-.85,.8),(1.0,-.7,.8)],.12,'brown',8);k.tube([(-.1,.42,.7),(.35,.42,.85),(.45,.1,.95),(1.0,-.05,.9)],.10,'dark',8);k.tube([(-2.4,-.85,.8),(-2.62,-.5,.8),(-2.62,.2,.75),(-2.4,.42,.7)],.10,'brown',8)
    k.box(-2.3,1.2,.05,.62,.6,.4,'cream',ch=.05);[k.disc(-2.42+.24*i,1.2,.62,.68,.07,'lamp',8) for i in range(2)];k.box(-1.0,1.18,.05,.5,1.1,.36,'rust',ch=.05)
    k.save('Power Pack')
def girder(name,L,W,seed,seg):
    k=Kit();r=np.random.default_rng(seed);x0,x1=-L/2,L/2;J=np.linspace(x0,x1,seg+1)
    k.bar((x0+.05,0),(x1-.05,0),W*.62,-.9,-.1,'dark')
    for i in range(seg):k.bar((J[i]+.02,0),(J[i+1]-.02,0),W,-.14,0,('teal','brown','teal','rust')[(i+seed)%4],ch=.03)
    k.bar((x0,-W/2+.07),(x1,-W/2+.07),.10,-.02,.10,'brown');k.bar((x0,W/2-.07),(x1,W/2-.07),.10,-.02,.10,'brown')
    for x in J[1:-1]:k.box(x,0,-.02,.08,.55,W-.3,'brown',ch=.02);k.bolts([(x+a,y) for a in(-.16,.16) for y in np.arange(-W/2+.32,W/2-.2,.3)],.08,.045)
    for x in(x0+.18,x1-.18):k.box(x,0,-.95,.12,.32,W+.16,'rust',ch=.03)
    k.save(name)
def gangway():
    k=Kit();walkway(k,-1.95,1.95,0,1.0,.1,.21);handrail(k,-1.95,1.95,-.52,.1,1.25);handrail(k,-1.95,1.95,.52,.1,1.25)
    for x in(-1.85,1.85):k.box(x,0,-.45,.14,.34,1.2,'rust' if x<0 else 'teal',ch=.03)
    k.save('Gangway')
def pipes():
    k=Kit()
    for y,r,f in((-.22,.24,'teal'),(.28,.17,'rust')):
        k.tube([(x,y,0) for x in(-2,-1,0,1,2)],r,f,12)
        for x in(-1.9,.05 if r>.2 else -.6,1.9):k.tube([(x-.07,y,0),(x+.07,y,0)],r+.09,'brown',12)
    for x in(-1.25,1.2):k.box(x,.02,-.35,.30,.2,1.0,'dark',ch=.03);k.box(x,.02,.28,.36,.14,.94,'brown')
    k.tube([(.62,-.22,.1),(.62,-.22,.42)],.08,'brown',8);k.disc(.62,-.22,.40,.48,.22,'rust',14);k.disc(.62,-.22,.46,.52,.12,'dark',10);k.save('Pipe Run')
if __name__=='__main__':
    boom('Gantry Boom A',3,1,box=1);boom('Gantry Boom B',6,-1,box=2);boom('Gantry Boom Buckled',9,1,torn=True);house();head();slip('Slipway Girder North',40.9,4,True);slip('Slipway Girder South',36.7,12);carriage();clamp();power();girder('Plate Girder',13.4,1.6,1,4);girder('Short Girder',4.0,.85,2,2);gangway();pipes()
