"""Place painted steel and basalt sampling windows onto the shared orthographic UV charts."""
import json,sys,zlib
sys.dont_write_bytecode=True
from pathlib import Path
import numpy as np
from paint_surfaces import coverage,weather_edges,windows,stencil,deck_paint,basalt_light
from paint_groups import from_args
from hall_paint import hall_sign
from wreck_finishes import colour as wreck_colour,details as wreck_details
from small_craft_finishes import colour as craft_colour,details as craft_details
from mining_finishes import mining_colour,mining_details
from home_finishes import home_colour,home_details
from paint_groups import retouch_chart,hall_correction
from stone_and_winch import selected,group_stone,dust_field,stone_tile,deck_stock,drum_track,float_joint
from PIL import Image,ImageDraw,ImageFilter,ImageOps

GROUP=from_args(sys.argv)
ROOT=Path(__file__).resolve().parent
charts=json.loads(Path(sys.argv[1]).read_text())
SIZE=charts[0].get('side',4096)
PAD=5
INK=(38,32,26)
work=Image.open(ROOT/'paintings/homestead-swatches.png').convert('RGB')
half=work.width//2
tiles=[work.crop((x+4,y+4,x+half-4,y+half-4)) for x,y in ((0,0),(half,0),(0,half),(half,half))]
maps={n:Image.new('RGB' if n=='Base' or n=='Emission' else 'L',(SIZE,SIZE), (45,40,34) if n=='Base' else 0)
      for n in ('Base','Shadow','Light','Ink','Emission')}
records=[]
lamps={'Cargo wharf casting':(.28,.48),'Quay dispatch booth':(.74,.82),'Guide access hood':(.74,.52),
       'Family accommodation deck':(.80,.67)}

