"""Face-following basalt beds and fitted plate stock for the homestead atlas."""
from collections import defaultdict
import numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage


def selected(c):
    return (c['id']==1 and c['mat']=='Basalt') or (
        c['id']==18 and c['axis']==2 and c['positive'] and c['obj'] in
        ('Clipped reduction housing','Severed machine deck','Closed drive sprocket',
         'Closed return drum','Guide access hood','Transfer pallet'))


def group_stone(stones):
    piece=stones[0]['id']
    samples=[];adjacent=defaultdict(list)
    for c in stones:
        for world,normal,_ in c['stone']:
            pts=np.asarray(world);x,y,z=pts.mean(0);nz=normal[2]
            radius=np.hypot(x/19,y/15)
            bedding=z-.18*x+.10*y+.58*np.sin(y*.23)
            ledge=np.exp(-((radius-.69)/.17)**2)
            samples.append(.64*np.cos(.83*bedding)+.46*np.cos(.29*x+.18*y)+.82*nz+.38*ledge)
            k=len(samples)-1
            for a,b in zip(world,world[1:]+world[:1]):
                adjacent[tuple(sorted((tuple(a),tuple(b))))].append(k)
    score=np.asarray(samples);pairs=np.array([(a,b) for ids in adjacent.values() if len(ids)==2 for a,b in [ids,ids[::-1]]])
    for _ in range(3):
        sums=np.bincount(pairs[:,0],score[pairs[:,1]],minlength=len(score))
        count=np.bincount(pairs[:,0],minlength=len(score))
        score=.46*score+.54*np.divide(sums,count,out=score.copy(),where=count>0)
    warm=score>=np.quantile(score,{3:.72,4:.84,5:.77,6:.79,8:.78,10:.74,11:.82}.get(piece,.775))
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    linked=pairs[warm[pairs[:,0]] & warm[pairs[:,1]]]
    graph=coo_matrix((np.ones(len(linked)),linked.T),shape=(len(warm),len(warm)))
    _,groups=connected_components(graph,directed=False)
    warm &= np.bincount(groups)[groups]>=5
    start=0
    for c in stones:
        end=start+len(c['stone']);c['warm']=warm[start:end];start=end
    print('Olive ledge faces:',int(warm.sum()),'of',len(warm),flush=True)


def dust_field(pads):
    # World-space distance preserves the same dust patch across UV islands and facet edges.
    density=12;origin=np.array([-28.,-24.]);size=(672,576)
    seats=Image.new('L',size)
    heights=[0.]
    for i,outline in enumerate(pads,1):
        pts=np.asarray(outline);heights.append(pts[:,2].mean())
        ImageDraw.Draw(seats).polygon([tuple(q) for q in (pts[:,:2]-origin)*density],fill=i)
    seats=np.asarray(seats)
    distance,nearest=ndimage.distance_transform_edt(seats==0,return_indices=True)
    altitude=np.asarray(heights)[seats[tuple(nearest)]]
    return origin,density,distance/density,altitude


