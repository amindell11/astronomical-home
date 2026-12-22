from pathlib import Path
import sys,json,base64,zlib
import numpy as np
from PIL import Image,ImageDraw
from math import cos,sin,pi
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import draw as p
from draw import setup,dot,pp,rect,line,label,save,white,dim,data,hero,bg

def paint(r,blank=True):
    w,h,z=r['W'],r['H'],r['z']
    X=lambda x:(x-r['x0'])*z
    Y=lambda y:(r['y0']-y)*z
    setup(w,h)
    rect((0,0,w,h),'#09111D')
    for x in np.arange(-40,42,4):
        for y in np.arange(-30,32,4):dot((X(x),Y(y)),.78,'#4C5965')
    raw=Image.frombytes('RGBA',(w,h),zlib.decompress(base64.b64decode(r['layer'])))
    p.pic.paste(raw.resize(p.pic.size,Image.Resampling.BILINEAR),(0,0),raw.getchannel('A').resize(p.pic.size,Image.Resampling.BILINEAR))
    for b in r['rows']:
        x,y=X(b['x']),Y(b['y']);R=b['r']*z
        if b['kind']=='rock':
            dot((x,y),R,'#364457','#677B92',1)
            dot((x-R*.28,y-R*.14),R*.23,'#283545')
            dot((x+R*.27,y+R*.35),R*.14,'#2B384B')
            dot((x+R*.22,y-R*.36),R*.11,'#2D3A4E')
        else:
            k=b['kind'];isBlue=b.get('id')==0;color=hero if isBlue else '#FF9868'
            if k in ['lifeboat','disabled']:
                dot((x,y),R,'#152D36','#73EDD6',2)
                for j in [1,-1]:line((x+j*R*.5,y),(x,y+.6*R),'#60DCC3',1.8)
                continue
            if k=='deck':dot((x,y),R,'#192536','#B9BAC7',1.4);continue
            if k=='wreck':dot((x,y),R,'#765549','#B29476',1.5);continue
            a=b['a'];u,v=-sin(a),-cos(a)
            def xy(i,j):return x+R*(u*i-v*j),y+R*(v*i+u*j)
            points=[(.92,0),(.55,.8),(-.65,.95),(-.98,.32),(-.79,0),(-.98,-.32),(-.65,-.95),(.55,-.8)]
            if isBlue:points=[(1.3,0),(-1,1),(-.56,0),(-1,-1)]
            vs=[pp(xy(i,j)) for i,j in points]
            p.d.polygon(vs,fill=color if isBlue or k=='rival' else '#DC784C')
            p.d.line(vs+vs[:1],fill='#FFD1A6' if not isBlue else '#D6FAFF',width=p.S)
            line(xy(-.5,0),xy(.59,0),'#1B2536',2.2)
        p.d.arc(pp((x-R,y-R,x+R,y+R)),211,329,fill='#F5C885',width=max(2,round(.16*z*p.S)))
    if blank:
        x,y=X(0),Y(0);R=1.6*z
        dot((x,y),R,None,white,1.7)
        p.d.polygon([pp((x+R*.38*cos(a*pi/2),y+R*.38*sin(a*pi/2))) for a in range(4)],fill=white)
    return p.pic.copy()
def sheet():
    a=json.loads(Path('blind-panels.json').read_text())
    w,h=a[0]['W'],a[0]['H'];img=Image.new('RGB',((4*w+24)*p.S,(3*h+16)*p.S),'#030812')
    for i,r in enumerate(a):img.paste(paint(r),pp((i%4*(w+8),i//4*(h+8))))
    img.resize((img.width//p.S,img.height//p.S),Image.Resampling.LANCZOS).save('shadows.png')
if __name__=='__main__':sheet()

