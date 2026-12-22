"""Paint placement for the communal hold, three households, grow beds and sling court."""
import numpy as np
from PIL import Image,ImageDraw
from hall_paint import paint as hall_plate

COLOURS={
    'Housing over forepeak':(100,109,99),'End pressure lock':(147,95,66),
    'Clipped hold shoulder':(123,128,91),'Double-skinned hold side':(100,105,77),
    'Single cargo hold sole':(66,60,52),'Recovered hold floor':(88,83,71),
    'Platform cut from hatch covers':(151,127,93),'Stage step':(140,119,87),
    'Communal bench':(150,125,87),'Recessed games floor insert':(108,106,79),
    'Inset deck corner':(117,112,87),'Drive room weather cover':(88,85,64),
    'Shipboard galley':(136,123,95),'Crew stores':(122,110,87),
    "Prospector's pressure cabin":(148,127,95),'Assay rack crosshead':(82,78,65),
    'Sealed sample core':(117,107,88),'Radio watch and switchgear':(106,125,108),
    'Directional comms horn':(117,119,99),'Relay pedestal':(86,80,67),
    'Family sleeping wing':(125,88,71),'Family kitchen and dayroom':(140,128,103),
    'Enclosed transfer passage':(83,89,81),'Bolted bearing sill':(69,65,56),
    'Threshold walk':(81,77,64),'Racked planting tray':(84,87,69),
    'Glazed growing tunnel':(116,120,98),'Hydroponic pressure trough':(77,79,64),
    'Crop channel':(93,103,70),'Service aisle':(76,72,61),'Freight collar':(85,83,71),
    'Replaceable collar shoe':(111,115,96),'Cargo sling mesh':(85,86,75),
    'Sling perimeter binding':(105,100,83),'Enclosed net watch':(122,116,91),
    'Pallet-channel crossbar':(135,121,91),'Reused goal upright':(131,117,88),
    'Game mark on net':(148,135,102),'Play tether':(137,117,86)
}


def home_colour(c,tag,mat,tex):
    colour=COLOURS.get(tag)
    if colour is None or mat not in ('Hull','Patch','Iron'):return tex
    rank=int(c['obj'].rsplit('.',1)[1]) if '.' in c['obj'] else 0
    if tag=='Clipped hold shoulder':
        colour=((117,121,105),(131,105,85),(115,119,103),(122,124,109),
                (118,121,105),(139,125,101),(115,118,104),(115,120,105))[rank%8]
    if tag=='Recovered hold floor':
        colour=((100,91,72),(97,91,73),(92,93,75),(103,96,77),(112,101,77))[rank%5]
    if tag=='Replaceable collar shoe':
        colour=((151,122,84),(141,93,62),(117,127,91),(157,134,72),(110,118,107),(137,100,77))[rank%6]
    shift=((rank*7)%13)-6 if tag in ('Recovered hold floor','Replaceable collar shoe','Clipped hold shoulder') else 0
    return np.array(colour)+shift+np.clip(tex-tex.mean(axis=(0,1)),-19,19)*.76


def pigment(image,amount,colour):
    a=np.asarray(image)
    image.paste(Image.fromarray(np.uint8(np.clip(a+(np.array(colour)-a)*amount[:,:,None],0,255))))


