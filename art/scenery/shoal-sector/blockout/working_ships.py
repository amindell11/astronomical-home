from working_modules import *


def hull(name,sections,z,mat=HULL):
    def ring(x,half,depth):
        return [(x,half*y,z+depth*h) for y,h in [(-.82,-1),(.82,-1),(1,-.58),(1,.60),(.78,1),(-.78,1),(-1,.60),(-1,-.58)]]
    return loft(name,[ring(*s) for s in sections],mat)


def nozzle(x,y,z,r,l):
    shape=[(0,r*.72),(-l*.23,r*.57),(-l*.59,r*.55),(-l*.97,r*.87),
           (-l,r*.985),(-l*.95,r),(-l*.39,r*.70),(-l*.15,r*.76),(0,r*.82)]
    obj=turned("Drive bell and throat",Vector((x,y,z)),X,Y,Z,shape,IRON,24)
    for a in [0,pi/2,pi,pi*1.5]:
        beam("Nozzle stiffener",(x-l*.19,y+cos(a)*r*.72,z+sin(a)*r*.72),
             (x-l*.86,y+cos(a)*r*.94,z+sin(a)*r*.94),.030,.045,HULL)
    return obj


def freight_case(x,y,z):
    panel("Salvaged cargo container",x,y,z,1.34,.54,.57,HULL,.012,.006)
    for s in [-1,1]:
        for j in range(7):
            xx=x-.57+j*.19
            beam("Container corrugation",(xx,y+s*.27,z-.22),(xx,y+s*.27,z+.22),.020,.024,IRON)
        for xx in [x-.65,x+.65]:
            panel("Corner casting",xx,y+s*.25,z+.275,.082,.064,.058,PATCH,.009,.002)
    for dx in [-.43,.43]:
        line("Ratchet lashing",[(x+dx,y-.34,z-.31),(x+dx,y-.27,z+.28),(x+dx,y+.26,z+.29),(x+dx,y+.34,z-.31)],.014,IRON)


def side_plates(x0,y,z,length,count):
    for j in range(count):
        x=x0+(j+.5)*length/count
        panel("Replaceable side armour",x,y,z,length/count-.028,.115,.34,HULL if j!=1 else PATCH,.018,.006)


def sight_slit(x0,z0,x1,z1,y,w):
    rim=[(x0,y-w/2,z0),(x1,y-w/2,z1),(x1,y+w/2,z1),(x0,y+w/2,z0)]
    solid("Armoured viewport gasket",[(x,y,z-.008) for x,y,z in rim],rim,DARK,False)
    a,b=x0+(x1-x0)*.18,x1-(x1-x0)*.18
    za,zb=z0+(z1-z0)*.18+.003,z1-(z1-z0)*.18+.003
    mesh("Recessed sight glass",[(a,y-w*.34,za),(b,y-w*.34,zb),(b,y+w*.34,zb),(a,y+w*.34,za)],[(0,1,2,3)],PATCH)


def worklight(x,y,z):
    panel("Work light body",x,y,z,.074,.043,.037,IRON,.005,.001)
    panel("Work light lens",x,y,z+.02,.045,.024,.008,LIGHT,.002,.001)


