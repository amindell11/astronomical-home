"""Paint the working ships and loose equipment at the scale of their existing fittings."""
import numpy as np
from PIL import Image,ImageDraw
from mining_finishes import ORE,FRESH,STEEL,blend

COATS={
    'Clipped collision bow':(110,126,109),'Armoured loadmaster\'s cab':(145,145,117),
    'Welded collision doubler':(136,128,97),'Drive yoke':(75,72,61),'Drive bell and rolled lip':(70,64,56),
    'Folded lifting jib':(133,114,84),'Derrick heel':(115,101,77),'Sealed salvage case':(126,90,66),
    'Flush container lid':(151,103,73),'Case restraint':(62,59,49),'Bundle tie':(70,66,56),
    'Pocket lattice girder chord':(111,112,96),'Pocket lattice girder diagonal':(90,92,79),
    'Ballasted machinery hull':(112,126,113),"Tug operator's eyeline to crosshead":(130,142,129),
    'Aft motor cowling':(78,78,68),'Tow brake hood':(145,121,68),'Rope drum cheek':(133,111,68),
    'Split towing drum':(116,103,73),'Wound tow cable':(127,124,103),'Tow line':(114,113,93),
    'Replaceable compression pad':(89,80,65),'Fender crosshead':(135,127,105),'Push girder':(110,111,90),
    'Diagonal push brace':(125,117,96),'Drive bell and throat':(75,68,58),
    'Offset single driver wedge':(141,143,121),'Demountable ore skip':(93,105,94),'Skip cradle':(74,73,59),
    'Carrier backbone':(92,85,69),'Drive inspection cowling':(83,83,69),'Driver harness access':(126,125,107),
    'Tensioned steel messenger':(98,95,81),'Insulated lighting feeder':(66,63,53),
    'Industrial worklight housing':(105,93,71),'Folded lamp shade':(115,110,87),'Lighting junction cabinet':(112,118,99),
    'Lamp suspension yoke':(127,119,95),'Cable ferrule':(135,126,102),
    'Folded navigation dayboard':(155,94,59),'Dayboard return':(136,108,81),'Beacon drum':(97,98,82),
    'Beacon housing':(84,82,67),'Lens guard':(124,116,94),'Lens cage ear':(111,108,90),
    'Spar float':(91,112,105),'Spar float hoop':(68,78,69),'Claim recorder':(83,108,104),
    'Recessed directional antenna face':(147,144,117),'Antenna feed element':(82,85,73),'Aerial radome':(126,132,116),
    'Reclaimed berth identification panel':(133,86,64),'Replacement lower edge':(105,102,79),
    'Rigid folded return':(109,89,65),'Panel splice':(151,125,87),'Salvaged signal staff':(85,82,69),
    'Woven cargo sling':(121,116,92),'Perimeter webbing':(113,109,87),'Container end casting':(89,86,71),
    'Load lifting eye':(133,126,103),'Lifting lug socket':(106,97,78)
}


