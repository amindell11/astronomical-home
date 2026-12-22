"""Paint details anchored to the exposed panel outlines and occupants of a chart."""
import base64,json
import numpy as np
from scipy import ndimage
from PIL import Image,ImageDraw,ImageFont

PAD=5
def grey(a):
    return Image.fromarray(np.clip(a,0,255).astype('uint8'))


def coverage(c,mask):
    shape=np.asarray(mask)>0
    if not c['visible']:return shape
    w,h,data=c['visible']
    pixels=np.unpackbits(np.frombuffer(base64.b64decode(data),np.uint8))[:w*h].reshape(h,w)
    inner=Image.fromarray(pixels*255).resize((mask.width-2*PAD,mask.height-2*PAD),Image.Resampling.BILINEAR)
    visible=np.zeros_like(shape);visible[PAD:-PAD,PAD:-PAD]=np.asarray(inner)>127
    return shape & visible


def windows(c,seed):
    w,h=c['w'],c['h'];density=c['density']
    base=np.full((h,w,3),(27,20,16),np.uint8)
    ink=np.zeros((h,w),np.uint8);emission=np.zeros((h,w,3),np.uint8)
    yy,xx=np.mgrid[:h,:w]
    for index,coords in c['faces']:
        q=np.asarray(coords)*density+PAD
        # Use the long edge as the sill, including on windows oblique to the chart grid.
        long=q[1]-q[0];short=q[-1]-q[0]
        if np.linalg.norm(long)<np.linalg.norm(short):long,short=short,long
        uv=(np.stack((xx-q[0,0],yy-q[0,1]),axis=-1)@np.linalg.inv(np.stack((long,short))))
        u,v=uv[:,:,0],uv[:,:,1];inside=(u>=0)&(u<=1)&(v>=0)&(v<=1)
        length=np.linalg.norm(long);height=np.linalg.norm(short)
        panes=max(1,round(length/density/.44));segment=np.minimum(panes-1,np.maximum(0,(u*panes).astype(int)))
        t=(u*panes)%1
        edge=np.minimum(np.minimum(t,1-t)*length/panes,np.minimum(v,1-v)*height)
        for k in range(panes):
            active=inside&(segment==k);key=(seed+index*7+k*13)%23
            power=.035 if key<3 else .29 if key<8 else .66+.06*(key%5)
            gradient=(.23+.74*np.clip(1-v,0,1)**1.25)*(.76+.24*t)
            blind=(v>(.57 if key%3==0 else .77)) & (key%4==0)
            value=np.clip(power*gradient*np.where(blind,.15,1)*np.clip((edge-.40)/1.05,0,1),0,1)
            gain=np.clip(gradient*(.45+power*.45),0,1)
            pigment=np.stack((30+37*gain,19+17*gain,14+7*gain),axis=-1)
            frame=(edge<1.0)|blind
            base[active]=np.where(frame[:,:,None],(30,24,21),pigment)[active]
            ink[active]=np.where(edge<1.2,148,np.where(blind,66,0))[active]
            emission[active]=(value[:,:,None]*[171,138,80])[active]
    zero=Image.new('L',(w,h))
    return Image.fromarray(base),zero,zero.copy(),Image.fromarray(ink),Image.fromarray(emission)


def weather_edges(c,seed,mask,visible,base,shadow,light,ink):
    hull=np.asarray(mask)>0;distance=ndimage.distance_transform_edt(hull)
    density=c['density'];broad=min(c['span'])>.48
    main=(2.8 if broad else 1.25)*density/56
    rim=np.clip(main+.65-distance,0,1)*hull
    # A light on the inboard lip leaves the recess line intact.
    dy,dx=np.gradient(distance);facing=np.clip(-dy*.69+dx*.32,0,1)
    lip=np.clip(1.2-abs(distance-main-1),0,1)*facing*hull
    ink.paste(grey(np.maximum(np.asarray(ink),rim*(152 if broad else 100))))
    light.paste(grey(np.maximum(np.asarray(light),lip*(63 if broad else 40))))
    if c['visible']:
        hidden=hull & ~visible
        if hidden.any():
            dist=ndimage.distance_transform_edt(~hidden)
            occlusion=np.exp(-dist/(density*.10))*hull
            shadow.paste(grey(np.maximum(np.asarray(shadow),occlusion*153)))
            contact=np.clip(density*.058+1-dist,0,1)*visible
            ink.paste(grey(np.maximum(np.asarray(ink),contact*187)))
    if not broad:return
    corners=[]
    for _,face in c['faces']:
        if len(face)<4:continue
        poly=np.asarray(face)*density+PAD
        for j,q in enumerate(poly):
            p=poly[j-1]-q;r=poly[(j+1)%len(poly)]-q
            if min(np.linalg.norm(p),np.linalg.norm(r))<density*.20:continue
            ix,iy=np.rint(q).astype(int)
            if distance[iy,ix]>3:continue
            corners.append((q,p/np.linalg.norm(p),r/np.linalg.norm(r)))
    if not corners:return
    rng=np.random.default_rng(seed);draw=ImageDraw.Draw(base)
    for j in rng.choice(len(corners),min(3,len(corners)),replace=False):
        q,p,r=corners[j]
        reach=density*rng.uniform(.07,.23);depth=density*rng.uniform(.025,.065)
        points=[q,q+p*reach,q+p*reach*.46+r*depth*.43,q+p*reach*.27+r*depth,q+r*depth*1.6]
        draw.polygon([tuple(a) for a in points],fill=(125,88,57))
        draw.line([tuple(q+p*reach*.08+r),tuple(q+p*reach*.42+r)],fill=(152,129,94),width=1)


def stencil(c,visible,base):
    if not c['letter']:return
    w,h=base.size;density=c['density']
    # Choose a fully exposed rectangle with enough room for the ink and an outer margin.
    for size in range(round(density*.54),6,-1):
        font=ImageFont.truetype('consolab.ttf',size)
        l,t,r,b=font.getbbox(c['letter']);gw,gh=r-l,b-t
        safe=ndimage.minimum_filter(visible.astype(np.uint8),size=(gh+4,gw+4),mode='constant')
        yy,xx=np.nonzero(safe)
        if not len(xx):continue
        j=np.argmin((xx-w*.30)**2+(yy-h*.41)**2)
        pos=(int(xx[j])-gw//2-l,int(yy[j])-gh//2-t)
        faded=(131,126,100) if c['letter']=='C2' else (165,152,118)
        ImageDraw.Draw(base).text(pos,c['letter'],font=font,fill=faded)
        print('STENCIL',json.dumps([c['id'],c['obj'],c['letter'],(c['x']+xx[j]+.5)/4096,
              1-(c['y']+yy[j]+.5)/4096,size]))
        return
    raise ValueError('No exposed stencil position on '+c['obj'])

