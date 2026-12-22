"""Draw the recorded station, launches and contact points from story.json."""
from pathlib import Path
from math import cos,sin,pi,hypot
from PIL import Image, ImageDraw
import sys,json
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import draw as p
from draw import setup,label,dot,rect,line,save,blend,white,panel,hero,prize,data,dim,bg,pp

gold='#FFD971'
fire='#FF9068'
steel='#A3B6C9'
muted='#5A7189'
deck='#253E54'
ink='#0A111E'
trace=json.loads(Path('story.json').read_text())

def polygon(v,c,edge=None,width=1):
    p.d.polygon([pp(q) for q in v],fill=c)
    if edge:p.d.line([pp(q) for q in v+[v[0]]],fill=edge,width=round(p.S*width),joint='curve')

def chip(cx,cy,r,a,color):
    u,v=-sin(a),-cos(a)
    def xy(x,y):return cx+r*(u*x-v*y),cy+r*(v*x+u*y)
    polygon([xy(1.55,0),xy(-1.02,.98),xy(-.59,0),xy(-1.02,-.98)],color,ink,1)
    line(xy(.48,0),xy(-.25,0),ink,1.1)
def arrow(cx,cy,tx,ty,color,w=2,r=8):
    l=hypot(tx-cx,ty-cy)
    if l<1:return
    x,y=(tx-cx)/l,(ty-cy)/l
    line((cx,cy),(tx,ty),color,w)
    polygon([(tx+x,ty+y),(tx-x*r+y*r*.53,ty-y*r-x*r*.53),(tx-x*r-y*r*.53,ty-y*r+x*r*.53)],color)

def window(rec,t,x,y,width,height,span=57,mid=(0,0),tail=1.3,crew=True,contact=False):
    oldpic,oldd=p.pic,p.d
    setup(width,height)
    rect((0,0,width,height),panel)
    z=min(width,height)/span;X=lambda u:width/2+z*(u-mid[0]);Y=lambda v:height/2-z*(v-mid[1])
    point=lambda a,b:(X(a),Y(b))
    F=rec['frames'];f=min(F,key=lambda f:abs(f['t']-t));t=f['t']
    new=set();boat='carried' in rec['row']
    if boat:new={6,7}
    elif not contact and t>61.6:new={s[0] for s in f['s'] if s[0] not in [q[0] for q in min(F,key=lambda f:abs(f['t']-61.6))['s']]}
    for a in range(-50,51,5):
        for b in range(-50,51,5):dot(point(a,b),.9,'#25384C')
    for k in rec['rocks']:
        dot(point(k['x'],k['y']),k['r']*z,'#1E3144','#32475D',.9)
    for k in range(48):
        a=k*pi/24
        line(point(15.9*cos(a),15.9*sin(a)),point(15.9*cos(a+.052),15.9*sin(a+.052)),'#31475F',1.25)
    h=f['a'];g=h+pi*.25+pi*.5*f['i']
    if crew:
        for s in f['s']:
            if s[0] and s[6]!='hero' and s[0] not in new:chip(*point(*s[1:3]),max(3.6,1.08*z),s[3],muted)
    for j in range(4):
        a=h+pi*.5*j;u=cos(a);v=sin(a)
        def proj(i,q):return point(i*u-q*v,i*v+q*u)
        line(proj(1,0),proj(10,0),'#38546A',1.12*z)
        line(proj(1,0),proj(10,0),'#23394D',.53*z)
        if rec.get('sections'):
            for vs in rec['sections']:polygon([proj(*xy) for xy in vs],deck,steel,1.5)
            center=10.64
        else:
            center=11.4
            dot(proj(center,0),4.25*z,deck,steel,1.5)
            dot(proj(center,0),3.3*z,deck,'#49637B',1.1)
        dot(proj(center,0),.97*z,panel,'#6B849D',1.1)
        line(proj(center,0),proj(center+1.25,0),'#91A8BD',1.2)
    u,v=cos(g),sin(g)
    gp=lambda l,q:point(u*l-v*q,v*l+u*q)
    for j in [-1,1]:
        line(gp(1.5,j*1.65),gp(10,j*1.65),gold,1.8)
        for k in [4.3,7.3,10.3]:line(gp(k-1.3,j),gp(k,0),gold,2.2)
    dot(point(0,0),1.65*z,ink,steel,1.2);dot(point(0,0),.77*z,gold)
    if not contact:
        for j in range(6):line(gp(12+j*1.6,0),gp(12.81+j*1.6,0),blend(gold,panel,j/8+.16),1.35)
    if boat:
        dock=point(0,-20)
        dot(dock,2.45*z,None,'#70ADA5',1.1)
        path=[point(*s[1:3]) for g0 in F if g0['t']<=t for s in g0['s'] if s[0]!=0 and s[6]=='hero']
        for j in range(1,len(path)):line(path[j-1],path[j],blend(panel,prize,.55+.40*j/len(path)),2.3)
        if path:
            u0,v0=path[-1];R=max(5.3,1.38*z)
            polygon([(u0-R,v0),(u0,v0-R),(u0+R,v0),(u0,v0+R)],prize,ink,1)
            dot((u0,v0),R*.35,ink)
    for shot in f['b']:
        dot(point(shot[0],shot[1]),1.6,hero if shot[2]==0 else fire)
    hist=[k for k in F if t-tail<=k['t']<=t]
    for s in f['s']:
        i=s[0]
        if i and i not in new:continue
        col=fire if i else hero
        prev=None
        for k in hist:
            o=next((o for o in k['s'] if o[0]==i),None)
            if o:
                b=point(*o[1:3])
                if prev:line(prev,b,blend(panel,col,.27+.7*(1-(t-k['t'])/tail)),max(1.7,z*.34))
                prev=b
        if i:dot(point(*s[1:3]),1.7*z,None,fire,1)
        else:dot(point(*s[1:3]),1.22*z,None,hero,1)
        chip(*point(*s[1:3]),max(4,1.12*z),s[3],col)
    if contact:
        hit=rec['row']['firstHit'];moment=min(F,key=lambda q:abs(q['t']-hit))
        if abs(hit-t)<.08:
            o=moment['s'][0]
            dot(point(*o[1:3]),1.48*z,None,white,1.45)
    img=p.pic;p.pic,p.d=oldpic,oldd
    p.pic.paste(img,pp((x,y)))

