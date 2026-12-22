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
    if not blank:
        for side in [-1,1]:
            x,y=X(15+side*3.2),Y(2.7)
            for v in np.arange(2.7,-15.9,-1):line((x,Y(v)),(x,Y(v-.48)),'#79CDF7',1.1)
            line((x,y),(x-side*z*1.25,y),hero,2.3);line((x,y),(x,y+z*1.4),hero,2.3)
        line((X(-6),Y(0)),(X(6),Y(0)),'#374455',5)
        for a in range(10):dot((X((a-4.5)*1.2),Y(0)),3,'#A7C1C8','#09131A',.6)
        if r.get('rope'):
            u,v=[next(o for o in r['rows']if o.get('id')==k) for k in [0,r['rope']]]
            line((X(u['x']),Y(u['y'])),(X(v['x']),Y(v['y'])),hero,2.4)
    if 'trails' in r:
        hist=r['trails']
        for j,(before,after) in enumerate(zip(hist,hist[1:])):
            for i,x,y in after:
                a=next((s for s in before if s[0]==i),None)
                if a:
                    c=p.blend('#1D2734',white if i==6 else '#F39B62',.22+.72*(j+1)/len(hist))
                    line((X(a[1]),Y(a[2])),(X(x),Y(y)),c,2.4 if i==6 else 1.8)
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
                level=b.get('sun') or 0
                color='#78F3CA' if level<.1 else '#FFCB65' if level<.45 else '#FF795B'
                dot((x,y),R,'#0D2433',white,1.5);dot((x,y),R+3.5,None,color,1.85)
                p.d.polygon([pp((x+R*.51*cos(a*pi/2),y+R*.51*sin(a*pi/2))) for a in range(4)],fill=white if k=='lifeboat' else '#FFB671')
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