def stone_tile(c,field):
    # Project the mineral beds in object space and resolve folded faces by depth.
    w,h=c['w'],c['h'];ss=2;W,H=w*ss,h*ss;den=c['density']*ss
    bed=np.full((H,W,3),[54,55,55],dtype='uint8')
    layers=np.zeros((H,W,3),dtype='uint8')
    front=np.full((H,W),-np.inf,dtype='f')
    normal=np.mean([s[1] for s in c['stone']],axis=0)
    eye=np.array([0.,0.,1. if c['positive'] else -1.]) if c['axis']==2 else np.array([*normal[:2],0.])
    origin,dust_density,dust_dist,dust_z=field
    for (_,poly),(world,n,breaks),warm in zip(c['faces'],c['stone'],c['warm']):
        uv=np.asarray(poly)*den+5*ss+(ss-1)/2;pts=np.asarray(world);n=np.asarray(n);center=pts.mean(0)
        x0,y0=np.maximum(0,np.floor(uv.min(0)).astype(int))
        x1,y1=np.minimum([W,H],np.ceil(uv.max(0)).astype(int)+1)
        if x0>=x1 or y0>=y1:continue
        q=uv-[x0,y0];shape=Image.new('1',(x1-x0,y1-y0));ImageDraw.Draw(shape).polygon([tuple(v) for v in q],fill=1)
        yy,xx=np.nonzero(np.asarray(shape))
        if not len(xx):continue
        xyz=np.column_stack((xx,yy,np.ones(len(xx))))@np.linalg.lstsq(np.column_stack((q,np.ones(len(q)))),pts,rcond=None)[0]
        yy+=y0;xx+=x0;zsort=xyz@eye
        keep=zsort>=front[yy,xx]-.001
        xx,yy,xyz,zsort=xx[keep],yy[keep],xyz[keep],zsort[keep]
        if not len(xx):continue
        front[yy,xx]=zsort
        x,y,z=xyz.T
        radius=max(.1,np.linalg.norm(center[:2]))
        inward=-np.dot(n[:2],center[:2])/radius
        hollow=np.clip(.63*inward-.60*n[2]+.10-.055*center[2],0,1)
        palettes={3:((67,65,61),(100,87,65)),4:((66,72,72),(86,83,68)),
                  5:((67,68,64),(93,81,66)),6:((65,69,65),(89,83,66)),
                  8:((68,69,66),(96,86,66)),10:((76,70,63),(102,83,62)),11:((65,74,73),(92,87,69))}
        slate,olive=map(np.array,palettes.get(c['id'],((59.,61.,62.),(78.,73.,60.))))
        dark=np.array([38.,40.,42.]) if c['id']==1 else np.array([43.,44.,42.])
        pigment=(olive if warm else slate)*(1-hollow*.86)+dark*hollow*.86
        # One broad light-to-dark sweep per plane, with subdued variation along the bed.
        fall=(xyz-center)@[-.64,.38,.41]/max(1,np.ptp(pts,axis=0).max())
        wash=10.0*fall+2.8*np.sin(.42*z-.28*x+.12*y)+1.6*n[2]
        rgb=pigment+wash[:,None];shadow=np.full(len(xx),hollow*34);light=np.zeros(len(xx));ink=np.zeros(len(xx))
        for j,fold in enumerate(breaks):
            a,b=pts[j],pts[(j+1)%len(pts)];vec=b-a;length=np.linalg.norm(vec)
            if fold<.17 or length<.58:continue
            t=np.clip((xyz-a)@vec/(length*length),0,1)
            dist=np.linalg.norm(xyz-(a+t[:,None]*vec),axis=1)
            strength=np.clip((fold-.17)*1.6,0,1)*min(1,length/2.2)
            taper=.35+.65*np.sin(np.pi*t)**.65
            rim=np.exp(-(dist/(.20+.065*strength))**2)*taper*strength
            skirt=np.exp(-((dist-.38)/.24)**2)*strength*taper
            rgb-=skirt[:,None]*[3.2,3.0,2.7]
            rgb+=rim[:,None]*[13,13,11];light=np.maximum(light,rim*24)
            if fold>.43 and length>.95:
                ink=np.maximum(ink,85*strength*taper*np.exp(-(dist/.075)**2))
        # Two dipping contacts crop out only on the broad southeast shoulder.
        se=(c['id']==1)*np.clip((x-2.8)/2.8,0,1)*np.clip((-y-2.4)/2.5,0,1)*np.clip(n[2]*1.4,0,1)
        strata=y+.66*(x-4)-.55*z+.23*np.sin(x*.62)
        for level in (-5.8,-2.6):
            t=strata-level
            band=se*np.exp(-(t/.33)**2)
            run=(.45+.55*np.cos(x*.42+level)**2)*se
            rgb+=band[:,None]*[9,7,2]
            rgb-=run[:,None]*np.exp(-((t+.24)/.17)**2)[:,None]*[7,6,5]
            shadow=np.maximum(shadow,run*73*np.exp(-((t+.23)/.14)**2))
            ink=np.maximum(ink,run*73*np.exp(-((t+.19)/.078)**2))
        ix,iy=np.rint((xyz[:,:2]-origin)*dust_density).astype(int).T
        ix=ix.clip(0,dust_dist.shape[1]-1);iy=iy.clip(0,dust_dist.shape[0]-1)
        d=dust_dist[iy,ix];dz=dust_z[iy,ix]-z
        dust=np.exp(-(d/.78)**2-(dz/2.3)**2)*np.clip(1+n[2],0,1)
        rgb+=dust[:,None]*[8,4,-2];shadow=np.maximum(shadow,59*dust*np.exp(-(d/.28)**2))
        if c['id'] in (8,10,11):
            # Ore entrained at the working face settles along the low side of the bench.
            sx,sy,dx,dy,run={8:(-1.36,1.67,.83,-.56,8.2),10:(.26,.08,.86,-.51,3.6),
                             11:(2.85,.25,.92,-.39,3.9)}[c['id']]
            along=(x-sx)*dx+(y-sy)*dy;across=-(x-sx)*dy+(y-sy)*dx
            trail=np.exp(-((along-run*.31)/(run*.58))**2-(across/(.64+.19*np.maximum(along,0)))**2)
            trail*=np.clip(.40+.60*n[2],0,1)*np.exp(-np.maximum(z-1.4,0)*.64)
            fresh=float('cut floor' in c['obj'])
            if c['id']==8:fresh=np.maximum(fresh,np.exp(-((np.hypot(x-sx,y-sy)-3.45)/1.78)**2))
            rgb+=np.asarray(fresh)[...,None]*(10+5*max(0,n[2]))*np.array([1,.99,.85])
            contact=trail*.62;rgb=rgb*(1-contact[:,None])+np.array([144,89,56])*contact[:,None]
            # Ore-bearing bands emerge through the dust on the newly worked face.
            seam=z-.18*x+.24*y+.18*np.sin(x*.8)
            band=trail*np.exp(-((seam-(.35 if c['id']==10 else -.28))/.14)**2)
            rgb+=band[:,None]*[19,11,3]
        bed[yy,xx]=np.clip(rgb,0,255);layers[yy,xx]=np.clip(np.column_stack((shadow,light,ink)),0,255)
    empty=~np.isfinite(front)
    if empty.any():
        nearest=ndimage.distance_transform_edt(empty,return_distances=False,return_indices=True)
        bed[empty]=bed[tuple(nearest[:,empty])];layers[empty]=layers[tuple(nearest[:,empty])]
    return [Image.fromarray(a).resize((w,h),Image.Resampling.LANCZOS) for a in (bed,*np.moveaxis(layers,2,0))]


