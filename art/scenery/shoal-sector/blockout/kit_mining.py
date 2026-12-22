from kit_hardware import *


def headframe():
    p=pad("Winder control recess cut floor")
    retain(('Shaft ','Cut shaft','Rock-bolted','Leg shoe','Headframe','Battered','Tower lattice','Head sheave',
            'Sheave rim','Hoist ','Winding drum','Ore conveyor','Sloping ore','Chute lip','Loading ledge chord',
            'Loading ledge diagonal','Loading ledge cross','Cantilevered loading deck','Cage ','Lift cage',
            'Suspension tail','Winch ','Brake hydraulics'),True)
    with at(*p,14):
        branch_hab("Winding engine control room",-.37,.10,0,.0,3.33,1.45,1.18,'air')
        slab("Switchgear end cabinet",1.40,.05,.65,1.32,-.03,.80,.12,.048,mat=IRON)
    with at(-8.37,1.68,.98,90):
        slab("Winder motor bonnet",2.59,0,.94,1.61,-.55,.56,.21,.062)
        louvres(2.62,0,.555,.66,.65,4)
        access(1.70,-.76,.22,.36)
    # Two folded service covers leave a length of belt exposed between them.
    a=Vector((1.83,1.51,1.99));b=Vector((11.80,-5.43,.40));d=(b-a).normalized();side=Z.cross(d).normalized()
    for t,step in [(.17,.23),(.72,.15)]:
        c=a.lerp(b,t);q=a.lerp(b,t+step)
        for s in [-1,1]:
            beam("Conveyor hood bracket",c+side*s*.73-Z*.20,c+side*s*.73+Z*.41,.16,.19,HULL)
        bridge("Stepped conveyor access hood",c+Z*.48,q+Z*.48,1.72,.15)
    with at(14.02,-6.30,-.22,-3):
        for x in [-1.0,.83]:small_bin(x,.65,0,1.34,.54,.57)
        deck_marks(0,-.41,.012,4.95,2.05)
    pipe_run("Winder control feed",[(8.9,4.30,.48),(9.50,3.57,.30),(10.37,1.71,-.06),(12.06,-2.0,-.09),(13.50,-5.04,-.19)],.09,IRON)


def sorter():
    retain(('Main process stringer','Process cross frame','Shear brace','Replaceable hopper liner','Hopper rim',
            'Hopper post','Intake grizzly','Feeder','Floating screen cheek','Screen spring seat',
            'Screen deck bar','Screen longitudinal wire','Fines discharge','Coarse discharge'))
    with at(-.41,.29,-.54):
        hood=[(-2.79,-1.03),(-2.41,-1.25),(-.45,-1.25),(-.12,-.85),(-.22,1.06),(-2.59,1.07),(-2.79,.79)]
        plate("Vibrator head cover",hood,.74,1.33,.082)
        for x in [-2.43,-.45]:
            for y in [-.92,.97]:beam("Cover mount",(x,y,.26),(x,y,1.05),.15,.18,IRON)
        slab("Access leaf",-1.65,-.18,1.31,1.18,1.30,1.40,.18,.043,mat=PATCH)
        with at(.46,1.27,.12,90):
            pressure_bottle(0,0,.25,1.18,.26)
            slab("Exciter motor bed",0,0,1.32,.64,-.34,.10,.14,.054,mat=IRON)
        for s in [-1,1]:
            a=Vector((3.39,s*.68,.38));b=Vector((6.1,s*1.98,.60))
            short_truss("Cantilevered belt bearer",a-Z*.46,b-Z*.46,.48,.17,3)
            normal=Z.cross(b-a).normalized()
            for p in [a,b]:beam("Outrigger crosshead",p-normal*.34-Z*.46,p+normal*.34-Z*.46,.15,.17,HULL)
            beam("Belt bearer tie",a-Z*.46,a+Z*.20,.16,.17,HULL)
        pipe_run("Exciter motor feeder",[(-2.60,-.89,.38),(-2.72,-.96,-.31),(-1.07,-.97,-.35),(-1.04,1.31,-.35),(.39,1.31,.27)],.077)
        slab("Grizzly wear cap",-5.54,-1.22,2.65,.28,1.49,1.75,.10,.054,mat=PATCH)


