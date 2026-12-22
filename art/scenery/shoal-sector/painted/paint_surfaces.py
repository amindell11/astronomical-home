"""Paint details anchored to the exposed panel outlines and occupants of a chart."""
import base64,json,zlib
import numpy as np
from scipy import ndimage
from PIL import Image,ImageDraw,ImageFont,ImageFilter


def grey(a):
    return Image.fromarray(np.clip(a,0,255).astype('uint8'))


def coverage(c,mask):
    shape=np.asarray(mask)>0
    if not c['visible']:return shape
    w,h,data=c['visible']
    pixels=np.unpackbits(np.frombuffer(zlib.decompress(base64.b64decode(data)),np.uint8))[:w*h].reshape(h,w)
    ratio=224/c['density'];offset=.5-ratio*(c['origin']+.5)
    sampled=Image.fromarray(pixels*255).transform(mask.size,Image.Transform.AFFINE,(ratio,0,offset,0,ratio,offset),Image.Resampling.BILINEAR)
    visible=np.asarray(sampled)>127
    return shape & visible


def windows(c,seed):
    w,h=c['w'],c['h'];density=c['density']
    base=np.full((h,w,3),(27,20,16),np.uint8)
    ink=np.zeros((h,w),np.uint8);emission=np.zeros((h,w,3),np.uint8)
    yy,xx=np.mgrid[:h,:w]
    ss=c['ss']
    for index,coords in c['faces']:
        q=np.asarray(coords)*density+c['origin']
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
            sky=np.clip(1-v,0,1)
            gradient=(.20+.76*sky**1.5)*(.76+.24*t)
            gradient+=.18*np.exp(-((v-.31)/.23)**2-((t-.68)/.36)**2)
            sill=np.clip((1-v)/.19,0,1)
            blind=(v>(.58 if key%3==0 else .78)) & (key%4==0)
            blind &= ~((v>.78)&(v<.815))
            furniture=(key==12)&(((t>.32)&(t<.78)&(v>.56)&(v<.66))|
                                  ((t>.35)&(t<.43)&(v>=.66)&(v<.90)))
            transmission=np.where(blind,.15,np.where(furniture,.20,1))*sill
            value=np.clip(power*gradient*transmission*np.clip((edge/ss-.40)/1.05,0,1),0,1)
            gain=np.clip(gradient*(.45+power*.45)*(.65+.35*sill),0,1)
            pigment=np.stack((30+37*gain,19+17*gain,14+7*gain),axis=-1)
            frame=(edge<1.0*ss)|blind|furniture
            base[active]=np.where(frame[:,:,None],(30,24,21),pigment)[active]
            ink[active]=np.where(edge<1.2*ss,148,np.where(blind,66,0))[active]
            emission[active]=(value[:,:,None]*[171,138,80])[active]
    zero=Image.new('L',(w,h))
    return Image.fromarray(base),zero,zero.copy(),Image.fromarray(ink),Image.fromarray(emission)


def weather_edges(c,seed,mask,visible,base,shadow,light,ink):
    hull=np.asarray(mask)>0;distance=ndimage.distance_transform_edt(hull)
    density=c['density'];broad=min(c['span'])>.48
    ss=c['ss']
    yy,xx=np.ogrid[:mask.height,:mask.width]
    phase=np.sin(xx/density*.96+yy/density*.69+(seed%47)*.14)
    main=(2.45 if broad else 1.22)*density/56*(1+.16*phase)
    rim=np.clip(main+.65-distance,0,1)*hull
    # A light on the inboard lip leaves the recess line intact.
    dy,dx=np.gradient(distance);facing=np.clip(-dy*.69+dx*.32,0,1)
    lip=np.clip(1.25-abs(distance-main-ss)/ss,0,1)*facing*hull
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
    service_wear(c,seed,mask,visible,distance,base,shadow,light)
    if not broad:return
    corners=[]
    for _,face in c['faces']:
        if len(face)<4:continue
        poly=np.asarray(face)*density+c['origin']
        for j,q in enumerate(poly):
            p=poly[j-1]-q;r=poly[(j+1)%len(poly)]-q
            if min(np.linalg.norm(p),np.linalg.norm(r))<density*.20:continue
            ix,iy=np.rint(q).astype(int)
            if distance[iy,ix]>3*ss:continue
            corners.append((q,p/np.linalg.norm(p),r/np.linalg.norm(r)))
    if not corners:return
    rng=np.random.default_rng(seed);draw=ImageDraw.Draw(base)
    for j in rng.choice(len(corners),1 if max(c['span'])>2 else min(2,len(corners)),replace=False):
        q,p,r=corners[j]
        reach=density*rng.uniform(.11,.32);depth=density*rng.uniform(.025,.078)
        points=[q,q+p*reach,q+p*reach*.46+r*depth*.43,q+p*reach*.27+r*depth,q+r*depth*1.6]
        draw.polygon([tuple(a) for a in points],fill=(125,88,57))
        draw.line([tuple(q+p*reach*.08+r),tuple(q+p*reach*.42+r)],fill=(152,129,94),width=ss)


