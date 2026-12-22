from PIL import Image, ImageDraw
from pathlib import Path
from math import sin,cos,hypot
import json

W,H,S=343,225,3
G,split,rows=5,27,14
papers=json.loads(Path('blind-flights.json').read_text())
def loc(x,y):return round(x*S),round(y*S)
def blend(a,b,f):return tuple(round(i+(j-i)*f) for i,j in zip(a,b))

def zoom(pair):
    pts=[p for q in pair for f in q['frames'] for p in f['s'] if p[1]==1]
    return min(8.9,(W*.5-12)/max(1,max(abs(p[2]-1.5)for p in pts)),
               (H*.5-12)/max(1,max(abs(p[3]-3)for p in pts)))

def panel(packet,scale):
    im=Image.new('RGB',loc(W,H),'#0D1B2A')
    d=ImageDraw.Draw(im)
    def p(x,y):return loc(W/2+(x-1.5)*scale,H/2-(y-3)*scale)
    def disk(x,y,r,fill,border=None,width=1):
        d.ellipse([p(x-r,y+r),p(x+r,y-r)],fill=fill,outline=border,width=round(width*S))
    def line(points,fill,width):
        d.line([p(x,y)for x,y in points],fill=fill,width=round(width*S),joint='curve')
    for y in range(-20,35,4):
        for x in range(-30,40,4):disk(x,y,.09,'#2A4053')
    disk(-15,9,5,'#20354A','#384F62')
    line([(-6,0),(6,0)],'#7FA7AB',3.7)
    for i in range(10):disk((i-4.5)*1.2,0,.27,'#ABDBD4')
    F=packet['frames']
    paths={}
    for f in F:
        for v in f['s']:paths.setdefault(v[0],[]).append([f['t'],*v[1:6]])
    end={s[0] for s in F[-1]['s']}
    falls={i:(t,x,y) for t,i,x,y in packet['loss']}
    for side,a,b in [(3,(43,35,62),(142,100,161)),(2,(70,70,51),(210,177,87)),(1,(50,94,130),(74,208,255))]:
        for i,V in paths.items():
            if V[0][1]!=side:continue
            for j,((t,_,x,y,*_),(_,_,u,v,*_))in enumerate(zip(V,V[1:])):
                line([(x,y),(u,v)],blend(a,b,.15+.85*j/len(V)),2 if side==1 else 1.1)
            if side==1:
                disk(*V[0][2:4],.35,'#152D44','#728DA2',.9)
                for t in range(1,10):
                    if t>V[-1][0]:break
                    v=min(V,key=lambda x:abs(x[0]-t))
                    disk(*v[2:4],.18,'#CEEFFF')
    for side in (3,2,1):
        for i,V in paths.items():
            t,kind,x,y,angle,r=V[-1]
            if kind!=side:continue
            if i in falls or i not in end:
                if side!=1: continue
                if i in falls:t,x,y=falls[i]
                disk(x,y,.8,'#0D1B2A','#56C4EA',1)
                for sign in [-1,1]:line([(x-.41,y-.41*sign),(x+.41,y+.41*sign)],'#71D4F3',1.3)
                continue
            if side==2:
                d.polygon([p(x+cos(k*1.570796)*r,y+sin(k*1.570796)*r)for k in range(4)],
                  fill='#E7B96A',outline='#FFE1A0',width=S)
            else:
                nx,ny=-sin(angle),cos(angle)
                v=lambda j,k:p(x+r*(nx*j+ny*k),y+r*(ny*j-nx*k))
                d.polygon([v(1.1,0),v(-.73,.74),v(-.4,0),v(-.73,-.74)],
                    fill='#68D5FF' if side==1 else '#B682BB',outline='#102435',width=2)
    return im

picture=Image.new('RGB',loc(4*W+2*G+split,6*H+5*rows),'#030B14')
for j,pair in enumerate(papers):
    scale=zoom(pair)
    for k,packet in enumerate(pair):
        picture.paste(panel(packet,scale),loc((j%2)*(2*W+G+split)+k*(W+G),(j//2)*(H+rows)))
picture.resize((picture.width//S,picture.height//S),Image.Resampling.LANCZOS).save('blind.png')

