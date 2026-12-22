from pathlib import Path
import sys,json
from math import cos,sin,pi
from PIL import Image,ImageDraw
S=3
W,H,G=319,219,8
def pt(x,y):return (round(x*S),round(y*S))
def panel(d):
    img=Image.new('RGB',pt(W,H),'#101A28')
    g=ImageDraw.Draw(img)
    frames=d['frames'];t=frames[-1]['t']
    track=[q for f in frames for q in f['s']]
    z=min(4.45,(W/2-8)/max(abs(q[1]-2) for q in track),(H/2-8)/max(abs(q[2]) for q in track))
    def xy(x,y):return pt(W/2+(x-2)*z,H/2-y*z)
    def circle(x,y,r,c,b=None,s=1):
        g.ellipse((xy(x-r,y+r),xy(x+r,y-r)),fill=c,outline=b,width=round(s*S))
    def ln(x,y,X,Y,c,s=1):
        g.line((xy(x,y),xy(X,Y)),fill=c,width=round(s*S))
    for x in range(-30,35,5):
        for y in range(-20,21,5):circle(x,y,.08,'#31445B')
    rock=d['rock'];rx,ry=rock['x'],rock['y']
    g.rectangle([xy(rx-3.4,ry),xy(rx+3.4,ry-26)],fill='#17393F')
    circle(rx,ry,5,'#394858','#67819A')
    P=d['pile']
    for j in range(28):
        a=j*pi/14;b=a+.13
        ln(P['x']+P['r']*cos(a),P['y']+P['r']*sin(a),P['x']+P['r']*cos(b),P['y']+P['r']*sin(b),'#BE9066',1.1)
    for id in [2,3,4,5,6,7,1]:
        tracks=[(frame['t'],q[1],q[2]) for frame in frames for q in frame['s'] if q[0]==id]
        if not tracks:continue
        for k,((_,x,y),(time,a,b)) in enumerate(zip(tracks,tracks[1:])):
            f=.2+.8*time/(t or 1)
            color=tuple(round(a+(b-a)*f) for a,b in zip((19,32,46),(255,211,106) if id==1 else (136,178,208)))
            ln(x,y,a,b,color,2.2 if id==1 else 1.25)
        for time,x,y in tracks:
            if abs(time-round(time))<.0001:circle(x,y,.33 if id==1 else .26,'#FCE3A5' if id==1 else '#9DB6C9')
        t0,x,y=tracks[-1]
        if id==1:
            points=[xy(x+1.65*cos(a*pi/2),y+1.65*sin(a*pi/2)) for a in range(4)]
            g.polygon(points,fill='#FFDF84',outline='#070C11',width=S)
        elif t0>=t-.001:circle(x,y,.99,'#E1ECF6','#091321',.8)
        else:circle(x,y,.92,None,'#89A0B3',1.1)
    return img
d=json.loads(Path('blind-tracks.json').read_text())
im=Image.new('RGB',pt(4*(W+G)-G,3*(H+G)-G),'#060C14')
for i,r in enumerate(d):im.paste(panel(r),pt(i%4*(W+G),i//4*(H+G)))
im.resize((im.width//S,im.height//S),Image.Resampling.LANCZOS).save('tracks.png')

