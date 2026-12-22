"""Place painted steel and basalt sampling windows onto the shared orthographic UV charts."""
import json,sys,zlib
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFilter,ImageFont,ImageOps

ROOT=Path(__file__).resolve().parent
SIZE=4096
PAD=5
INK=(38,32,26)
work=Image.open(ROOT/'paintings/homestead-swatches.png').convert('RGB')
half=work.width//2
tiles=[work.crop((x+4,y+4,x+half-4,y+half-4)) for x,y in ((0,0),(half,0),(0,half),(half,half))]
maps={n:Image.new('RGB' if n=='Base' else 'L',(SIZE,SIZE), (45,40,34) if n=='Base' else 0)
      for n in ('Base','Shadow','Light','Ink','Emission')}
numbers={'Cargo wharf casting':'W4','Quay dispatch booth':'04','Guide access hood':'18',
         'Recovered power cassette':'76','Acquired courier bunk':'14','Converted pressure-can home':'7'}
lamps={'Cargo wharf casting':(.28,.48),'Quay dispatch booth':(.74,.82),'Guide access hood':(.74,.52),
       'Family accommodation deck':(.80,.67)}

def mark(c):
    name=c['obj'];mat=c['mat'];rock=mat=='Basalt';glass=mat in ('Glass','Roof glass')
    seed=zlib.crc32((str(c['id'])+name).encode())
    w,h=c['w'],c['h'];ww,hh=w-2*PAD,h-2*PAD
    sel=3 if rock else 2 if mat in ('Iron','Recess') else 1 if mat=='Patch' else 0
    if 'bunk' in name.lower() or 'stores' in name.lower() or 'crushed hull' in name.lower() and seed%3==0:sel=1
    if c['id']==31 and 'offcut' in name.lower():sel=[1,2,0,1][seed%4]
    metal=not (rock or glass);broad=min(c['span'])>.52
    tile=tiles[sel];tw,th=tile.size
    if seed%2:tile=ImageOps.mirror(tile)
    if seed%4==2:tile=ImageOps.flip(tile)
    # Small hardware carries a piece of a brush stroke rather than a miniature complete panel.
    sx,sy=c['span'];width=min(1,max(.08,sx/(13 if rock else 3.8)))
    height=min(1,max(.08,sy/(13 if rock else 3.8)))
    u=(1-width)*((seed%109)/108);v=(1-height)*(((seed>>8)%83)/82)
    crop=(int(tw*u),int(th*v),max(int(tw*u)+1,int(tw*(u+width))),max(int(th*v)+1,int(th*(v+height))))
    paint=tile.crop(crop).resize((ww,hh),Image.Resampling.LANCZOS)
    tex=np.pad(np.asarray(paint),((PAD,PAD),(PAD,PAD),(0,0)),mode='edge').astype('f')
    if rock:tex=tex*[.66,.73,.87]+[1,3,6]
    if mat=='Recess':tex*=.57
    if sel==0:tex=tex*[.91,.93,.96]+[2,1,1]
    rust=('sprocket' in name.lower() or 'return drum' in name.lower() or 'chain dog' in name.lower()
          or 'forged' in name.lower() or 'sheared deck' in name.lower())
    if rust:
        tex=tex*[.72,.45,.35]+[26,17,14]
    if 'baling band' in name.lower():tex=tex*.62+[18,20,19]
    if name.startswith(('Bent face offcut','Crushed hull plate')):
        rank=int(name.split('.')[-1]) if '.' in name else 0
        if rank%3==1:tex=tex*[.84,.54,.43]+[24,9,6]
        elif rank%3==2:tex=tex*[.66,.83,.87]+[6,12,13]
    if 'gearbox' in name.lower() or 'reaction flange' in name.lower():tex=tex*[.90,.78,.68]+[4,2,0]
    if 'bell' in name.lower() or 'exhaust' in name.lower():tex*=np.linspace(.55,1,w)[None,:,None]
    if ('bunk' in name.lower() or 'offcut' in name.lower()) and seed%4==1:
        tex=tex*[.80,.98,1.11]+[0,4,6]
    if 'band' in name.lower() or 'bearing' in name.lower():tex=tex*.82+[13,12,8]
    if c['axis']!=2:tex*=.90 if not rock else .83
    if not c['positive'] and c['axis']==2:tex*=.77
    lum=tex@np.array([.299,.587,.114])
    tone=float(np.percentile(lum,62));low=np.maximum(0,tone-lum)
    def field(value):return Image.fromarray(np.clip(value,0,255).astype('uint8'))
    sh=field(low*1.7);ink=field(np.maximum(0,low-9)*3.1);light=field(np.maximum(0,lum-tone-5)*2.1)
    emit=Image.new('L',(w,h))
    mask=Image.new('L',(w,h));md=ImageDraw.Draw(mask)
    for idx,coords in c['faces']:
        poly=[(x*c['density']+PAD,y*c['density']+PAD) for x,y in coords]
        md.polygon(poly,fill=255)
    hull=np.asarray(mask).astype(float)
    inner=np.asarray(mask.filter(ImageFilter.MinFilter(3))).astype(float)
    line=(hull-inner)/255
    if metal:
        ink=field(np.maximum(np.asarray(ink),line*(115 if broad else 71)))
        lip=np.maximum(0,hull-np.roll(hull,2,axis=0))/255
        light=field(np.maximum(np.asarray(light),lip*48))
    if glass:
        yy,xx=np.mgrid[:h,:w];f=.37+.56*(1-yy/max(h,1))+.07*xx/max(w,1)
        # Amber is concentrated at the sill; the upper glass still reflects cold sky.
        f=np.clip(.24+.47*yy/max(1,h)+.16*(xx/max(1,w)),0,1)
        tex=np.stack((131*f+20,96*f+24,60*f+21),axis=-1)
        sh=Image.new('L',(w,h));ink=field(line*150);light=Image.new('L',(w,h));emit=field(f*112)
    base=Image.fromarray(np.clip(tex,0,255).astype('uint8'));d=ImageDraw.Draw(base)
    if c['positive'] and c['axis']==2:
        def pen(layer):return ImageDraw.Draw(layer)
        def point(x,y):return (round(PAD+x*(ww-1)),round(PAD+y*(hh-1)))
        def stroke(layer,coords,col,width):
            pen(layer).line([point(x,y) for x,y in coords],fill=col,width=max(1,round(width*c['density'])))
        if name.startswith(('Closed drive sprocket','Closed return drum','Bearing housing')):
            # Concentric seats and local interruptions follow the actual axis of the casting.
            for r,angles in ((.455,((12,88),(102,190),(214,354))),(.355,((5,47),(53,163),(180,338)))):
                bbox=(*point(.5-r,.5-r),*point(.5+r,.5+r))
                for a,b in angles:
                    d.arc(bbox,a,b,fill=(52,47,36),width=max(1,round(.05*c['density'])))
                    pen(ink).arc(bbox,a,b,fill=135,width=max(1,round(.029*c['density'])))
                    pen(light).arc(bbox,a+5,min(b,a+39),fill=59,width=max(1,round(.023*c['density'])))
            for angle in (24,33,101,110,205,214,280,289):
                a=np.deg2rad(angle);px,py=point(.5+.40*np.cos(a),.5+.40*np.sin(a))
                r=max(1,round(.039*c['density']));d.ellipse((px-r,py-r,px+r,py+r),fill=(49,43,37))
                d.point((px,py-r),fill=(167,138,94))
        if name in ('Clipped reduction housing','Cargo wharf casting','Family accommodation deck','Upper residential terrace',
                    'Acquired courier bunk','Family stores and living quarters','Stores and galley envelope'):
            seam=[(.03,.78),(.22,.78),(.29,.65),(.55,.65)]
            stroke(base,seam,(58,52,41),.042);stroke(ink,seam,128,.026)
            stroke(light,[(x,y+.008) for x,y in seam],61,.019)
            for x,y in [(.10,.74),(.15,.74),(.35,.61),(.40,.61)]:
                px,py=point(x,y);r=max(1,round(.025*c['density']))
                d.ellipse((px-r,py-r,px+r,py+r),fill=(61,55,43))
        if name.startswith('Bent face offcut'):
            stroke(base,[(.02,.22),(.12,.17),(.14,.22),(.21,.18)],(147,103,69),.045)
            stroke(ink,[(.01,.23),(.10,.20),(.12,.24)],119,.024)
        if name in numbers and broad:
            font=ImageFont.truetype('consolab.ttf',max(9,int(min(h*.21,c['density']*.42))))
            x=int(ww*.25)+PAD;y=int(hh*.40)+PAD
            d.text((x,y),numbers[name],font=font,fill=(185,168,133),stroke_width=0)
        if name in lamps:
            x,y=[PAD+round(v*n) for v,n in zip(lamps[name],(ww,hh))]
            r=max(2,round(c['density']*.047));d.rectangle((x-r-2,y-r-2,x+r*3+2,y+r+2),fill=INK)
            d.rectangle((x-r,y-r,x+r*3,y+r),fill=(225,172,94))
            ImageDraw.Draw(emit).rectangle((x-r,y-r,x+r*3,y+r),fill=235)
    for n,im in zip(maps,(base,sh,light,ink,emit)):maps[n].paste(im,(c['x'],c['y']))

for c in json.loads(Path(sys.argv[1]).read_text()):mark(c)
for n,im in maps.items():im.save(Path(sys.argv[2])/f'Shoal_Homestead_{n}.png',compress_level=6)