def drill_vertical():
    p=pad('Rig working bench cut floor')
    retain(('Drill skid','Skid spreader','Rotary table','Bore casing','Feed mast chord','Raked mast stay',
            'Mast head tie','Drill steel','Core rack floor','Core rack curb','Labelled drill core'),True)
    from math import radians
    from mathutils import Matrix
    along=Matrix.Rotation(radians(17),3,'Z')@X
    for prefix in ("Feed mast chord","Raked mast stay","Mast head tie"):
        for obj in objects(prefix):
            inv=obj.matrix_world.inverted()
            for vert in obj.data.vertices:
                q=obj.matrix_world@vert.co;vert.co=inv@(q-along*max(0,q.z-p.z-.16)*.37)
    with at(*p,17):
        with at(.6,.1,0):
            from geometry import arc
            arc("Open chuck with drill steel",0,0,.51,.48,.22,.23,mat=PATCH,n=32)
            slab("Travelling head",-.86,0,.67,1.46,1.61,2.30,.16,.065)
            slab("Stepped head inspection plate",-.88,.30,.54,.68,2.28,2.42,.092,.035,mat=PATCH)
            pipe_run("Head to rotary table return",[(-.66,.62,1.75),(.18,.78,1.33),(.29,.76,.70),(.22,.44,.59)],.078,PATCH)
            beam("Rotary feed yoke",(-.76,0,1.89),(0,0,1.89),.18,.19,IRON)
            for s in [-1,1]:beam("Head guide",(-.29,s*.66,.25),(-1.53,s*.66,3.46),.16,.15,IRON)
        slab("Hydraulic power skid",-1.55,.38,1.67,1.20,.10,.28,.17,.05,mat=IRON)
        pressure_bottle(-1.48,.59,.56,1.42,.32)
        slab("Pump motor cover",-1.43,-.06,1.10,.53,.21,.78,.14,.055)
        louvres(-1.43,-.04,.785,.72,.34,3)
        pipe_run("Moving pressure loop",[(-.87,.56,.69),(-.53,.79,1.07),(-.25,.81,2.29),(-.21,.75,2.16)],.084,PATCH)


def drill_lateral():
    p=pad('Feed carriage recess cut floor')
    retain(('Rack feed bed','Carriage guide','Rack bed sleeper','Feed carriage','Drifter','Drifter clamp',
            'Auger shaft','Replaceable auger flight'),True)
    with at(*p,8):
        slab("Return power unit",-2.63,-.79,1.94,.88,.03,.69,.17,.060)
        louvres(-2.72,-.83,.68,1.12,.47,4)
        for s in [-1,1]:
            beam("Bit stop bracket",(2.94,s*.66,.29),(3.05,s*.38,.89),.13,.16,IRON)
        pipe_run("Hydraulic feed umbilical",[(-2.04,-.81,.58),(-1.69,-.95,.72),(-.87,-.97,1.11),(-.58,-.43,1.07)],.085,PATCH)
        with at(-.03,.11,.73):
            slab("Auger tail guard",0,0,1.15,.79,.16,.42,.13,.055)
            for y in [-.34,.34]:beam("Guard cheek",(-.40,y,-.24),(-.40,y,.22),.11,.12,HULL)
        small_bin(.99,.89,.0,1.22,.58,.43)


def drum_carrier():
    retain(('Automatic drawhead','Draft gear','Carrier side sill','End yoke','Drum pocket bearer'))
    zs=-.54
    for j,x in enumerate([-7.30,-4.70,-2.02,1.76,4.42,7.10]):
        with at(x,-.02,zs,90):
            if j!=2:
                r=.64 if j==4 else .82
                for dx in [-.64,.64]:
                    slab("Saddle crosshead",dx,0,.25,1.71,-.19,.32 if j==4 else .22,.082,.038,mat=IRON)
                pressure_bottle(0,0,.67 if j==4 else .76,2.24,r)
                if j in [1,5]:access(.10,0,1.57,.30)
            for sign in [-1,1]:
                for yy in [-.64,.64]:
                    beam("Hinged clamping jaw",(sign*1.28,yy,-.01),(sign*.91,yy,.39 if j!=2 else .25),.19,.22,HULL)
        if j==2:
            for s in [-1,1]:beam("Vacant drum bay diagonal",(x-.77,-1.29*s,-.72),(x+.77,1.29*s,-.72),.13,.15,IRON)
        if j in [0,3,5]:
            slab("Brake and clamp actuator",x+.71,-1.32,.62,.34,-.59,-.24,.078,.031,mat=PATCH)
    pipe_run("Flexible brake coupling",[(-1.44,-1.33,-.49),(-.39,-1.33,-.49),(-.18,-1.14,-.76),(.16,-1.14,-.76),(.39,-1.33,-.49),(1.88,-1.33,-.49)],.067)


MINES={8:headframe,9:sorter,10:drill_vertical,11:drill_lateral,12:drum_carrier}