def legend(x,y):
    for c,txt,w in [(hero,'Pilot',81),(gold,'Hangar',104),(fire,'New pair',117),(muted,'Other ships',134)]:
        dot((x,y+10),5,c);label(x+12,y-2,txt,16,data);x+=w
def regret():
    setup(1340,920)
    label(30,19,'A minute later, the door still opens your way',34,white,True)
    label(31,71,'Same rock field and pilot. One different key during a 0.3 s boost.',20,data)
    legend(862,73)
    times=[.6,1.6,5.04,62.56]
    titles=['Impact','Pilot pulls away','Crew restores cover','Next pair out']
    for j,t in enumerate(times):
        x=157+292*j
        label(x,116,titles[j],17,white,True);label(x+277,116,f'{t:.1f} s',16,data,False,'ra')
    for j,key in enumerate(['away','close']):
        y=149+301*j;r=trace[key]
        label(30,y+9,['W + D','W + A'][j],21,hero,True)
        label(30,y+43,['Open north','Open south'][j],17,data)
        label(30,y+170,'Damage',16,data)
        label(30,y+195,['0','78'][j],40,[prize,fire][j],True)
        label(30,y+250,'in 10 s',16,dim)
        for k,t in enumerate(times):
            window(r,t,157+k*292,y,279,286,[42,55,68,65][k],(0,[-3,-6,-6,-3][k]),[.6,1.3,1.5,1.12][k])
    line((30,766),(1309,766),'#273E55',1.1)
    label(31,784,'Mean damage from the pair across 128 maps',22,white,True)
    for j,(txt,num,col) in enumerate([('Open away',2.7,prize),('Random exit',32.6,data),('Open toward pilot',80.4,fire)]):
        x=31+433*j
        label(x,828,txt,18,col,True);label(x+396,824,f'{num:.1f}',21,white,True,'ra')
        rect((x,861,x+396,869),'#24384B');rect((x,861,x+396*num/90,869),col)
    label(31,887,'Example 423032. The pilot returns south after fighting elsewhere. The pair launches at 61.6 s. Earlier squads arrive normally.',15,dim)
    save('regret.png')