def scrap_hauler():
    # Open well between two box girders. Both crane feet run on the well coamings.
    for s in [-1,1]:
        with at(0,s*.89,0):
            stations=[(-3.04,.17,.26),(-2.75,.20,.28),(2.96,.20,.28),(3.54,.15,.22)]
            if s<0:
                hull("Aft section of repaired cargo girder",stations[:2]+[(-1.64,.20,.28)],-.04)
                hull("Forward section of repaired cargo girder",[(-.37,.20,.28)]+stations[2:],-.04)
                for y in [-.145,.145]:
                    for z in [-.25,.18]:
                        beam("Splice chord",(-1.77,y,z),(-.24,y,z),.055,.077,IRON)
                for j in range(4):
                    xx=-1.65+j*.42
                    beam("Exposed cargo frame",(xx,-.15,-.25),(xx,.15,.18),.056,.064,HULL)
                    beam("Exposed cargo frame",(xx,.15,-.25),(xx,-.15,.18),.056,.064,HULL)
                for z in [-.14,.0]:
                    line("Exposed runway power and coolant",[(-1.68,-.04,z),(-1.46,-.08,z+.04),(-.53,-.08,z+.04),(-.33,-.03,z)],.033,PATCH)
            else:hull("Cargo well box girder",stations,-.04)
            beam("Crane runway",(-2.33,0,.24),(2.90,0,.24),.066,.08,PATCH)
            if s>0:side_plates(-2.48,s*.19,-.07,4.77,5)
            else:
                side_plates(-2.48,-.19,-.07,.85,2)
                side_plates(-.39,-.19,-.07,2.69,3)
            for x,l in [(-2.21,.63),(.06,.78),(1.83,.90)]:
                fishplate("Runway flange doubler",x,s*.12,.214,l,.17,.048,PATCH)
                fishplate("Doubler lap",x+l*.32,s*.12,.257,l*.27,.14,.032,HULL)
    for j in range(8):
        x=-2.57+j*.79
        beam("Cargo floor transverse",(x,-.91,-.23),(x,.91,-.23),.105,.14,IRON)
    for s in [-1,1]:beam("Cargo skidway",(-2.57,s*.42,-.12),(3.04,s*.42,-.12),.085,.09,HULL)
    hull("Aft machinery room",[(-3.22,.80,.30),(-3.03,.995,.38),(-2.58,1,.38),(-2.23,.84,.32)],.04)
    for s in [-1,1]:
        nozzle(-3.20,s*.55,.01,.25 if s<0 else .31,.80 if s<0 else .64)
        if s>0:
            cylinder("Replacement drive adapter",(-3.40,.55,.01),(-3.14,.55,.01),.31,HULL,20)
            for dx in [-3.32,-3.21]:band("Adapter reinforcement",dx,.55,.01,.313,.05,PATCH)
        if s>0:
            service_bay(-2.83,s*.51,.422,.80,.62)
            fishplate("Cut-down donor cowling",-2.81,.22,.456,.81,.27,.055,PATCH)
        else:
            panel("Engine access hood",-2.83,s*.51,.416,.66,.68,.095,HULL)
            vent(-2.83,s*.51,.478,.46,.40,6)
        line("Engine coolant return",[(-3.06,s*.70,.33),(-2.89,s*.84,.34),(-2.48,s*.84,.34),(-2.29,s*.72,.30)],.024,PATCH)
    freight_case(-1.45,-.25,.205)
    for j in range(3):
        y=-.37+j*.30
        beam("Recovered I-beam web",(-.63,y,-.04),(2.34-j*.22,y,.12),.035,.25,HULL)
        for dz in [-.11,.11]:
            beam("Recovered I-beam flange",(-.64,y,-.04+dz),(2.34-j*.22,y,.12+dz),.19,.032,PATCH if j==1 else HULL)
    for x in [.06,1.64]:
        panel("Dunnage bearer",x,0,-.105,.14,1.38,.108,IRON)
        for y in [-.37,-.07,.23]:
            panel("Beam packing block",x,y,-.045+(x+.64)*.052,.18,.21,.10,HULL)
    for x in [.06,1.64]:
        line("Hold-down chain",[(x,-.73,-.11),(x,-.4,.25),(x,.37,.26),(x,.74,-.10)],.022,IRON)
    x=.80
    for s in [-1,1]:
        panel("Crane wheel truck",x,s*.89,.31,.58,.17,.13,IRON)
        for dx in [-.20,.20]:
            cylinder("Runway wheel",(x+dx,s*.89-.07,.30),(x+dx,s*.89+.07,.30),.086,PATCH,12)
            beam("Portal leg",(x+dx,s*.89,.37),(x+dx*.24,s*.78,.99),.060,.067,HULL)
    beam("Crane bridge",(.8,-1,.99),(.8,1,.99),.16,.16,HULL)
    panel("Hoist trolley",.80,-.09,1.06,.36,.43,.12,IRON)
    cylinder("Winding drum",(.80,-.23,1.15),(.80,.05,1.15),.092,HULL,16)
    for dx in [-.055,.055]:
        line("Hoist fall",[(x+dx,-.10,1.11),(x+dx,-.10,.40)],.006)
    beam("Magnetic lifter shoe",(.50,-.10,.36),(1.10,-.10,.36),.20,.071,IRON)
    hull("Fore collision bulkhead",[(2.79,.96,.25),(3.10,1.02,.34),(3.80,.96,.33),(4.0,.70,.22)],-.005)
    with at(3.37,.26,.31):
        hull("Cargo master's armoured cab",[(-.48,.31,.22),(-.24,.34,.29),(.34,.32,.27),(.49,.24,.19)],.10)
        panel("Cab access roof",-.14,0,.396,.45,.45,.036,PATCH)
        for y in [-.142,-.052,.052,.142]:
            sight_slit(.370,.359,.435,.325,y,.069)
        hatch(-.18,0,.424)
    for s in [-1,1]:
        panel("Forward mooring cleat",3.80,s*.63,.269,.20,.09,.08,IRON)
        panel("Lamp bracket",2.93,s*.79,.297,.14,.11,.090,IRON)
        worklight(2.93,s*.79,.349)
    for x in [-2.31,-1.81,-1.30,-.79,-.28,.23,.72]:
        line("Festoon cable loop",[(x,.986,.25),(x+.07,1.01,.14),(x+.24,1.02,.09),(x+.42,1.01,.15),(x+.50,.986,.25)],.012,DARK)
    panel("Travel drive motor",.69,.90,.411,.42,.16,.14,HULL)
    for j in range(5):beam("Motor cooling rib",(.55+j*.052,.828,.473),(.55+j*.052,.97,.473),.014,.026,IRON)
    panel("Fore machinery access",3.27,-.49,.348,.75,.53,.05,PATCH)
    hatch(3.38,-.51,.380)
    cylinder("Runway power reel",(2.97,-.55,.42),(2.97,-.27,.42),.12,HULL,20)
    for y in [-.55,-.27]:cylinder("Reel flange",(2.97,y-.012,.42),(2.97,y+.012,.42),.155,IRON,20)
    line("Reel supply",[(2.97,-.53,.46),(2.84,-.70,.36),(2.82,-.90,.28)],.018)
    for k in range(2):
        fishplate("Recovered shields on cargo case",-1.48+k*.12,-.24,.496+k*.047,1.13-k*.18,.46,.045,HULL if k else PATCH)
    for xx in [-1.85,-1.03]:
        line("Shield bundle tie",[(xx,-.54,.26),(xx,-.49,.582),(xx,-.01,.582),(xx,.06,.27)],.02,IRON)
    for k in range(3):
        with at(1.60,.12,.26+k*.045,3 if k==1 else 0):
            fishplate("Recovered plate offcut",0,0,0,1.17-k*.13,.71-k*.085,.045,[IRON,PATCH,HULL][k])
    for x in [1.27,1.86]:
        line("Offcut bundle strap",[(x,-.32,-.065),(x,-.25,.405),(x,.43,.405),(x,.52,-.04)],.025,IRON)
    fishplate("Forepeak collision repair",3.60,-.42,.337,.54,.56,.051,HULL)
    fishplate("Forepeak welded doubler",3.74,-.38,.38,.31,.35,.036,PATCH)
    beam("Cab radio whip",(3.05,.48,.65),(3.05,.48,.95),.012,.012,PATCH)