def deck_stock(c,base,shadow,light,ink):
    """Cross joints bound end courses; short butt joints terminate at those cross joints."""
    w,h=base.size;den=c['density'];ox=c['origin']
    yy,xx=np.ogrid[:h,:w];x=(xx-ox)/den;y=(yy-ox)/den
    center,along=np.asarray(c['cover_axes'])
    across=np.array([-along[1],along[0]])
    t=(x-center[0])*along[0]+(y-center[1])*along[1]
    u=(x-center[0])*across[0]+(y-center[1])*across[1]
    outer=c['obj']=='Severed machine deck'
    low,high=(-1.90,2.02) if outer else (-1.13,1.67)
    butt=.85 if not outer else 1.26
    mid=(t>=low)&(t<high)
    plate=np.where(t<low,0,np.where(mid,1+(u>butt),3+(u<-.95)))
    values=np.array([0,5,-4,3,-6]) if not outer else np.array([-5,2,-4,4,-2])
    rgb=np.asarray(base).astype('f')+values[plate][:,:,None]*[1,.91,.75]
    seams=[(t-low,u,np.ones_like(mid)),(t-high,u,np.ones_like(mid)),(u-butt,t,mid),(u+.95,t,t>=high)]
    sh=np.array(shadow);hi=np.array(light);line=np.array(ink)
    for off,run,active in seams:
        thin=(.031 if outer else .026);joint=np.exp(-(off/thin)**2)*active
        lip=np.exp(-((off-thin*1.7)/.019)**2)*active
        fastener=np.hypot((run+.15)%.46-.23,off-.11)
        bolt=active*np.clip((.043-fastener)*den/c['ss']+.5,0,1)
        rgb=rgb*(1-.26*joint[:,:,None])-(bolt*13)[:,:,None]
        sh=np.maximum(sh,np.uint8(49*joint));hi=np.maximum(hi,np.uint8(49*lip))
        glint=np.hypot((run+.15+.013)%.46-.23,off-.126)
        hi=np.maximum(hi,np.uint8(65*active*np.exp(-(glint/.019)**2)))
        line=np.maximum(line,np.uint8(np.maximum(175*joint,148*bolt)))
    cx,cy=c['drum']
    rad=np.hypot(x-cx,y-cy);angle=np.arctan2(y-cy,x-cx)
    # The chain enters at the upper tangent in world space, near the lid's forward end.
    entry=np.exp(-((t-2.18)/.42)**2)*np.exp(-((u-.10)/2.00)**2)
    rub=entry*(.56+.44*np.cos((t-2.18)*19)**2)
    rgb=rgb*(1-.25*rub[:,:,None])+np.array([135,117,87])*.25*rub[:,:,None]
    grease=np.exp(-((rad-2.40)/.23)**2)*(.64+.36*np.cos(angle+.4)**2)
    sh=np.maximum(sh,np.uint8(grease*98))
    base.paste(Image.fromarray(np.uint8(rgb.clip(0,255))));shadow.paste(Image.fromarray(sh))
    light.paste(Image.fromarray(hi));ink.paste(Image.fromarray(line))


