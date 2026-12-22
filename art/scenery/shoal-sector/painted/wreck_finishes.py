"""Surviving pigment, fracture lips, frame bays and working berth additions."""
import numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage

SHELL={19:(108,123,106),20:(114,124,105),21:(151,128,92),22:(91,119,111),
       23:(139,92,68),24:(125,129,108)}
COATS={'Box keel flange':(140,125,100),'Box keel web':(71,61,51),'Keel diaphragm':(106,86,63),
       'Rolled rib flange':(144,114,82),'Transverse frame web':(87,67,51),
       'Pressure bulkhead wing':(88,79,64),'Header over torn door':(99,76,55),
       'Ragged cabin bulkhead':(83,75,58),'Wall stiffener':(105,83,61),
       'Deck plate remnant':(96,91,72),'Exposed transverse frame':(117,90,64),
       'Berth cradle rib':(126,98,71),'Curved shell stringer':(106,85,64),
       'Single lifeboat':(137,139,115),'Emergency launch pressure cabin':(141,146,123),
       'Ram inspection saddle':(112,131,119),'Launch skid':(129,125,102),
       'Launch piston':(141,138,121),'Clamshell hinge':(85,72,54),
       'Release piston':(122,122,106),'Ram cylinder':(109,109,91),
       'Flush service cover':(140,125,94),'Split launch pressure line':(75,73,61),
       'Remaining socket':(99,79,58),'Pipe inside open chase':(66,62,53),
       'Fractured pipe with exposed wall':(89,79,63),'Valve gallery':(79,72,60),
       'Bent valve branch':(99,85,64),'One surviving valve cover':(128,119,94),
       'Isolation bonnet':(136,118,83),'Accumulator saddle':(79,72,58),
       'Forged bottle band':(86,74,58),'Pressure bottle':(129,130,109),
       'Keeper gusset':(110,90,66),'Berth latch pedestal':(119,108,79)}


def colour(c,tag,mat,tex):
    if mat in ('Roof glass','Glass'):return tex
    role=c['role'];i=c['id'];rank=int(c['obj'].split('.')[-1]) if '.' in c['obj'] else 0
    if role:
        coat=SHELL[i]
        if i==19 and tag=='Peeled pressure skin':
            # The inward-facing low panels surround an open mechanical well.
            coef=np.clip((abs(c['center'][1])-3)/3,0,1)
            coat=np.array([84,79,62])*(1-coef)+np.array([112,122,102])*coef
        if i==20 and tag=='Folded engine-room shoulder':coat=(135,119,88)
        if i==24 and tag=='Torn main deck':coat=(94,95,78)
        if i==24 and tag=='Fallen roof corner':coat=(142,137,106)
        if role=='back':coat=(69,63,51)
        elif role=='bore':coat=(110,99,80)
        elif role=='edge':coat=(118,81,56)
        elif mat=='Patch':coat=np.asarray(coat)+[7,2,-6]
    else:
        coat=COATS.get(tag)
        if coat is None:
            if 'flange' in tag or 'chord' in tag:coat=(123,98,72)
            elif 'web' in tag or 'pipe' in tag.lower():coat=(78,65,53)
            else:coat={'Hull':(104,93,72),'Patch':(130,109,79),'Iron':(79,66,52),'Recess':(48,45,39)}.get(mat,(97,87,70))
    if tag=='Pressure bottle' and i==25:coat=((126,131,110),(125,123,100),(113,115,94))[rank]
    if role=='skin' and i in (19,20):coat=np.asarray(coat)+(rank%5-2)*1.55
    if c['axis']!=2:coat=np.asarray(coat)*.94
    return np.asarray(coat)+np.clip(tex-tex.mean(axis=(0,1)),-23,23)*.91


def pigment(im,factor,color):
    a=np.asarray(im).astype('f')
    im.paste(Image.fromarray(np.uint8(np.clip(a+(np.asarray(color)-a)*factor[:,:,None],0,255))))


