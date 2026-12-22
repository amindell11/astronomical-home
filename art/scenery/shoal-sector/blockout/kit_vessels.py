from kit_hardware import *
from working_ships import hull
from worked_basalt import angular_stone
from random import Random


def houseboat():
    retain(('Continuous service spine','Longitudinal mounting rail','Engineering compartment','Drive bell and throat',
            'Donor drive reaction flange','Attitude jet casing','Heat rejection cassette','Graphite radiator face',
            'Radiator return manifold','Cooler mounting crosshead','Spine cross frame','Fore communications room'))
    for side in [-1,1]:
        with at(-2.34,side*.38,.175):
            for j in range(3):
                slab("Radiator blade cover",-.30+j*.30,0,.27,.53,-.012,.057,.033,.013,mat=IRON)
    with at(-.55,.03,-.40):
        housing("Family accommodation deck",2.99,1.19,1.03,(.10,1.68))
        slab("Upper berth extension",-.53,.46,1.47,.52,.77,1.09,.14,.048)
        louvres(.88,.23,1.027,.53,.34,3)
    deck_walk("Family entry landing",[(-1.88,-.72,-.25),(-.75,-.72,-.25)],.32)
    for xx in [-1.64,-.90]:
        beam("Landing bracket",(xx,-.40,-.38),(xx,-.81,-.315),.10,.105,IRON)
    with at(-.46,.84,-.36,180):
        housing("Acquired courier bunk",2.03,.65,.76,(.14,.93),False)
    beam("Pressurised family passage",(-.73,.39,.02),(-.73,.66,.02),.38,.39,HULL)
    with at(1.53,0,-.30):
        slab("Stores and galley envelope",0,0,1.67,1.11,-.03,.65,.20,.064,mat=HULL)
        plate("Galley lid step",[(-.72,-.38),(.06,-.38),(.23,-.12),(.17,.35),(-.65,.38)],.63,.70,.025,mat=PATCH)
        access(.53,.17,.66,.26)
        small_bin(-.15,-.66,.07,.69,.36,.42)
        for dx in [-.32,.32]:beam("Outboard stores runner",(dx,-.88,.05),(dx,-.32,.05),.09,.12,IRON)
    with at(2.88,.04,.015,90):
        slab("Bridge plinth",0,0,1.14,.89,-.06,.20,.14,.04)
        housing("Family freighter command cell",1.31,.92,.57,(0,.70),False)
    with at(-.50,-.58,-.05):
        slab("Galley planter saddle",0,0,.93,.37,-.08,.29,.075,.039,mat=IRON)
        for x in [-.21,.23]:slab("Glazed growing tray",x,0,.39,.32,.26,.34,.049,.025,.048,.038,PATCH)
    pipe_run("Galley water and return line",[(1.32,-.49,.00),(.90,-.60,.07),(.64,-.61,.21),(-.05,-.60,.21),(-.12,-.61,.25)],.061,PATCH)
    for x in [-1.79,.77]:beam("Pressure section crossbearer",(x,-.60,-.26),(x,.97,-.26),.16,.19,IRON)
    with at(-2.42,-.64,-.05):
        pressure_bottle(0,0,0,.91,.14)
        beam("Supplemental gas rack",(-.37,0,-.10),(.37,.28,-.10),.13,.13,IRON)


def tug():
    retain(('Ballasted machinery hull','Drive bell and throat','Replacement lattice push chord','Open push arm knee',
            'Open push arm crossweb','Push girder','Diagonal push brace','Fender crosshead','Replaceable compression pad',
            'Tow winch bed','Split towing drum','Rope drum cheek','Wound tow cable','Drum bearing stand',
            'Axial guide roller','Tow line','Fender spring housing','Forward fairlead sheave','Fairlead bearing block','Fairlead foundation'))
    with at(-.78,-.16,.03,90):
        slab("Half-deck cab seat",0,0,1.21,.94,-.07,.19,.14,.042,mat=IRON)
        housing("Tug operator's eyeline to crosshead",1.24,.93,.64,(-.01,.64),False)
    slab("Tow brake hood",.25,.53,.88,.44,.11,.53,.11,.037)
    louvres(.23,.53,.53,.64,.33,3)
    slab("Aft motor cowling",-1.32,.28,.72,.65,-.06,.19,.128,.046)
    louvres(-1.34,.29,.19,.54,.37,3)
    for o in objects("Split towing drum")+objects("Rope drum cheek"):
        for p in o.data.polygons:
            if len(p.vertices)>4:p.use_smooth=False
        for e in o.data.edges:e.use_edge_sharp=True
    pipe_run("Tow brake feed",[(-.84,.55,.10),(-.43,.62,.18),(-.15,.61,.25),(.03,.54,.40)],.066)
    for x,y in [(1.86,.71),(1.86,-.71)]:slab("Compression pad clamp",x,y,.34,.64,-.22,-.005,.07,.035,mat=IRON)


def skiff():
    retain(('Carrier backbone','Drive bell and throat','Bin slide rail','Attitude jet casing'))
    with at(0,.008,-.03):
        slab("Skip cradle",-.30,0,1.51,.84,-.10,.14,.11,.035,mat=IRON)
        bottom=rectangle(-.30,0,1.20,.57,.10);rim=rectangle(-.30,0,1.50,.83,.13)
        pts=[(x,y,.11) for x,y in bottom]+[(x,y,.54) for x,y in rim]+[(x,y,.54) for x,y in inset(rim,.075)]+[(x,y,.21) for x,y in inset(bottom,.068)]
        n=len(rim);fs=[tuple(reversed(range(n))),tuple(range(3*n,4*n))]
        fs.extend((j*n+k,j*n+(k+1)%n,(j+1)*n+(k+1)%n,(j+1)*n+k) for j in range(3) for k in range(n))
        mesh("Demountable ore skip",pts,fs,HULL)
        rng=Random(1607)
        for x,y,z,l,w,h in [(-.62,-.06,.36,.58,.40,.34),(-.15,.10,.40,.68,.38,.40),(.11,-.13,.34,.42,.31,.29)]:
            angular_stone("Loaded ore",x,y,z,l,w,h,7,rng)
        slab("Cab mounting socket",.99,0,.72,.80,-.03,.18,.095,.031,mat=IRON)
        with at(.97,0,.07):
            housing("Offset single driver wedge",.96,.71,.39,(-.05,.35),False,form="driver")
            slab("Driver harness access",-.26,.10,.24,.21,.35,.398,.048,.017,mat=PATCH)
        beam("Skip latch",(.42,-.38,.18),(.42,.38,.18),.14,.17,IRON)
        slab("Drive inspection cowling",-1.09,0,.35,.64,-.05,.26,.077,.037,mat=PATCH)


SHIPS={14:houseboat,15:tug,16:skiff}
