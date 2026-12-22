"""Hold-floor plate stock, court paint and traffic wear in the hall's hull coordinates."""
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter


def paint(c,tag,seed,base,sh,light,ink):
    tags=('Housing over forepeak','Clipped hold shoulder','Recovered hold floor','Recessed games floor insert',
          'Platform cut from hatch covers','Communal bench','Drive room weather cover','Stage step','Inset deck corner')
    if tag not in tags:return False
    w,h=base.size;den=c['density'];origin,a,b=np.array(c['world_xy'])
    def pt(x,y):
        v=(np.array([x,y])-origin)@np.array([a,b]).T*den+c['origin']
        return tuple(v)
    def path(image,points,color,width):
        ImageDraw.Draw(image).line([pt(x,y) for x,y in points],fill=color,width=max(1,round(width*den)),joint='curve')
    def seam(p,q,fast=True):
        P,Q=np.array(p),np.array(q);delta=Q-P;length=np.linalg.norm(delta);along=delta/length
        side=np.array([-along[1],along[0]])
        path(base,[P,Q],(58,54,43),.053);path(ink,[P,Q],131,.029)
        path(light,[P+side*.035,Q+side*.035],46,.021)
        if not fast:return
        draw=ImageDraw.Draw(base)
        for t in np.arange(.16,length-.12,.53):
            pos=P+t*along+side*.085;u,v=pt(*pos);r=den*.032
            if -r<u<w+r and -r<v<h+r:
                draw.ellipse((u-r,v-r,u+r,v+r),fill=(58,52,42))
                draw.line((u-r*.42,v-r*.58,u+r*.14,v-r*.58),fill=(153,137,102),width=max(1,round(.012*den)))
    def plate(points,coat):
        ImageDraw.Draw(base).polygon([pt(*v) for v in points],fill=coat)
    def footpath(points,width,power):
        m=Image.new('L',(w,h));path(m,points,power,width)
        m=m.filter(ImageFilter.GaussianBlur(max(.5,width*den*.19)))
        base.paste((142,124,91),(0,0,w,h),m)
    def glaze(points,coat,strength):
        m=Image.new('L',(w,h));ImageDraw.Draw(m).polygon([pt(*v) for v in points],fill=strength)
        base.paste(coat,(0,0,w,h),m)
    def scuffs(cx,cy,angle,reach,count):
        rng=np.random.default_rng(round((cx+24)*137+(cy+13)*271))
        along=np.array([np.cos(angle),np.sin(angle)]);side=np.array([-along[1],along[0]])
        m=Image.new('L',(w,h))
        for _ in range(count):
            start=np.array([cx,cy])+along*rng.uniform(-reach,reach)+side*rng.uniform(-.22,.22)
            end=start+along*rng.uniform(.08,.31)+side*rng.uniform(-.04,.04)
            radius=rng.uniform(.009,.023)
            ImageDraw.Draw(m).polygon([pt(*v) for v in (start,(start+end)*.5+side*radius,end,(start+end)*.5-side*radius)],
                                      fill=int(rng.integers(43,94)))
        base.paste((170,146,103),(0,0,w,h),m)
    if tag=='Recovered hold floor':
        rank=int(c['obj'].rsplit('.',1)[1]) if '.' in c['obj'] else 0
        cx=-10.41+5.23*rank
        glaze([(cx-2.59,-3.75),(cx-.71,-3.75),(cx-.71,-1.55),(cx-2.59,-1.55)],(119,102,75),85)
        glaze([(cx-2.59,1.52),(cx+.46,1.52),(cx+.46,3.75),(cx-2.59,3.75)],(76,83,70),80)
        scuffs(cx-.31,-2.7,.08,.77,13)
        # The aisle follows the galley side, skirts the court and returns to the benches.
        footpath([(13.6,-1.42),(11,-.22),(8.06,-.18),(7.34,-2.68),(-.54,-2.68),(-3.74,-1.94),(-8.65,-1.82)],.69,89)
        footpath([(-7.89,1.85),(-3.7,2.07),(-.56,2.60),(6.66,2.60),(8.18,1.32)],.48,49)
        for y in (-1.54,1.51):seam((cx-2.57,y),(cx+2.57,y))
        cut=cx+(.86 if rank%2 else -.71)
        seam((cut,-3.71),(cut,-1.54));seam((cut+.52,1.51),(cut+.52,3.71))
        if rank==4:
            plate([(11.32,1.54),(12.91,1.54),(12.91,3.65),(11.62,3.65),(11.32,3.36)],(100,98,78))
            seam((11.32,1.56),(11.32,3.36))
        return True
    if tag=='Housing over forepeak':
        plate([(13.1,-3.94),(14.45,-3.94),(14.45,-1.99),(13.10,-1.99)],(99,107,91))
        plate([(15.90,2.26),(17.19,2.26),(15.5,3.88),(15.90,3.88)],(111,115,99))
        for y in (-2.01,2.25):seam((13.08,y),(17.28,y))
        seam((14.48,-3.96),(14.48,-2.01));seam((15.92,2.25),(15.92,3.92))
        seam((13.79,-2.01),(13.79,2.25))
        footpath([(13.15,-.39),(13.88,-1.27),(14.26,-2.46),(15.78,-2.49),(16.20,-1.58)],.52,69)
        for x in (16.4,16.78):path(base,[(x+.13,-1.82),(x,-1.56),(x+.13,-1.30)],(178,152,103),.065)
        return True
    if tag=='Clipped hold shoulder':
        rank=int(c['obj'].rsplit('.',1)[1]) if '.' in c['obj'] else 0
        outer=4.52 if rank>=4 else -4.51
        center=(-10.36,-4.68,2.56,9.52)[rank%4]
        glaze([(center+.19,outer-.51),(center+2.65,outer-.51),(center+2.65,outer+.51),(center+.19,outer+.51)],
              (107,109,92) if rank%2 else (131,128,102),48)
        # Chipped primer collects along the inboard flange. Only a short length is rubbed bare.
        y=outer-np.sign(outer)*.42
        rng=np.random.default_rng(388+rank);start=center+rng.uniform(-1.35,-.31)
        run=np.linspace(start,start+rng.uniform(.72,1.49),21)
        coastline=y+np.sign(outer)*np.cumsum(rng.uniform(-.018,.018,len(run)))
        path(base,list(zip(run,coastline)),(119,82,58),.063)
        path(base,list(zip(run[4:10],coastline[4:10])),(154,135,103),.023)
        scuffs(start+.24,outer-.12,float(rng.uniform(-.33,.28)),.29,4)
        seam((center+.19,outer-.54),(center+.19,outer+.54))
        if rank in (2,4,7):
            patch=[(center-.74,outer-.40),(center-.23,outer-.40),(center-.13,outer-.30),(center-.13,outer+.39),(center-.74,outer+.39)]
            plate(patch,(135,106,71) if rank==4 else (109,96,72));seam(patch[-1],patch[0],False)
        return True
    if tag=='Platform cut from hatch covers':
        glaze([(-12.85,-2.4),(-11.4,-2.4),(-11.4,2.35),(-12.85,2.35)],(105,89,66),85)
        glaze([(-9.44,-.83),(-7.75,-.83),(-7.75,2.34),(-9.44,2.34)],(172,150,106),74)
        scuffs(-8.48,-.08,.03,.52,12)
        for x in (-11.40,-9.44):seam((x,-2.42),(x,2.37))
        seam((-12.80,.97),(-11.40,.97));seam((-9.44,-.83),(-7.68,-.83))
        footpath([(-7.72,-.14),(-9.53,-.14),(-10.72,.55)],.59,52)
        return True
    if tag=='Recessed games floor insert':
        lo,hi=-.045,6.83;low,high=-1.98,1.97
        glaze([(lo,low),(2.0,low),(2.0,high),(lo,high)],(120,100,68),72)
        glaze([(4.67,low),(hi,low),(hi,high),(4.67,high)],(85,98,75),94)
        for sx,sy,ang in [(1.38,-.84,.45),(5.10,1.06,-.56),(3.68,-.50,.83)]:
            scuffs(sx,sy,ang,.53,19)
        seam((2.0,low),(2.0,high),False);seam((4.67,low),(4.67,high),False)
        footpath([(lo+.22,low+.31),(2.7,-.38),(4.72,.50),(hi-.24,high-.32)],.82,78)
        footpath([(lo+.27,high-.23),(2.15,.76),(4.56,-.79),(hi-.22,low+.30)],.53,58)
        m=Image.new('L',(w,h))
        path(m,[(lo+.17,low+.12),(hi-.17,low+.12),(hi-.17,high-.12),(lo+.17,high-.12),(lo+.17,low+.12)],226,.080)
        for x in (lo+1.12,hi-1.12):path(m,[(x,low+.12),(x,high-.12)],193,.065)
        path(m,[(2.80,0),(3.39,.45),(3.98,0),(3.39,-.45),(2.80,0)],212,.062)
        # Interrupt the pigment with hard-edged scratches instead of modulating entire bars.
        rng=np.random.default_rng(204)
        for _ in range(92):
            x=rng.uniform(lo,hi);y=rng.choice([low+.12,high-.12])+rng.uniform(-.05,.05)
            path(m,[(x,y),(x+rng.uniform(.02,.16),y+.015)],0,rng.uniform(.010,.039))
        base.paste((163,151,111),(0,0,w,h),m)
        return True
    if tag=='Drive room weather cover':
        yy,xx=np.ogrid[:h,:w];soot=np.exp(-((xx-w*.20)/(w*.30))**2-((yy-h*.6)/(h*.49))**2)
        base.paste((51,45,38),(0,0,w,h),Image.fromarray(np.uint8(112*soot)))
    return True