def fracture(c,seed,mask,base,shadow,light,ink):
    edges=c['lips'];role=c['role']
    if not edges:return
    w,h=base.size;d=c['density'];o=c['origin']
    lines=Image.new('L',(w,h));draw=ImageDraw.Draw(lines)
    for pair,severity in edges:
        draw.line([tuple(q) for q in np.asarray(pair)*d+o],fill=max(1,round(255*severity)),width=1)
    arr=np.asarray(lines)
    if not arr.any():return
    pix,nearest=ndimage.distance_transform_edt(arr==0,return_indices=True)
    dist=(pix/d).astype('f')
    weight=arr[tuple(nearest)].astype('f')/255
    yy,xx=np.ogrid[:h,:w];x=(xx-o)/d;y=(yy-o)/d
    rng=np.random.default_rng(seed)
    angle=rng.uniform(-1.3,1.3);t=x*np.cos(angle)+y*np.sin(angle)
    broad=.54+.46*np.sin(t*rng.uniform(3.5,7.2)+seed%19)
    fleck=.43+.21*np.sin(t*21+y*7)+.17*np.cos(x*37-y*16+seed%7)+.12*np.sin(x*57+y*33)
    reveal=(.022+weight*(.087+.23*broad**2))*(.54+.84*fleck)
    if role=='edge':reveal+=weight*.14
    elif role=='back':reveal*=.75
    inkedge=np.exp(-((dist-reveal)/(.014+.010*weight))**2)*(.16+.76*weight)
    under=np.clip((reveal-dist)*d/c['ss']+.5,0,1)
    # The warm undercoat runs farther into surviving paint than the metal exposed by the tear.
    pigment(base,under*(.51+.44*weight),(143,82,48))
    steel=np.clip((reveal*(.16+.32*fleck)-dist)*d/c['ss']+.48,0,1)*(.21+.79*weight)*(.35+.65*broad)
    pigment(base,steel,(181,166,135))
    scale=np.maximum(0,np.sin(t*7.3+seed%13)*.56+.44)**4
    rust=np.exp(-np.maximum(dist-reveal,0)/(.056+.29*scale))*(1-under)*weight
    pigment(base,rust*.47,(97,61,43))
    hi=np.maximum(np.asarray(light),np.uint8(steel*75));light.paste(Image.fromarray(hi))
    shadow.paste(Image.fromarray(np.maximum(np.asarray(shadow),np.uint8(rust*89))))
    ink.paste(Image.fromarray(np.maximum(np.asarray(ink),np.uint8(inkedge*150))))

    # Angular islands of peeled coating expose a dark undercut along one side.
    hull=np.asarray(mask);brush=ImageDraw.Draw(base);line=ImageDraw.Draw(ink);glint=ImageDraw.Draw(light)
    for pair,severity in edges:
        A,B=np.array(pair);delta=B-A;length=np.linalg.norm(delta)
        if severity<.45 or length<.09 or rng.random()>min(.89,length/.83):continue
        tangent=delta/length;normal=np.array([-tangent[1],tangent[0]])
        for _ in range(max(1,int(length/.68))):
            q=A+rng.uniform(.08,.90)*delta
            point=lambda v:tuple(v*d+o)
            trial=np.rint((q+normal*.060)*d+o).astype(int)
            if not (0<=trial[0]<w and 0<=trial[1]<h and hull[trial[1],trial[0]]):normal=-normal
            half=rng.uniform(.08,.31)*(.48+severity)
            bite=rng.uniform(.045,.22)*(.46+severity)
            split=rng.uniform(-.7,.65)
            if rng.random()<.17:bite*=1.65
            def chip(reach,stretch):
                return [point(q-tangent*half*stretch),point(q+tangent*half*.91*stretch),
                        point(q+tangent*half*.63+normal*reach*.46),point(q+tangent*half*split+normal*reach),
                        point(q+tangent*half*(split-.19)+normal*reach*.71),point(q-tangent*half*.82+normal*reach*.53)]
            primer=chip(bite*1.18,1.24);brush.polygon(primer,fill=(135,82,51));line.line(primer[1:4],fill=125,width=max(1,round(.018*d)))
            raw=chip(bite*rng.uniform(.47,.79),.83)
            tone=int(rng.integers(-12,14))
            brush.polygon(raw,fill=(171+tone,157+tone,132+tone))
            glint.line(raw[2:4],fill=83,width=max(1,round(.020*d)))


