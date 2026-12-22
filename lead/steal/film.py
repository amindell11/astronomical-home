"""python film.py <seed> <faction> <out.mp4>: the same theft against today's crew and the new one, from far enough out to see both you and the hull, lined up on the moment the thief lets go."""
import json,math,sys,numpy as np,imageio_ffmpeg as ff,subprocess
from PIL import Image,ImageDraw,ImageFont
seed,fac,out=sys.argv[1:4];W,H=800,450;SS=2;FPS=30;F=lambda n,b=False:ImageFont.truetype('C:/Windows/Fonts/'+('seguisb.ttf' if b else 'segoeui.ttf'),n*SS)
wrap=lambda a:(a+math.pi)%(2*math.pi)-math.pi;NAME={'bastion':'Bastion','shoal':'Shoal'}[fac]
V=[(json.load(open(f'frames_{seed}_{fac}-today.json')),f"Today's {NAME}"),(json.load(open(f'frames_{seed}_{fac}-new.json')),f'New {NAME}')]
def lerp(a,b,u):
    B={s[0]:s for s in b['s']};S=[]
    for s in a['s']:
        q=B.get(s[0],s);S.append([s[0],s[1],s[2]+(q[2]-s[2])*u,s[3]+(q[3]-s[3])*u,s[4]+wrap(q[4]-s[4])*u,s[5]])
    dt=(b['t']-a['t'])*u;P={s[0]:s for s in S};g=[]
    for r in a['r']:
        n=lambda x,y:min(S,key=lambda s:(s[2]-x)**2+(s[3]-y)**2);i,j=n(r[0],r[1]),n(r[2],r[3]);g.append([i[2],i[3],j[2],j[3]])
    return dict(t=a['t']+dt,hit=a['hit'],c=[p+(q-p)*u for p,q in zip(a['c'],b['c'])],s=S,r=g,q=[[x+vx*dt,y+vy*dt,vx,vy,c] for x,y,vx,vy,c in a['q']])
def at(fr,t):
    k=max(0,min(len(fr)-2,int(np.searchsorted([f['t'] for f in fr],t))-1));a,b=fr[k],fr[k+1];return lerp(a,b,min(1,max(0,(t-a['t'])/(b['t']-a['t']))))
C={'you':(127,212,255),'them':(255,166,92) if fac=='bastion' else (255,110,170),'hull':(214,220,230)}
def wide(v,t):
    # eased camera that keeps the thief, the hull and the near enemies in view
    X=[]
    for u in np.linspace(-.8,.8,9):
        fr=v['frames'];f=at(fr,min(max(t+u,fr[0]['t']),fr[-1]['t']-.001));h=next(s for s in f['s'] if s[1]=='hull');me=next((s for s in f['s'] if s[0]==0),h);dx,dy=abs(h[2]-me[2]),abs(h[3]-me[3]);X.append([(h[2]+me[2])/2,(h[3]+me[3])/2,max(34,dy/2+17,(dx/2+17)*9/16)])
    return list(np.mean(X,0))
def panel(f,rocks):
    im=Image.new('RGB',(W*SS,H*SS),'#0b0e14');d=ImageDraw.Draw(im);cx,cy,h=f['c'];k=H*SS/2/h;X=lambda x:(x-cx)*k+W*SS/2;Y=lambda y:(cy-y)*k+H*SS/2
    for x,y,r in rocks:
        if abs(x-cx)<h*2+r and abs(y-cy)<h+r+2: d.ellipse([X(x-r),Y(y+r),X(x+r),Y(y-r)],fill='#222a38')
    for a,b,c,e in f['r']: d.line([X(a),Y(b),X(c),Y(e)],fill='#8a97a8',width=2*SS)
    for id,kd,x,y,yaw,th in f['s']:
        n=(-math.sin(yaw),math.cos(yaw));p=(n[1],-n[0]);A=lambda q,s:(X(x+n[0]*q+p[0]*s),Y(y+n[1]*q+p[1]*s))
        if kd=='hull': d.polygon([A(2.4,.6),A(1.1,1.9),A(-1.7,1.6),A(-.8,.2),A(-2.3,-1.2),A(.3,-1.9)],fill=C[kd]);continue
        if th>.08: d.polygon([A(-1.6,.9),A(-3.2-2.6*th,0),A(-1.6,-.9)],fill='#ffe08a')
        d.polygon([A(3.9,0),A(-2,2),A(-1.1,0),A(-2,-2)],fill=C[kd])
    for x,y,vx,vy,s in f['q']: L=math.hypot(vx,vy) or 1;d.line([X(x),Y(y),X(x-vx/L*2.5),Y(y-vy/L*2.5)],fill=C['them'] if s else C['you'],width=2*SS)
    me=[s for s in f['s'] if s[0]==0]
    if me and 0<=f['t']-f['hit']<=.5: d.ellipse([X(me[0][2]-4.5),Y(me[0][3]+4.5),X(me[0][2]+4.5),Y(me[0][3]-4.5)],outline='#ff5a4d',width=2*SS)
    return im,bool(me)
A=[next(f['a'] for f in v['frames'] if f['a']) for v,_ in V];T0,T1=-8,12;N=int((T1-T0)*FPS);OW,OH=W*2+12,H+88
p=subprocess.Popen([ff.get_ffmpeg_exe(),'-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{OW}x{OH}','-r',str(FPS),'-i','-','-c:v','libx264','-crf','20','-pix_fmt','yuv420p','-movflags','+faststart',out],stdin=subprocess.PIPE)
for i in range(N):
    t=T0+i/FPS;big=Image.new('RGB',(OW*SS,OH*SS),'#0b0e14');d=ImageDraw.Draw(big)
    for j,(v,name) in enumerate(V):
        fr=v['frames'];tt=A[j]+t;last=fr[-1]['t'];f=at(fr,min(max(tt,fr[0]['t']),last-.001));f['c']=wide(v,min(tt,last-1));im,me=panel(f,v['rocks']);x0=j*(W+12)*SS;big.paste(im,(x0,44*SS));d.text((x0+14*SS,8*SS),name,font=F(19,True),fill='#e6edf6')
        dead=tt>=last-.05 and last-A[j]<T1-.5;d.text((x0+14*SS,(H+52)*SS),'You are dead' if dead else 'You are towing their hull' if t<0 else f'You let go {t:.0f} s ago',font=F(16),fill='#ff8a7a' if dead else '#c5d0de')
    im=big.resize((OW,OH),Image.LANCZOS);p.stdin.write(np.asarray(im).tobytes())
    if i in(int(-T0*FPS)-30,int((-T0+3)*FPS),int((-T0+8)*FPS)): im.save(out.replace('.mp4',f'_{i}.png'))
p.stdin.close();p.wait();print(A,[v['frames'][-1]['t'] for v,_ in V])
