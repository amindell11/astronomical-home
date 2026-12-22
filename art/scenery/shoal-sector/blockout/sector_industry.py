import bpy
from sector_work import *


def remove_parts(prefixes):
    for o in list(bpy.context.scene.objects):
        if o.name.startswith(prefixes):bpy.data.objects.remove(o,do_unlink=True)


def headframe():
    remove_parts(('Salvaged pressure cabin','Clerestory pane','Roof repair plate','Pressure hatch','Hatch lid',
                  'Cabin collar','Freight case','Raised case band','Loading ledge handrail','Loading ledge stanchion','Loading ledge end post'))
    bpy.data.objects['Bored quarry wall'].name='Exposed Shoal basalt • shaft wall'
    site=cut_pad("Winder control recess",7.9,4.1,14,4.4,2.35,-.04)
    with site.space():
        placed('crew-container',-1.63,.11,-.04,0,1)
        service_bay(1.12,0,.12,.79,.65)
        panel("Switchgear mounting plinth",1.12,0,.045,.92,.72,.16,HULL)
        apron(-1.91,1.65,-.64,.08)
        footway((-1.92,-.64,.08),(-1.92,.11,.08))
    for x in [-2.8,.13]:
        beam("Cage guide",(x,1.68,-3.50),(x,1.68,1.38),.13,.14,HULL)
    panel("Lift cage deck",-1.33,1.68,-1.36,2.73,2.37,.14,IRON)
    for x in [-2.56,-.10]:
        for y in [.59,2.77]:beam("Cage corner angle",(x,y,-1.31),(x,y,.09),.085,.084,HULL)
        beam("Cage roof bearer",(x,.58,.09),(x,2.78,.09),.10,.13,IRON)
    beam("Cage suspension crosshead",(-2.65,1.68,.09),(.0,1.68,.09),.17,.19,PATCH)
    line("Suspension tail",[(-1.32,1.68,.18),(-1.32,1.68,3.8),(.11,1.70,7.02)],.036,IRON)
    with at(-8.37,1.68,.98,90):
        for x in [-1.84,1.75]:
            cylinder("Winch brake drum",(x-.09,0,0),(x+.09,0,0),1.19,IRON,24)
        panel("Winch gearbox",2.41,0,-.21,.87,1.52,1.31,HULL,.12)
        line("Brake hydraulics",[(2.5,-.76,.18),(2.04,-.92,.18),(1.78,-.99,.22)],.045,PATCH)
    with at(14.02,-6.30,-.22,-3):
        for x in [-.97,.86]:freight_case(x,.78,.294)
        for x in [-2.54,2.56]:
            worklight(x,-.85,.011)
        hatch(1.82,-1.06,.014)
    line("Loading ledge water and power",[(8.60,3.67,.29),(9.89,2.15,-.03),(11.36,-1.18,-.13),(13.64,-5.15,-.19)],.050,IRON)


