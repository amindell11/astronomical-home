from pathlib import Path
from math import sin,cos,pi
import json
from PIL import Image,ImageDraw
S=3
W,H,G=289,230,7
def point(x,y):return round(x*S),round(y*S)
def panel(rows):
    img=Image.new('RGB',point(W,H),'#0D1A29');d=ImageDraw.Draw(img)
    z=6.9
    def xy(x,y):return point(W*.5+(x+12)*z,H*.5-y*z)
    def line(a,b,c,w=1):
        d.line((xy(*a),xy(*b)),fill=c,width=round(w*S))
    def circle(x,y,r,c,edge,width=1):
        d.ellipse((xy(x-r,y+r),xy(x+r,y-r)),fill=c,outline=edge,width=round(width*S))
    for x in range(-32,10,4):
        for y in range(-18,19,4):circle(x,y,.075,'#30465B',None)
    circle(0,0,1.18,'#374964','#FFD788',1.3)
    for j in range(8):
        a=j*pi/4;line((1.5*cos(a),1.5*sin(a)),(2.07*cos(a),2.07*sin(a)),'#DBB271',.9)
    for i,x,y,nx,ny,r in rows:
        def near(a,b):return xy(x+r*(a*nx+b*ny),y+r*(a*ny-b*nx))
        hull=[(1.34,0),(-.92,1),(-.55,0),(-.92,-1)] if i==0 else [(1.07,0),(.59,.77),(-.61,.91),(-.97,.35),(-.80,0),(-.97,-.35),(-.61,-.91),(.59,-.77)]
        v=[near(*a) for a in hull]
        d.polygon(v,fill='#72CEFD' if not i else '#F29259')
        d.line(v+[v[0]],fill='#C8F3FF' if not i else '#FFC093',width=S)
        d.line((near(-.39,0),near(.7,0)),fill='#0A1C2D',width=round(1.5*S))
    return img
data=json.loads(Path('blind-still.json').read_text())
sheet=Image.new('RGB',point(4*(W+G)-G,3*(H+G)-G),'#050C15')
for j,s in enumerate(data):sheet.paste(panel(s),point(j%4*(W+G),j//4*(H+G)))
sheet.resize((sheet.width//S,sheet.height//S),Image.Resampling.LANCZOS).save('before.png')