def hall_sign(c,visible,base,records):
    right=np.array([1.,0.]);up=np.array([0.,1.])
    position=np.array([10.505,-.015]);origin,a,b=np.array(c['world_xy']);axes=np.array([a,b])
    center=(position-origin)@axes.T*c['density']+c['origin']
    R=right@axes.T;U=up@axes.T
    size=round(c['density']*1.29);font=ImageFont.truetype('consolab.ttf',size)
    box=font.getbbox('HALL');width,height=box[2]-box[0],box[3]-box[1]
    glyph=Image.new('L',(width+8,height+8));ImageDraw.Draw(glyph).text((4-box[0],4-box[1]),'HALL',fill=238,font=font)
    transform=(R[0],R[1],glyph.width/2-np.dot(center,R),-U[0],-U[1],glyph.height/2+np.dot(center,U))
    alpha=glyph.transform(base.size,Image.Transform.AFFINE,transform,Image.Resampling.BICUBIC)
    assert visible[np.asarray(alpha)>0].all(),'HALL intersects a deck fitting'
    base.paste((187,167,119),(0,0,*base.size),alpha)
    ss=c['ss'];record=[c['id'],c['obj'],'HALL',(c['x']+(center[0]+.5)/ss)/4096,1-(c['y']+(center[1]+.5)/ss)/4096,size/ss,
                         [[R[0],-R[1]],[U[0],-U[1]]]]
    if records is not None:records.append(record)
    print('STENCIL',record,flush=True)