def stencil(c,visible,base,records=None):
    if not c['letter']:return
    w,h=base.size;density=c['density']
    # Choose a fully exposed rectangle with enough room for the ink and an outer margin.
    ss=c['ss'];is_ferry=c['letter']=='C2'
    household=c['letter'] in ('A3','C5')
    mining=8<=c['id']<=12
    margin=round(density*(.28 if is_ferry else .095)) if (is_ferry or household or mining) else 2*ss
    clearance=ndimage.distance_transform_edt(visible) if is_ferry or household or mining else None
    target=w*.30,h*.41
    cap=.48 if is_ferry or household or mining else .54
    for size in range(round(density*cap),6*ss,-ss):
        font=ImageFont.truetype('consolab.ttf',size)
        l,t,r,b=font.getbbox(c['letter']);gw,gh=r-l,b-t
        safe=ndimage.minimum_filter(visible.astype(np.uint8),size=(gh+2*margin,gw+2*margin),mode='constant')
        yy,xx=np.nonzero(safe)
        if not len(xx):continue
        if is_ferry or household or mining:
            j=np.argmax(clearance[yy,xx]-.09*np.hypot(xx-w*.73,yy-h*.72))
        else:j=np.argmin((xx-target[0])**2+(yy-target[1])**2)
        pos=(int(xx[j])-gw//2-l,int(yy[j])-gh//2-t)
        faded=(131,126,100) if c['letter']=='C2' else (165,152,118)
        if household or c['letter'] in ('S2','42','N4','B3'):faded=(56,48,38) if c['letter']=='N4' else (61,52,39)
        if c['letter']=='C':faded=(198,180,133)
        ImageDraw.Draw(base).text(pos,c['letter'],font=font,fill=faded)
        record=[c['id'],c['obj'],c['letter'],(c['x']+(xx[j]+.5)/ss)/c.get('side',4096),
                1-(c['y']+(yy[j]+.5)/ss)/c.get('side',4096),size/ss]
        print('STENCIL',json.dumps(record))
        if records is not None:records.append(record)
        return (int(np.floor((pos[0]+l)/ss))-4,int(np.floor((pos[1]+t)/ss))-4,
                int(np.ceil((pos[0]+r)/ss))+5,int(np.ceil((pos[1]+b)/ss))+5)
    raise ValueError('No exposed stencil position on '+c['obj'])



def basalt_light(c,base,light):
    if not (c['axis']==2 and c['positive']):return
    plane=Image.new('L',base.size);ridges=Image.new('L',base.size)
    pd=ImageDraw.Draw(plane);rd=ImageDraw.Draw(ridges);edges={}
    for (_,face),slope in zip(c['faces'],c['slopes']):
        points=[tuple(np.asarray(p)*c['density']+c['origin']) for p in face]
        pd.polygon(points,fill=round(3+6*max(slope,0)))
        for a,b in zip(points,points[1:]+points[:1]):
            key=tuple(sorted((a,b)))
            if key in edges and abs(edges[key]-slope)>.18:
                rd.line((a,b),fill=round(min(30,abs(edges[key]-slope)*53)),width=6)
            edges[key]=slope
    lift=np.asarray(plane.filter(ImageFilter.GaussianBlur(.9))).astype('f')
    soft=np.asarray(ridges.filter(ImageFilter.GaussianBlur(3))).astype('f')
    base.paste(Image.fromarray(np.uint8(np.clip(np.asarray(base)+(lift+soft*.19)[:,:,None]*[.82,.90,1],0,255))))
    light.paste(grey(np.maximum(np.asarray(light),soft*.37)))


def service_wear(c,seed,mask,visible,distance,base,shadow,light):
    tag=c['obj'].lower();density=c['density']
    if min(c['span'])<.05:return
    rim=any(word in tag for word in ('hatch','cover','frame','coaming','recess','housing','vent','lid','cap','home','quarters','bunk','room','cab','hab','command','shoe','clamp'))
    footing=any(word in tag for word in ('bed','terrace','gallery','apron','walk','threshold','cradle','quay','wharf','stair','deck','pallet','seat','plinth'))
    hot=any(word in tag for word in ('drive','bell','exhaust','radiator','engine','return','louvre','vent'))
    band=any(word in tag for word in ('band','strap','hold-down','link','bearing','dog'))
    torn=any(word in tag for word in ('torn','severed','sheared','crushed','offcut','scrap'))
    hull=np.asarray(mask)>0
    contact=hull & ~visible
    if not (rim or footing or hot or torn or band or min(c['span'])>.22):return
    # Locate the start of the wear at a projected fitting edge or exposed plate lip.
    use_seat=c['visible'] and contact.any() and (footing or hot or rim or torn)
    if use_seat:
        nearest=ndimage.distance_transform_edt(~contact)
        candidates=visible & (nearest>0)&(nearest<=max(2,density*.025))
    else:candidates=visible & (distance>0)&(distance<=max(2,density*.025))
    ys,xs=np.nonzero(candidates)
    if not len(xs):return
    rng=np.random.default_rng(seed+17*c['axis']+c['positive'])
    w,h=base.size
    anchor_x=w*rng.uniform(.06,.94);anchor_y=h*rng.uniform(.12,.88)
    if torn or hot:anchor_x=w*(.07 if seed%2 else .93)
    j=np.argmin((xs-anchor_x)**2+(ys-anchor_y)**2)
    cx,cy=xs[j],ys[j]
    reach=min(1.50 if footing else .82,max(c['span'])*.47)*rng.uniform(.76,1.16)
    width=min(.64,min(c['span'])*.43)
    if band or torn:reach=max(reach,.19)
    rx=max(10,int(density*(reach+.10)));ry=max(10,int(density*(max(width,.17)+.14)))
    box=(max(0,cx-rx),max(0,cy-ry),min(w,cx+rx+1),min(h,cy+ry+1))
    x0,y0,x1,y1=box;yy,xx=np.ogrid[y0:y1,x0:x1]
    x=(xx-cx)/density;y=(yy-cy)/density
    edge=(nearest if use_seat else distance)[y0:y1,x0:x1]/density
    seat=np.exp(-1.7*(x/max(.12,reach))**2-2.1*(y/max(.10,width))**2)
    flow=rng.uniform(7,18);wave=(.53+.23*np.sin(x*flow+y*9+seed%5)+.15*np.sin(x*37-y*11)+.09*np.cos(y*43+x*19))
    depth=(.032+( .11 if (band or rim or torn) else .07)*wave)*seat
    primer=np.clip((depth-edge)*density/c['ss']+.48,0,1)*seat
    stain=np.exp(-edge/(.09 if hot else .055))*seat
    if band or torn:
        # The crown rubs to bare steel. Oxide remains in the folded or clamped side.
        rubbed=np.exp(-np.abs(edge-.025)*29)*seat*(.4+.6*wave)
    else:rubbed=np.exp(-np.abs(edge-depth*.72)*70)*seat*wave*.45
    arr=np.asarray(base.crop(box)).astype('f')
    arr*=1-stain[:,:,None]*(.23 if hot else .12)
    # The brush follows the tangent at the loaded lip. Gaps expose the original coat.
    edge_field=nearest if use_seat else distance
    dx=edge_field[cy,min(w-1,cx+2)]-edge_field[cy,max(0,cx-2)]
    dy=edge_field[min(h-1,cy+2),cx]-edge_field[max(0,cy-2),cx]
    norm=max(.001,np.hypot(dx,dy));dx,dy=dx/norm,dy/norm
    along=-dy*x+dx*y;inward=dx*x+dy*y
    flakes=np.zeros(edge.shape,dtype=np.float32)
    for _ in range(4 if rim or footing or torn else 2):
        center=rng.uniform(-.55,.55)*reach
        length=rng.uniform(.12,.47)*reach+.035
        profile=np.maximum(0,1-np.abs((along-center)/length))
        bite=(.018+rng.uniform(.055,.135)*profile)*profile
        boundary=(bite-edge)*density/c['ss']
        flakes=np.maximum(flakes,np.clip(.48+boundary,0,1)*seat)
    if hot or footing or rim:
        runs=np.zeros(edge.shape,dtype=np.float32)
        for _ in range(2 if hot else 1):
            at=rng.uniform(-.22,.22)*reach;trail=rng.uniform(.12,.42) if hot else rng.uniform(.07,.25)
            taper=np.clip(1-inward/trail,0,1)
            path=along-at-inward*.14
            runs=np.maximum(runs,taper*np.exp(-(path/(.008+.025*taper))**2)*(inward>0)*seat)
        arr*=1-runs[:,:,None]*.25
        stain=np.maximum(stain,runs*.7)
    arr=arr*(1-flakes[:,:,None]*.88)+np.array([143,80,44])*flakes[:,:,None]*.88
    raw=flakes*np.clip(1-edge/.028,0,1)
    arr=arr*(1-raw[:,:,None]*.63)+np.array([169,143,108])*raw[:,:,None]*.63
    primer*=.56
    arr=arr*(1-primer[:,:,None])+np.array([131,75,48])*primer[:,:,None]
    arr=arr*(1-rubbed[:,:,None]*.61)+np.array([151,132,101])*rubbed[:,:,None]*.61
    if tag.startswith(('pressed baling band','bent face offcut','crushed hull plate')):
        # Stress burnishes one shoulder of a band; torn endgrain breaks through the primer.
        if tag.startswith('pressed baling band'):
            shoulder=np.exp(-((edge-.032)/.019)**2)*(.68+.32*np.cos(along*7))
            amount=.85*shoulder*seat
        else:
            amount=.87*np.clip((.11-edge)*22,0,1)*seat*(.5+.5*wave)
        arr=arr*(1-amount[:,:,None])+np.array([171,148,112])*amount[:,:,None]
        rubbed=np.maximum(rubbed,amount)
    base.paste(Image.fromarray(np.uint8(np.clip(arr,0,255))),box[:2])
    shadow.paste(grey(np.maximum(np.asarray(shadow.crop(box)),stain*(103 if hot else 51))),box[:2])
    light.paste(grey(np.maximum(np.asarray(light.crop(box)),rubbed*(96 if band or torn else 47))),box[:2])


def deck_paint(c,seed,mask,base,shadow,light,ink):
    density=c['density'];o=c['origin'];w,h=base.size
    name=c['obj'];walk=name not in ('Lower residential terrace','Upper residential terrace','Back row bearing terrace',
                                     'Northern landing extension','Cargo wharf casting')
    width=.28 if walk else .72
    trace=Image.new('L',(w,h));guide=ImageDraw.Draw(trace)
    for route in c['routes']:
        points=[np.array(p)*density+o for p in route]
        guide.line([tuple(p) for p in points],fill=122,width=max(1,round(width*density)),joint='curve')
        if walk and name in ('Crew access apron','Lower door gallery','Back terrace gallery','North notch gallery'):
            a,b=max(zip(points,points[1:]),key=lambda ab:np.linalg.norm(ab[1]-ab[0]))
            tangent=(b-a)/np.linalg.norm(b-a);across=np.array([-tangent[1],tangent[0]])
            middle=a*.43+b*.57
            for n in range(-4,5):
                at=middle+tangent*n*density*.085
                pair=[tuple(v) for v in (at-across*.15*density,at+across*.15*density)]
                ImageDraw.Draw(ink).line(pair,fill=185,width=round(.042*density))
                ImageDraw.Draw(light).line([tuple(np.asarray(v)+tangent*.032*density) for v in pair],fill=52,width=round(.018*density))
    swept=np.asarray(trace.filter(ImageFilter.GaussianBlur(width*density*.26))).astype('f')/255
    arr=np.asarray(base).astype('f')
    arr+=swept[:,:,None]*[37,34,25]
    base.paste(Image.fromarray(np.uint8(np.clip(arr,0,255))))
    if not walk:
        cuts=(.27,.68) if seed%2 else (.36,.77)
        for j,u in enumerate(cuts):
            path=[(u*w,o), (u*w,h*(.33+j*.13)),((u+.045)*w,h*(.38+j*.13)),((u+.045)*w,h-o)]
            ImageDraw.Draw(ink).line(path,fill=144,width=round(density*(.041 if j else .057)),joint='curve')
            ImageDraw.Draw(light).line([(x+density*.035,y) for x,y in path],fill=34,width=round(density*.022))
