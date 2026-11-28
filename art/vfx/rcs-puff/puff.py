import numpy as np, json
from PIL import Image, ImageDraw, ImageFont, ImageFilter
rng=np.random.default_rng
W,H,SS=96,96,3
BG=np.array((14,16,26))/255
def zig(seed,amp,count):
    r=rng(seed); ph=r.random(); k=count*r.uniform(.8,1.25); jit=r.uniform(.5,1,64)
    def f(t):
        u=t*k+ph; i=np.floor(u).astype(int)%64
        return -amp*jit[i]*(u-np.floor(u))**1.5
    return f
def polar_mask(cx,cy,rfun,yy,xx):
    dx=xx-cx; dy=yy-cy; r=np.hypot(dx,dy); a=np.arctan2(dx,dy)  # a=0 points down (+y)
    return (r<rfun(a)).astype(float)
def shape(kind,frame,scale,seed):
    h=w=H*SS; yy,xx=np.mgrid[0:h,0:w]/h
    r=rng(seed*31+frame*7)
    if kind=='stub':   # short BD2 teardrop, nozzle at top centre
        L=.62*scale*(1+r.uniform(-.12,.12)); Wd=.36*scale*(1+r.uniform(-.15,.15))
        y=yy; x=(xx-.5)
        t=np.clip(y/L,0,1); top=np.clip(y/.12,0,1)**.5
        prof=top*((1-t)**1.0*.64+.36*np.sqrt(np.clip(1-t**4,0,1))*(1-.45*t))*(y<=L)
        z1=zig(seed+frame*13+1,.3,1.5); z2=zig(seed+frame*13+2,.3,1.5)
        p=prof*Wd
        return ((x>-(p+z1(y)*p))&(x<(p+z2(y)*p))&(p>0)).astype(float)
    if kind=='puff':   # round cloud puff detached a little from nozzle
        R=.26*scale*(1+r.uniform(-.1,.1)); cy=.08+R*1.1; nl=int(r.integers(5,8))
        ph=r.random()*6.28; amp=r.uniform(.12,.2)
        rf=lambda a: R*(1+amp*np.abs(np.sin(a*nl/2+ph)))
        m=polar_mask(.5,cy,rf,yy,xx)
        neck=((np.abs(xx-.5)<R*.35*(1-(yy-.04)/(cy))) & (yy>.04)&(yy<cy)).astype(float)
        return np.maximum(m,neck)
    if kind=='fan':    # short three-lobed "pff" fan
        out=np.zeros((h,w))
        for k,ang in enumerate((-.42,0,.42)):
            L=(.5 if k==1 else .36)*scale*(1+r.uniform(-.15,.15)); wd=.11*scale
            ca,sa=np.cos(ang),np.sin(ang); dx=xx-.5; dy=yy-.06
            u=dx*sa+dy*ca; v=dx*ca-dy*sa
            t=np.clip(u/L,0,1); p=wd*np.sqrt(np.clip(u/.05,0,1))*(1-t)**.8*(u<=L)*(u>0)
            out=np.maximum(out,(np.abs(v)<p).astype(float))
        return out
    if kind=='burst':  # starburst pop like dash launch burst, short spikes
        R=.2*scale; cy=.06+R*.9; n=7; ph=r.random()
        rf=lambda a: R*(.55+.45*np.maximum(0,np.cos((a/6.283*n+ph)*6.283))**3*(1+.6*np.cos(a)))
        return polar_mask(.5,cy,rf,yy,xx)
def render(kind,frame,col,strength=1.0,glow=.6):
    base=np.array(col,float)/255
    s=.35+.65*strength
    rim=shape(kind,frame,s,1); mid=shape(kind,frame,s*.72,1)*rim; core=shape(kind,frame,s*.42,1)*mid
    # shrink bands toward nozzle by eroding: use scaled shapes (already), fine for sketch
    cR=base*.5; cM=np.minimum(1,base*1.05+.12); cC=np.minimum(1,.75+base*.3)
    img=np.zeros((H*SS,W*SS,4))
    for m,c,a in ((rim,cR,.78),(mid,cM,.88),(core,cC,1)):
        img[...,:3]=img[...,:3]*(1-m[...,None])+c*m[...,None]; img[...,3]=np.maximum(img[...,3],m*a)
    im=Image.fromarray((img*255).astype(np.uint8),'RGBA').resize((W,H),Image.LANCZOS)
    a=np.array(im).astype(float)/255; op=.35+.65*strength
    g=np.array(Image.fromarray((rim*255).astype(np.uint8)).resize((W,H)).filter(ImageFilter.GaussianBlur(7)),float)/255*glow
    out=g[...,None]*base*op
    out=out*(1-a[...,3:]*op)+a[...,:3]*a[...,3:]*op
    return np.clip(out,0,1)