def mark(c,legacy=False):
    glyph=None
    name=c['obj'];mat=c['mat'];rock=mat=='Basalt';glass=mat in ('Glass','Roof glass')
    seed=zlib.crc32((str(c['id'])+name).encode())
    size=c['w'],c['h']
    ss=1 if rock else 4
    pad=PAD*ss
    c=dict(c,ss=ss,pad=pad,origin=pad+(ss-1)*.5,density=c['density']*ss,w=size[0]*ss,h=size[1]*ss)
    w,h=c['w'],c['h'];ww,hh=w-2*pad,h-2*pad
    sel=3 if rock else 2 if mat in ('Iron','Recess') else 1 if mat=='Patch' else 0
    if 'bunk' in name.lower() or 'stores' in name.lower() or 'crushed hull' in name.lower() and seed%3==0:sel=1
    if c['id']==31 and 'offcut' in name.lower():sel=[1,2,0,1][seed%4]
    metal=not (rock or glass);broad=min(c['span'])>.52
    tile=tiles[sel];tw,th=tile.size
    # Sample calm pigment fields. The model's own edges supply the seams and chipped corners.
    fields=[(.17,.34,.77,.66),(.13,.34,.64,.56),(.22,.39,.75,.58),(.13,.22,.70,.61)]
    tile=tile.crop(tuple(round(k*tw) for k in fields[sel]));tw,th=tile.size
    if seed%2:tile=ImageOps.mirror(tile)
    if seed%4==2:tile=ImageOps.flip(tile)
    # Small hardware carries a piece of a brush stroke rather than a miniature complete panel.
    sx,sy=c['span'];width=min(1,max(.08,sx/(13 if rock else 3.8)))
    height=min(1,max(.08,sy/(13 if rock else 3.8)))
    u=(1-width)*((seed%109)/108);v=(1-height)*(((seed>>8)%83)/82)
    crop=(int(tw*u),int(th*v),max(int(tw*u)+1,int(tw*(u+width))),max(int(th*v)+1,int(th*(v+height))))
    paint=tile.crop(crop).resize((ww,hh),Image.Resampling.LANCZOS)
    tex=np.pad(np.asarray(paint),((pad,pad),(pad,pad),(0,0)),mode='edge').astype('f')
    if rock:
        # Compress all fissure and scratch values into a narrow cool range.
        tone=np.clip((tex.mean(axis=2)-57)*.11,-3,3)
        tex=np.array([43,46,55])+tone[:,:,None]
    tag=name.split('.')[0]
    colors={
        'Converted pressure-can home':(94,105,91),'Family stores and living quarters':(142,121,91),
        'Former assay crew bunkhouse':(99,104,98),'Short upper family hab':(116,79,59),
        'West gallery home':(112,120,96),'Stepped loft home':(124,101,77),
        'North notch dwelling':(88,103,94),'Quay dispatch booth':(126,110,81),
        'Family accommodation deck':(106,118,104),'Acquired courier bunk':(102,82,64),
        'Upper berth extension':(92,104,96),'Stores and galley envelope':(151,123,82),
        'Family freighter command cell':(96,101,96),'Engineering compartment':(74,65,53),
        'Bridge plinth':(60,56,47),'Bearing housing':(66,62,51),'Bearing inspection cover':(137,126,99),
        'Clipped reduction housing':(100,108,91),'Severed machine deck':(76,75,62)}
    if c['id']==1 and any(t in tag.lower() for t in ('terrace','gallery','wharf casting','walk','access apron','deck','landing extension','refuge seat','bench sill','stair tread')) and tag not in colors:
        colors[tag]=(72,64,53) if seed%3 else (64,62,53)
    if tag in colors and mat in ('Hull','Patch','Iron'):
        tex=np.array(colors[tag])+np.clip(tex-tex.mean(axis=(0,1)),-20,20)*.75
    if c['id']==31:
        rank=int(name.split('.')[-1]) if '.' in name else 0
        palette={'Compressed structural scrap':(55,50,44),'Pressed baling band':(99,101,91),
                 'Crushed hull plate':[(111,101,79),(106,72,52),(149,129,90),(70,83,78)][rank%4],
                 'Bent face offcut':[(138,87,59),(165,141,100),(97,70,50),(109,126,122),(62,77,78),(136,144,123),(122,98,70),(73,71,58),(99,88,68)][rank%9]}
        if tag in palette:tex=np.array(palette[tag])+np.clip(tex-tex.mean(axis=(0,1)),-22,22)*.72
    if c['id'] in range(2,8):tex=home_colour(c,tag,mat,tex)
    if mat=='Recess':tex*=.57
    if sel==0:tex=tex*[.91,.93,.96]+[2,1,1]
    rust=('sprocket' in name.lower() or 'return drum' in name.lower() or 'chain dog' in name.lower()
          or 'forged' in name.lower() or 'sheared deck' in name.lower())
    if rust:
        tex=tex*[.72,.45,.35]+[26,17,14]
    if 'baling band' in name.lower():tex=tex*.84+[6,8,6]
    if 'gearbox' in name.lower() or 'reaction flange' in name.lower():tex=tex*[.90,.78,.68]+[4,2,0]
    if 'bell' in name.lower() or 'exhaust' in name.lower():tex*=np.linspace(.55,1,w)[None,:,None]
    if ('bunk' in name.lower() or 'offcut' in name.lower()) and seed%4==1:
        tex=tex*[.80,.98,1.11]+[0,4,6]
    if 'band' in name.lower() or 'bearing' in name.lower():tex=tex*.82+[13,12,8]
    if c['axis']!=2:tex*=.90 if not rock else .83
    if not c['positive'] and c['axis']==2:tex*=.77
    if GROUP.name=='Mining':tex=mining_colour(c,tag,mat,tex)
    if GROUP.name=='SmallCraft':tex=craft_colour(c,tag,mat,tex)
    if GROUP.name=='Wrecks':tex=wreck_colour(c,tag,mat,tex)
    lum=tex@np.array([.299,.587,.114])
    tone=float(np.percentile(lum,62));low=np.maximum(0,tone-lum)
    def field(value):return Image.fromarray(np.clip(value,0,255).astype('uint8'))
    sh=field(low*1.7);ink=field(np.maximum(0,low-9)*3.1);light=field(np.maximum(0,lum-tone-5)*2.1)
    mask=Image.new('L',(w,h));md=ImageDraw.Draw(mask)
    for idx,coords in c['faces']:
        poly=[(x*c['density']+c['origin'],y*c['density']+c['origin']) for x,y in coords]
        md.polygon(poly,fill=255)
    visible=coverage(c,mask)
    base=Image.fromarray(np.clip(tex,0,255).astype('uint8'));d=ImageDraw.Draw(base)
    emit=Image.new('RGB',(w,h))
    if glass and (mat=='Roof glass' or GROUP.name=='Homestead' or c['id']==13):
        base,sh,light,ink,emit=windows(c,seed)
    if metal:
        contact=visible
        if c['id']==30 and tag in ('Freight container','Upper freight container','Container end casting'):
            contact=np.asarray(mask)>0
        weather_edges(c,seed,mask,contact,base,sh,light,ink)
    if rock:basalt_light(c,base,light)
    if c['routes']:deck_paint(c,seed,mask,base,sh,light,ink)
    if GROUP.name=='Wrecks':wreck_details(c,tag,seed,mask,base,sh,light,ink,emit)
    if GROUP.name=='SmallCraft':craft_details(c,tag,seed,mask,base,sh,light,ink,emit)
    if GROUP.name=='Mining':mining_details(c,tag,seed,base,sh,light,ink)
    if GROUP.name=='Homes':home_details(c,tag,seed,visible,mask,base,sh,light,ink,emit)
    if c['positive'] and c['axis']==2:
        def pen(layer):return ImageDraw.Draw(layer)
        def point(x,y):return (round(pad+x*(ww-1)),round(pad+y*(hh-1)))
        def stroke(layer,coords,col,width):
            pen(layer).line([point(x,y) for x,y in coords],fill=col,width=max(1,round(width*c['density'])))
        if c.get('drum'):
            yy,xx=np.ogrid[:h,:w];cx,cy=np.array(c['drum'])*c['density']+c['origin']
            radius=np.hypot(xx-cx,yy-cy)/c['density']
            stain=np.exp(-((radius-2.34)/.36)**2)*.64 + .21*np.exp(-((radius-2.65)/.61)**2)
            soot=np.exp(-((radius-2.30)/.18)**2)*.60
            arr=np.asarray(base)*(1-stain[:,:,None])+np.array([86,54,37])*stain[:,:,None]
            base=Image.fromarray(np.uint8(arr*(1-soot[:,:,None]*.56)));d=ImageDraw.Draw(base)
            seam_set=([[(.02,.29),(.30,.29),(.36,.35),(.64,.35)],[(.09,.76),(.55,.76),(.65,.65),(.97,.65)]]
                      if name=='Clipped reduction housing' else [[(.27,.02),(.27,.41),(.35,.49),(.35,.98)],[(.67,.05),(.67,.92)]])
            if not legacy:deck_stock(c,base,sh,light,ink)
            for seam in seam_set if legacy else ():
                stroke(base,seam,(43,40,33),.082)
                a,b=np.array(seam[0]),np.array(seam[1]);normal=np.array([-(b-a)[1],(b-a)[0]])
                normal/=max(.001,np.linalg.norm(normal))
                for f in (.30,.38,.79):
                    u,v=a+(b-a)*f+normal*.018;px,py=point(u,v)
                    rr=max(2,round(.046*c['density']))
                    d.ellipse((px-rr,py-rr,px+rr,py+rr),fill=(54,49,40))
                    d.line((px-ss,py-rr+ss,px+ss,py-rr+ss),fill=(147,127,93))
                stroke(ink,seam,176,.052);stroke(light,[(u,v+.006) for u,v in seam],62,.026)
            if name=='Severed machine deck':
                edge=np.asarray(mask)-np.asarray(mask.filter(ImageFilter.MinFilter(11)))
                torn=np.exp(-((xx-w*.21)/(w*.32))**2)*edge/255
                sh.paste(field(np.maximum(np.asarray(sh),torn*157)))
                base=Image.fromarray(np.uint8(np.asarray(base)*(1-.48*torn[:,:,None])+np.array([102,65,40])*.48*torn[:,:,None]))
                d=ImageDraw.Draw(base)
        if name.startswith(('Closed drive sprocket','Closed return drum')):
            yy,xx=np.ogrid[:h,:w];radius=np.hypot((xx-w*.5)/ww,(yy-h*.5)/hh)
            face=np.array([111,83,59]);ring=np.array([64,65,60]);land=np.array([153,132,98])
            band=np.where((radius>.422)[:,:,None],ring,face)
            band=np.where(((radius>.453)&(radius<.475))[:,:,None],land,band)
            az=np.arctan2((yy-h*.5)/hh,(xx-w*.5)/ww)
            rub=np.maximum(0,np.cos(az+.8))**2*np.clip(1-abs(radius-.434)/.025,0,1)
            band=band+rub[:,:,None]*[30,28,20]
            gr=np.asarray(base).mean(axis=2);arr=band+np.clip(gr-np.median(gr),-19,19)[:,:,None]*.56
            base=Image.fromarray(np.uint8(np.clip(arr,0,255)));d=ImageDraw.Draw(base)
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
        if name in ('Cargo wharf casting','Upper residential terrace','Stores and galley envelope'):
            across=.37 if name=='Upper residential terrace' else .68
            seam=[(across,.05),(across,.84)]
            stroke(ink,seam,118,.034)
            for y in [.22,.26,.70,.74]:
                px,py=point(across+.025,y);d.ellipse((px-ss,py-ss,px+ss,py+ss),fill=(62,52,41))
        if tag in ('Bent face offcut','Split gearbox lid','Door threshold','Guide access hood'):
            # Rubbed paint on the loaded fold or the edge approached by boots.
            exposure=np.asarray(mask)-np.asarray(mask.filter(ImageFilter.MinFilter(7)))
            yy,xx=np.ogrid[:h,:w]
            where=(.55+.45*np.cos(yy*.047/ss+xx*.058/ss+seed%17))**4
            wear=where*exposure/255
            color=np.asarray(base)*(1-.54*wear[:,:,None])+np.array([167,131,93])*.54*wear[:,:,None]
            base=Image.fromarray(np.uint8(color));d=ImageDraw.Draw(base)
        if not legacy and selected(c):
            if name.startswith(('Closed drive sprocket','Closed return drum')):drum_track(c,base,light,ink)
            if name in ('Guide access hood','Transfer pallet'):float_joint(c,base,ink,light)
        if c['id']==2 and name=='Recovered hold floor.004' and mat=='Hull':
            hall_sign(c,visible,base,records)
        else:glyph=stencil(c,visible,base,records)
        if name in lamps and mat=='Hull':
            x,y=[pad+round(v*n) for v,n in zip(lamps[name],(ww,hh))]
            r=max(2,round(c['density']*.047));d.rectangle((x-r-2*ss,y-r-2*ss,x+r*3+2*ss,y+r+2*ss),fill=INK)
            d.rectangle((x-r,y-r,x+r*3,y+r),fill=(78,43,22))
            ImageDraw.Draw(emit).rectangle((x-r,y-r,x+r*3,y+r),fill=(174,129,72))
    for n,im in zip(maps,(base,sh,light,ink,emit)):
        maps[n].paste(im.resize(size,Image.Resampling.LANCZOS) if ss>1 else im,(c['x'],c['y']))

    if glyph:return tuple(v+(c['x'] if i%2==0 else c['y']) for i,v in enumerate(glyph))


