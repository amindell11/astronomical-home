from kit_hardware import *


def meeting():
    retain(('Double-skinned hold side','Hatch coaming','Single cargo hold sole','Machinery raft',
            'Drive bell and throat','Bulkhead upright','Hold end bulkhead','Transverse frame flange'))
    base=bounds(objects("Single cargo hold sole")[0])[1].z
    with at(0,0,base):
        for j in range(5):
            slab("Recovered hold floor",-10.45+j*5.23,0,5.21,7.55,-.068,.11,.14,.035,mat=PATCH if j==3 else HULL)
        stage=[(-12.85,-2.41),(-8.85,-2.41),(-7.75,-1.70),(-7.75,1.64),(-8.45,2.34),(-12.85,2.34)]
        plate("Platform cut from hatch covers",stage,.09,.52,.068)
        for j in range(3):slab("Stage step",-7.67+j*.16,0,.19,1.66,.09,.43-j*.103,.036,.018)
        for y in [-1.92,1.92]:
            beam("Stage light post",(-12.11,y,.45),(-12.11,y,1.83),.105,.12,IRON)
            beam("Stage lamp bracket",(-12.11,y,1.76),(-11.58,y,1.76),.11,.12,HULL)
            work_lamp(-11.6,y,1.76)
        beam("Stage lighting bridge",(-12.11,-2.12,1.80),(-12.11,2.12,1.80),.14,.18,HULL)
        for y in [-1.16,0,1.16]:
            slab("Downlight reflector",-12.0,y,.36,.27,1.59,1.81,.055,.028,mat=IRON)
        slab("Recessed games floor insert",3.36,.0,7.39,4.53,.096,.168,.29,.037,.14,.037,HULL)
        for j in range(6):
            for y in [-1.14,1.14]:
                x=-6.67+j*.63
                slab("Communal bench",x,y, .175,1.75,.245,.319,.039,.017,mat=PATCH)
                for off in [-.60,.60]:beam("Bench bearer",(x,y+off,.09),(x,y+off,.276),.076,.09,IRON)
        deck_marks(3.36,-.02,.137,6.78,3.99)
        branch_hab("Shipboard galley",-2.3,2.88,0,.11,5.05,1.18,1.05,'air')
        branch_hab("Crew stores",7.34,2.82,0,.11,3.88,1.32,1.20,'locker')
        for xx in [8.11,9.64,11.18]:small_bin(xx,-2.38,.11,1.32,.63,.64)
    fore=[(13.08,-3.94),(15.44,-3.94),(17.18,-2.18),(17.17,2.24),(15.52,3.88),(13.08,3.88)]
    plate("Housing over forepeak",fore,-.98,.61,.092)
    slab("Fore lock foundation",15.06,.03,1.77,3.99,.58,.74,.10,.038,mat=IRON)
    with at(15.06,.03,.61,90):housing("End pressure lock",4.16,1.70,1.13,(.21,1.71),form="can")
    for s in [-1,1]:
        for x,l in [(-10.4,3.8),(-4.71,4.11),(2.53,5.06),(9.49,3.10)]:
            slab("Clipped hold shoulder",x,s*4.51,l,1.00,.65,1.22,.24,.071)
        short_truss("Stripped hatch bay",(-8.14,s*4.51,.93),(-6.93,s*4.51,.93),.66,.16,2)
        with at(-14.31,s*2.02,.09):
            slab("Drive room weather cover",0,0,2.01,1.92,-.20,.17,.28,.066)
            louvres(.14,0,.175,.98,.76,4)


def prospect():
    p=pad('Assay bench cut floor')
    retain(rock=True)
    with at(*p,7):
        branch_hab("Prospector's pressure cabin",-1.24,.25,0,.008,3.64,1.18,1.17,'seam')
        slab("Assay rack crosshead",1.74,.18,2.16,1.46,-.06,.33,.15,.062,mat=IRON)
        for j in range(4):
            yy=-.27+j*.30
            cylinder("Sealed sample core",(1.03,yy,.46),(2.52-j*.07,yy,.46),.123,PATCH if j==2 else HULL,16)
        access(2.55,.74,.332,.28)
        pipe_run("Sample wash supply",[(.31,.47,.64),(.66,.54,.36),(.88,.79,.34),(1.72,.79,.34)],.075)
        small_bin(-2.31,-.94,.01,.73,.40,.34)