def family_freighter():
    beam("Continuous service spine",(-2.92,0,-.13),(3.30,0,-.13),.42,.30,IRON)
    for y in [-.43,.43]:
        beam("Longitudinal mounting rail",(-2.74,y,-.08),(3.02,y,-.08),.09,.14,HULL)
    hull("Engineering compartment",[(-2.91,.48,.29),(-2.71,.67,.38),(-1.86,.67,.38),(-1.69,.51,.30)],.025)
    nozzle(-2.90,0,-.022,.32,.60)
    band("Donor drive reaction flange",-2.91,0,-.022,.354,.11,PATCH)
    for s in [-1,1]:
        cylinder("Attitude jet casing",(-2.68,s*.59,.01),(-2.32,s*.59,.01),.12,HULL,16)
        nozzle(-2.67,s*.59,.01,.095,.24)
    radiator_pair(-2.34,0,.408,.92,1.44)
    with at(-.44,0,-.12):
        pressure_shell("Accommodation pressure vessel",0,0,.49,2.52,.47,IRON,32)
        for x,l,a,b,mat in [(-.74,.82,-86,22,PATCH),(-.72,.88,21,82,HULL),(.14,.94,5,84,PATCH),
                              (.73,.51,-81,-18,HULL),(.91,.48,4,70,HULL)]:
            shell_patch("Second-hand thermal armour",x,0,.49,l,.472,a,b,mat,.036)
        for x in [-.25,.48]:
            band("Exposed thermal frame",x,0,.49,.478,.048,HULL)
        line("Cabin line under missing insulation",[(-.30,-.43,.72),(-.18,-.38,.80),(.34,-.38,.80),(.47,-.42,.72)],.023,PATCH)
        line("Cabin line under missing insulation",[(-.31,-.38,.80),(-.18,-.30,.88),(.33,-.30,.88),(.48,-.37,.80)],.019,HULL)
        for x in [-.94,.94]:
            band("Accommodation mounting band",x,0,.49,.47,.053)
            panel("Spine saddle",x,0,.135,.20,.77,.20,IRON)
        hatch(-.83,0,1.000)
        ports(-.32,-.307,.845,-1)
        panel("Galley air exchanger",.75,.12,.906,.48,.32,.13,HULL)
        vent(.78,.12,.982,.30,.20,5)
    with at(1.61,0,0):
        panel("Freight and stores module",0,0,.15,1.46,.94,.69,HULL,.044,.009)
        for x in [-.64,.64]:panel("Container end frame",x,0,.15,.074,.98,.72,IRON,.01,.003)
        panel("Grafted stores roof kerb",-.34,-.32,.53,.65,.19,.070,IRON,.014)
        for y in [-.35,.35]:beam("Container lid runner",(-.59,y,.505),(.59,y,.505),.035,.035,PATCH)
        panel("Replacement lid panel",-.18,0,.51,.74,.62,.03,PATCH,.016)
        hatch(.36,.0,.508)
    hull("Fore communications room",[(2.28,.43,.30),(2.5,.55,.34),(3.15,.51,.31),(3.50,.36,.24)],.02)
    with at(2.94,0,.31):
        hull("Family freighter pilothouse",[(-.35,.24,.17),(-.23,.27,.23),(.24,.245,.21),(.34,.22,.14)],.025)
        for y in [-.11,0,.11]:
            sight_slit(.258,.230,.314,.191,y,.073)
        panel("Windshield armour brow",.19,0,.239,.094,.48,.023,HULL)
    for x in [-1.75,.82,2.35]:
        panel("Spine cross frame",x,0,-.08,.14,1.10,.22,IRON)
    for s in [-1,1]:
        line("Longitudinal service trunk",[(-2.65,s*.49,.32),(-2.51,s*.61,.32),(-1.59,s*.61,.21),(-1.48,s*.49,.21),(.82,s*.49,.21),(1.00,s*.50,.22),(2.19,s*.50,.22),(2.51,s*.43,.15)],.033,IRON)
    with at(.53,.50,.17,90):
        cylinder("Side transfer tunnel",(0,0,0),(.32,0,0),.15,IRON,20)
        cylinder("Transfer collar",(.28,0,0),(.35,0,0),.18,PATCH,24)
    # Bottles, regulator and the short transfer staging share the service side of the spine.
    for y in [-.56,-.72]:
        r=.106 if y<-.6 else .080
        pressure_shell("Reserve breathing gas",1.53,y,.18,1.16,r,PATCH if y<-.6 else IRON,16)
        for x in [1.14,1.93]:
            band("Gas bottle clamp",x,y,.18,.081,.035)
        cylinder("Bottle isolation neck",(2.08,y,.18),(2.20,y,.18),.044,HULL,12)
    for x in [1.14,1.93]:
        beam("Gas rack bearer",(x,-.78,.079),(x,-.38,.079),.06,.064)
    line("Gas regulator manifold",[(2.17,-.72,.18),(2.22,-.72,.18),(2.22,-.56,.18),(2.18,-.56,.18),(2.18,-.46,.18)],.018,IRON)
    for x in [-2.55,-2.10]:
        line("Radiator feed loop",[(x,.55,.31),(x,.63,.34),(x,.63,.407),(x,.67,.418)],.023,PATCH)
    panel("Transfer staging",.53,.65,-.04,.47,.45,.045,IRON,.015,.004)
    for x in [.34,.72]:
        beam("Transfer platform knee",(x,.42,-.19),(x,.80,-.058),.026,.039,HULL)
    with at(.60,.49,.0,90):
        ladder(.08,0,-.01,.34)
    panel("Navigation transceiver",2.59,-.34,.343,.29,.19,.084,IRON,.009)
    beam("Comms whip",(2.57,-.34,.385),(2.57,-.34,.71),.011,.012,PATCH)
    # A donor cabin keeps its old end wall and mates through a new side trunk.
    with at(-.72,.82,.0):
        hull("Grafted mail-courier sleeping section",[(-.90,.23,.23),(-.74,.31,.29),(.48,.31,.29),(.86,.235,.23)],.27)
        panel("Insulated roof on donor cabin",-.11,.02,.561,.97,.41,.041,PATCH,.026)
        fishplate("Patch over redundant cabin hatch",-.32,.06,.581,.45,.28,.029,HULL)
        for x in [-.61,.43]:
            beam("Welded cabin saddle",(x,-.44,-.06),(x,.23,-.06),.092,.08)
            beam("Saddle knee",(x,-.40,-.19),(x,.16,-.029),.057,.064,HULL)
        ports(-.51,.18,.535,1,1)
    cylinder("Pressurised side connection",(-.66,.31,.31),(-.66,.61,.31),.19,IRON,20)
    shell_patch("Cabin shroud overlap",-1.15,0,.37,.37,.501,-83,-11,HULL,.025)
    shell_patch("Welded strip across shroud split",-1.25,0,.37,.16,.523,-75,-26,PATCH,.024)
    shell_patch("Aft insulation joint cover",.20,0,.37,.28,.482,-67,-29,PATCH,.023)
    with at(1.51,-.66,.29):
        panel("Provision locker",0,-.23,.04,.71,.36,.40,PATCH,.018)
        panel("Insulated locker lid",0,-.23,.251,.70,.36,.034,HULL)
        for x in [-.25,.25]:
            beam("Stores rack bearer",(x,-.46,-.16),(x,.24,-.16),.052,.059)
            line("Locker restraint",[(x,-.42,-.13),(x,-.42,.27),(x,-.04,.27),(x,-.04,-.14)],.017,IRON)
    with at(-2.12,-.77,.08):
        service_bay(0,0,0,.83,.35)
        beam("External bay mount",(-.29,.27,-.05),(-.29,-.16,.01),.070,.075)
        beam("External bay mount",(.29,.27,-.05),(.29,-.16,.01),.070,.075)
    line("Replacement cabin fresh-water feed",[(1.13,-.47,.24),(.95,-.55,.28),(.64,-.55,.44),
         (.47,-.46,.50),(.38,-.32,.69),(.38,.15,.81),(.30,.40,.59),(.08,.64,.48)],.027,PATCH)
    with at(1.24,.14,.54):
        panel("Family dry stores chest",0,0,.12,.56,.34,.25,IRON,.024)
        fishplate("Stores chest lid",0,0,.242,.56,.34,.028,PATCH)
        for dx in [-.20,.20]:
            line("Chest brackets",[(dx,-.20,-.021),(dx,-.173,.273),(dx,.173,.273),(dx,.20,-.021)],.018,HULL)
    with at(-.22,-.38,.79):
        panel("Planter saddle",0,.065,-.037,.66,.36,.118,HULL,.024)
        panel("Galley planter plenum",0,0,.037,.64,.28,.09,IRON,.012)
        for x in [-.17,0,.17]:
            panel("Recessed planting tray",x,0,.093,.152,.21,.037,DARK,.008)
            for j in range(3):
                with at(x-.037+j*.033,-.047+j*.040,.115,32*j):
                    fishplate("Kitchen greens",0,0,0,.069,.026,.013,HULL,fall=.30)
            for y in [-.046,.037]:beam("Tray lid separator",(x-.051,y,.106),(x+.051,y,.106),.013,.014,IRON)
        line("Planter feed",[(-.24,-.09,.052),(-.30,-.10,.048),(-.32,-.074,-.01),(-.32,.067,-.057)],.012,HULL)


