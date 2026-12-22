from pathlib import Path
from PIL import Image,ImageDraw
import json,math
S=3
W,H,G=300,205,6
pt=lambda x,y:(round(x*S),round(y*S))
def paint(F):
    im=Image.new('RGB',pt(W,H),'#0F1B2C')
    d=ImageDraw.Draw(im)
    points=[p for f in F for p in f['s']]
    z=min(6.5,(W/2-14)/max(abs(p[1]) for p in points),(H*.66-12)/max(1,max(p[2] for p in points)),(H*.34-12)/max(1,max(-p[2] for p in points)))
    def xy(x,y):return pt(W/2+x*z,H*.66-y*z)
    def disk(x,y,r,fill,ed=None):
        d.ellipse([xy(x-r,y+r),xy(x+r,y-r)],fill=fill,outline=ed,width=3)
    for x in range(-25,26,4):
        for y in range(-12,25,4):disk(x,y,.09,'#2F4257')
    d.line([xy(-6,0),xy(6,0)],fill='#516782',width=3*S)
    for j in range(10):disk(1.2*(j-4.5),0,max(.33,1.3/z),'#FACD82')
    for id in range(2,6):
        coords=[(f['t'],v) for f in F for v in f['s'] if v[0]==id]
        if not coords:continue
        old=coords[0][1];disk(old[1],old[2],.45,None,'#87A3BC')
        for t,b in coords[1:]:
            color=tuple(round(a+(b-a)*t/10)for a,b in zip([50,75,99],[162,211,251]))
            d.line((xy(old[1],old[2]),xy(b[1],b[2])),fill=color,width=round(1.7*S));old=b
        _,x,y,a,r=coords[-1][1]
        r=max(r,5.7/z)
        u,v=-math.sin(a),math.cos(a)
        p=lambda j,k:xy(x+r*(u*j+v*k),y+r*(v*j-u*k))
        d.polygon([p(1,0),p(.46,.77),p(-.67,.81),p(-.86,0),p(-.67,-.81),p(.46,-.77)],fill='#E49A62',outline='#FCC692',width=S)
        d.line([p(-.4,0),p(.65,0)],fill='#14273C',width=2*S)
    return im
packets=json.loads(Path('watch.json').read_text())
img=Image.new('RGB',pt((W+G)*4-G,(H+G)*3-G),'#040B14')
for i,q in enumerate(packets):img.paste(paint(q),pt(i%4*(W+G),i//4*(H+G)))
img.resize((img.width//S,img.height//S),Image.Resampling.LANCZOS).save('watch.png')