partial='--stone-and-winch' in sys.argv
hall_only='--hall-correction' in sys.argv
home_pass='--homes-finishes' in sys.argv or hall_only
craft_pass='--craft-repairs' in sys.argv
out=Path(sys.argv[2])
if partial or home_pass or craft_pass:
    for key in maps:maps[key]=Image.open(out/f'{GROUP.prefix}_{key}.png').copy()
fields={}
if GROUP.name=='Wrecks':
    flanges=[c for c in charts if c['id']==19 and c['obj'].startswith('Cradle inner deck edge flange')]
    for c in charts:
        if c['id']==19 and c['obj'].startswith('Peeled pressure skin'):
            points=sorted({tuple(q['center'][:2]) for q in flanges if q['center'][1]*c['center'][1]>0})
            route=np.array(points)
            c['dock_route']=[(2*route[0]-route[1]).tolist(),*points,(2*route[-1]-route[-2]).tolist()]
for piece in sorted({c['id'] for c in charts if c['mat']=='Basalt'}):
    stones=[c for c in charts if c['id']==piece and c['mat']=='Basalt']
    group_stone(stones);fields[piece]=dust_field(stones[0]['pads'])
for c in charts:
    if home_pass and not (hall_correction(c) if hall_only else retouch_chart(c)):continue
    if c['mat']=='Basalt':
        for key,tile in zip(('Base','Shadow','Light','Ink'),stone_tile(c,fields[c['id']])):
            maps[key].paste(tile,(c['x'],c['y']))
    elif selected(c) and c['letter']:
        box=(c['x'],c['y'],c['x']+c['w'],c['y']+c['h'])
        protected={k:m.crop(box) for k,m in maps.items()} if partial else None
        mark(c,legacy=True)
        old={k:m.crop(box) for k,m in maps.items()}
        glyph=mark(c)
        local=tuple(v-box[i%2] for i,v in enumerate(glyph))
        yy,xx=np.ogrid[:c['h'],:c['w']]
        dx=np.maximum(0,np.maximum(local[0]-xx,xx-local[2]))
        dy=np.maximum(0,np.maximum(local[1]-yy,yy-local[3]))
        feather=np.clip(1-np.hypot(dx,dy)/(.33*c['density']),0,1)
        blend=Image.fromarray(np.uint8(255*feather**2*(3-2*feather)))
        for k,image in old.items():
            maps[k].paste(image,box,blend)
            if partial:maps[k].paste(protected[k].crop(local),glyph)
        print('PROTECTED',c['letter'],*glyph)
    elif not partial or selected(c):mark(c)
if craft_pass:
    for box in json.loads(Path(sys.argv[1]).with_name('reflectors.json').read_text()):
        maps['Emission'].paste((0,0,0),tuple(box))
for k,im in maps.items():
    if (partial or home_pass) and k=='Emission':continue
    im.save(out/f'{GROUP.prefix}_{k}.png',compress_level=6)

if GROUP.name!='Homestead':
    Path(sys.argv[1]).with_name('lettering.json').write_text(json.dumps(records))
