import gzip, json, csv, math
from pathlib import Path
from collections import Counter
from math import hypot,atan2,sqrt,cos,sin,acos,asin,pi

DT=.02
P=(0.,-4.5)
HP=1.2
R=4.5
drag=.3
q=1/(1+drag*DT)
radii=(1.6,1.3,1.3,1.3)
accel=(hypot(8125,3750)/800,)+(hypot(7040,3080)/800,)*3
vmax=(20,19,19,19)
def ang(a):return atan2(a[1]-P[1],a[0])
def wrap(a):return (a+pi)%(2*pi)-pi
def dist(a,b):return hypot(a[0]-b[0],a[1]-b[1])
def gap(a,b,p):
    dx=b[0]-a[0];dy=b[1]-a[1];d=dx*dx+dy*dy
    if d==0:return dist(p,a)
    t=max(0,min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/d))
    return hypot(p[0]-a[0]-dx*t,p[1]-a[1]-dy*t)
def pose(f,i):return f['g'][i]
def inback(s):return s is not None and s[1]<P[1]
def rear(g):return g[13] is not None and g[13]<P[1]
def chord(g,rad):
    return gap(g,g[12:14],P)<R+rad-.12

# Any intercept must reach the angular interval of the shot, dilated by the guard's silhouette.
def detour(s,a,b,r):
    L=dist(s,P)
    wall=min(R+r,L)
    start=ang(a);span=wrap(ang(b)-start)
    half=abs(span)/2+asin(min(1,r/wall))
    delta=max(0,abs(wrap(ang(s)-start-span/2))-half)
    alpha=acos(min(1,wall/L))
    if delta<=alpha:return L*sin(delta)
    return sqrt(max(0,L*L-wall*wall))+wall*(delta-alpha)
def eta(s,i,a,b):
    r=radii[i];speed=hypot(s[2],s[3]);need=detour(s,a,b,r)
    length=0.;u=0.;coast=1.;A=accel[i]
    for n in range(601):
        extra=A*DT/(1-q)*(n*DT-u)
        if length>=need-1e-7 and gap(a,b,(s[0]+s[2]*u,s[1]+s[3]*u))<=r+extra+1e-7:return n
        speed=min(vmax[i],speed*q+A*DT)
        length+=speed*DT;coast*=q;u+=coast*DT
    raise ValueError('Unresolved range')

# Keep ambiguous boxes. Only a completely excluded tube justifies "no room".
def has_room(a,b,h,r=1.3):
    stack=[(min(a[0],b[0])-r,min(a[1],b[1])-r,max(a[0],b[0])+r,max(a[1],b[1])+r)]
    while stack:
        x0,y0,x1,y1=stack.pop();x=(x0+x1)/2;y=(y0+y1)/2;u=(x,y)
        half=hypot(x1-x0,y1-y0)/2
        d1=dist(u,P)-R-r;d2=dist(u,h)-HP-r
        if min(d1,d2)+half<-.001:continue
        d=gap(a,b,u)-r
        if d>half+1e-8:continue
        if half<.01 or d<=0 and min(d1,d2)>=0:return True
        stack.extend([(x0,y0,x,y),(x0,y,x,y1),(x,y0,x1,y),(x,y,x1,y1)])
    return False
def fits(F,b):
    a=b['start']
    for k in range(b['launch'],b['impact']+1):
        v=b['v']
        end=b['end'] if k==b['impact'] else (a[0]+v[0]*DT,a[1]+v[1]*DT)
        if has_room(a,end,F[k]['h']):return True
        a=end
    return False
def earliest(F,clocks,a,b):
    opportunities=[k+eta(F[k]['g'][i],i,a,b) for i,k in enumerate(clocks) if k is not None]
    return min(opportunities) if opportunities else None
def secs(n):return n*DT if n is not None else None
def margin(F,clocks,b):
    n=earliest(F,clocks,b['start'],b['end'])
    return None if n==None else (n-b['impact'])*DT