def notch():
    setup(1280,883)
    label(30,19,'A notch gives a head-on shove more leverage',34,white,True)
    label(31,70,'Same ship, same approach, same wheel inertia. The pilot aims at the hub and boosts forward and left.',19,data)
    for j,txt in enumerate(['First contact','0.4 s later','After one minute']):
        label(218+347*j,116,txt,18,white,True)
    for j,k in enumerate(['round','notch']):
        rec=trace[k];hit=rec['row']['firstHit'];y=151+284*j
        label(31,y+12,['Round plate','Notched plate'][j],22,white,True)
        label(31,y+128,'Final turn',17,data)
        label(31,y+161,('%.0f°'%(-rec['row']['turn']*180/pi)),42,[dim,prize][j],True)
        for n,t in enumerate([hit,hit+.4,rec['row']['t']]):
            x=218+n*347
            window(rec,t,x,y,333,270,[17,27,44][n],[(11.5,10.5),(11,7),(0,0)][n],.85,False,True)
    line((30,730),(1248,730),'#273E55',1.1)
    label(31,749,'One boost, at least 30° off the gap',20,white,True)
    label(31,789,'Round plates',17,data)
    label(31,821,'Notched plates',17,data)
    for j,(n,col) in enumerate([(38,muted),(62,prize)]):
        for i in range(86):rect((215+i*9,798+j*32,221+i*9,812+j*32),col if i<n else '#24384B')
        label(1012,788+j*32,f'{n} of 86 turns held',18,col,True)
    label(31,854,'Example 424041. The gold opening starts on the right. Each square stands for one approach in the held-out maps.',15,dim)
    save('notch.png')



def berth():
    setup(1326,953)
    label(30,19,'You can leave. The disabled ship can’t.',35,white,True)
    label(31,74,'One boost, then chase the nearest enemy. The reinforcements launch on their usual schedule.',20,data)
    x=34
    for text,col,step in [('Pilot',hero,84),('Hangar',gold,109),('First pair',fire,117),('Disabled ship',prize,159),('Other ships',muted,140)]:
        dot((x,128),5.2,col);label(x+13,115,text,17,data);x+=step
    for j,txt in enumerate(['The shove','First launch','After the fight moves on']):
        label(165+j*382,158,txt,18,white,True)
        label(531+j*382,158,['0.6 s','20.6 s','72.6 s'][j],16,data,False,'ra')
    for i,key in enumerate(['safe','swept']):
        r=trace[key];y=192+i*283
        label(31,y+10,['Open north','Open south'][i],20,white,True)
        label(31,y+43,['W + D','W + A'][i],17,hero)
        label(31,y+136,'Displaced',16,data)
        label(30,y+162,['0 u','35.7 u'][i],33,[prize,fire][i],True)
        for j,t in enumerate([.6,20.6,72.6]):
            x=165+j*382
            window(r,t,x,y,367,270,[54,58,88][j],(0,[0,0,-17][j]),[.6,1.2,3][j])
    line((31,770),(1295,770),'#273E55',1.3)
    label(31,787,'How far the disabled ship ended up from its berth',21,white,True)
    for j,(key,txt,co,values) in enumerate([('gold','Working hangar',prize,[9.92,32.34]),('random','Random exits',dim,[19.38,20.45])]):
        y=844+38*j;label(31,y-9,txt,17,data)
        for i,v in enumerate(values):
            x=215+i*552
            rect((x,y,x+391,y+10),'#23374A');rect((x,y,x+391*v/36,y+10),co if not i or j else fire)
            label(x+405,y-9,f'{v:.1f} u',18,white,True)
    for x,title in [(215,'Open away'),(767,'Open toward the ship')]:label(x,818,title,14,dim)
    label(31,920,'Example 429240 above. Means across 128 maps below. All disabled ships survived. The pilot averaged 3.9 kills per minute.',15,dim)
    save('berth.png')
if __name__=='__main__':regret();notch();berth()