def sorter():
    # The intake drops onto a two-deck screen. The split discharge keeps the fractions apart.
    for y in [-1.35,1.35]:girder("Main process stringer",(-6.98,y,-.35),(5.53,y,-.35),.23,.44)
    for x in [-6.71,-5.0,-3.32,-1.61,.20,2.07,3.94,5.31]:
        girder("Process cross frame",(x,-1.41,-.43),(x,1.41,-.43),.15,.31)
    for x in [-6.62,-3.2,.20,3.6]:
        beam("Shear brace",(x,-1.29,-.37),(x+1.58,1.29,-.36),.085,.11,HULL)
    l,w=2.62,2.50;x=-5.54
    rim=[(x-l/2,-w/2,1.59),(x+l/2,-w/2,1.59),(x+l/2,w/2,1.59),(x-l/2,w/2,1.59)]
    throat=[(x-.52,-.35,.23),(x+.52,-.35,.23),(x+.52,.35,.23),(x-.52,.35,.23)]
    for j in range(4):
        k=(j+1)%4;p=[throat[j],throat[k],rim[k],rim[j]]
        inward=Vector((x,0,0))-Vector(rim[j]);inward.z=0
        off=inward.normalized()*.13
        solid("Replaceable hopper liner",p,[Vector(v)+off for v in p],HULL if j!=1 else PATCH,False)
        beam("Hopper rim",rim[j],rim[k],.10,.14,IRON)
        beam("Hopper post",rim[j],(rim[j][0],rim[j][1],-.40),.103,.12,HULL)
    for k in range(6):
        xx=x-1.06+k*.41
        beam("Intake grizzly",(xx,-1.18,1.59),(xx,1.18,1.59),.075,.13,IRON)
    conveyor((-5.62,0,.06),(-2.63,0,.99),.88,"Feeder")
    for y in [-.98,.98]:
        p=[(-2.72,y,.10),(2.21,y,-.01),(2.36,y,.62),(-2.6,y,1.15)]
        solid("Floating screen cheek",p,[(a,b+.12,c) for a,b,c in p],PATCH if y>0 else HULL,False)
        for xx in [-2.24,1.87]:
            panel("Screen spring seat",xx,y,-.01,.38,.40,.31,IRON)
            for k in range(3):cylinder("Isolator stack",(xx,y,.09+k*.083),(xx,y,.14+k*.083),.18,HULL,16)
    for j in range(17):
        xx=-2.48+j*.275;z=.83-(xx+2.48)*.093
        beam("Screen deck bar",(xx,-.92,z),(xx,.97,z),.082,.085,HULL)
    for y in [-.64,-.36,0,.36,.64]:beam("Screen longitudinal wire",(-2.55,y,.87),(2.1,y,.435),.029,.037,IRON)
    conveyor((1.50,-.38,.0),(7.12,-2.87,.91),.86,"Fines discharge")
    conveyor((2.12,.42,.35),(7.43,2.09,.64),1.07,"Coarse discharge")
    with at(-.38,1.33,.04):
        pressure_shell("Screen exciter motor",0,0,.20,1.57,.25,IRON)
        panel("Exciter motor bed",0,0,-.12,1.44,.63,.25,HULL)
        for xx in [-.46,.46]:band("Motor clamp",xx,0,.20,.256)
    panel("Local controls",-3.36,-1.32,.07,.73,.52,.71,HULL)
    line("Tray motor feeder",[(-3.36,-1.10,.14),(-3.36,-.96,-.23),(-2.1,-.96,-.23),(-2.1,1.36,-.23),(-.90,1.36,.23)],.045,PATCH)


def drill_a():
    site=cut_pad("Rig working bench",-.30,-.24,17,5.55,3.57,.04)
    with site.space():
        for s in [-1,1]:
            girder("Drill skid",(-2.53,s*1.14,.12),(2.54,s*1.14,.12),.13,.23)
        for x in [-1.90,1.78]:
            girder("Skid spreader",(x,-1.36,.13),(x,1.36,.13),.14,.21)
        panel("Rotary table",.60,.1,.25,1.56,1.50,.39,IRON)
        arc("Bore casing flange",.6,.1,.43,.53,.30,.12,mat=PATCH,n=28)
        for y in [-.60,.81]:
            beam("Feed mast chord",(.51,y,.16),(.51,y,3.52),.13,.14,HULL)
            beam("Raked mast stay",(-1.78,y,.12),(.51,y,3.49),.11,.13,IRON)
        beam("Mast head tie",(.51,-.67,3.55),(.51,.87,3.55),.18,.16,HULL)
        panel("Travelling rotary head",.56,.1,2.09,.78,1.53,.60,HULL)
        cylinder("Drill steel",(.60,.1,.26),(.60,.1,2.12),.125,IRON,16)
        with at(-1.47,.39,.31):pump(1)
        line("Rotary head supply",[(-.32,.68,.89),(-.02,.81,.78),(.42,.82,2.75),(.79,.48,2.38)],.043,IRON)
        tray("Core rack",-.27,-.99,.23,2.36,.63)
        for j in range(3):
            cylinder("Labelled drill core",(-1.27,-1.19+j*.20,.35),(.76,-1.19+j*.20,.35),.083,PATCH,14)


