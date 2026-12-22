"""Shoal ore, material choices and working wear on the five mining layouts."""
import numpy as np
from PIL import Image,ImageDraw

ORE=(138,84,53)
FRESH=(173,124,73)
STEEL=(144,141,123)
MUSTARD=(151,126,65)

COATS={
    'Shaft collar':(98,94,78),'Cut shaft lip':(153,145,121),'Shaft sump':(51,45,40),
    'Shaft lining':(70,65,57),'Battered winding leg':(144,131,102),
    'Headframe backstay':(110,110,93),'Tower lattice':(126,106,79),
    'Hoist wire':(133,133,116),'Sheave rim':(148,128,79),'Head sheave axle':(111,99,78),
    'Winding drum':(150,141,119),'Winding drum hoop':(82,78,66),'Winch brake drum':(103,91,68),
    'Winch gearbox':(114,101,78),'Winder motor bonnet':(124,127,105),
    'Winding engine control room':(112,125,107),'Switchgear end cabinet':(125,107,83),
    'Cantilevered loading deck':(94,88,73),'Lift cage deck':(106,100,83),
    'Cage corner angle':(129,113,83),'Cage suspension crosshead':MUSTARD,
    'Sloping ore chute':(127,112,87),'Chute lip':STEEL,'Stepped conveyor access hood':(115,109,88),
    'Replaceable hopper liner':(132,105,78),'Grizzly wear cap':STEEL,'Intake grizzly':(125,116,95),
    'Hopper rim':(111,96,75),'Vibrator head cover':(116,121,102),'Access leaf':(144,117,82),
    'Floating screen cheek':(117,100,78),'Screen deck bar':(126,123,102),
    'Screen longitudinal wire':(112,113,96),'Screen spring seat':(87,76,63),
    'Travelling head':(140,111,78),'Stepped head inspection plate':(105,87,68),
    'Feed mast chord':(144,132,107),'Raked mast stay':(119,117,99),'Head guide':STEEL,'Drill steel':STEEL,
    'Pump motor cover':(151,117,83),'Hydraulic power skid':(100,94,79),
    'Rotary table':(108,103,85),'Open chuck with drill steel':(145,126,78),
    'Bore casing flange':(131,118,93),'Core rack floor':(104,93,75),'Labelled drill core':ORE,
    'Drifter':(113,133,122),'Return power unit':(104,131,122),'Carriage guide':STEEL,
    'Feed carriage':(108,116,100),'Auger shaft':(114,109,92),'Replaceable auger flight':(148,130,97),
    'Auger tail guard':(124,130,109),'Guard cheek':(131,112,75),'Bit stop bracket':MUSTARD,
    'End yoke':(129,118,95),'Automatic drawhead':(129,126,107),'Draft gear':(88,77,63),
    'Hinged clamping jaw':(128,114,84),'Brake and clamp actuator':MUSTARD,
    'Vacant drum bay diagonal':(117,109,91),'Saddle crosshead':(100,91,73),
    'Flexible brake coupling':(84,75,62)
}


def mining_colour(c,tag,mat,tex):
    if mat in ('Roof glass','Glass'):return tex
    rank=int(c['obj'].rsplit('.',1)[1]) if '.' in c['obj'] else 0
    colour=COATS.get(tag)
    if colour is None:
        if tag.endswith(' belt'):colour=(103,91,73)
        elif tag.endswith(' flight'):colour=STEEL
        elif 'ore skirt' in tag:colour=(128,91,62)
        elif 'bearing' in tag or 'pulley' in tag:colour=(97,88,72)
        elif 'flange' in tag or 'chord' in tag:colour=(113,104,84)
        elif 'diagonal' in tag or 'cross tie' in tag:colour=(95,91,77)
        else:colour={'Hull':(113,104,85),'Iron':(82,74,62),'Patch':(135,117,87),'Recess':(51,47,41)}.get(mat,(103,98,82))
    if c['id']==12:
        if tag=='Pressure bottle':
            colour=((124,112,84),(110,125,112),(141,100,77),(101,110,107),(144,132,106))[rank%5]
        if tag=='Forged bottle band':colour=(89,86,72) if rank%3 else (126,119,96)
    if tag=='Pressure bottle' and c['id']==11:colour=(114,133,120)
    return np.asarray(colour)+np.clip(tex-tex.mean(axis=(0,1)),-26,26)*.86


def blend(im,coverage,colour):
    pixels=np.asarray(im).astype('f')
    im.paste(Image.fromarray(np.uint8(np.clip(pixels+(np.asarray(colour)-pixels)*coverage[:,:,None],0,255))))


