from PIL import Image, ImageDraw, ImageFont
from functools import lru_cache
from pathlib import Path
import math,json

S=2
BG='#0B1420'; PANEL='#111F30'; FG='#F3F8FF'; DIM='#AAC0D5'; GRID='#253C4F'
TEAL='#79EDC6'; SUN='#FFCC7C'; BLUE='#6BD5F9'; PINK='#FD91B4'; FAINT='#4C677F'; ACCENT='#EFEDF7'
def p(x,y):return (round(x*S),round(y*S))
def rect(x,y,u,v):return p(x,y)+p(u,v)
@lru_cache(None)
def font(size,bold):
    for face in (('segoeuib.ttf','DejaVuSans-Bold.ttf') if bold else ('segoeui.ttf','DejaVuSans.ttf')):
        try:return ImageFont.truetype(face,size*S)
        except OSError:pass
    raise OSError('Install Segoe UI or DejaVu Sans')
class Figure:
    def __init__(self,w,h):
        self.wh=w,h
        self.im=Image.new('RGB',p(w,h),BG)
        self.d=ImageDraw.Draw(self.im)
    def save(self,name):self.im.resize(self.wh,Image.Resampling.LANCZOS).save(name)
    def text(self,x,y,s,size=18,c=FG,b=False,anchor='lt'):
        self.d.text(p(x,y),s,font=font(size,b),fill=c,anchor=anchor)
    def line(self,pts,c,width=1):
        self.d.line([p(x,y) for x,y in pts],c,width=round(S*width),joint='curve')
    def disk(self,x,y,r,fill=None,edge=None,width=1):
        self.d.ellipse(rect(x-r,y-r,x+r,y+r),fill=fill,outline=edge,width=round(S*width))
    def box(self,x,y,w,h,c=PANEL,r=12):self.d.rounded_rectangle(rect(x,y,x+w,y+h),r*S,fill=c)
    def ship(self,x,y,yaw,r,c,down=False):
        u=-math.sin(yaw);v=math.cos(yaw)*(1 if down else -1)
        def xy(a,b):return p(x+(u*a-v*b)*r,y+(v*a+u*b)*r)
        self.d.polygon([xy(1.2,0),xy(-.8,.82),xy(-.48,0),xy(-.8,-.82)],fill=c,outline=BG,width=S)
    def diamond(self,x,y,r):
        self.d.polygon([p(x-r,y),p(x,y-r),p(x+r,y),p(x,y+r)],fill=SUN,outline='#FFDC96',width=S)
    def ray(self,x,y,a,b,box,c,width=2,step=False):
        if abs(a)+abs(b)<1e-6:return
        l,t,r,d=box
        if not(l<=x<=r and t<=y<=d):return
        end=min((r-x)/a if a>0 else (l-x)/a if a<0 else 1e6,(d-y)/b if b>0 else (t-y)/b if b<0 else 1e6)
        if step:
            for v in range(0,int(end),10):
                z=min(end,v+6)
                self.line([(x+v*a,y+v*b),(x+z*a,y+z*b)],c,width)
        else:self.line([(x,y),(x+end*a,y+end*b)],c,width)

def nearest(frames,t):return min(frames,key=lambda f:abs(f['t']-t))
def body(f,i):return next((q for q in f['s']if q[0]==i),None)

def return_picture():
    src=json.loads(Path('retakes.json').read_text())
    data=next(v for v in src if v['seed']==445331 and v['variant']=='priced')
    e=data['event'];index=e['hatch'];hx=1.2*(index-4.5)
    fig=Figure(1488,903)
    fig.text(46,34,'One guard crossed the deck and came back',35,FG,True)
    fig.text(47,90,'Map 445331   /   Selected from 48 fights   /   The same Shoal gun stays in range',19,DIM)
    for x,c,s in [(49,BLUE,'Tracked guard'),(316,PINK,'Shoal and its gun line'),(666,TEAL,'Target hatch'),(884,SUN,'Loose wreck')]:
        fig.disk(x+5,142,5,c);fig.text(x+19,133,s,17,c,True)
    fs=data['actual']['frames']
    for j,(t,caption)in enumerate([(5.56,'Leaves the hatch'),(7.68,'Crosses to the far side'),(10.64,'Returns to shade it')]):
        frame=nearest(fs,t)
        left=46+471*j;top=173;W=453;H=307
        fig.box(left,top,W,H)
        def X(x):return left+W/2+x*19
        def Y(y):return top+H/2-y*19
        for x in range(-10,11,2):
            for y in range(-6,7,2):fig.disk(X(x),Y(y),1.35,GRID)
        fig.line([(X(-6),Y(0)),(X(6),Y(0))],FAINT,4)
        for i in range(10):fig.disk(X(1.2*(i-4.5)),Y(0),4,DIM if i!=index else TEAL)
        fig.disk(X(hx),Y(0),11,None,TEAL,2.5)
        actor=body(frame,e['id']);gun=body(frame,e['by'])
        trail=[body(g,e['id'])for g in fs if g['t']<=frame['t']]
        trail=[(X(v[2]),Y(v[3]))for v in trail if v]
        fig.line(trail,'#3F8CA8',3)
        for f in fs:
            if f['t']>frame['t'] or abs(f['t']-round(f['t']))>.025:continue
            v=body(f,e['id'])
            if v:fig.disk(X(v[2]),Y(v[3]),3.2,BLUE)
        if gun:
            a=gun[4]
            fig.ray(X(gun[2]),Y(gun[3]),-math.sin(a),-math.cos(a),(left+3,top+3,left+W-3,top+H-3),PINK,2.5)
        for i,side,x,y,a,r in frame['s']:
            if abs(x)>10.5 or abs(y)>7:continue
            if side==2:fig.diamond(X(x),Y(y),r*11.5)
            else:fig.ship(X(x),Y(y),a,r*12.5,BLUE if i==e['id'] else PINK if i==e['by']else FAINT)
        fig.text(left+2,top+H+18,f'{t:.2f} s',20,BLUE,True)
        fig.text(left+95,top+H+18,caption,20,FG,True)
    fig.text(47,569,'Did the same guard hold this hatch for half a second?',23,FG,True)
    fig.text(47,614,'Actual bearing',18,BLUE,True)
    fig.text(47,670,'Reported aim fixed',18,SUN,True)
    def T(t):return 267+1144*(t-4.6)/8.9
    for i in range(5,14):
        fig.line([(T(i),598),(T(i),705)],GRID,1)
        fig.text(T(i),718,str(i)+' s',15,DIM,False,'mt')
    for j,(name,c) in enumerate([('actual',BLUE),('fixed',SUN)]):
        y=625+j*56
        fig.line([(267,y),(1411,y)],GRID,3)
        row=data[name]
        for a,b in zip(row['frames'],row['frames'][1:]):
            if a['own'] and a['t']<13.5:
                fig.line([(T(a['t']),y),(T(min(b['t'],13.5)),y)],c,15)
        if row['d']['died']:
            x=T(row['d']['died'])
            for sign in (-1,1):fig.line([(x-6,y-6*sign),(x+6,y+6*sign)],PINK,2.5)
            fig.text(x+15,y-10,'Guard lost',16,PINK)
    fig.text(47,775,'The colored bands show shade from this guard alone. The real shooter approached from below the deck.',18,FG)
    fig.text(47,810,'In the paired replay only the guard’s report of that gun’s aim changed. The shooter could still turn and fire.',18,DIM)
    fig.text(47,845,'Two other planned returns still happened under the false bearing. This example does not establish a general response.',18,DIM)
    fig.save('return.png')

if __name__=='__main__':return_picture()