def analyse(v):
    F=v['frames'];H=v['hits'];seed=v['seed'];name=v['variant']
    assert len(H)==10 and v['info']['out']
    start=next(i for i,f in enumerate(F)if inback(f['h']))
    end=H[-1]['impact'];time=secs(end-start)
    assert end>start
    raw=[None]*4;est=[None]*4;plan=[None]*4;chosen=[None]*4
    z=dict(variant=name,seed=seed,cross=secs(start),destroy=secs(end),remaining=time)
    posts=[];shoot=[];tally=Counter()
    for k in range(end):
        f=F[k];h=f['h']
        for i,g in enumerate(f['g']):
            if not g:continue
            if raw[i] is None and g[9]!=None and g[9]<P[1]:raw[i]=k
            if est[i] is None and g[10]!=None and g[10]<P[1]:est[i]=k
            if plan[i] is None and g[6] and g[11] and g[10]!=None and g[10]<P[1]:plan[i]=k
            if chosen[i] is None and g[6] and rear(g) and g[14]==None:chosen[i]=k
            if not inback(h):continue
            if inback(g):tally['reached']+=1
            if not g[6]:continue
            tally['decisions']+=1
            if not g[11]:tally['noLine']+=1
            if g[12]==None:tally['idle']+=1;continue
            if g[14]!=None:
                tally['pushRear' if rear(g) else 'pushFront']+=1
                continue
            if not rear(g):tally['front']+=1;continue
            tally['self']+=1
            if chord(g,radii[i]):tally['blocked']+=1
            if gap(g,g[12:14],P)<R:tally['through']+=1
            if dist(g[12:14],h)<radii[i]+HP:tally['occupied']+=1
            if dist(g,P)<=R+radii[i]+.15:tally['atRim']+=1
    for tag,values in [('raw',raw),('estimated',est),('plan',plan),('chosen',chosen)]:
        ticks=[t for t in values if t is not None]
        z[tag]=secs(min(ticks)-start) if ticks else None
    for item in ['decisions','noLine','idle','pushRear','pushFront','front','self','blocked','through','occupied','atRim','reached']:
        z[item]=tally[item]
    for i in range(4):
        k=start
        while k<end:
            g=pose(F[k],i)
            if not g or not rear(g) or g[14]!=None:k+=1;continue
            a=k
            while k<end:
                u=pose(F[k],i)
                if not u or not rear(u) or u[14]!=None:break
                k+=1
            reason='destroyed' if k==end else 'push' if u[14]!=None else 'idle' if u[12]==None else 'front'
            target=g[12:14];n=eta(g,i,target,target)
            ever=min(dist(pose(F[j],i),target)for j in range(a,k))
            posts.append(dict(variant=name,seed=seed,id=i+2,at=secs(a),held=secs(k-a),bestTime=secs(n),short=int(n>k-a),
                reached=int(ever<=radii[i]),initial=dist(g,target),blocked=int(chord(g,radii[i])),
                through=int(gap(g,target,P)<R),occupied=int(dist(target,F[a]['h'])<HP+radii[i]),end=reason))
    for j,b in enumerate(H):
        k=b['launch'];f=F[k]
        if not inback(f['h']):continue
        a=b['start'];u=b['end'];at=b['impact']
        r=dict(variant=name,seed=seed,ordinal=j+1,fire=secs(k),impact=secs(at),flight=secs(at-k+1),
            since=secs(at-start),range=dist(f['h'],P),room=int(fits(F,b)),first=int(not shoot),last=int(j==9),
            fromCross=margin(F,[start]*4,b),fromSample=margin(F,raw,b),fromPlan=margin(F,plan,b),fromChoice=margin(F,chosen,b))
        r['proposed']=int(any(g and len(g)>14 and g[12]!=None and gap(a,u,g[12:14]) <= (1.6 if g[14]!=None else radii[i]) for i,g in enumerate(f['g'])))
        shoot.append(r)
    z['rearShots']=len(shoot)
    z['firstRear']=shoot[0]['since'] if shoot else None
    z['atRear']=int(any(inback(g)for f in F[start:end]for g in f['g']))
    z['inTime']=int(any(o['reached']for o in posts))
    return z,posts,shoot
def table(dest,rows):
    with open(dest+'.csv','w',newline='')as f:
        a=csv.DictWriter(f,fieldnames=list(rows[0]));a.writeheader()
        a.writerows({k:round(v,6)if type(v)==float else v for k,v in row.items()}for row in rows)
def generate():
    trials=[];posts=[];shots=[];clips={}
    with gzip.open('finalPylon-frames.jsonl.gz','rt')as inp:
        for line in inp:
            v=json.loads(line)
            if v['seed']==446201:clips[v['variant']]=v
            if v['variant'].endswith('around'):
                a,b,c=analyse(v);trials.append(a);posts.extend(b);shots.extend(c)
    assert len(trials)==96 and len(shots)==770
    table('lateTrials',trials);table('posts',posts);table('shotWindows',shots)
    Path('front-frames.json').write_text(json.dumps(clips,separators=(',',':')))
if __name__=='__main__':generate()
