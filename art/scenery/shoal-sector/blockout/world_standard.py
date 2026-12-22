"""Three approved comparison subjects. Run directly in Blender 5.1 with -- build or -- render."""
from pathlib import Path
import sys,tempfile,json
ROOT=Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(ROOT))
import bpy
from world_shapes import *
from style_test import original_stone,finish
from worked_basalt import Site


def west():
    site=Site(-9.75,.20,78,510)
    hall=[(-5.38,2.50),(-4.44,1.63),(.65,1.63),(1.69,2.27),(4.28,2.27),(5.32,3.44),
          (5.19,5.26),(3.78,6.22),(-2.86,6.22),(-5.34,4.87)]
    landing=[(-4.95,-.88),(-3.55,-2.17),(.42,-2.17),(1.43,-1.47),(3.28,-1.47),
             (4.66,-.62),(4.66,2.88),(3.94,3.40),(-3.95,3.40),(-4.95,2.49)]
    site.cut("Residential wall socket",hall,2.42,15)
    site.cut("Lower landing socket",landing,.90,15)
    with site.space():
        plate("Communal pressure hall • upper armour",hall,1.89,4.88,.25,.22,.235)
        plate("Receiving deck • lower hull",landing,.45,2.33,.23,mat=IRON)
        # The three pressure galleries share the hall above them and the receiving deck below.
        for x in [-2.90,-.38,2.14]:
            with at(x,.68,2.19,90):
                slab("Gallery cradle",0,0,3.17,1.56,-.15,.26,.25,.12,mat=IRON)
                pressure_bottle(0,0,.75,3.00,.65)
        slab("Lower transfer head",-3.86,-1.62,1.92,1.82,2.12,3.69,.40,.17,mat=HULL)
        bridge("Inclined enclosed passenger trunk",(-3.88,-1.93,3.81),(.72,4.06,5.55),1.71,.80)
        strip("Main hall • recessed communal sight strip",1.98,2.91,4.66,2.28,.63)
        machinery("District air circulation plant",-3.53,4.23,4.61,.97,.58)
        vents(3.05,4.74,4.64,1.39,.73,3)


def wharf():
    site=Site(13.18,4.56,-13,884)
    deck=[(-4.85,-.98),(-3.75,-2.06),(.44,-2.06),(1.18,-3.70),(2.89,-3.70),
          (3.50,-2.83),(3.50,-.94),(4.76,-.08),(4.76,2.70),(3.72,3.48),(-4.04,3.48),(-4.85,2.48)]
    back=[(-4.15,2.62),(-3.10,1.88),(3.44,1.88),(4.21,2.72),(3.93,5.59),(2.94,6.03),(-3.50,5.68),(-4.15,4.79)]
    site.cut("Freight approach",deck,1.36,17)
    site.cut("Receiver foundations",back,2.79,17)
    with site.space():
        plate("Cargo wharf • stepped landing casting",deck,.59,2.96,.23,.27,.21)
        plate("Shore manifold • armoured plinth",back,2.31,3.68,.22,.16,.19,IRON)
        tank_bay(-.15,3.96,3.47,5.30,3.16,.47)
        machinery("Capstan gearbox",-2.90,.24,2.71,1.04,.71)
        bridge("Cargo handling boom",(-2.90,.24,3.51),(.78,-1.16,3.87),1.13,.46)
        slab("Hoist carriage",.70,-1.12,1.11,.78,3.71,4.18,.21,.13)
        for y in [-2.68,-2.02]:
            slab("Dock capture shoe",2.12,y,1.19,.34,2.68,3.09,.10,.075,mat=IRON)
        strip("Wharf dispatch window strip",-2.23,1.62,2.75,1.92,.60)


