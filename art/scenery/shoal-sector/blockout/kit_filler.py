from kit_hardware import *
from working_modules import loft
from math import sin,cos
from random import Random


def messenger(x):
    return Vector((x,.30*sin(x*.36)-.14*x/6.7,.44*(x/6.7)**2-.26))


def lamps():
    retain()
    xs=[-6.80,-5.5,-4.0,-2.05,-.25,1.55,3.52,5.25,6.82]
    points=[messenger(x) for x in xs]
    pipe_run("Tensioned steel messenger",points,.067,IRON)
    power=[p+Vector((0,.067,-.064-(.045 if j%2 else 0))) for j,p in enumerate(points)]
    pipe_run("Insulated lighting feeder",power,.021,HULL)
    for j in [1,3,4,6,7]:
        p=points[j];s=1 if j in [1,4,7] else -1
        q=p+Vector((.06,s*.38,-.29))
        beam("Lamp suspension yoke",p,q,.066,.074,IRON)
        with at(*q,scale=2.45):
            slab("Industrial worklight housing",0,0,.26,.16,-.05,.10,.032,.014,mat=HULL)
            # Inclined lens and projecting rear shade remain identifiable in the overhead view.
            pane=[(-.108,-.104,-.045),(.108,-.104,-.045),(.108,-.048,.066),(-.108,-.048,.066)]
            solid("Floodlight glazing",pane,[(x,y-.011,z+.008) for x,y,z in pane],LIGHT,False)
            slab("Folded lamp shade",0,.027,.30,.12,.09,.127,.023,.008,mat=IRON)
        pipe_run("Lamp tap",[power[j],p+Vector((.12,.08,-.15)),q+X*.075],.014,IRON)
    p=points[1]
    slab("Lighting junction cabinet",p.x+.17,p.y+.11,.57,.31,p.z-.13,p.z+.17,.052,.025,mat=HULL)
    for p in [points[0],points[-1]]:
        cylinder("Cable ferrule",p-X*.15,p+X*.15,.077,PATCH,14)
        slab("Anchor tongue",p.x,p.y,.37,.17,p.z-.049,p.z+.049,.046,.018,mat=IRON)


def marker():
    centre=objects("Beacon drum")[0].location.copy()
    retain(('Beacon drum',))
    with at(centre.x,centre.y,centre.z):
        outline=[(-1.47,-.46),(-1.20,-.70),(-.44,-.70),(.01,-.32),(.95,-.32),(1.48,.02),(1.42,.43),(.89,.58),(-1.20,.63),(-1.47,.40)]
        plate("Folded navigation dayboard",outline,-.10,.22,.066)
        wheel("Beacon housing",.55,.06,.18,.47,.37,[(0,.86),(.13,1),(.88,1),(1,.90)],IRON,24)
        wheel("Fresnel beacon lens",.55,.06,.49,.32,.23,[(0,.88),(.14,1),(.74,1),(1,.71)],LIGHT,24)
        for y in [-.20,.32]:beam("Lens cage ear",(.55,y,.39),(.55,y,.74),.084,.085,IRON)
        beam("Lens guard",(.55,-.21,.74),(.55,.33,.74),.087,.090,HULL)
        slab("Dayboard return",-.83,-.06,.81,.27,.20,.38,.079,.029,mat=PATCH)


def transponder():
    retain(('Spar float',))
    p=objects("Spar float")[0].location.copy()
    with at(*p,-12):
        slab("Claim recorder",.36,-.04,.77,.59,.18,.55,.105,.044)
        beam("Antenna hinge",(-.86,-.43,.12),(-.86,.41,.12),.15,.15,IRON)
        pts=[(-1.25,-.77,.31),(-.59,-.77,.52),(-.42,-.58,.57),(-.42,.61,.57),(-.58,.78,.52),(-1.26,.78,.31),(-1.35,.66,.28),(-1.35,-.61,.28)]
        outline=[(x,y) for x,y,_ in pts]
        def dish_z(x):return .35+.31*(x+1.25)
        rings=[]
        for distance,h in [(0,-.045),(0,.092),(.089,.092),(.117,.013)]:
            rings.append([(x,y,dish_z(x)+h) for x,y in inset(outline,distance)])
        loft("Recessed directional antenna face",rings,PATCH)
        for y in [-.27,.24]:
            beam("Antenna feed element",(-1.16,y,dish_z(-1.16)+.035),(-.70,y,dish_z(-.70)+.035),.142,.056,IRON)
        for y in [-.50,.51]:
            beam("Antenna support",(-.86,y,.12),(-.79,y,.49),.09,.10,HULL)
        cylinder("Transponder coax",(.93,0,0),(1.55,0,.11),.062,IRON,12)
        cylinder("Aerial radome",(1.39,0,.081),(1.65,0,.13),.095,HULL,16)


def banner():
    retain(('Salvaged signal staff','Clamped hinge sleeve','Hinge leaf'))
    face=[(-2.0,-1.12),(1.93,-1.12),(2.48,-.76),(2.48,.78),(2.18,1.13),(-1.82,1.13),(-2.0,.91)]
    plate("Reclaimed berth identification panel",face,-.32,-.17,.044)
    for y in [-.78,.78]:
        girder("Folded sign backing channel",(-2.25,y,-.36),(2.22,y,-.36),.16,.17)
        slab("Mast clamp plate",-1.94,y,.54,.29,-.20,-.11,.057,.022,mat=PATCH)
    for o in objects("Hinge leaf"):
        p=o.location
        beam("Tie into sign backing",p,(-1.77,p.y*.70,-.29),.19,.14,IRON)
    plate("Replacement lower edge",[(.43,-1.14),(1.94,-1.14),(2.49,-.77),(2.49,-.55),(.62,-.72)],-.205,-.12,.023,mat=HULL)
    # The broad splice interrupts the later painted field.
    plate("Panel splice",[(-.75,-1.06),(-.54,-1.06),(.01,.99),(-.21,.99)],-.178,-.125,.018,mat=PATCH)
    x=2.46
    p=[(x,-.75,-.27),(x,.76,-.27),(2.86,.56,-.09),(2.86,-.61,-.09)]
    solid("Rigid folded return",p,[(a,b,c+.11) for a,b,c in p],HULL,False)