def drill_b():
    site=cut_pad("Feed carriage recess",-.50,-.03,8,7.9,2.48,.13)
    with site.space():
        for y in [-.67,.67]:
            girder("Rack feed bed",(-3.81,y,.24),(3.79,y,.24),.15,.24)
            cylinder("Carriage guide",(-3.68,y,.45),(3.77,y,.45),.083,PATCH,16)
        for x in [-3.5,-1.61,.49,2.65]:beam("Rack bed sleeper",(x,-.87,.15),(x,.87,.15),.17,.12,IRON)
        panel("Feed carriage",-1.55,0,.53,2.36,1.49,.28,IRON)
        pressure_shell("Drifter",-1.77,0,.88,2.39,.33,HULL)
        for x in [-2.47,-1.09]:band("Drifter clamp",x,0,.88,.333,.079)
        cylinder("Auger shaft",(-.68,0,.88),(3.85,0,.88),.106,IRON,18)
        rings=[]
        for j in range(83):
            xx=-.43+j*.050;a=j*TAU/19
            rings.append([(xx+d,r*cos(a),.88+r*sin(a)) for d,r in [(-.047,.095),(-.047,.278),(.047,.278),(.047,.095)]])
        loft("Replaceable auger flight",rings,PATCH)
        with at(-2.74,-.90,.28):
            panel("Hydraulic reservoir",0,0,.30,1.47,.62,.62,HULL)
            hatch(-.36,0,.63)
        line("Feed return hose",[(-2.50,-.90,.81),(-2.14,-.77,.90),(-1.40,-.64,.81),(-1.04,-.31,.98)],.036,IRON)
        stock_bin(.86,.90,.14,1.23,.51,.37)


def drums():
    # Two unequal carriers couple at a drawhead; the empty pocket exposes its four clamps.
    for lo,hi in [(-8.52,-.31),(.32,8.56)]:
        for s in [-1,1]:
            girder("Carrier side sill",(lo,s*1.32,-.16),(hi,s*1.32,-.16),.18,.31)
            for x in [lo+.10,hi-.10]:
                beam("End yoke",(x,-1.36,-.18),(x,1.36,-.18),.20,.29,IRON)
    for x in [-8.82,0,8.83]:
        panel("Automatic drawhead",x,0,-.16,.74,.48,.35,HULL,.07)
        for y in [-.35,.35]:beam("Draft gear",(x-.33,y,-.16),(x+.33,0,-.16),.105,.125,IRON)
    for j,x in enumerate([-7.30,-4.70,-2.02,1.76,4.42,7.10]):
        for dx in [-.78,.78]:
            girder("Drum pocket bearer",(x+dx,-1.39,-.23),(x+dx,1.39,-.23),.14,.22)
        for s in [-1,1]:
            for dx in [-.73,.73]:
                beam("Locking jaw",(x+dx,s*1.27,-.12),(x+dx,s*.82,.44),.14,.20,PATCH)
        if j==4:
            for dx in [-.46,.46]:panel("Reducer saddle block",x+dx,0,-.03,.19,1.55,.30,IRON)
        if j==2:continue
        with at(x,0,.56,90):
            radius=.65 if j==4 else .82
            pressure_shell("Exchange ore drum",0,0,0,2.22,radius,PATCH if j==4 else HULL,28)
            for f in [-.70,.70]:band("Drum saddle band",f,0,0,radius+.004,.109)
            hatch(0,0,radius+.004)
    for xx in [-6.60,-2.71,3.65,6.36]:
        panel("Clamp actuator",xx,1.32,.03,.41,.24,.19,HULL)
        line("Actuator branch",[(xx,1.40,-.10),(xx+.18,1.43,-.05),(xx+.18,1.32,.06)],.025,PATCH)
    line("Carrier brake line",[(-8.55,1.40,-.11),(-.40,1.40,-.11),(-.17,1.28,-.32),(.14,1.22,-.32),(.39,1.40,-.11),(8.55,1.40,-.11)],.039,IRON)


def skiff():
    hull("Carrier backbone",[(-1.16,.36,.16),(-.95,.39,.18),(.87,.38,.18),(1.47,.26,.16)],-.095)
    nozzle(-1.05,0,-.095,.16,.47)
    for y in [-.36,.36]:
        beam("Bin slide rail",(-.87,y,.07),(.51,y,.07),.061,.058,IRON)
    for x in [-.50,.13]:
        stock_bin(x,0,.083,.59,.65,.34)
    with at(.94,0,.07):
        hull("Single-seat armoured cell",[(-.37,.22,.15),(-.23,.23,.23),(.19,.20,.23),(.40,.153,.13)],.07)
        for y in [-.073,.073]:sight_slit(.224,.288,.319,.243,y,.090)
        hatch(-.18,0,.308)
    for y in [-.26,.26]:
        cylinder("Attitude jet",(-1.17,y,-.06),(-.94,y,-.06),.068,HULL,12)
    with at(-.84,0,.124):service_bay(0,0,0,.34,.48)
    line("Bin-lock hydraulic supply",[(.64,-.31,.09),(.43,-.40,.12),(-.71,-.40,.12),(-.80,-.28,.15)],.016,PATCH)


MINING={8:headframe,9:sorter,10:drill_a,11:drill_b,12:drums,16:skiff}