def outposts():
    # Each independent post has one pressure envelope and one working attachment.
    site=Site(1.36,9.93,-19,471)
    shell=[(-2.66,-.45),(-2.0,-1.12),(1.72,-1.12),(2.51,-.29),(2.22,.98),(-1.80,1.23),(-2.66,.65)]
    site.cut("North relay bench",shell,.55,14)
    with site.space():
        plate("North relay • receiver shelter",shell,.12,2.40,.19,.165,.15)
        wheel("Receiver rotor",-1.42,.02,2.23,.64,.53,[(0,.7),(.24,1),(.79,1),(1,.8)],HULL)
        strip("Relay control strip",.66,-.41,2.23,1.45,.56)
    site=Site(5.60,-10.18,158,915)
    shell=[(-2.64,-.86),(-2.23,-1.31),(1.40,-1.31),(2.72,-.30),(2.23,1.03),(-1.88,1.03)]
    site.cut("Southern water station",shell,-1.52,14)
    with site.space():
        plate("Water station • cut steel shoe",shell,-1.83,-.37,.20,.16,.14)
        for y in [-.47,.51]:
            pressure_bottle(-.12,y,-.02,3.04,.45)
        slab("Pump end cover",1.49,.02,1.03,1.54,-.61,.48,.27,.16)
    site=Site(-4.46,-10.63,146,912)
    shell=[(-2.25,-.72),(-1.86,-1.29),(.46,-1.29),(2.22,-.38),(2.22,1.12),(-1.26,1.12),(-2.25,.30)]
    site.cut("Survey refuge socket",shell,2.46,14)
    with site.space():
        plate("Survey refuge • reclaimed bow shell",shell,2.05,3.91,.21,.185,.14)
        strip("Refuge window strip",-.35,-.64,3.77,1.69,.59)


def lantern():
    west();wharf();outposts()
    bpy.context.scene['review_focus']=(-11.6,.95,3.7)


def bell(x,y,z,r,l):
    profile=[(0,.72),(-.24,.60),(-.59,.56),(-.94,.86),(-1,1),(-.83,1),(-.35,.72),(0,.82)]
    turned("Drive bell and rolled lip",Vector((x,y,z)),X,Y,Z,[(p*l,k*r) for p,k in profile],IRON,24)


def scrap():
    # A deep cargo pocket sits between the drive yoke and the collision bow.
    bed=[(-2.75,-1.02),(-1.85,-1.31),(1.49,-1.31),(2.25,-.82),(2.28,.96),(1.52,1.34),(-2.12,1.31),(-2.75,.89)]
    plate("Salvage load bed",bed,-.51,-.08,.13,mat=IRON)
    aft=[(-3.49,-.66),(-3.07,-1.22),(-2.40,-1.28),(-1.86,-.87),(-1.86,.72),(-2.40,1.30),(-3.15,1.12),(-3.49,.59)]
    plate("Drive yoke",aft,-.41,.62,.14,.145,.12)
    for y in [-.55,.55]:bell(-3.22,y,-.02,.36,.78)
    with at(-2.60,.03,.51,90):
        cylinder("Derrick brake drum",(-.63,0,.18),(.63,0,.18),.27,IRON,20)
        for u in [-.53,.53]:
            slab("Drum bearing stand",u,0,.22,.67,-.07,.32,.071,.05,mat=HULL)
            cylinder("Brake drum cheek",(u-.07,0,.18),(u+.07,0,.18),.34,PATCH,20)
    bow=[(1.59,-1.18),(2.25,-1.24),(3.75,-.87),(4.00,-.33),(3.83,.61),(3.19,1.06),(2.21,1.17),(1.59,.61)]
    plate("Clipped collision bow and control cell",bow,-.42,.59,.16,.16,.14)
    with at(2.96,-.035,.445,90):strip("Recessed crew sight strip",0,0,0,1.43,.57)
    slab("Starboard box girder",-.11,1.10,4.09,.40,-.44,.38,.16,.08,mat=HULL)
    slab("Port crash beam",-.11,-1.32,4.12,.25,-.36,.28,.10,.06,mat=HULL)
    for x in [-1.56,-.35,.85]:
        beam("Exposed side-frame diagonal",(x,-1.31,.17),(x+.52,-.67,.27),.17,.22,HULL)
    for x in [-1.2,.06,1.32]:
        for y in [-.90,.90]:
            knee("Bolted pocket knee",x,y,-.08,.31,.56,.44)
        beam("Freight cross bearer",(x,-1.08,-.16),(x,1.08,-.16),.23,.25,IRON)
    load=[(-1.74,-.77),(-1.48,-.94),(.50,-.83),(.88,-.46),(.81,.29),(.38,.52),(-1.51,.56),(-1.74,.30)]
    plate("Recovered hull section",load,-.10,.41,.13,mat=PATCH)
    slab("Remaining pressure skin",-.75,.0,1.47,.98,.36,.59,.20,.09,mat=HULL)
    # One oblique lifting arm crosses the payload; the other side of the well is open.
    machinery("Derrick slew bearing",.88,.98,.25,.46,.51)
    bridge("Stowed knuckle boom",(.88,.98,.99),(-.68,-.74,.99),.79,.36)
    slab("Magnetic grab",-.66,-.70,.78,.65,.58,.84,.17,.08,mat=IRON)