def ore_stream(c,tag,seed,base,shadow,light,ink):
    w,h=base.size;o=c['origin'];den=c['density'];l,b=c['span']
    x=(np.arange(w)[None,:]-o)/den;y=(np.arange(h)[:,None]-o)/den
    u=x/max(.001,l);v=y/max(.001,b)
    coarse='Coarse' in tag or tag in ('Replaceable hopper liner','Sloping ore chute')
    belt=tag.endswith(' belt') or tag=='Sloping ore chute'
    track=.46+.047*np.sin(u*3.5+seed%7)
    margin=np.abs(v-track)
    dust=np.exp(-((margin-.30)/.17)**2)*(.68+.17*np.cos(u*5.4+seed%3))
    if not belt:dust=np.clip(.29+.66*v,.0,.95)*(.75+.16*np.cos(u*4.6))
    blend(base,dust*.73,ORE)
    rubbed=np.exp(-(margin/.14)**2)*(.55+.22*np.cos(u*4.7))
    blend(base,rubbed*.57,STEEL)
    light.paste(Image.fromarray(np.maximum(np.asarray(light),np.uint8(rubbed*42))))
    draw=ImageDraw.Draw(base);di=ImageDraw.Draw(ink)
    rng=np.random.default_rng(seed)
    count=min(165,max(4,round(l*b*(17 if coarse else 24))))
    for j in range(count):
        frac=rng.uniform(.014,.986);bank=.22 if j%3 else .75
        cross=np.clip(bank+rng.normal(0,.084),.02,.97)
        px=o+frac*l*den;py=o+cross*b*den
        scale=rng.uniform(.024,.085 if coarse else .047)*den
        if coarse and j%9==0:scale*=1.65
        poly=[(px-scale,py+scale*.29),(px-scale*.62,py-scale*.50),(px+scale*.25,py-scale*.68),
              (px+scale,py-scale*.04),(px+scale*.40,py+scale*.64)]
        draw.polygon([(a+scale*.16,b+scale*.30) for a,b in poly],fill=(79,57,44))
        tone=int(rng.integers(-14,16))
        draw.polygon(poly,fill=(141+tone,89+tone,56+tone))
        draw.polygon([poly[0],poly[1],poly[2],(px+.18*scale,py)],fill=(168+tone,117+tone,70+tone))
        di.line(poly[2:4],fill=75,width=max(1,round(.013*den)))
    # The larger fragments lodge behind flights and at side skirts, leaving the slide polished.
    pockets=((.12,.24),(.49,.72),(.85,.21)) if coarse else ((.16,.65),(.70,.23))
    for j,(uc,vc) in enumerate(pockets):
        rx=min(.55,l*.16);ry=min(.23,b*.26);cx=o+l*den*uc;cy=o+b*den*vc
        bank=[(cx+dx*rx*den,cy+dy*ry*den) for dx,dy in
              [(-1,-.28),(-.62,-.75),(-.10,-.88),(.38,-.61),(.96,-.08),(.80,.36),(.21,.68),(-.49,.65)]]
        draw.polygon(bank,fill=(117,73,49))
        for _ in range(9 if coarse else 15):
            tx=cx+rx*den*rng.uniform(-.73,.64);ty=cy+ry*den*rng.uniform(-.47,.36)
            rr=den*rng.uniform(.042,.125 if coarse else .064)
            shape=[(tx-rr,ty+rr*.22),(tx-rr*.65,ty-rr*.6),(tx+rr*.22,ty-rr*.74),(tx+rr*.88,ty-rr*.12),(tx+rr*.52,ty+rr*.57)]
            draw.polygon([(px,py+rr*.20) for px,py in shape],fill=(76,53,42))
            draw.polygon(shape,fill=(154,96,57))
            draw.polygon([shape[0],shape[1],shape[2],(tx,ty+rr*.08)],fill=(183,132,81))
    if belt:
        for j in range(4):
            vj=.4+.055*j;start=rng.uniform(.04,.45);end=min(.98,start+rng.uniform(.13,.47))
            draw.line([(o+start*l*den,o+vj*b*den),(o+end*l*den,o+(vj+.012)*b*den)],
                      fill=(143,132,106),width=max(1,round(.014*den)))