def produce(c,seed,base,shadow,light,ink,emit):
    # Broad harvest rows show through the fixed, opaque DrawnPaint material.
    w,h=base.size;d=c['density'];o=c['origin'];tag=c['obj'].split('.')[0]
    if tag=='Glazed growing tunnel':
        if c['mat']!='Roof glass':return
        beds=[np.array(q)*d+o for _,q in c['faces']]
    elif tag in ('Racked planting tray','Crop channel'):
        beds=[np.array([[.09*c['span'][0],.13*c['span'][1]],[.91*c['span'][0],.13*c['span'][1]],
                        [.91*c['span'][0],.87*c['span'][1]],[.09*c['span'][0],.87*c['span'][1]]])*d+o]
    else:return
    surface=ImageDraw.Draw(base);si=ImageDraw.Draw(ink);li=ImageDraw.Draw(light)
    for j,q in enumerate(beds):
        a=q[1]-q[0];b=q[-1]-q[0]
        if np.linalg.norm(a)<np.linalg.norm(b):a,b=b,a
        start=q[0]
        def at(u,v):return tuple(start+u*a+v*b)
        surface.polygon([at(0,0),at(1,0),at(1,1),at(0,1)],fill=(58,66,52))
        rank=int(c['obj'].rsplit('.',1)[1]) if '.' in c['obj'] else 0
        young=(tag=='Glazed growing tunnel' and rank%2==1) or (tag=='Racked planting tray' and rank%3==0)
        cut=(tag=='Racked planting tray' and rank%6==4) or (tag=='Crop channel' and rank//2%6==4)
        rows=max(1,round(np.linalg.norm(b)/d/(.19 if young else .23)))
        rng=np.random.default_rng(seed+j)
        count=max(4,round(np.linalg.norm(a)/d/(.16 if young else .19)))
        for r in range(rows):
            v=(r+.5)/rows
            surface.line([at(.02,v),at(.98,v)],fill=(78,75,51),width=max(2,int(.026*d)))
            phase=rng.uniform(.15,.65)
            for k in range(count):
                u=(k+phase+rng.uniform(-.20,.20))/count
                if u>.98 or rng.random()<(.22 if young else .10):continue
                cy=v+rng.uniform(-.11,.11)/rows
                if cut or (tag=='Glazed growing tunnel' and not young and .48<u<.73):
                    surface.line([at(u,cy),at(u+.10/count,cy-.09/rows)],fill=(106,107,66),width=max(1,int(.014*d)))
                    continue
                vigour=rng.uniform(.48,.86) if young else rng.uniform(.72,1.18)
                for leafno in range(rng.integers(2,4) if young else rng.integers(3,6)):
                    root=u+rng.uniform(.02,.40)/count
                    side=(-1 if leafno%2 else 1)
                    du=rng.uniform(.18,.52)*vigour/count
                    dv=side*rng.uniform(.20,.42)*vigour/rows
                    vein=[at(root,cy),at(root+du*.46,cy+dv*.56),at(root+du,cy+dv)]
                    points=[vein[0],at(root+du*.18,cy+dv*.78),vein[-1],at(root+du*.75,cy+dv*.19)]
                    tone=int(rng.integers(-13,13))
                    coat=(106+tone,119+tone,76+tone) if side<0 else (118+tone,126+tone,81+tone)
                    surface.polygon(points,fill=coat)
                    if not young and leafno%3==0:surface.line(vein,fill=(135+tone,137+tone,96+tone),width=max(1,int(.006*d)))
        si.polygon([at(.01,.03),at(.99,.03),at(.99,.97),at(.01,.97)],fill=0)
        if tag=='Glazed growing tunnel':
            # Wide, subdued reflections leave the leaf rows visible in the pigment.
            li.polygon([at(.05,.03),at(.095,.03),at(.18,.97),at(.145,.97)],fill=36)
            for u in (.22,.48,.73):
                surface.line([at(u,0),at(u,1)],fill=(64,68,57),width=max(2,int(.055*d)))
                si.line([at(u,0),at(u,1)],fill=118,width=max(2,int(.026*d)))
            ImageDraw.Draw(emit).polygon([at(0,0),at(1,0),at(1,1),at(0,1)],fill=(0,0,0))
            ImageDraw.Draw(shadow).polygon([at(0,.90),at(1,.90),at(1,1),at(0,1)],fill=50)


def home_details(c,tag,seed,visible,mask,base,sh,light,ink,emit):
    if c['mat']=='Glass':
        # A crew work lamp is a single reflector and lens.
        w,h=base.size
        if c['axis']==2 and c['positive']:
            yy,xx=np.ogrid[:h,:w];v=(yy-c['pad'])/max(1,h-2*c['pad'])
            lens=np.clip(1-(v-.57)**2*2.9,0,1)*np.asarray(mask)/255
            pigment(base,lens,(95,72,39))
            emit.paste(Image.fromarray(np.uint8(lens[:,:,None]*[155,122,69])))
        else:base.paste((66,62,51),(0,0,*base.size))
        return
    if not (c['positive'] and c['axis']==2) and tag!='Cargo sling mesh':return
    if c['id']==6 and tag in ('Glazed growing tunnel','Racked planting tray','Crop channel'):
        produce(c,seed,base,sh,light,ink,emit)
    if 'world_xy' not in c or c['mat']=='Roof glass':return
    if c['id']==2:
        hall_plate(c,tag,seed,base,sh,light,ink)
        if tag=='Housing over forepeak' and c['mat']=='Hull':
            origin,a,b=np.array(c['world_xy']);d=c['density'];o=c['origin']
            for py in (-1.79,-1.33):
                u,v=(np.array([16.23,py])-origin)@np.array([a,b]).T*d+o
                ImageDraw.Draw(emit).rectangle((u-.05*d,v-.04*d,u+.05*d,v+.04*d),fill=(166,126,66))
        return
    if tag not in ('Cargo sling mesh','Freight collar','Replaceable collar shoe','Sling perimeter binding'):return
    w,h=base.size;d=c['density'];o=c['origin'];yy,xx=np.ogrid[:h,:w]
    origin,a,b=np.array(c['world_xy']);u=(xx-o)/d;v=(yy-o)/d
    x=origin[0]+a[0]*u+b[0]*v;y=origin[1]+a[1]*u+b[1]*v
    x=x+.16;y=y-.074
    if tag=='Cargo sling mesh':
        run,cross=(x,y) if c['cord_axis']==0 else (y,x)
        limit,edge=(2.38,1.70) if c['cord_axis']==0 else (1.70,2.38)
        border=abs(abs(cross)-edge)<.064
        centre=(abs(cross)<.064)&(c['cord_axis']==1)
        service=(abs(abs(cross)-.68)<.064)&(abs(run)<.68)
        marked=(border|centre|service)&(abs(run)<limit+.041)
        # The overlying transverse wire takes the same dab across each painted crossing.
        crossing=((np.abs(np.abs(run)-limit)<.032)&(np.abs(cross)<edge+.028))
        if c['cord_axis']==0:crossing |= (abs(run)<.032)&(abs(cross)<edge+.028)
        marked |= crossing
        chalk=(.88+.045*np.sin(run*2.75+cross*.45))*marked
        pigment(base,chalk,(185,163,118))
        ink.paste(Image.fromarray(np.uint8(np.asarray(ink)*(1-.96*chalk))))
        sh.paste(Image.fromarray(np.uint8(np.asarray(sh)*(1-.86*chalk))))
    else:
        # Two chalk drawings follow the width of the collar: a little skiff and an orbit.
        def path(points,colour,width):
            chart=(np.array(points)-[.16,-.074]-origin)@np.array([a,b]).T*d+o
            ImageDraw.Draw(base).line([tuple(q) for q in chart],fill=colour,width=max(2,int(d*width)),joint='curve')
        def arcpath(theta,drawing,colour,width):
            points=[((3.76+n)*np.cos(theta+t/3.76),(3.76+n)*np.sin(theta+t/3.76)) for t,n in drawing]
            path(points,colour,width)
        arcpath(-1.76,[(-.74,0),(-.34,-.14),(.22,-.12),(.87,.04),(.19,.14),(-.30,.08),(-.47,.14),(-.74,0)],(194,169,117),.063)
        for start,n in [(-1.20,-.08),(-1.34,.04)]:arcpath(-1.76,[(start,n),(-.78,n+.012)],(168,133,90),.045)
        orbit=[(.69*np.cos(t),.126*np.sin(t)+.018*np.cos(t)) for t in np.linspace(0,2*np.pi,37)]
        arcpath(.77,orbit,(185,174,132),.065)
        arcpath(.77,[(-.13,0),(.03,-.09),(.15,0),(.02,.095),(-.13,0)],(170,133,91),.043)