def colour(c,tag,mat,tex):
    rank=int(c['obj'].rsplit('.',1)[1]) if '.' in c['obj'] else 0
    coat=COATS.get(tag)
    if tag in ('Salvaged beam flange','Salvaged beam web'):
        coat=((161,136,95),(114,137,132),(143,96,72))[rank//2%3 if tag.endswith('flange') else rank%3]
        if tag.endswith('web'):coat=np.asarray(coat)*.71
    elif tag=='Freight container':coat=((131,104,77),(102,114,96),(109,82,66),(127,123,102),(87,107,104),(152,130,95))[rank%6]
    elif tag=='Upper freight container':coat=((108,123,121),(144,114,79))[rank%2]
    elif mat=='Ore':coat=ORE
    if coat is None:return tex
    return np.asarray(coat)+np.clip(tex-tex.mean(axis=(0,1)),-23,23)*(.28 if tag=='Woven cargo sling' else .79)


def ore_faces(c,base,light,ink):
    d=c['density'];o=c['origin'];draw=ImageDraw.Draw(base);hi=ImageDraw.Draw(light);di=ImageDraw.Draw(ink)
    for (_,coords),(world,normal) in zip(c['faces'],c['ore_faces']):
        poly=np.asarray(coords)*d+o;pts=[tuple(v) for v in poly];n=np.asarray(normal);mid=np.mean(world,axis=0)
        level=np.clip(.12+.32*n[2]-.37*n[0]+.14*np.sin(mid[0]*12+mid[1]*7),0,1)
        rich=np.asarray(ORE)+np.array([-15,-14,-8])
        coat=rich*(1-level)+np.asarray(FRESH)*level
        draw.polygon(pts,fill=tuple(map(int,coat)))
        if level>.39:
            a,b=max(zip(poly,np.roll(poly,-1,axis=0)),key=lambda e:np.linalg.norm(e[1]-e[0]))
            mid=(a+b)*.5
            tip=mid*.74+poly.mean(0)*.26
            draw.polygon([tuple(a*.86+b*.14),tuple(b*.90+a*.10),tuple(tip)],fill=FRESH)
            hi.line([tuple(a*.85+b*.15),tuple(a*.13+b*.87)],fill=63,width=max(1,round(.018*d)))
        if n[2]<.25:di.line(pts[:2],fill=78,width=max(1,round(.014*d)))


def lamp(c,tag,rank,mask,base,shadow,light,ink,emit):
    w,h=base.size;d=c['density'];o=c['origin'];l,b=c['span']
    yy,xx=np.ogrid[:h,:w];u=(xx-o)/d/max(l,.0001);v=(yy-o)/d/max(b,.0001)
    power=(0.,.94,.77,.23,1.)[rank] if tag=='Floodlight glazing' else .74
    if tag=='Floodlight glazing':
        edge=np.minimum(np.minimum(u,1-u),np.minimum(v,1-v))
        lit=np.clip(edge*20,0,1)*(.69+.31*np.exp(-((v-.56)/.28)**2))*(.91+.09*np.cos((u-.5)*4.8))
    else:
        radius=np.hypot(u-.5,v-.5)
        lit=np.clip((.51-radius)*15,0,1)*(.69+.27*np.cos(radius*31)**2) if c['axis']==2 else np.broadcast_to(.76+.16*np.cos(v*24),(h,w))
    lit=lit*(np.asarray(mask)/255)
    rgb=np.array([29,26,22])+lit[:,:,None]*np.array([28,13,3])*(.32+power*.68)
    base.paste(Image.fromarray(rgb.astype('uint8')))
    shadow.paste(0,(0,0,w,h));light.paste(0,(0,0,w,h));ink.paste(0,(0,0,w,h))
    emit.paste(Image.fromarray(np.uint8(np.clip(lit[:,:,None]*power*[250,220,141],0,255))))


def banner(c,tag,base,shadow,light,ink):
    w,h=base.size;d=c['density'];o=c['origin']
    center,a,b=np.array(c['world_xy']);yy,xx=np.ogrid[:h,:w]
    x=center[0]+(xx-o)/d*a[0]+(yy-o)/d*b[0];y=center[1]+(xx-o)/d*a[1]+(yy-o)/d*b[1]
    def pt(q):return tuple((np.asarray(q)-center)@np.array([a,b]).T*d+o)
    def path(im,points,col,width):
        ImageDraw.Draw(im).line([pt(q) for q in points],fill=col,width=max(1,int(d*width)),joint='curve')
    # Pulled cloth beds down at its two mast clamps; shallow folds converge there.
    r=np.hypot(x+1.88,y+.67);r2=np.hypot(x+1.88,y-.66)
    folds=np.exp(-r*.97)*np.cos(np.arctan2(y+.67,x+1.88)*18+r*1.5)
    folds+=np.exp(-r2*1.2)*np.sin(np.arctan2(y-.66,x+1.88)*19-r2)
    mottling=2.8*np.sin(x*3.4+y*.93)+2*np.cos(y*6.8-x*.84)
    body=(mottling+12*folds)[:,:,None]
    base.paste(Image.fromarray(np.uint8(np.clip(np.asarray(base)+body,0,255))))
    if tag=='Panel splice':return
    if tag=='Reclaimed berth identification panel':
        patch=[(-1.58,.47),(-1.04,.51),(-.98,.84),(-1.49,.91),(-1.61,.78)]
        ImageDraw.Draw(base).polygon([pt(q) for q in patch],fill=(112,112,86))
        path(ink,patch+[patch[0]],113,.029)
        for edge,end in zip(patch,patch[1:]+patch[:1]):
            a0,a1=np.array(edge),np.array(end);delta=a1-a0;length=np.linalg.norm(delta)
            for t in np.arange(.04,length-.03,.092):
                q=a0+delta*t/length;path(base,[q,q+delta*.041/length],(174,154,109),.019)
        # A crew tally: two unequal berth outlines gathered around a single painted knot.
        mark=Image.new('L',(w,h))
        path(mark,[(-.86,.30),(-.62,.55),(.03,.51),(.44,.22),(.87,.26),(1.08,.49),(1.53,.46)],232,.19)
        path(mark,[(-.82,-.33),(-.56,-.51),(-.03,-.49),(.39,-.25),(.84,-.30),(1.12,-.50),(1.52,-.43)],218,.15)
        ImageDraw.Draw(mark).polygon([pt(q) for q in ((.19,-.02),(.43,.15),(.72,-.02),(.43,-.18))],fill=231)
        # Broken brush fibres and a rubbed fold interrupt the paint within the same silhouette.
        abrasion=np.exp(-((x-.83)/.48)**2-((y-.17)/.43)**2)
        dry=(.5+.5*np.sin(y*96+x*9))**6
        opacity=np.asarray(mark)/255*(.84+.08*np.cos(x*8+y*3)-.34*abrasion*dry)
        for k in range(5):
            xp=-.73+.041*k
            thread=np.exp(-((x-xp-.31*y)/.016)**2-((y+.37)/.34)**2)
            opacity*=1-.64*thread
        blend(base,opacity,(194,176,130))
        # A torn selvedge exposes the backing on the upper free edge.
        rip=[(1.34,-1.30),(1.72,-1.28),(1.89,-1.17),(1.82,-1.07),(1.73,-1.10),
             (1.69,-1.05),(1.63,-1.14),(1.52,-1.11),(1.47,-1.18),(1.36,-1.15)]
        ImageDraw.Draw(base).polygon([pt((rx,-.38-ry)) for rx,ry in rip],fill=(67,60,48))
        for j in range(12):
            start=1.37+.044*j;length=.069+.046*np.cos(j*.97)**2
            path(base,[(start,.71+.05*np.sin(j*.52)),(start+.042,.78+length)],(158,137,101),.018)
        # Missing threads show the dark backing inside the surviving hem.
        rng=np.random.default_rng(2915);brush=ImageDraw.Draw(base)
        for side in (-1,1):
            hem=(-1.12 if side<0 else 1.13)+c['center'][1]
            path(ink,[(-1.72,hem-side*.12),(1.77,hem-side*.12)],104,.028)
            for _ in range(43):
                x0=rng.uniform(-1.60,1.79);length=rng.uniform(.026,.15)*(1.6 if .45<x0<1.2 else 1)
                path(base,[(x0,hem),(x0+.04,hem-side*length)],(71,62,50),.028)
                path(base,[(x0+.032,hem),(x0+.042,hem-side*length*.70)],(162,137,99),.016)
    elif tag=='Replacement lower edge':
        patch=[(.60,-1.28),(1.85,-1.28),(2.41,-.92),(2.33,-.84),(.74,-.99)]
        ImageDraw.Draw(base).polygon([pt(q) for q in patch],fill=(113,108,79))
        for j in range(9):
            xpos=.83+.146*j
            path(base,[(xpos,-1.01+.035*j),(xpos+.043,-.96+.035*j)],(164,144,105),.026)
        path(ink,[(.48,-.87),(1.42,-.93),(2.22,-.68)],126,.035)
        for k in range(11):
            q=.58+.136*k
            path(base,[(q,-.90),(q+.035,-.83)],(163,143,109),.024)


def details(c,tag,seed,mask,base,shadow,light,ink,emit):
    rank=int(c['obj'].rsplit('.',1)[1]) if '.' in c['obj'] else 0
    if c['mat']=='Ore':ore_faces(c,base,light,ink);return
    if tag in ('Floodlight glazing','Fresnel beacon lens'):lamp(c,tag,rank,mask,base,shadow,light,ink,emit);return
    if c['mat'] in ('Glass','Roof glass'):return
    w,h=base.size;d=c['density'];o=c['origin'];l,b=c['span']
    if min(l,b)<.001:return
    x=(np.arange(w)[None,:]-o)/d;y=(np.arange(h)[:,None]-o)/d;u=x/l;v=y/b
    top=c['axis']==2 and c['positive'];draw=ImageDraw.Draw(base)
    def point(f,g):return (o+f*l*d,o+g*b*d)
    def seam(p,q,bolts=True):
        a=np.array(point(*p));b0=np.array(point(*q));delta=b0-a;ln=np.linalg.norm(delta);t=delta/max(1,ln);n=np.array([-t[1],t[0]])
        ImageDraw.Draw(ink).line([tuple(a),tuple(b0)],fill=155,width=max(1,round(.047*d)))
        ImageDraw.Draw(light).line([tuple(a+n*d*.032),tuple(b0+n*d*.032)],fill=52,width=max(1,round(.020*d)))
        if bolts:
            for s in np.arange(d*.14,ln-d*.06,d*.43):
                cx,cy=a+t*s+n*d*.067;rr=d*.026
                draw.ellipse((cx-rr,cy-rr,cx+rr,cy+rr),fill=(57,50,41))
    if top and tag=="Armoured loadmaster's cab" and c['mat']=='Hull':
        # The salvaged cab's side glass is screened by its flashing. A roof-edge vision block faces the load.
        origin,A,B=np.array(c['world_xy'])
        X=origin[0]+x*A[0]+y*B[0];Y=origin[1]+x*A[1]+y*B[1]
        pane=(np.abs(X-2.81)<.102)&(np.abs(Y-.02)<.57)
        frame=(np.abs(X-2.81)<.146)&(np.abs(Y-.02)<.62)
        blend(base,frame*.97,(46,44,36))
        inside=pane & (abs(Y+.16)>.033)&(abs(Y-.24)>.033)
        glow=np.clip(.32+.56*(X-2.708)/.204,0,1)*np.where(Y<-.16,.28,1)*inside
        blend(base,inside*.95,(50,30,19))
        em=np.asarray(emit).copy();em=np.maximum(em,np.uint8(glow[:,:,None]*[152,121,66]))
        emit.paste(Image.fromarray(em))
    if top and tag=='Industrial worklight housing':
        # Top return of the angled reflector is visible above its yoke.
        origin,A,B=np.array(c['world_xy']);X=origin[0]+x*A[0]+y*B[0]-c['center'][0];Y=origin[1]+x*A[1]+y*B[1]-c['center'][1]
        border=(np.abs(X)<.255)&(Y<-.069)&(Y>-.179)
        aperture=(np.abs(X)<.23)&(Y<-.08)&(Y>-.165)
        blend(base,border*.96,(39,32,25))
        gradient=np.clip((Y+.17)/.075,.32,1)*(.79+.20*np.cos(X*7.4))
        power=(0.,.94,.77,.23,1.)[rank]
        em=np.maximum(np.asarray(emit),np.uint8(np.clip((aperture*gradient*power)[:,:,None]*[247,214,134],0,255)))
        emit.paste(Image.fromarray(em))
    if top and tag in ('Clipped collision bow','Drive yoke','Ballasted machinery hull','Aft motor cowling','Drive inspection cowling'):
        cut=.30 if tag in ('Clipped collision bow','Ballasted machinery hull') else .67
        blend(base,np.broadcast_to((u<cut)*.19,(h,w)),(147,126,91))
        seam((cut,0),(cut,1));seam((cut,.72),(1,.72),l>1.4)
    if tag in ('Drive bell and rolled lip','Drive bell and throat','Drive yoke','Aft motor cowling','Drive inspection cowling'):
        soot=.70*np.exp(-((u-.035)/.30)**2)*(.67+.30*np.cos(v*7+rank))
        blend(base,soot,(44,39,35))
        shadow.paste(Image.fromarray(np.maximum(np.asarray(shadow),np.uint8(90*soot))))
    if tag in ('Salvaged beam flange','Salvaged beam web','Flush container lid','Welded collision doubler'):
        # Torn ends expose layers of primer and bright sheared metal.
        wave=.52+.22*np.sin(v*15+seed%11)+.16*np.cos(v*27+rank)
        end=np.minimum(u,1-u)
        broken=np.clip((.10+.10*wave-end)*l*d/c['ss']+.5,0,1)
        blend(base,broken*.73,(135,87,56))
        raw=np.clip((.025+.061*wave-end)*l*d/c['ss']+.5,0,1)
        if tag.startswith('Salvaged beam'):
            family=rank//2 if tag.endswith('flange') else rank
            fresh_side=(u<.5) if family!=1 else (u>.5)
            raw*=np.where(fresh_side,.97,.18)
            chips=np.clip(.06-abs(v-.14-.10*np.sin(13*u+family)),0,1)*12*np.exp(-((u-(.35+.1*family))/.13)**2)
            blend(base,chips,(151,109,73))
        blend(base,raw*.89,(180,163,128))
        if top and tag=='Flush container lid':
            seam((.18,0),(.18,1))
            draw.polygon([point(.62,.08),point(.91,.08),point(.91,.37),point(.66,.37)],fill=(134,119,87))
            ImageDraw.Draw(ink).line([point(.62,.08),point(.66,.37),point(.91,.37)],fill=118,width=max(1,int(.022*d)))
        if tag.startswith('Salvaged beam'):
            family=rank//2 if tag.endswith('flange') else rank
            if family==0:blend(base,(abs(u-.27-v*.12)<.040)*.84,(166,146,103))
            elif family==1:
                blend(base,np.broadcast_to((u>.63)*.52,(h,w)),(80,92,89))
                seam((.63,.08),(.63,.92),False)
            else:blend(base,(abs(u-.66+v*.06)<.07)*.77,(146,103,76))
            for f in ((.15,) if family==0 else (.30,.41) if family==1 else (.74,)):
                cx,cy=point(f,.62);rr=.039*d
                draw.ellipse((cx-rr,cy-rr,cx+rr,cy+rr),fill=(55,47,39))
                draw.line((cx-rr*.4,cy-rr*.7,cx+rr*.15,cy-rr*.7),fill=(153,134,100),width=max(1,int(.012*d)))
    if tag in ('Fender crosshead','Replaceable compression pad','Axial guide roller','Compression pad clamp'):
        # Short raking strokes cluster on the contact side of the replaceable pad.
        rng=np.random.default_rng(seed+int(c['axis']))
        for k in range(14 if tag=='Replaceable compression pad' else 7):
            fx=rng.uniform(.08,.86);fy=rng.uniform(.20,.88);reach=rng.uniform(.065,.24)
            draw.line([point(fx,fy),point(min(.99,fx+reach),min(.98,fy+.17))],fill=(153,139,108) if k%3 else (69,58,48),width=max(1,int(rng.uniform(.012,.036)*d)))
        if top:blend(base,np.broadcast_to(.78*np.exp(-((v-.74)/.20)**2),(h,w)),(164,151,121))
    if tag in ('Split towing drum','Rope drum cheek','Forward fairlead sheave','Wound tow cable') and top:
        fade=.45*np.exp(-((u-.13)/.095)**2)+.39*np.exp(-((u-.87)/.11)**2)
        blend(base,np.broadcast_to(fade,(h,w)),(64,55,44))
        if tag=='Wound tow cable':blend(base,.24*(.5+.5*np.cos((x+y*.11)*55))**5,(70,65,52))
    if top and tag=='Demountable ore skip':
        bank=.69*np.exp(-((v-.80)/.19)**2)*(.60+.30*np.cos(u*4))
        blend(base,bank,ORE);blend(base,np.broadcast_to(.43*np.exp(-((v-.28)/.12)**2),(h,w)),STEEL)
    if top and tag=='Folded navigation dayboard':
        stripe=(abs(u-.23-.10*v)<.102)
        blend(base,stripe*(.84+.08*np.sin(y*9)),(182,170,129))
    if top and tag=='Recessed directional antenna face':
        for pos in (.20,.32):
            stripe=np.broadcast_to(abs(u-pos)<.032,(h,w))
            blend(base,stripe*.80,(80,101,91))
    if top and c['id']==29 and tag in ('Reclaimed berth identification panel','Replacement lower edge','Panel splice','Rigid folded return'):
        banner(c,tag,base,shadow,light,ink)
    if tag=='Woven cargo sling':
        # Large rope value only. The actual diamond mesh supplies every crossing.
        shadow.paste(18,(0,0,w,h));ink.paste(12,(0,0,w,h));light.paste(11,(0,0,w,h))
    if top and tag in ('Upper freight container','Freight container'):
        # The physical rope supplies a shadow. Keep the underlying cargo panels quiet under it.
        ink.paste(Image.fromarray(np.uint8(np.asarray(ink)*.55)))
        shadow.paste(Image.fromarray(np.uint8(np.asarray(shadow)*.65)))
        if tag=='Upper freight container' and rank==0:
            fold=np.exp(-((v-.22-.14*u)/.11)**2)*(.44+.55*u)
            blend(base,fold*.60,(143,148,121))
            seam((.08,.77),(.87,.77),False)
        if tag=='Freight container' and rank in (0,5):
            blend(base,np.broadcast_to((u<.30)*.67,(h,w)),(168,145,100))

        if rank in (1,4):seam((.73,0),(.73,1),False)
        if rank%3==0:
            blend(base,np.broadcast_to(.24*np.exp(-((v-.70)/.17)**2),(h,w)),(156,139,101))
        if tag=='Upper freight container' and rank==1:
            path=[point(.18,.16),point(.46,.16),point(.52,.32),point(.52,.78),point(.18,.78)]
            draw.polygon(path,fill=(112,99,74));ImageDraw.Draw(ink).line(path+[path[0]],fill=136,width=max(1,round(.025*d)))