def details(c,tag,seed,mask,base,shadow,light,ink,emit):
    if c['mat'] in ('Roof glass','Glass'):return
    rank=int(c['obj'].split('.')[-1]) if '.' in c['obj'] else 0
    w,h=base.size;d=c['density'];o=c['origin'];l,b=c['span']
    yy,xx=np.ogrid[:h,:w];x=(xx-o)/d;y=(yy-o)/d;u=x/max(l,.001);v=y/max(b,.001)
    top=c['axis']==2 and c['positive'];role=c['role'];i=c['id']
    def at(f,g):return (o+f*l*d,o+g*b*d)
    def joint(start,end,bolts=True):
        a,b0=np.array(at(*start)),np.array(at(*end));delta=b0-a;L=np.linalg.norm(delta)
        t=delta/max(1,L);n=np.array([-t[1],t[0]])
        ImageDraw.Draw(ink).line([tuple(a),tuple(b0)],fill=158,width=max(1,round(.039*d)))
        ImageDraw.Draw(light).line([tuple(a+n*.031*d),tuple(b0+n*.031*d)],fill=46,width=max(1,round(.019*d)))
        if bolts:
            for k in np.arange(.13*d,L-.10*d,.50*d):
                px,py=a+t*k+n*.079*d;r=.027*d
                ImageDraw.Draw(base).ellipse((px-r,py-r,px+r,py+r),fill=(56,48,39))
                ImageDraw.Draw(base).line((px-r*.55,py-r*.63,px+r*.19,py-r*.63),fill=(148,131,99),width=max(1,round(.012*d)))
    if top:
        xy,A,B=np.asarray(c['world_xy'])
        X=xy[0]+A[0]*x+B[0]*y;Y=xy[1]+A[1]*x+B[1]*y
    if role:
        if role=='skin' and top and min(l,b)>.45:
            # Joints are local to real plates, while livery continues across a split section.
            if i==22:
                pigment(base,(np.abs(Y-.14-.11*X)<.13)*.70,(166,139,94))
                pigment(base,(np.abs(Y+.105-.11*X)<.032)*.69,(151,126,86))
            elif i==23:
                cx,cy=c['center'][:2]
                joint((.04,.31),(.78,.31))
                joint((.56,.73),(.99,.73),False)
            elif tag in ('Retained stern armour','Folded engine-room shoulder','Torn main deck','Shredded upper armour','Fractured hatch shoulder'):
                f=.29+.10*(seed%4);joint((f,0),(f,1),l>1.3)
                if l>3.8:joint((f,.57),(1,.57),True)
            field=np.clip(.5+.43*np.sin(x*.83+y*.39+rank),0,1)
            pigment(base,field*.16,(143,135,109))
        if role=='back':
            dirt=.36*np.exp(-((v-.21)/.24)**2)*(.73+.23*np.cos(u*6+rank))
            pigment(base,dirt,(61,51,43))
        if role=='bore' and top:
            joint((.5,.04),(.5,.96),False)
        fracture(c,seed,mask,base,shadow,light,ink)
        if i==19 and top and tag=='Peeled pressure skin':
            # The walk follows actual latch stations on the inner deck edge.
            route=np.array(c['dock_route']);dist=np.full((h,w),np.inf,dtype='f');along=np.zeros_like(dist);offset=0
            for A,B in zip(route,route[1:]):
                D=B-A;L=np.linalg.norm(D)
                if L<.01:continue
                side=np.array([-D[1],D[0]])/L*np.sign(c['center'][1])
                ax,ay=A+side*.28;dx=X-ax;dy=Y-ay
                t=np.clip((dx*D[0]+dy*D[1])/(L*L),0,1)
                gap=np.hypot(dx-D[0]*t,dy-D[1]*t);use=gap<dist
                along=np.where(use,offset+L*t,along);dist=np.minimum(dist,gap);offset+=L
            walk=np.clip((.27-dist)*d/c['ss']+.5,0,1)
            pigment(base,walk*.76,(125,126,103))
            tread=(along%1.70<.16)&(dist<.245)
            il=ImageDraw.Draw(ink)
            ink.paste(Image.fromarray(np.maximum(np.asarray(ink),np.uint8(tread*85))))
            marks=((along+.13)%2.7<.55)&(dist>.165)&(dist<.26)
            pigment(base,marks*.94,(183,153,90))
    if i==20 and tag in ('Box keel flange','Box keel web','Rolled rib flange','Transverse frame web'):
        if tag=='Box keel flange':
            grain=np.broadcast_to(.65*np.exp(-((v-.43)/.29)**2),(h,w))
            pigment(base,grain,(160,137,101))
            if top:
                for station in (-8.1,-5.45,-2.65,.07,2.71,5.35,8.12):
                    splice=(abs(X-station)<.27)
                    pigment(base,splice*.81,(127,81,53))
                    for dx in (-.17,.17):
                        cx,cy=c['center'][:2];head=np.hypot(X-(station+dx),Y-cy)
                        pigment(base,np.clip((.041-head)*d/c['ss']+.5,0,1)*.87,(59,48,37))
                        gleam=np.hypot(X-(station+dx-.009),Y-(cy+.014))
                        light.paste(Image.fromarray(np.maximum(np.asarray(light),np.uint8(np.exp(-(gleam/.018)**2)*67))))
                    lip=np.exp(-((abs(X-station)-.26)/.036)**2)
                    ink.paste(Image.fromarray(np.maximum(np.asarray(ink),np.uint8(156*lip))))
        elif tag=='Rolled rib flange':
            pigment(base,np.broadcast_to(.50*np.exp(-((v-.45)/.27)**2),(h,w)),(172,142,104))
            if top:
                seat=(abs(Y)>.90)&(abs(Y)<1.28)
                pigment(base,seat*.88,(103,65,43))
        elif tag=='Transverse frame web':pigment(base,np.broadcast_to((v>.76)*.48,(h,w)),(117,77,51))
    if top and ('flange' in tag or 'chord' in tag or tag in ('Rolled rib flange','Curved shell stringer','Deck transverse','Deck edge compression chord')):
        # A rolled flange has a dark seam at the web and a rubbed crown at its exposed shoulder.
        hollow=np.broadcast_to(.48*np.exp(-((v-.17)/.095)**2),(h,w))
        pigment(base,hollow,(75,53,42));pigment(base,np.broadcast_to(.51*np.exp(-((v-.70)/.11)**2),(h,w)),(158,136,104))
        if l>1.45:
            start=.13+.51*((seed%31)/30);g=min(.21,.42/l)
            pigment(base,np.broadcast_to(((u>start)&(u<start+g))*.55,(h,w)),(132,79,49))
            if b>.12:joint((start,.04),(start,.93),False)
    if top and tag in ('Deck plate remnant','Pressure bulkhead wing','Launch skid','Valve gallery','One surviving valve cover'):
        joint((.31,0),(.31,1));joint((.31,.70),(1,.70),False)
    if i==19 and top and (tag.startswith('Cradle inner deck edge') or tag=='Launch skid'):
        across=np.abs((x+.14)%.96-.48)
        pigment(base,np.broadcast_to(np.exp(-(across/.21)**6)*(.64+.12*np.cos(y*11)),(h,w)),(170,145,92))
    if i==19 and top and tag=='Ram inspection saddle':
        joint((.11,0),(.11,.92),False)
        pigment(base,np.broadcast_to((u>.67)*(v>.66)*.64,(h,w)),(125,117,89))
        for q in (.10,.20):ImageDraw.Draw(base).line([at(q,.09),at(q+.06,.23)],fill=(168,145,92),width=max(1,int(.055*d)))
    if tag=='Pressure bottle':
        crown=np.broadcast_to(.43*np.exp(-((v-.32)/.17)**2),(h,w))
        pigment(base,crown,(152,151,122))
        dirt=np.exp(-((u-.91)/.17)**2)*(.47+.38*np.cos(v*4)**2)
        pigment(base,dirt*.70,(97,66,46))
        if i==25 and rank==1:
            # Heat travels back from the failed gallery end, fading before the far saddle.
            phase=u-.58-.048*np.sin(v*11)-.022*np.sin(19*v+3)
            phase+=.017*np.sin(v*43+u*3.5)+.009*np.cos(v*76+rank)
            char=np.clip(phase*6.4+.37,0,1)
            pigment(base,char*.89,(44,42,39))
            oxidized=np.exp(-(phase/.102)**2)*(.68+.24*np.cos(v*14))
            pigment(base,oxidized,(144,85,49))
            ash=np.exp(-((phase+.073)/.043)**2)*(.48+.22*np.sin(v*9))
            pigment(base,ash,(140,124,95))
            if top:
                # Brittle paint lifts at the boundary of the heat-affected area.
                rng=np.random.default_rng(seed)
                for k in range(21):
                    v0=rng.uniform(.12,.89);u0=.58+.048*np.sin(v0*11)+rng.uniform(-.064,.047)
                    reach=rng.uniform(.014,.057);half=rng.uniform(.008,.028)
                    pts=[at(u0-reach,v0),at(u0-.42*reach,v0-half),at(u0+.35*reach,v0-.7*half),
                         at(u0+.72*reach,v0+half),at(u0-.46*reach,v0+.63*half)]
                    ImageDraw.Draw(base).polygon(pts,fill=(102,83,62) if k%3 else (144,126,95))
                    ImageDraw.Draw(ink).line(pts[1:3],fill=120,width=max(1,round(.014*d)))
                for q in (.69,.76):
                    ImageDraw.Draw(ink).line([at(q,.05),at(q-.043,.29),at(q-.025,.39)],fill=121,width=max(1,round(.026*d)))
        elif top and l>1:
            joint((.22,.12),(.22,.88),False)
            if i==25 and rank==0:
                for loc,width in ((.32,.037),(.39,.020)):
                    pigment(base,np.broadcast_to((abs(u-loc)<width)*.53,(h,w)),(154,132,91))
            if i==25 and rank==2:
                patch=[at(.39,.17),at(.62,.17),at(.67,.31),at(.66,.70),at(.39,.70)]
                ImageDraw.Draw(base).polygon(patch,fill=(106,117,99))
                ImageDraw.Draw(ink).line(patch+[patch[0]],fill=135,width=max(1,round(.025*d)))
                for fu,fv in ((.42,.24),(.59,.24),(.62,.60),(.42,.60)):
                    cx,cy=at(fu,fv);rr=.028*d
                    ImageDraw.Draw(base).ellipse((cx-rr,cy-rr,cx+rr,cy+rr),fill=(63,54,42))
    if tag in ('Fractured pipe with exposed wall','Bent valve branch','Remaining socket'):
        pigment(base,np.broadcast_to(np.exp(-((u-.87)/.13)**2)*.50,(h,w)),(66,48,39))
        pigment(base,np.broadcast_to(np.exp(-((u-.97)/.035)**2)*.74,(h,w)),(166,150,119))
        if tag=='Fractured pipe with exposed wall' and c['axis']==0 and c['positive']:
            # The return wall inside the open tube remains charred behind its sheared mouth.
            radius=np.hypot(u-.5,v-.5)
            pigment(base,np.clip((.41-radius)*18,0,1)*.90,(46,44,38))
            pigment(base,np.exp(-((radius-.45)/.032)**2)*.81,(161,146,114))
