import numpy as np, os
from PIL import Image, ImageFilter, ImageDraw, ImageFont
rng=np.random.default_rng
FW,FH,SS=64,256,3
def zig(seed,amp,count):
    r=rng(seed); ph=r.random(); k=count*r.uniform(.8,1.25); jit=r.uniform(.5,1,64)
    def f(t):
        u=t*k+ph; i=np.floor(u).astype(int)%64
        return -amp*jit[i]*(u-np.floor(u))**1.5
    return f
def shape(kind,frame,scale,wm=1.0):
    h,w=FH*SS,FW*SS; yy,xx=np.mgrid[0:h,0:w]; y=yy/h; x=(xx/w-.5)*2   # x in [-1,1] across frame width
    r=rng(1000+frame*7)
    if kind=='stub':
        L=.92*scale*(1+r.uniform(-.1,.06)); Wd=.62*wm*(1+r.uniform(-.12,.12))
        t=np.clip(y/L,0,1); top=np.clip(y/.05+.35,0,1)**.5   # starts wide at nozzle (no gap)
        prof=top*((1-t)**1.2*.75+.25*np.sqrt(np.clip(1-t**4,0,1))*(1-.6*t))*(y<=L)
        z1=zig(frame*13+1,.35,2.2); z2=zig(frame*13+2,.35,2.2); p=prof*Wd
        return ((x>-(p+z1(y)*p))&(x<(p+z2(y)*p))&(p>0)).astype(float)
    if kind=='fan':
        out=np.zeros((h,w))
        for k,ang in enumerate((-.11,0,.11)):
            L=(.92 if k==1 else .62)*scale*(1+r.uniform(-.12,.08)); wd=(.34 if k==1 else .24)*wm
            ca,sa=np.cos(ang),np.sin(ang); dx=(xx/w-.5)*FW/FH; dy=y
            u=dx*sa+dy*ca; v=(dx*ca-dy*sa)*FH/FW*2
            t=np.clip(u/L,0,1); p=wd*np.clip(u/.03+.4,0,1)**.5*(1-t)**.9*(u<=L)*(u>=0)
            out=np.maximum(out,(np.abs(v)<p).astype(float))
        return out
def masks(kind,f,s=1):
    ws=.55+.45*s; rim=shape(kind,f,s,ws); mid=shape(kind,f,s*.8,ws*.68)*rim; core=shape(kind,f,s*.5,ws*.36)*mid
    return rim,mid,core
def bake(kind,out):
    os.makedirs(out,exist_ok=True)
    bands=Image.new('RGB',(FW*4,FH*2)); glow=Image.new('L',(FW*4,FH*2))
    for f in range(8):
        rim,mid,core=masks(kind,f)
        im=Image.fromarray((np.dstack([rim,mid,core])*255).astype(np.uint8)).resize((FW,FH),Image.LANCZOS)
        x,y=(f%4)*FW,(f//4)*FH; bands.paste(im,(x,y)); glow.paste(im.split()[0].filter(ImageFilter.GaussianBlur(6)),(x,y))
    bands.save(f'{out}/Rcs_{kind}_Bands.png'); glow.save(f'{out}/Rcs_{kind}_Glow.png')
def colour(kind,f,col,s=1):
    rim,mid,core=[np.array(Image.fromarray((m*255).astype(np.uint8)).resize((FW,FH),Image.LANCZOS),float)/255 for m in masks(kind,f,s)]
    b=np.array(col)/255; cR=b*.5; cM=np.minimum(1,b*1.05+.12); cC=np.minimum(1,.75+b*.3)
    rgb=np.zeros((FH,FW,3)); a=np.zeros((FH,FW))
    for m,c,al in ((rim,cR,.78),(mid,cM,.88),(core,cC,1)):
        rgb=rgb*(1-m[...,None])+c*m[...,None]; a=np.maximum(a,m*al)
    g=np.array(Image.fromarray((rim*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6)),float)/255*.6
    bg=np.array((14,16,26))/255
    out=bg+g[...,None]*b; out=out*(1-a[...,None])+rgb*a[...,None]
    return Image.fromarray((np.clip(out,0,1)*255).astype(np.uint8))
if __name__=='__main__':
    for k in ('stub','fan'): bake(k,'/tmp/claude-0/rcs/bake2')
    font=ImageFont.truetype('/mnt/project-files/menu-rework/source/a/Rajdhani-Medium.ttf',22)
    s=Image.new('RGB',(FW*2*8+40,FH*2*2+80),(14,16,26)); d=ImageDraw.Draw(s)
    for ri,k in enumerate(('stub','fan')):
        d.text((10,10+ri*(FH*2+40)),{'stub':'A long stub','fan':'C long fan'}[k]+'   (frames 0-3, then 60% and 35% push, then Bastion / Veil)',fill=(220,220,230),font=font)
        cols=[(254,134,26)]*4+[(254,134,26)]*2+[(43,210,247),(168,246,59)]
        for j,(f,sc) in enumerate([(0,1),(1,1),(2,1),(3,1),(0,.6),(0,.35),(1,1),(2,1)]):
            s.paste(colour(k,f,cols[j],sc).resize((FW*2,FH*2),Image.LANCZOS),(10+j*(FW*2+4),40+ri*(FH*2+40)))
    s.save('/mnt/project-files/engine-look/rcs-sketch-r4-long.png')
