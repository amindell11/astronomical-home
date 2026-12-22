from lateness import *
from close import read
import numpy as np

def room_exact(a,b,h,pad=0):
    r=min(radii)
    obstacles=((P,R+r-pad),(h,HP+r-pad))
    ax,ay=a;dx=b[0]-ax;dy=b[1]-ay
    L=hypot(dx,dy);u=(dx/L,dy/L) if L>0 else (1,0)
    n=(-u[1],u[0])
    def safe(x,y):return all((x-o[0])**2+(y-o[1])**2>=d*d-1e-9 for o,d in obstacles)
    def diff(x,y):
        c1,c2=obstacles
        return (x-c1[0][0])**2+(y-c1[0][1])**2-c1[1]**2-((x-c2[0][0])**2+(y-c2[0][1])**2-c2[1]**2)
    for sign in [-1,1]:
        x=ax+sign*n[0]*r;y=ay+sign*n[1]*r
        if safe(x,y)or safe(x+dx,y+dy):return True
        f=diff(x,y);delta=diff(x+dx,y+dy)-f
        if abs(delta)>1e-10 and 0<-f/delta<1 and safe(x-dx*f/delta,y-dy*f/delta):return True
    for tip,sign in [(a,-1),(b,1)]:
        x,y=tip
        angles=[atan2(y-o[1],x-o[0])for o,_ in obstacles]
        f=diff(x,y);A=diff(x+r,y)-f;B=diff(x,y+r)-f
        scale=hypot(A,B)
        if scale and abs(f)<=scale:
            base=atan2(B,A);phi=acos(-f/scale)
            angles.extend([base+phi,base-phi])
        for t in angles:
            vx,vy=cos(t),sin(t)
            if sign*(vx*u[0]+vy*u[1])>=-1e-9 and safe(x+r*vx,y+r*vy):return True
    return False
def exact(F,b,pad):
    a=b['start']
    for k in range(b['launch'],b['impact']+1):
        u=b['v']
        end=b['end']if k==b['impact']else(a[0]+DT*u[0],a[1]+DT*u[1])
        if room_exact(a,end,F[k]['h'],pad):return True
        a=end
    return False

def second_eta(s,i,a,b):
    v=hypot(s[2],s[3]);r=radii[i];L=0.;err=0.;e=0.;x,y,vx,vy=s[:4]
    d=dist(s,P);R0=min(d,R+r)
    u=wrap(ang(s)-ang(a));v2=wrap(ang(s)-ang(b))
    gapAngle=0. if abs(abs(u)+abs(v2)-abs(wrap(ang(a)-ang(b))))<1e-8 else min(abs(u),abs(v2))
    theta=max(0,gapAngle-asin(min(1,r/R0)))
    foot=d*cos(theta)
    if foot>=R0:needed=d*sin(theta)
    else:
        touch=sqrt(max(0,d*d-R0*R0))
        needed=touch+R0*(theta-atan2(touch,R0))
    assert abs(needed-detour(s,a,b,r))<1e-7
    for n in range(601):
        if L>=needed-1e-7 and gap(a,b,(x,y))<=r+err+1e-7:return n
        v=min(vmax[i],v*q+DT*accel[i]);L+=v*DT
        e=q*e+DT*accel[i];err+=e*DT
        vx*=q;vy*=q;x+=vx*DT;y+=vy*DT
    raise ValueError('Unresolved alternative bound')

def check():
    original=read('shotWindows')
    key={(v,int(s),int(h)):i for i,(v,s,h)in enumerate(zip(original['variant'],original['seed'],original['ordinal']))}
    rows=[];orient=[]
    with gzip.open('finalPylon-frames.jsonl.gz','rt')as inp:
        for line in inp:
            v=json.loads(line)
            if not v['variant'].endswith('around'):continue
            F=v['frames'];hit=v['hits']
            cross=next(k for k,a in enumerate(F)if inback(a['h']))
            choice=[]
            for i in range(4):
                def eligible(g):return g[6] and g[10]!=None and g[10]<P[1] and g[11]
                choice.append(next((k for k,f in enumerate(F[:-1])if eligible(f['g'][i])),None))
            for h,b in enumerate(hit):
                if not inback(F[b['launch']]['h']):continue
                idx=key[v['variant'],v['seed'],h+1];t=original['fromPlan'][idx]
                e=min(a+second_eta(F[a]['g'][i],i,b['start'],b['end'])for i,a in enumerate(choice)if a!=None)
                assert abs((e-b['impact'])*DT-t)<1e-8
                feasible=exact(F,b,0);leeway=exact(F,b,.05)
                assert not feasible or original['room'][idx]
                rows.append(dict(variant=v['variant'],seed=v['seed'],ordinal=h+1,room=int(feasible),room05=int(leeway),fromPlan=t,
                    first=int(original['first'][idx]),last=int(original['last'][idx])))
            for i in range(4):
                k=0;end=hit[-1]['impact']
                while k<end:
                    g=F[k]['g'][i]
                    if not rear(g) or g[14]!=None:k+=1;continue
                    start=k
                    while k<end and rear(F[k]['g'][i]) and F[k]['g'][i][14]==None:k+=1
                    if k<=cross:continue
                    dest=g[12:14]
                    n=second_eta(g,i,dest,dest)
                    orient.append(dict(variant=v['variant'],seed=v['seed'],id=i+2,start=secs(start),duration=secs(k-start),
                        bestTime=secs(n),late=secs(n-(k-start)),through=int(gap(g,dest,P)<R),
                        reached=int(any(dist(F[j]['g'][i],dest)<=radii[i] for j in range(start,k)))))
    table('fitCheck',rows);table('orders',orient)
    print(len(rows),'shot bounds replicated with velocity recurrence')
    for s in ['all','first','last']:
        q0=[r for r in rows if s=='all' or r[s]]
        print(s,len(q0),'exact room',sum(r['room']for r in q0),'room with .05 overlap',sum(r['room05']for r in q0),
            'no fit OR late',sum(not r['room']or r['fromPlan']>0 for r in q0))
    print('full commitments',len(orient),*[np.median([r[k]for r in orient]) for k in ['duration','bestTime','late']],
        sum(r['late']>0 for r in orient),sum(r['reached']for r in orient))
if __name__=='__main__':check()