def mining_details(c,tag,seed,base,shadow,light,ink):
    if c['mat'] in ('Roof glass','Glass'):return
    w,h=base.size;d=c['density'];pad=c['origin'];l,b=c['span']
    if min(l,b)<.019:return
    x=(np.arange(w)[None,:]-pad)/d;y=(np.arange(h)[:,None]-pad)/d
    u=x/max(.001,l);v=y/max(.001,b)
    top=c['axis']==2 and c['positive']
    name=c['obj'];rank=int(name.rsplit('.',1)[1]) if '.' in name else 0
    brush=ImageDraw.Draw(base);il=ImageDraw.Draw(ink);hl=ImageDraw.Draw(light)
    def at(a,z):return (pad+a*d,pad+z*d)
    def joint(p,q,fasten=True):
        P=np.asarray(p);Q=np.asarray(q);delta=Q-P;length=np.linalg.norm(delta)
        if length<.01:return
        t=delta/length;n=np.array([-t[1],t[0]])
        il.line([at(*P),at(*Q)],fill=154,width=max(1,round(.048*d)))
        hl.line([at(*(P+n*.034)),at(*(Q+n*.034))],fill=56,width=max(1,round(.021*d)))
        if fasten:
            for f in np.arange(.15,length-.09,.48):
                a,z=at(*(P+t*f+n*.080));r=d*.033
                brush.ellipse((a-r,z-r,a+r,z+r),fill=(57,51,41))
                brush.line((a-r*.55,z-r*.53,a+r*.19,z-r*.53),fill=(150,135,104),width=max(1,round(d*.011)))
    if ('hopper liner' in tag.lower() or tag.endswith(' belt') or tag=='Sloping ore chute') and (top or tag=='Replaceable hopper liner') and min(l,b)>.22:
        ore_stream(c,tag,seed,base,shadow,light,ink)
    if top and tag in ('Cantilevered loading deck','Winder motor bonnet','Stepped conveyor access hood','Vibrator head cover','Lift cage deck',
                       'Hydraulic power skid','Return power unit','Auger tail guard','Travelling head','Exciter motor bed'):
        if min(l,b)>.40 and tag!='Auger tail guard':
            jx=l*(.29 if seed%2 else .68)
            blend(base,np.broadcast_to((u<jx/l)*.24,(h,w)),(146,114,82))
            joint((jx,0),(jx,b));joint((jx,b*.43),(l,b*.43),l>1.8)
        if tag=='Auger tail guard':joint((l*.13,0),(l*.13,b))
        if tag in ('Cantilevered loading deck','Lift cage deck'):
            stripe=np.exp(-((v-.31-.09*u)/.17)**2)*(.28+.14*np.cos(u*3.8))
            blend(base,stripe,ORE)
    if top and (tag in ('Winding drum','Winch brake drum','Carriage guide','Auger shaft','Labelled drill core') or 'pulley' in tag or 'bearing' in tag):
        if tag=='Labelled drill core':
            blend(base,np.broadcast_to(.27+.22*np.cos(x*9+np.sin(y*7)+rank*2),(h,w)),FRESH)
            brush.rectangle([at(l*.09,.0),at(l*.15,b)],fill=(158,146,112))
        elif tag=='Winding drum':
            wrap=(.5+.5*np.cos((x*.99+y*.12)*2*np.pi/.17))**6
            blend(base,wrap*.35,(73,69,58))
            crown=.43*np.exp(-((v-.36)/.17)**2)
            blend(base,np.broadcast_to(crown,(h,w)),(170,162,129))
            grime=.63*np.exp(-((u-.16)/.065)**2)*(.36+.64*np.exp(-((v-.70)/.23)**2))
            blend(base,grime,(71,60,46))
            hl.line([at(.06,b*.34),at(l-.06,b*.36)],fill=58,width=max(1,round(.025*d)))
        else:
            grease=np.exp(-((u-.13)/.12)**2)+np.exp(-((u-.87)/.10)**2)
            blend(base,np.broadcast_to(np.clip(grease*.57,0,.65),(h,w)),(57,53,44))
            gloss=np.exp(-((v-.39)/.07)**2)
            blend(base,np.broadcast_to(gloss*.37,(h,w)),(165,154,126))
    if tag in ('Battered winding leg','Headframe backstay','Feed mast chord','Stepped conveyor access hood') and l>1.5 and b>.07:
        # A short riveted splice at the loaded end, with primer exposed at the lap.
        start=(.16,.69,.25,.57)[(rank+seed)%4]*l
        length=min(l*.22,.63)
        plate=[at(start,b*.08),at(start+length,b*.08),at(start+length,b*.67),at(start+length*.80,b*.91),at(start,b*.91)]
        brush.polygon(plate,fill=(125,94,66));il.line(plate+[plate[0]],fill=156,width=max(1,round(.028*d)))
        for dx in (.16,.79):
            cx,cy=at(start+length*dx,b*.31);rr=min(.038,b*.10)*d
            brush.ellipse((cx-rr,cy-rr,cx+rr,cy+rr),fill=(64,52,40))
            brush.line((cx-rr*.46,cy-rr*.54,cx+rr*.17,cy-rr*.54),fill=(165,142,100),width=max(1,round(.012*d)))
    if top and tag in ('Open chuck with drill steel','Shaft collar','Sheave rim','Bore casing flange'):
        xx=(u-.5)*2;yy=(v-.5)*2;r=np.hypot(xx,yy);theta=np.arctan2(yy,xx)
        wear=np.exp(-((r-.90)/.042)**2)
        blend(base,wear*.68,STEEL)
        grease=np.exp(-((r-.71)/.070)**2)
        blend(base,grease*.56,(61,52,42))
        if tag!='Bore casing flange':
            arc=(r>.81)&(r<.97)&(theta>.59)&(theta<1.23)
            blend(base,arc*.71,MUSTARD)
        if tag=='Shaft collar':
            for theta in (.18,1.66,3.12,4.73):
                ray=np.array([np.cos(theta)*l*.5,np.sin(theta)*b*.5]);centre=np.array([l,b])*.5
                joint(centre+ray*.72,centre+ray*.98,False)
    if tag in ('Replaceable auger flight','Drill steel','Intake grizzly','Chute lip','Feeder flight','Coarse discharge flight','Fines discharge flight'):
        dust=.65*np.exp(-((v-.78)/.29)**2)*(.65+.24*np.cos(u*5+rank*.6))
        blend(base,dust,ORE)
        blend(base,np.broadcast_to(.64*np.exp(-((v-.22)/.10)**2),(h,w)),STEEL)
    if c['id']==12 and tag in ('Pressure bottle','Forged bottle band','Automatic drawhead','Hinged clamping jaw'):
        if tag=='Pressure bottle':
            # Mouth residue collects at one end, with different maintenance histories along the string.
            end=.10 if rank in (0,2,3) else .88
            stain=.77*np.exp(-((u-end)/(.11+.016*(rank%3)))**2)*(.84+.13*np.sin(v*6+rank))
            blend(base,stain,ORE)
            if top:
                crown=.35*np.exp(-((v-.36)/.19)**2)
                blend(base,np.broadcast_to(crown,(h,w)),(165,153,119))
                lower=.33*np.exp(-((v-.91)/.14)**2)
                blend(base,np.broadcast_to(lower,(h,w)),(62,59,49))
                # Powder fans out from the bung at one end of the reused shell.
                across=(v-(.30+.10*(rank%3)))
                axial=np.abs(u-end)
                spill=np.exp(-(axial/.24)**2-(across/(.061+.32*axial))**2)
                blend(base,spill*.80,(146,86,48))
                if rank in (0,3):
                    joint((l*.10,b*.79),(l*.87,b*.79))
                if rank in (1,4):
                    brush.polygon([at(.15*l,.05*b),at(.33*l,.05*b),at(.35*l,.17*b),at(.35*l,.96*b),at(.15*l,.96*b)],
                                  fill=(135,123,94) if rank==1 else (115,102,80))
                if rank in (1,4):joint((l*.36,0),(l*.36,b))
                if rank==2:
                    plate=[at(l*a,b*z) for a,z in ((.36,.16),(.62,.16),(.70,.31),(.70,.68),(.36,.68))]
                    brush.polygon(plate,fill=(123,125,102));il.line(plate+[plate[0]],fill=149,width=max(1,round(.026*d)))
                    for fu,fv in ((.39,.21),(.58,.21),(.65,.36),(.65,.61),(.39,.61)):
                        cx,cy=at(fu*l,fv*b);rr=.030*d
                        brush.ellipse((cx-rr,cy-rr,cx+rr,cy+rr),fill=(69,61,47))
                        brush.point((cx,cy-rr),fill=(160,145,109))
                if rank in (0,3):
                    for q in ([.23] if rank==0 else [.32,.39]):
                        brush.rectangle([at(l*q,0),at(l*(q+.025),b)],fill=(149,133,100))
        elif top:
            blend(base,np.broadcast_to(.7*np.exp(-((v-.31)/.15)**2),(h,w)),STEEL)
            if tag=='Hinged clamping jaw' and rank%5==0:
                brush.rectangle([at(l*.70,0),at(l*.88,b)],fill=MUSTARD)
    if top and tag in ('Drum pocket bearer flange','End yoke','Automatic drawhead','Core rack curb','Drifter clamp','Core rack floor','Rack bed sleeper'):
        # Loose oxide collects against the stop and in the bottom of the empty carrier pocket.
        scatter=.6*np.exp(-((u-.82)/.22)**2-((v-.69)/.32)**2)
        blend(base,scatter,(157,97,58))
    if top and tag in ('Cut shaft lip','Stepped head inspection plate','Grizzly wear cap'):
        brush.rectangle([at(.07,b*.10),at(min(.22,l*.27),b*.38)],fill=MUSTARD)