def relay():
    a=pad('Radio equipment cut cut floor');b=pad('Water receiver cut cut floor')
    retain(rock=True)
    with at(*a,54):
        branch_hab("Radio watch and switchgear",-1.09,-.24,0,.01,2.39,1.32,1.11,'air')
        slab("Relay pedestal",1.01,.15,1.48,1.19,-.07,.49,.22,.073,mat=IRON)
        for y in [-.30,.53]:beam("Horn mount",(1.05,y,.42),(1.17,.13,1.66),.13,.15,HULL)
        axis=Vector((.46,-.56,.68)).normalized();start=Vector((1.13,.15,1.37))
        u=axis.cross(Z).normalized();v=axis.cross(u)
        sharp_stations(turned("Directional comms horn",start,axis,u,v,[(0,.13),(.27,.16),(.68,.48),(.76,.49),(.76,.39),(.38,.13)],HULL,16),16)
        pipe_run("Radio feeder",[(1.13,.15,1.43),(1.18,.48,.57),(.88,.54,.35),(-.16,.48,.40)],.066,IRON)
    with at(*b,-30):
        slab("Pump skid",0,0,3.27,1.46,-.04,.20,.13,.048,mat=IRON)
        pressure_bottle(-.62,.04,.54,1.63,.34)
        machinery("Booster pump",.89,.05,.17,.42,.51)
        pipe_run("Suction branch",[(.14,.04,.54),(.36,.04,.54),(.57,.05,.44)],.086,PATCH)
    pipe_run("Rock-to-rock service main",[a+Vector((.54,.53,.40)),a+Vector((1.47,1.55,.21)),b+Vector((-1.19,-.34,.29)),b+Vector((-.56,0,.39))],.092)


def family():
    floors=sorted(objects('Family berth cut cut floor'),key=lambda o:o.location.x)
    left,right=[pad('Family berth cut cut floor',objects('Family berth cut cut floor').index(o)) for o in floors]
    retain(('Enclosed transfer passage','Expansion joint','Sealed corridor vestibule'),True)
    with at(*left):
        branch_hab("Family sleeping wing",0,.09,0,.01,3.35,1.30,1.15,'locker')
        pressure_bottle(-.70,1.00,.39,1.40,.28)
        beam("Tank seat",(-1.34,.99,.11),(-.06,.99,.11),.42,.31,IRON)
    with at(*right):
        branch_hab("Family kitchen and dayroom",.12,.06,0,.01,2.99,1.65,1.31,'seam')
        small_bin(.71,-.98,.01,.75,.35,.33)
    for end in [left+Vector((1.52,.06,.43)),right+Vector((-1.33,.05,.43))]:
        slab("Passage adapter",end.x,end.y,.51,.79,end.z-.39,end.z+.41,.095,.052)


