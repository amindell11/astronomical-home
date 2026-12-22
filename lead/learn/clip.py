"""python clip.py: two visits by the same pilot to the same crew, side by side, on the game's own camera. From opus/r5/visit_frames.json."""
import json,math,cv2,numpy as np,imageio_ffmpeg as ff,subprocess
from PIL import Image,ImageDraw,ImageFont
D=[d for d in json.load(open('../../opus/r5/visit_frames.json')) if d['who']=='learns'][0]
W,H=800,450;SS=2;FPS=30;F=lambda n,b=False:ImageFont.truetype('C:/Windows/Fonts/'+('seguisb.ttf' if b else 'segoeui.ttf'),n*SS)
wrap=lambda a:(a+math.pi)%(2*math.pi)-math.pi
def lerp(a,b,u):
    B={s[0]:s for s in b['s']};S=[]
    for s in a['s']:
        q=B.get(s[0],s);S.append([s[0],s[1],s[2]+(q[2]-s[2])*u,s[3]+(q[3]-s[3])*u,s[4]+wrap(q[4]-s[4])*u,s[5]])
    dt=(b['t']-a['t'])*u
    return dict(t=a['t']+dt,hit=a['hit'],sh=a['sh'],hl=a['hl'],c=[p+(q-p)*u for p,q in zip(a['c'],b['c'])],s=S,q=[[x+vx*dt,y+vy*dt,vx,vy,c] for x,y,vx,vy,c in a['q']],f=[[x+vx*dt,y+vy*dt,vx,vy] for x,y,vx,vy in a['f']])
def at(fr,t):
    i=max(0,min(len(fr)-2,next((k for k,f in enumerate(fr) if f['t']>t),len(fr)-1)-1));a,b=fr[i],fr[i+1];return lerp(a,b,min(1,max(0,(t-a['t'])/max(1e-6,b['t']-a['t']))))
def watched(f):
    me=next((s for s in f['s'] if s[0]==0),None)
    if not me: return False,[]
    cx,cy,h=f['c'];on=[s for s in f['s'] if s[1]=='them' and abs(s[2]-cx)<h*16/9 and abs(s[3]-cy)<h and abs(wrap(math.atan2(-(me[2]-s[2]),me[3]-s[3])-s[4]))<.35]
    return me[5]<.05,on
def panel(f,tr):
    im=Image.new('RGB',(W*SS,H*SS),'#0b0e14');d=ImageDraw.Draw(im,'RGBA');cx,cy,h=f['c'];k=H*SS/2/h;X=lambda x:(x-cx)*k+W*SS/2;Y=lambda y:(cy-y)*k+H*SS/2
    for x,y,r in D['rocks']:
        if abs(x-cx)<h*2+r and abs(y-cy)<h+r+2: d.ellipse([X(x-r),Y(y+r),X(x+r),Y(y-r)],fill='#222a38')
    C={'you':(127,212,255),'them':(125,255,168),'hull':(154,163,178)};drift,on=watched(f);ids={s[0] for s in on}
    for id,kd,x,y,yaw,th in f['s']:
        n=(-math.sin(yaw),math.cos(yaw));p=(n[1],-n[0]);A=lambda q,s:(X(x+n[0]*q+p[0]*s),Y(y+n[1]*q+p[1]*s))
        if kd=='hull': d.polygon([A(2.4,.6),A(1.1,1.9),A(-1.7,1.6),A(-.8,.2),A(-2.3,-1.2),A(.3,-1.9)],fill=C[kd]);continue
        if id in ids: d.polygon([A(3,0),A(26,5.5),A(26,-5.5)],fill=(125,255,168,34))
        if th>.08: d.polygon([A(-1.6,.9),A(-3.2-2.6*th,0),A(-1.6,-.9)],fill='#ffa63d')
        d.polygon([A(3.2,0),A(-1.6,1.6),A(-.9,0),A(-1.6,-1.6)],fill=C[kd])
    for x,y,vx,vy in f['f']: L=math.hypot(vx,vy) or 1;d.line([X(x),Y(y),X(x-vx/L*2.5),Y(y-vy/L*2.5)],fill='#ffb454',width=3*SS)
    for x,y,vx,vy,s in f['q']: L=math.hypot(vx,vy) or 1;d.line([X(x),Y(y),X(x-vx/L*2.5),Y(y-vy/L*2.5)],fill=C['them'] if s else C['you'],width=2*SS)
    me=[s for s in f['s'] if s[0]==0]
    if me and 0<=f['t']-f['hit']<=.6: d.ellipse([X(me[0][2]-4.5),Y(me[0][3]+4.5),X(me[0][2]+4.5),Y(me[0][3]-4.5)],outline='#ff5a4d',width=2*SS)
    return im
V=[(D['V'][0]['fr'],'First visit'),(D['V'][2]['fr'],'Third visit, same way in')];N=int(24.8*FPS);tot=[[0,0],[0,0]];OW,OH=W*2+12,H+92
p=subprocess.Popen([ff.get_ffmpeg_exe(),'-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{OW}x{OH}','-r',str(FPS),'-i','-','-c:v','libx264','-crf','20','-pix_fmt','yuv420p','-movflags','+faststart','learn.mp4'],stdin=subprocess.PIPE)
for i in range(N):
    big=Image.new('RGB',(OW*SS,OH*SS),'#0b0e14');d=ImageDraw.Draw(big)
    for j,(fr,name) in enumerate(V):
        f=at(fr,i/FPS);dr,on=watched(f)
        if dr and any(s[1]=='them' and abs(s[2]-f['c'][0])<f['c'][2]*16/9 and abs(s[3]-f['c'][1])<f['c'][2] for s in f['s']): tot[j][1]+=1;tot[j][0]+=bool(on)
        x0=j*(W+12)*SS;big.paste(panel(f,None),(x0,46*SS));d.text((x0+14*SS,9*SS),name,font=F(19,True),fill='#e6edf6')
        if tot[j][1]: d.text((x0+14*SS,(H+56)*SS),f'Looking at you for {100*tot[j][0]/tot[j][1]:.0f}% of the time you were drifting so far',font=F(15),fill='#9fb0c4')
    p.stdin.write(np.asarray(big.resize((OW,OH),Image.LANCZOS)).tobytes())
    if i in(150,420,700): big.resize((OW,OH),Image.LANCZOS).save(f'clip_{i}.png')
p.stdin.close();p.wait();print(tot,[round(100*a/b) for a,b in tot])