def sprocket(x,y,z,r,h):
    n=36
    profile=[(.79,0),(1,.16),(1,.79),(.90,1),(.71,1),(.65,.80),(.65,.14)]
    vs=[]
    for rr,zz in profile:vs.extend((x+r*rr*cos(TAU*i/n),y+r*rr*sin(TAU*i/n),z+h*zz) for i in range(n))
    fs=[(j*n+i,j*n+(i+1)%n,((j+1)%len(profile))*n+(i+1)%n,((j+1)%len(profile))*n+i) for j in range(len(profile)) for i in range(n)]
    mesh("Haul sprocket rim",vs,fs,HULL)
    for j in range(5):
        a=(j+.22)*TAU/5
        beam("Cast wheel web",(x+.21*r*cos(a),y+.21*r*sin(a),z+h*.45),(x+.76*r*cos(a),y+.76*r*sin(a),z+h*.45),r*.17,h*.47,IRON)
    wheel("Flanged drive bearing",x,y,z+h*.10,r*.33,h,[(0,.95),(.15,1),(.76,.96),(1,.74)],PATCH,28)


def ferry():
    bed=[(-11.9,7.7),(-10.38,6.32),(-11.47,6.05),(-10.72,5.22),(-11.49,4.59),(-10.04,4.32),
         (-11.62,1.09),(-8.36,1.37),(-7.03,.56),(-4.01,.95),(-1.92,2.39),(-1.78,5.36),
         (-3.28,7.10),(-6.28,7.48),(-8.75,7.14)]
    plate("Severed hauler deck and machine foundation",bed,-1.06,.35,.18)
    sprocket(-4.51,4.12,.10,2.54,.83)
    cowl=[(-10.86,6.33),(-9.86,2.14),(-8.54,1.60),(-6.24,1.70),(-5.57,2.21),
          (-6.76,3.18),(-7.27,4.31),(-6.81,5.26),(-5.68,6.15),(-6.52,6.81),(-9.78,6.99)]
    plate("Clipped reduction housing",cowl,.11,1.62,.23,.23,.19)
    with at(-8.80,4.44,1.42,90):strip("Winch inspection gallery",0,0,0,2.14,.61)
    for y in [2.22,5.86]:
        beam("Sheared deck girder",(-11.65,y,-.46),(-6.68,y+.23,-.42),.38,.58,IRON)
    path=list(map(Vector,[(-4.55,6.36,.54),(-1.73,6.75,.52),(1.37,6.48,.43),(4.32,5.68,.31),(7.13,4.12,.15),(9.24,2.03,.00),(10.03,-.70,-.13),(9.63,-3.48,-.27),(7.83,-5.64,-.13),(4.98,-6.75,.09),(1.96,-6.66,.24),(-.42,-5.64,.42)]))
    ends=[]
    for j,p in enumerate(path):
        u=(path[min(j+1,len(path)-1)]-path[max(0,j-1)]);n=Z.cross(u).normalized()
        ends.append((p-n*.88,p+n*.88))
    for j,(a,b) in enumerate(ends):
        cylinder("Roller cross pin",a,b,.262,HULL,16)
        if j==0:continue
        for s,p in enumerate((a,b)):
            q=ends[j-1][s];d=p-q;l=d.xy.length
            with at(q.x,q.y,q.z,atan2(d.y,d.x)*180/pi):
                poly=[(-.25,-.23),(.10,-.39),(l-.14,-.39),(l+.29,-.17),(l+.24,.25),(l-.04,.36),(.03,.36),(-.26,.18)]
                base=-.17 if j%2 else -.33
                plate("Forged haul link",poly,base,base+.41,.085,mat=HULL if j%2 else IRON)
                if j%2:
                    wheel("Link hinge boss",l,0,base+.30,.31,.21,[(0,1),(.66,1),(1,.78)],PATCH,16)
    # The supported approach ends at the break; the returning chain hangs free beyond it.
    for side in [-1,1]:
        rail=[]
        for i in range(4):
            p=path[i]
            tangent=path[min(i+1,3)]-path[max(0,i-1)]
            normal=Z.cross(tangent).normalized()
            rail.append(p+normal*(1.16*side))
        for p,q in zip(rail,rail[1:]):
            beam("Transfer guide box",p-Z*.30,q-Z*.30,.36,.64,IRON)
        for i in range(3):
            p,q=rail[i:i+2]
            beam("Chain guide wear ledge",p+Z*.035,q+Z*.035,.47,.16,HULL)
    for i in [0,1,2,3]:
        p,q=ends[i]
        n=(q-p).normalized()
        beam("Hanger crosshead",p-n*.41-Z*.50,q+n*.41-Z*.50,.33,.34,IRON)
    with at(-.047,6.72,.68,-5):
        slab("Chain guide bridge",0,0,2.77,2.90,.44,.99,.42,.15,mat=HULL)
        for s in [-1,1]:
            slab("Guide bridge side bearing",0,s*1.20,1.83,.36,-.27,.57,.12,.08,mat=IRON)
        for x in [-.84,.84]:
            beam("Bridge hold-down",(x,-1.29,1.00),(x,1.29,1.00),.22,.21,PATCH)
    for a in [12,49,83,109]:
        with at(-4.51,4.12,.47,a):
            slab("Sprocket drive dog",2.42,0,.50,.43,0,.52,.11,.08,mat=HULL)
    sprocket(-1.43,-4.85,.01,1.36,.53)
    beam("Idler pivot seat",(-1.68,-4.69,.12),(-.29,-5.71,.26),.48,.37,IRON)
    with at(9.93,-.76,.03,77):
        pallet=[(-1.70,-1.57),(-1.28,-1.98),(.91,-1.98),(1.72,-1.28),(1.72,1.45),
                (1.19,1.77),(-1.24,1.77),(-1.70,1.26)]
        plate("Ferry transfer pallet",pallet,-.23,.49,.16,.18,.17)
        slab("Recovered power cassette",-.07,-.12,2.52,2.05,.26,1.33,.39,.19,.21,.19,PATCH)
        for x in [-.78,.66]:
            beam("Cassette clamp",(x,-1.17,.48),(x,-.87,1.20),.25,.19,IRON)
            beam("Cassette clamp",(x,.95,1.18),(x,1.23,.46),.25,.19,IRON)


SUBJECTS={1:lantern,13:scrap,18:ferry}


def build():
    rows=json.loads((ROOT/'manifest.json').read_text())
    import geometry as g
    with tempfile.TemporaryDirectory(dir=ROOT,prefix='.world-src-') as tmp:
        for r in rows:
            i=r['id']
            if i not in SUBJECTS:continue
            keep=set()
            if i==1:keep=original_stone(r,Path(tmp))
            else:g.reset(i)
            SUBJECTS[i]()
            r.update(finish(r['name'],ROOT/r['file'],60000 if i!=13 else 25000,i!=1,keep))
            print('WORLD',i,r['dimensions'],r['triangles'],flush=True)
    (ROOT/'manifest.json').write_text(json.dumps(rows,indent=2)+'\n')


if __name__=='__main__':
    mode=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'all'
    if mode in ['build','all']:build()
    if mode in ['render','all']:
        from world_compare import render
        render()