def growers():
    low=pad('Lower growing cut cut floor');high=pad('Nursery racks cut floor')
    retain(rock=True)
    with at(*low,4):
        for j,(x,y,l) in enumerate([(-.14,-.64,7.62),(.30,.86,6.30)]):
            with at(x,y,0,180 if j==0 else 0):
                slab("Hydroponic pressure trough",0,0,l,1.22,-.07,.30,.16,.057,mat=IRON)
                with at(0,0,.17):housing("Glazed growing tunnel",l-.15,1.23,.98,(0,l-.92),grow_glass=True)
                for xx in [-l*.32,0,l*.32]:
                    beam("Tunnel coupling rib",(xx,-.57,.62),(xx,-.40,1.07),.095,.09,HULL)
                pipe_run("Nutrient pipe",[(-l*.41,.58,.37),(-l*.34,.66,.47),(l*.34,.66,.47),(l*.43,.56,.36)],.069,PATCH)
        deck_walk("Service aisle",[(-4.09,.07,.294),(3.78,.07,.294)],.37)
    with at(*high,4):
        for y in [-.45,.48]:
            for j in range(3):
                xx=-2.53+j*1.70
                slab("Racked planting tray",xx,y,1.62,.70,.08,.32,.098,.036,.068,.10,HULL)
                for s in [-.48,.48]:beam("Tray saddle",(xx+s,y-.29,-.01),(xx+s,y+.29,.12),.12,.16,IRON)
                for s in [-.14,.15]:beam("Crop channel",(xx-.61,y+s,.244),(xx+.61,y+s,.244),.115,.09,PATCH)
                slab("Sealed grow lamp",xx,y,.62,.17,.70,.83,.045,.018,mat=LIGHT)
            beam("Shared lamp bar",(-3.21,y,.83),(1.53,y,.83),.094,.089,IRON)
            for xx in [-3.12,.98]:beam("Lamp hanger",(xx,y+.23,.22),(xx,y,.83),.074,.080,HULL)
        pressure_bottle(2.72,.05,.46,1.74,.35)
        slab("Water skid",2.60,.05,2.05,1.13,-.05,.18,.12,.04,mat=IRON)
        machinery("Feed pump",1.85,-.44,.12,.24,.30)
    pipe_run("Irrigation header",[high+Vector((2.08,-.43,.40)),high+Vector((2.02,-1.09,.23)),low+Vector((2.40,1.33,.55)),low+Vector((2.81,.95,.49))],.076,IRON)


def play_yard():
    retain(('Freight collar','Cargo sling mesh','Perimeter net lacing','Sling perimeter binding','Play tether','Game mark','Cargo lifting tab','Sling lifting eye'))
    ring=objects('Freight collar')[0];x,y,z=ring.location
    from geometry import arc
    with at(x,y,z):
        for start,end in [(-30,35),(37,91),(115,173),(177,230),(232,283),(285,326)]:
            arc("Replaceable collar shoe",0,0,.17,3.94,3.61,.18,start,end,HULL if start!=177 else PATCH,12)
        with at(0,3.66,.015):
            slab("Loadmaster perch",0,0,2.33,.91,-.05,.26,.15,.042,mat=IRON)
            with at(0,0,.21):housing("Enclosed net watch",2.17,.86,.74,(.24,.78),False,form="lookout")
        for side in (-1,1):
            goal=side*2.30
            for y in (-.77,.77):
                beam("Reused goal upright",(goal,y,-.29),(goal,y,.52),.076,.071,PATCH)
                beam("Scrap backstay",(goal,y,.47),(goal+side*.48,y,-.17),.061,.064,IRON)
            beam("Pallet-channel crossbar",(goal,-.81,.50),(goal,.81,.50),.085,.075,PATCH)
            beam("Reused goal back rail",(goal+side*.48,-.77,-.18),(goal+side*.48,.77,-.18),.071,.074,HULL)
        beam("Tally rail from a sling pin",(-.65,-3.28,.14),(.61,-3.28,.14),.07,.08,HULL)
        for x in [-.61,.57]:
            beam("Tally rail clip",(x,-3.47,-.01),(x,-3.28,.14),.08,.085,IRON)
        for x in [-.38,-.22,.20]:
            cylinder("Sliding scrap score collar",(x-.047,-3.28,.14),(x+.047,-3.28,.14),.10,PATCH,12)
        for az in [0,180]:
            with at(angle=az):
                slab("Sling jack bed",3.53,0,.57,.77,.16,.39,.095,.036)
                cylinder("Sling take-up spindle",(3.53,-.32,.46),(3.53,.32,.46),.134,IRON,16)
                pipe_run("Retained sling end",[(3.53,.18,.46),(3.34,.26,.28),(3.28,.26,-.07)],.062,PATCH)


HOMES={2:meeting,3:prospect,4:relay,5:family,6:growers,7:play_yard}
