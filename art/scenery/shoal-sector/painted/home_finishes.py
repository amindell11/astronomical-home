"""Paint placement for the communal hold, three households, grow beds and sling court."""
import numpy as np
from PIL import Image,ImageDraw

COLOURS={
    'Housing over forepeak':(100,109,99),'End pressure lock':(147,95,66),
    'Clipped hold shoulder':(96,107,99),'Double-skinned hold side':(87,91,78),
    'Single cargo hold sole':(66,60,52),'Recovered hold floor':(88,83,71),
    'Platform cut from hatch covers':(127,119,96),'Stage step':(109,103,83),
    'Communal bench':(130,118,95),'Recessed games floor insert':(85,93,82),
    'Shipboard galley':(118,124,103),'Crew stores':(122,110,87),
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
        rows=2 if np.linalg.norm(b)/d>.30 else 1
        rng=np.random.default_rng(seed+j)
        count=max(3,round(np.linalg.norm(a)/d/.34))
        for r in range(rows):
            v=(r+.5)/rows
            surface.line([at(.02,v),at(.98,v)],fill=(91,87,59),width=max(2,int(.044*d)))
            stem=[at(.02,v)]
            for k in range(count):
                u=(k+.40+rng.uniform(-.12,.12))/count
                offset=.06*np.sin(k*1.5+r)/rows
                stem.append(at(u,v+offset))
            stem.append(at(.98,v))
            surface.line(stem,fill=(108,107,71),width=max(2,int(.023*d)))
            for k in range(count):
                if (k+seed+r)%13==0:continue
                u=(k+.35+rng.uniform(-.10,.10))/count
                centre=v+.06*np.sin(k*1.5+r)/rows
                # Leaves join a runner at successive nodes, with separate cast shadows.
                for side in (-1,1):
                    root=u+(.38/count if side==1 else 0)
                    length=rng.uniform(.34,.60)/count;height=side*rng.uniform(.26,.42)/rows
                    def leaf(du,dv):return [at(root+du,centre+dv),
                        at(root+du+.10/count,centre+dv+height*.70),
                        at(root+du+length*.66,centre+dv+height),
                        at(root+du+length,centre+dv+height*.88),
                        at(root+du+length*.74,centre+dv+height*.23)]
                    surface.polygon(leaf(.025/count,.045/rows),fill=(48,61,40))
                    tone=rng.integers(-8,11)
                    coat=(int(107+tone),int(122+tone),int(75+tone)) if side==-1 else (int(121+tone),int(130+tone),int(84+tone))
                    surface.polygon(leaf(0,0),fill=coat)
                    surface.line([at(root,centre),at(root+length*.77,centre+height*.67)],fill=(90,102,65),width=max(1,int(.008*d)))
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
    floor=tag in ('Recovered hold floor','Recessed games floor insert','Platform cut from hatch covers','Housing over forepeak')
    net=tag in ('Cargo sling mesh','Freight collar','Replaceable collar shoe','Sling perimeter binding')
    if not (floor or net):return
    w,h=base.size;d=c['density'];o=c['origin'];yy,xx=np.ogrid[:h,:w]
    origin,a,b=np.array(c['world_xy']);u=(xx-o)/d;v=(yy-o)/d
    x=origin[0]+a[0]*u+b[0]*v;y=origin[1]+a[1]*u+b[1]*v
    if floor:
        if tag=='Housing over forepeak':
            band=np.clip((.13-np.abs(y+1.56))*d/4,0,1)*((x>15.85)&(x<17.07))
            pigment(base,.61*band,(170,128,78))
            for cx in (16.41,16.77):
                arrow=(abs(x-cx-abs(y+1.56)*.66)<.040)&(abs(y+1.56)<.27)
                pigment(base,arrow*.78,(191,163,111))
            for py in (-1.79,-1.33):
                lamp=(np.abs(x-16.23)<.073)&(np.abs(y-py)<.040)
                pigment(base,lamp*.78,(94,59,32))
                emit.paste((166,126,66),(0,0,w,h),Image.fromarray(np.uint8(lamp*255)))
        else:
            if tag=='Recovered hold floor':
                dist=np.minimum(abs(y-2.24),abs(y+2.26))
                wear=.19*np.exp(-((y+2.43)/.40)**2)
                pigment(base,wear,(133,117,87))
            elif tag=='Platform cut from hatch covers':dist=abs(x+11.25)
            else:
                edge=np.minimum(np.abs(abs(y)-1.92),np.abs(abs(x-3.39)-3.28))
                fleck=np.clip(.51+.35*np.sin(x*2.7+y*1.8)+.19*np.cos(y*7.6),.07,.92)
                pigment(base,np.exp(-(edge/.055)**4)*fleck,(156,145,116));return
            joint=np.exp(-(dist/.027)**2);bolt=np.hypot((x+.3)%.62-.31,dist-.085)
            ink.paste(Image.fromarray(np.maximum(np.asarray(ink),np.uint8(np.maximum(126*joint,87*np.exp(-(bolt/.035)**2))))))
        return
    x=x+.16;y=y-.074
    if tag=='Cargo sling mesh':
        bound=(abs(x)<2.49)&(abs(y)<1.81)
        side=np.minimum(abs(abs(x)-2.38),abs(abs(y)-1.70))
        centre=abs(np.hypot(x,y)-.78)
        dist=np.minimum(side,np.minimum(abs(x),centre))
        wear=np.clip(.61+.27*np.sin(x*2.1+y*3.7)+.14*np.cos(y*8),.13,.96)
        chalk=np.exp(-(dist/.13)**4)*np.minimum(1,wear+.23)*bound
        pigment(base,chalk,(199,180,136))
        ink.paste(Image.fromarray(np.uint8(np.asarray(ink)*(1-.87*chalk))))
        sh.paste(Image.fromarray(np.uint8(np.asarray(sh)*(1-.67*chalk))))
    else:
        # Two chalk drawings follow the width of the collar: a little skiff and an orbit.
        def path(points,colour,width):
            chart=(np.array(points)-[.16,-.074]-origin)@np.array([a,b]).T*d+o
            ImageDraw.Draw(base).line([tuple(q) for q in chart],fill=colour,width=max(2,int(d*width)),joint='curve')
        path([(-.81,-3.69),(-.62,-3.83),(-.23,-3.71),(-.55,-3.60),(-.67,-3.65),(-.81,-3.69)],(162,131,93),.037)
        path([(-.79,-3.74),(-.92,-3.78)],(144,116,83),.032)
        loop=[(2.53+.30*np.cos(t)-.10*np.sin(t),2.68-.17*np.cos(t)+.10*np.sin(t)) for t in np.linspace(0,2*np.pi,27)]
        path(loop,(153,149,119),.036)
        path([(2.50,2.63),(2.55,2.72),(2.61,2.65)],(149,125,91),.040)
