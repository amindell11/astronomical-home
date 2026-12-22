from picture import *
from close import read
from math import hypot
import gzip
f=Figure(1536,1028)
def label(x,y,s,c=FG,size=18,b=False,anchor='lt'):f.text(x,y,s,size,c,b,anchor)
data=read('shotWindows')
fit=read('fitCheck')
first=data['first']==1;last=data['last']==1
q=next(v for v in map(json.loads,gzip.open('finalPylon-frames.jsonl.gz','rt')) if v['seed']==446203 and v['variant']=='typical_old_around')
rear=[a for a in q['hits']if q['frames'][a['launch']]['h'][1]<-4.5]
label(48,33,'Why the pylon has a front',FG,39,True)
label(49,94,'96 bypasses   /   48 paired maps   /   Four ordinary guards, friendly fire on, clear sight through the pylon',DIM,20)
for i,(b,title,detail) in enumerate([(rear[0],'The first rear hit','The pilot already occupies the guard’s intended position.'),
                (rear[-1],'The killing shot','The pilot is already too close for another hull to fit.')]):
    x0=48+i*738;y0=178;ww=700;hh=345
    label(x0,136,title,FG,24,True)
    f.box(x0,y0,ww,hh)
    X=lambda x:x0+356+13*x
    Y=lambda y:y0+204+13*y
    for x in range(-22,24,2):
        for y in range(-14,8,2):f.disk(X(x),Y(y),1.25,GRID)
    fm=q['frames'][b['launch']];h=fm['h'];g=fm['g']
    f.line([(X(-19),Y(-4.5)),(X(19),Y(-4.5))],'#415467',1.3)
    f.disk(X(0),Y(-4.5),4.5*13,'#2C4157','#88A8BC',2)
    f.disk(X(0),Y(-4.5),3.75*13,None,FAINT,1.3)
    f.text(X(0),Y(-4.5),'PYLON',15,FG,True,'mm')
    trace=[v['h'] for v in q['frames'][:b['launch']+1] if -15<v['h'][1]<7]
    f.line([(X(s[0]),Y(s[1]))for s in trace],'#B5678A',2.5)
    if not i:
        ship=g[3];a,c=ship[12:14]
        for k in range(0,16,2):
            point=lambda u:(X(ship[0]+(a-ship[0])*u/16),Y(ship[1]+(c-ship[1])*u/16))
            f.line([point(k),point(k+1)],BLUE,2)
        f.disk(X(a),Y(c),1.3*13,None,BLUE,2)
        f.line([(X(a)-5,Y(c)),(X(a)+5,Y(c))],BLUE,2)
        f.line([(X(a),Y(c)-5),(X(a),Y(c)+5)],BLUE,2)
        label(x0+23,y0+91,'Planned position',BLUE,16,True)
        f.line([(x0+171,y0+100),(X(a)-19,Y(c)-9)],BLUE,1)
    else:
        f.disk(X(0),Y(-4.5),5.8*13,None,'#E4BC7A',1.5)
        f.disk(X(h[0]),Y(h[1]),2.5*13,None,'#E4BC7A',1.5)
        label(x0+18,y0+46,'No room for a guard',SUN,16,True)
        f.line([(x0+185,y0+55),(X(-2.3),Y(-9.65))],SUN,1)
    for j,ship in enumerate(g):
        if not ship:continue
        x,y=ship[:2]
        if y>10:continue
        f.ship(X(x),Y(y),ship[4],(1.6 if j==0 else 1.3)*13,BLUE,True)
    if fm['p'][1]<=9.8:f.diamond(X(fm['p'][0]),Y(fm['p'][1]),18)
    f.ship(X(h[0]),Y(h[1]),h[4],1.2*13,PINK,True)
    sx,sy=b['start'];ex,ey=b['end']
    f.line([(X(sx),Y(sy)),(X(ex),Y(ey))],PINK,4)
    f.disk(X(ex),Y(ey),4.6,'#FFF3D8')
    label(x0+ww-16,y0+16,'%.2f s'%(b['impact']*.02),FG,17,True,'rt')
    label(x0+18,y0+hh-25,'Pilot',PINK,16,True)
    label(x0+76,y0+hh-25,'Guard',BLUE,16,True)
    label(x0+151,y0+hh-25,'Wreck',SUN,16,True)
    label(x0,y0+hh+14,detail,DIM,18)
f.line([(48,583),(1484,583)],GRID,2)
label(48,609,'0.60 s late',BLUE,32,True)
label(48,657,'Earliest arrival bound relative to the first rear hit',FG,18,True)
times=sorted(data['fromPlan'][first])
def X(t):return 55+(t+.3)/1.65*650
for t in [0,.3,.6,.9,1.2]:
    f.line([(X(t),708),(X(t),810)],FG if t==0 else GRID,1.5)
    label(X(t),818,'Hit' if t==0 else '+%.1f s'%t,DIM,15,False,'mt')
stack={}
for t in times:
    k=round(t/.04);n=stack.get(k,0);stack[k]=n+1
    f.disk(X(t),799-9*n,4.1,BLUE if t>0 else TEAL)
label(48,864,'92 of 96 were late even with instant steering and foreknowledge',FG,17)
label(48,891,'of the actual shot path. External shoves are excluded.',DIM,17)
label(786,609,'91 of 96 had no room',SUN,32,True)
label(786,657,'Space for the smallest guard during the final shot',FG,18,True)
for j,v in enumerate(fit['room'][last]):
    x=786+j%24*28;y=702+(j//24)*32
    f.box(x,y,22,22,TEAL if v else SUN,4)
label(786,848,'No room',SUN,15,True)
label(894,848,'A fit was possible',TEAL,15,True)
label(786,888,'Even allowing 0.05 units of overlap, 88 shots still leave no room.',DIM,17)
f.line([(48,941),(1488,941)],GRID)
label(48,963,'The two stills show map 446203, chosen to illustrate both limits. The gold circles mark where a guard center cannot enter.',DIM,17)
label(48,990,'A rear shot starts with the pilot behind the pylon’s center. Both lower panels include every bypass on the corrected maps.',DIM,17)
f.save('front.png')
