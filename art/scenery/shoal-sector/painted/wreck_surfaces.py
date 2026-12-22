"""Identify the two shells and thickness of the existing wreck sheets before UV packing."""
import numpy as np

SKINS={'Peeled pressure skin','Shredded upper armour','Ruptured hull strake','Retained stern armour',
       'Folded engine-room shoulder','Fractured hatch shoulder','Remaining outer armour lap','Curved duct skin',
       'Torn bulkhead and flanged penetration','Torn main deck','Fallen roof corner','Spliced deck repair',
       'Surviving deck wing','Retained pressure-door keeper'}


def shell_faces(ob,world):
    tag=ob.name.split('.')[0]
    if tag not in SKINS:return {},{}
    roles={};sectors={}
    if tag=='Torn bulkhead and flanged penetration':
        step=len(world)//6
        for f in ob.data.polygons:
            bands={k//step for k in f.vertices}
            roles[f.index]='edge' if bands=={0,1} else 'back' if bands=={0,5} else 'bore' if bands in ({3,4},{4,5},{2,3}) else 'skin'
    else:
        mid=len(world)//2
        delta=world[:mid].mean(0)-world[mid:].mean(0)
        side=np.sign(world[:,1].mean())
        outward=delta[2] if tag!='Ruptured hull strake' else side*delta[1]+.27*delta[2]
        for f in ob.data.polygons:
            pair={int(k>=mid) for k in f.vertices}
            roles[f.index]='edge' if len(pair)>1 else 'skin' if ((0 in pair)==(outward>=0)) else 'back'
    for f in ob.data.polygons:
        for key in f.edge_keys:sectors.setdefault(key,set()).add(roles[f.index])
    edges={}
    for key,classes in sectors.items():
        if 'edge' not in classes or len(classes)<2:continue
        a,b=world[list(key)];x,y,z=(a+b)*.5
        span=np.maximum(np.ptp(world,axis=0),.001);fraction=((a+b)*.5-world.min(0))/span
        fx,fy,fz=fraction
        if tag in ('Peeled pressure skin','Shredded upper armour'):
            # Both ragged outer mouths follow the berth's centreline.
            severity=max(np.clip((x-3.5)/3.8,0,1),np.clip((abs(y)-4.8)/2.7,0,1)*(.38 if tag.startswith('Peeled') else .96))
        elif tag in ('Retained stern armour','Folded engine-room shoulder','Ruptured hull strake'):
            severity=max(np.clip((fx-.43)/.45,0,1),.70*fz**2)
        elif tag=='Curved duct skin':severity=np.clip((x-.24)/1.40,0,1)
        else:severity=max(np.clip((fx-.43)/.49,0,1),.52*(fy**3 if tag!='Fallen roof corner' else 1-fy))
        edges[key]=round(float(.08+.92*severity),4)
    return roles,edges