def drum_track(c,base,light,ink):
    w,h=base.size;p=c['pad'];yy,xx=np.ogrid[:h,:w]
    x=(xx-(w-1)*.5)/(w-2*p);y=(yy-(h-1)*.5)/(h-2*p)
    r=np.hypot(x,y);phi=np.arctan2(y,x)
    segments=np.searchsorted([-2.55,-.84,.83,2.42],phi)
    rgb=np.asarray(base).astype('f')+np.where((r>.17)&(r<.42),np.choose(segments,[-2,3,-2,1,-2]),0)[:,:,None]
    cut=np.zeros(r.shape)
    for a in (-2.55,-.84,.83,2.42):
        across=x*np.sin(a)-y*np.cos(a)
        cut=np.maximum(cut,np.exp(-(across/.0044)**2)*((x*np.cos(a)+y*np.sin(a))>.18)*(r<.421))
    track=np.exp(-((r-.444)/.009)**2)*(.47+.53*np.maximum(0,np.cos(phi-1.15))**2)
    rgb+=track[:,:,None]*[26,22,17]
    base.paste(Image.fromarray(np.uint8(rgb.clip(0,255))))
    light.paste(Image.fromarray(np.maximum(np.asarray(light),np.uint8(88*track))))
    ink.paste(Image.fromarray(np.maximum(np.asarray(ink),np.uint8(138*cut))))


def float_joint(c,base,ink,light):
    w,h=base.size;axis=.70 if c['obj']=='Guide access hood' else .30
    x=int(axis*w);den=c['density']
    for im,color,width,dx in [(ink,104,.030,0),(light,30,.018,.025)]:
        at=x+round(dx*den);ImageDraw.Draw(im).line((at,0,at,h),fill=color,width=max(1,round(width*den)))
    d=ImageDraw.Draw(base);r=.028*den
    for y in np.arange(c['pad']+.14*den,h-c['pad'],.48*den):
        cx=x+.082*den;d.ellipse((cx-r,y-r,cx+r,y+r),fill=(68,62,48))
