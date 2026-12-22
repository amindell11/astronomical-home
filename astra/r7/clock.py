import sys
from results import *
sys.path.insert(0,'../r6')
from picture import Figure,GRID,DIM,FG,SUN,TEAL,BLUE,PINK,FAINT,nearest,body
V='#DAA2FF';ink='#0B1520';GRAY='#7592AF'
f=Figure(1512,1096)
def text(x,y,s,size=18,c=FG,b=False,anchor='lt'):f.text(x,y,s,size,c,b,anchor)
d=json.loads(Path('scene.json').read_text())
text(46,32,'Time behind the pylon changes who can reach you',34,FG,True)
text(46,86,'Map 448202   /   Same pilot route and controls   /   The first 7.70 s of motion are identical',19,DIM)
for x,c,name in [(51,TEAL,'Pilot'),(182,BLUE,'Bastion'),(361,V,'Veil'),(493,SUN,'Pylon and wreck')]:
    f.disk(x,135,5,c);text(x+15,126,name,17,c,True)

def panel(i,name,t,title,note,shooter=None):
    L=46+478*i;T=163;W=464;H=336
    src=d[name];F=src['frames'];sample=nearest(F,t);x0=-2;y0=-10
    X=lambda x:L+W/2+(x-x0)*8.2;Y=lambda y:T+H/2-(y-y0)*8.2
    f.box(L,T,W,H)
    inside=lambda p:abs(p[2]-x0)<26.5 and abs(p[3]-y0)<18.7
    for x in range(-27,25,4):
        for y in range(-28,9,4):f.disk(X(x),Y(y),1.3,GRID)
    for s in sample['s']:
        j,k,x,y,a,r=s
        if j in [1,6]:continue
        trail=[]
        for v in F:
            if not (t-2.6<=v['t']<=sample['t']):continue
            u=body(v,j)
            if u and inside(u):trail.append((X(u[2]),Y(u[3])))
        if len(trail)>1:f.line(trail,{0:'#3F9488',1:'#3A80A0',3:'#86599D'}[k],2.1 if k==0 or j==shooter else 1.1)
    for s in sample['s']:
        j,k,x,y,a,r=s
        if not inside(s):continue
        if j==6:
            f.disk(X(x),Y(y),r*8.2,'#463A2C',SUN,2)
            f.disk(X(x),Y(y),r*6.9,None,'#846644')
            text(X(x),Y(y),str(int(sample['hp'])),16,SUN,True,'mm')
        elif j==1:f.diamond(X(x),Y(y),r*8)
        else:
            c={0:TEAL,1:BLUE,3:V}[k]
            f.ship(X(x),Y(y),a,r*8.7,c)
            if j==shooter:f.disk(X(x),Y(y),17,None,c,2.2)
    for x,y,k in sample['shot']:
        if abs(x-x0)<26.5 and abs(y-y0)<18.7:f.disk(X(x),Y(y),1.9,{0:TEAL,1:BLUE,3:V}[k])
    if shooter:
        event=next(b for b in src['events'] if b['id']==shooter and abs(b['impact']-t)<.04)
        f.line([(X(event['x']),Y(event['y'])),(X(event['playerX']),Y(event['playerY']))],V if i==1 else BLUE,2.7)
        f.disk(X(event['playerX']),Y(event['playerY']),5,None,FG,1.7)
    if not body(sample,6):
        f.disk(X(0),Y(-4.5),4.5*8.2,None,'#987C53',1.5)
        text(X(0),Y(-4.5),'GONE',13,SUN,True,'mm')
    text(L+14,T+14,'%.2f s'%t,16,FG,True)
    text(L+W-14,T+14,'240 HP' if i==0 else '720 HP TEST',15,DIM,True,'rt')
    text(L,T+H+14,title,20,FG,True)
    text(L,T+H+46,note,16,DIM)
panel(0,'rear_240',9.04,'The player is already leaving','The regular pylon fell at 7.70 s. Exit at 9.78 s.')
panel(1,'rear_720',10.20,'Veil lands its first hit','Same approach, but the longer job is unfinished.',9)
panel(2,'rear_720',14.48,'Bastion lands the killing shot','The guard has crossed to the back of the pylon.',5)
f.line([(46,596),(1466,596)],GRID)
text(46,619,'Pilots killed after crossing behind the center',24,FG,True)
text(46,660,'Hypothetical 720-health pylon   /   48 paired maps, two aim settings, 96 flights per curve',17,DIM)
groups=[read('length_'+n)for n in ('typical','best10')]
X=lambda t:108+min(t,19)/19*1185;Y=lambda v:973-v*2.58
for v in [0,24,48,72,96]:
    f.line([(X(0),Y(v)),(X(19),Y(v))],GRID)
    text(88,Y(v),str(v),15,DIM,False,'rm')
for j in [0,3,6,9,12,15,18]:
    text(X(j),987,str(j)+' s',15,DIM,False,'mt')
for name,col,label in [('rear_720',V,'Both crews'),('base_720',BLUE,'Bastion alone')]:
    deaths=sorted(z for g in groups for z,s in zip(g[name]['t']-g[name]['atRear'],g[name]['dead'])if s)
    pts=[(X(0),Y(0))]
    for j,z in enumerate(deaths):
        if z>19:break
        pts.extend([(X(z),Y(j)),(X(z),Y(j+1))])
    f.line(pts+[(X(19),pts[-1][1])],col,3.6)
    text(X(19)+12,Y(len(deaths)),f'{len(deaths)}  '+label,17,col,True,'lm')
for j,top,bottom in [(6,1,0),(10,47,6)]:
    x=X(j)
    f.line([(x,Y(top)),(x,Y(bottom))],GRAY,1.5)
    for n,c in [(top,V),(bottom,BLUE)]:f.disk(x,Y(n),4.8,c)
    f.line([(x-96,Y(top)-51),(x-15,Y(top)-51),(x,Y(top)-8)],GRAY,1.5)
    text(x-101,Y(top)-60,f'{j} s   {top} vs {bottom}',17,FG,True,'rt')
text(46,1042,'All deaths in these two curves were gunfire. Bastion aimed 61 of the 76 killing shots in the paired fights at the pilot.',17,DIM)
f.save('clock.png')