def cargo():
    retain()
    for j in [-1,0,1]:
        for k in [-1,1]:
            x=j*1.32;y=.275*k
            slab("Freight container",x,y,1.34,.54,-.41,.16,.048,.023)
            for xx in [x-.62,x+.62]:slab("Container end casting",xx,y,.10,.55,-.42,.182,.022,.014,mat=IRON)
    for k in [-1,1]:
        slab("Upper freight container",0,k*.275,1.34,.54,.16,.73,.049,.023,mat=PATCH if k>0 else HULL)
    def top(x):return .757 if abs(x)<=.66 else .757-(abs(x)-.66)*.422
    for sign in [-1,1]:
        for j in range(-5,6):
            c=j*.417
            # Clip a diagonal strand to the load perimeter and turn its ends under the lower tier.
            ys=sorted([(-1.995-c)/(sign*.96),(1.995-c)/(sign*.96)])
            v0=max(-.57,ys[0]);v1=min(.57,ys[1])
            if v1-v0<.065:continue
            visits=[v0,v1]+[(x-c)/(sign*.96) for x in [-.66,.66] if v0<(x-c)/(sign*.96)<v1]
            path=[Vector((c+sign*.96*y,y,top(c+sign*.96*y))) for y in sorted(visits)]
            a,b=path[0],path[-1]
            pipe_run("Woven cargo sling",[(a.x*.987,a.y*.98,-.393),*path,(b.x*.987,b.y*.98,-.393)],.027,IRON)
    for z in [-.392,.14]:
        pipe_run("Perimeter webbing",[(-1.98,-.56,z),(1.98,-.56,z),(2.0,-.48,z),(2,.49,z),(1.98,.56,z),(-1.98,.56,z),(-2,.47,z),(-2,-.46,z),(-1.98,-.56,z)],.033,HULL)
    for x in [-1.44,1.44]:
        with at(x,.56,-.14):
            beam("Lifting lug socket",(0,-.08,-.17),(0,.08,.08),.14,.16,HULL)
            eye("Load lifting eye",0,.07,.049,.139,IRON)


def bales():
    retain();rng=Random(7131)
    for x,y,z,l,w,az,layers in [(-.94,-.17,0,1.92,1.20,-4,5),(.94,.01,-.13,1.87,1.33,6,5),(-.13,.15,.86,1.24,.82,81,3)]:
        with at(x,y,z,az):
            slab("Compressed structural scrap",0,0,l*.80,w*.72,-.47,.19,.11,.046,mat=IRON)
            for j in range(layers-1):
                left=-l*.50+rng.uniform(-.09,.07);right=l*.5+rng.uniform(-.08,.09)
                by=-w*.48+rng.uniform(-.075,.075);ty=w*.46+rng.uniform(-.065,.07)
                poly=[(left,by+.09),(left+.24,by),(right-.38,by+.015),(right-.16,by-.08),(right,by+.12),
                      (right+.03,ty-.22),(right-.15,ty),(left+.47,ty-.08),(left+.11,ty+.04),(left-.04,ty-.13)]
                pts=[(a,b,-.42+j*.18+.052*sin(a*3.4+j)+.032*b) for a,b in poly]
                solid("Crushed hull plate",pts,[(a,b,c+.126) for a,b,c in pts],PATCH if j==2 else HULL,False)
            ztop=-.42+(layers-2)*.18+.13
            for j in range(3):
                yy=w*(j-1)*.29
                extent=l*(.44-.045*(j%2))
                with at(.04*(-1)**j,yy,ztop,-9+4*j):
                    p=[(-extent,-w*.10,0),(-.13*l,-w*.12,.04),(extent*.74,-w*.12,.09),
                       (extent,-w*.04,.10),(extent*.64,w*.10,.13),(-.16*l,w*.11,.08),(-extent,w*.07,.025)]
                    solid("Bent face offcut",p,[(a,b,c+.080) for a,b,c in p],PATCH if j==1 else HULL,False)
            for t in [-.28,.28]:
                xx=t*l;h=ztop+.205
                pts=[(xx,-w*.50,-.42),(xx,-w*.53,h-.13),(xx,-w*.43,h),(xx,w*.45,h),(xx,w*.53,h-.09),(xx,w*.49,-.43),(xx,-w*.50,-.42)]
                rings=[]
                for _,yy,zz in pts[:-1]:
                    oy=.037 if yy>0 else -.037
                    oz=.048 if zz>0 else -.041
                    rings.append([(xx-.056,yy,zz),(xx+.056,yy,zz),(xx+.056,yy+oy,zz+oz),(xx-.056,yy+oy,zz+oz)])
                n=len(rings)
                mesh("Pressed baling band",sum(rings,[]),[(j*4+k,j*4+(k+1)%4,((j+1)%n)*4+(k+1)%4,((j+1)%n)*4+k)
                                                          for j in range(n) for k in range(4)],IRON)
            if layers==3:
                slab("Sling lug backing",l*.28,.02,.24,.19,h-.04,h+.08,.033,.016,mat=IRON)
                eye("Sling attachment",l*.28,.035,h+.055,.14,PATCH)


FILLER={26:lamps,27:marker,28:transponder,29:banner,30:cargo,31:bales}