def tug():
    hull("Ballasted machinery hull",[(-1.68,.51,.26),(-1.49,.69,.34),(-.70,.74,.37),(.31,.71,.36),(1.16,.49,.29)],0)
    for s in [-1,1]:
        nozzle(-1.64,s*.39,-.035,.196 if s<0 else .235,.61 if s<0 else .47)
        if s>0:service_bay(-1.15,.365,.348,.81,.48)
        else:
            panel("Drive access trunk",-1.16,s*.36,.352,.76,.51,.095,HULL)
            vent(-1.23,s*.36,.409,.43,.32,6)
        if s<0:
            for dy in [-.082,.082]:
                for zz in [-.22,.015]:
                    beam("Replacement lattice push chord",(.38,s*.54+dy,zz),(1.98,s*.80+dy,zz),.062,.058,HULL)
            for j in range(5):
                x=.42+j*.30;y=-.54-j*.049
                beam("Open push arm knee",(x,y-.08,-.21),(x+.28,y-.115,.01),.05,.049,PATCH)
                beam("Open push arm crossweb",(x,y-.09,-.20),(x,y+.09,.01),.048,.059,IRON)
        else:beam("Push girder",(.39,s*.54,-.11),(1.98,s*.80,-.11),.19,.30,HULL)
        beam("Diagonal push brace",(.82,s*.24,-.13),(1.78,s*.79,-.13),.083,.12,IRON)
    beam("Fender crosshead",(1.94,-1.00,-.09),(1.94,1.00,-.09),.25,.29,IRON)
    for s in [-1,1]:
        panel("Replaceable compression pad",2.155,s*.70,-.06,.19,.61,.49,DARK,.025,.006)
        for j in [-.18,0,.18]:panel("Fender wear strip",2.23,s*.70+j,-.05,.04,.052,.46,IRON,.005,.003)
    panel("Tow winch bed",.28,0,.342,.87,1.02,.12,IRON)
    cylinder("Split towing drum",(.24,-.37,.55),(.24,.35,.55),.20,HULL,24)
    for y in [-.345,-.04,.34]:
        cylinder("Rope drum cheek",(.24,y-.017,.55),(.24,y+.017,.55),.257,IRON,24)
    for j in range(7):
        y=.005+j*.044
        cylinder("Wound tow cable",(.24,y,.55),(.24,y+.033,.55),.218,PATCH,20)
    for y in [-.40,.40]:
        panel("Drum bearing stand",.24,y,.47,.42,.09,.34,HULL,.035)
    cylinder("Axial guide roller",(.90,-.25,.42),(.90,.25,.42),.078,PATCH,16)
    line("Tow line",[(.24,.09,.76),(.76,.06,.54),(.90,.04,.50),(1.75,0,.16)],.021,IRON)
    with at(-.45,-.32,.37):
        hull("Offset tug control cab",[(-.35,.218,.19),(-.24,.245,.22),(.21,.225,.21),(.32,.17,.13)],.04)
        for y in [-.091,.035]:
            sight_slit(.224,.247,.282,.205,y,.080)
        for x in [-.14,.00]:
            panel("Berthing sight port",x,-.202,.237,.064,.036,.023,DARK,.003,.001)
        hatch(-.19,0,.26)
    with at(-.45,.38,.405):
        panel("Hydraulic power pack",0,0,0,.57,.37,.21,HULL)
        vent(0,0,.114,.39,.24,5)
    for s in [-1,1]:
        panel("Fender spring housing",1.91,s*.70,-.060,.21,.44,.32,HULL,.023)
        for k in range(3):
            panel("Fender backing lamina",1.987+.032*k,s*.70,-.06,.030,.63,.42,IRON,.012)
        beam("Clamp jaw seat",(.44,s*.54,-.25),(.96,s*.67,-.25),.23,.056,PATCH)
    with at(1.14,-.664,.032,-9):
        fishplate("Push arm crack arrestor",-.14,0,0,.64,.24,.052,PATCH)
        fishplate("Overlapping arm reinforcement",-.22,0,.045,.33,.18,.040,HULL)
    with at(-1.14,-.68,.03):
        fishplate("Repair to thruster sill",0,0,0,.74,.30,.051,IRON)
        fishplate("Reinforced sill lap",.23,0,.041,.28,.26,.045,PATCH)
    with at(-.77,.72,.15):
        for k in range(3):
            panel("Stowed fender laminations",0,0,k*.055,.55,.22,.058,DARK if k!=1 else HULL,.022)
        for dx in [-.19,.19]:
            beam("Fender rack bearer",(dx,-.20,-.034),(dx,.14,-.034),.055,.07,IRON)
            line("Fender spares binding",[(dx,-.12,-.04),(dx,-.12,.151),(dx,.12,.151),(dx,.12,-.04)],.017,PATCH)
    for x in [-.15,.38]:
        fishplate("Weld-on winch bed repair",x,.58,.34,.42,.29,.039,PATCH)
    with at(-.66,-.72,.04):
        pressure_shell("Strapped spare hydraulic ram",0,-.05,.04,.96,.089,HULL,16)
        for x in [-.31,.31]:
            band("Spare ram retention band",x,-.05,.04,.092,.04,IRON)
            beam("Ram rack tab",(x,.13,-.02),(x,-.14,-.02),.055,.08,PATCH)
    line("Return bypass around split side panel",[(-.39,.49,.49),(-.47,.60,.44),(-.75,.67,.39),
         (-1.01,.65,.37),(-1.14,.51,.415)],.026,PATCH)
    for y in [-.09,.09]:
        panel("Fairlead bearing block",1.80,y,.11,.24,.062,.30,HULL,.014)
    cylinder("Forward fairlead sheave",(1.79,-.105,.16),(1.79,.105,.16),.093,IRON,20)
    beam("Fairlead foundation",(1.78,0,-.035),(1.97,0,-.035),.24,.122,HULL)
    cylinder("Winch brake",(.24,.40,.55),(.24,.58,.55),.17,IRON,20)
    panel("Brake actuator",.46,.53,.51,.27,.155,.14,HULL,.018)
    panel("Hydraulic manifold block",-.135,.51,.445,.33,.15,.095,IRON,.014)
    for j in range(4):
        cylinder("Valve bank",(-.24+j*.074,.54,.46),(-.24+j*.074,.54,.54),.029,PATCH,10)
    for s in [-1,1]:
        line("Hydraulic pressure line",[(-.39,.49+s*.035,.43),(-.08,.53+s*.035,.43),(.21,.47+s*.035,.49)],.015,IRON)
        worklight(1.88,s*.85,.075)
