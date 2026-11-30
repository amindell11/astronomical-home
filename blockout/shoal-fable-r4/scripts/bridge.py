"""Rebuild the Shoal bridge wings with Blender 5.1: blender -b -P bridge.py."""
from pathlib import Path

import bpy
from mathutils import Vector


folder = Path(__file__).resolve().parents[1]
prior = folder.parent / "shoal-fable-r3/scripts/bridge.py"
old = {"__file__": str(prior)}
definitions = prior.read_text().split('\nwith b.push(R("Z",-9)', 1)[0]
exec(compile(definitions, str(prior), "exec"), old)
b, kit = old["b"], old["kit"]
R = old["R"]
beam, layer, surface = (old[key] for key in ("beam", "layer", "surface"))


# The front edge joins the main cab, then angles around the outer lookout.
plan = [(1.35,-1.26),(2.30,-1.23),(3.30,-1.20),(3.76,-.96),
        (4.02,-.55),(4.03,.32),(3.73,.72),(2.67,.90),(1.34,.99)]


def ring(z, scale):
    return [Vector((1.45+(x-1.45)*scale, y*scale, z-.145*max(0,x-2.04))) for x,y in plan]


def lookout():
    b.begin("Watch wing | pressure hull and sill")
    layer("gun",ring(.23,.86),ring(.39,.942),ring(.61,.989))
    layer("verd",ring(.35,.929),ring(.44,.967),ring(.62,1.004))
    sill, brow = ring(.625,1.004),ring(1.065,1.024)
    layer("tan",sill,brow)
    def patch(i,material,outline,depth):
        j=i+1
        p,q=sill[i],sill[j]
        n=Vector(((q-p).y,-(q-p).x,0)).normalized()
        face=[p.lerp(q,t).lerp(brow[i].lerp(brow[j],t),h)+n*depth for t,h in outline]
        surface(material,face,.022,n)
    b.begin("Watch wing | outer plating")
    patch(1,"rust",[(.04,.02),(.30,.02),(.28,.10),(.20,.13),(.21,.20),(.08,.16)],.026)
    patch(4,"rust",[(.47,.01),(.98,.01),(.98,.36),(.83,.28),(.85,.18),(.61,.20)],.026)
    b.begin("Watch wing | corner lookout ports")
    for i,left,right in [(1,.70,.91),(2,.11,.55)]:
        edge=.028/(sill[i+1]-sill[i]).length
        patch(i,"steeldk",[(left-edge,.23),(right+edge,.23),(right+edge,.71),(left-edge,.71)],.034)
        patch(i,"win",[(left,.31),(right,.31),(right,.63),(left,.63)],.060)
    b.begin("Watch wing | roof armor")
    layer("rustdk",ring(1.054,1.046),ring(1.13,1.043))
    layer("pale",ring(1.127,1.04),ring(1.40,.958))
    def tile(material,outline,raise_by=0):
        vertices=[(x,y,1.414-.145*max(0,x-2.04)+raise_by) for x,y in outline]
        surface(material,vertices,.038,(0,0,1))
    tile("tan",[(1.66,-.98),(2.30,-1.05),(2.53,-.78),(2.46,.66),(1.68,.82)])
    tile("pale",[(2.57,-.77),(2.34,-1.06),(3.22,-1.035),(3.39,-.87),
                 (3.23,.63),(2.52,.68)])
    tile("verd",[(3.44,-.88),(3.64,-.76),(3.84,-.44),(3.84,.23),(3.61,.53),
                 (3.29,.62),(3.33,.11),(3.49,-.05),(3.38,-.20)])
    tile("rust",[(3.76,-.43),(3.82,-.37),(3.82,.18),(3.63,.46),(3.55,.45),
                 (3.62,.23),(3.54,.24),(3.62,.08),(3.69,.09)],.044)
    tile("rust",[(2.53,-.74),(2.53,-.49),(2.48,-.28),(2.44,-.26),(2.46,-.53)],.044)
    # Two formed straps step down from the existing cab crown onto the wing roof.
    for y in (-.63,.36):
        points=[(1.52,y,1.765),(1.82,y,1.76),(2.16,y,1.44),(2.46,y,1.386)]
        for first,last in zip(points,points[1:]):
            beam("gun",first,last,.123,.062)
        for x,z in ((1.65,1.79),(2.34,1.432)):
            kit["can"](b,"tan",(x,y,z),(x,y,z+.028),[(.047,0),(.04,.028)],6)


def bent_flange(name, points, widths, height):
    b.begin(name)
    # Build open I-section framing. Its three runs stay visible at the torn tips.
    for z,w_scale,h,material in [(height/2,1,.047,"girder"),(0,.21,height,"rustdk"),
                                  (-height/2,1,.053,"steel")]:
        rings=[]
        for k, (point,width) in enumerate(zip(points,widths)):
            p=Vector(point)
            along=Vector(points[min(k+1,len(points)-1)])-Vector(points[max(k-1,0)])
            across=along.cross(Vector((0,0,1))).normalized()*width*w_scale/2
            crown=Vector((0,0,z))
            up=Vector((0,0,h/2))
            # The ribs sheared at different depths across the cap and web.
            if k==len(points)-1:
                crown+=along.normalized()*(z*.43)
            rings.append([p+crown-across-up,p+crown+across-up,p+crown+across+up,p+crown-across+up])
        layer(material,*rings)


def broken_root():
    # The former port lookout folded down and sheared between its frames.
    b.begin("Broken wing | torn collar")
    ring_a=[(-1.22,-.97,.05),(-1.22,-.90,-.65),(-1.22,.61,-.67),(-1.22,.77,.10)]
    ring_b=[(-1.86,-1.02,-.17),(-1.88,-.91,-.87),(-1.91,.57,-.80),(-1.85,.77,-.10)]
    layer("steeldk",ring_a,ring_b)
    b.begin("Broken wing | attached skins")
    near=[(-1.40,-1.035,-.04),(-1.95,-1.065,-.18),(-2.36,-1.10,-.36),
          (-2.21,-1.10,-.39),(-2.40,-1.124,-.575),(-2.59,-1.125,-.64),
          (-2.55,-1.126,-.73),(-2.24,-1.104,-.70),(-2.22,-1.10,-.82),
          (-2.00,-1.06,-.79),(-1.89,-1.04,-.95),(-1.43,-1.02,-.72)]
    surface("verd",near,.075,(0,-1,0))
    surface("orange",[(-1.41,-1.09,-.30),(-1.97,-1.117,-.43),(-2.26,-1.15,-.57),
                      (-2.14,-1.15,-.58),(-2.22,-1.15,-.65),(-1.92,-1.12,-.55),
                      (-1.41,-1.09,-.45)],.027,(0,-1,0))
    upper=[(-1.40,-.98,.08),(-1.88,-1.01,-.07),(-2.32,-.97,-.29),
           (-2.63,-.86,-.33),(-2.52,-.73,-.41),(-2.69,-.67,-.40),
           (-2.44,-.47,-.32),(-2.27,-.51,-.25),(-2.13,-.35,-.23),
           (-2.21,-.19,-.24),(-1.90,-.28,-.08),(-1.75,.36,.0),(-1.40,.63,.11)]
    surface("pale",upper,.066,(0,0,1))
    surface("rust",[(-2.15,-.91,-.153),(-2.41,-.91,-.235),(-2.53,-.86,-.282),
                    (-2.36,-.77,-.236),(-2.28,-.78,-.221),(-2.31,-.69,-.243),
                    (-2.12,-.78,-.152)],.032,(0,0,1))
    bent_flange("Broken wing | forward frame",
                [(-1.62,-.81,-.56),(-2.23,-.85,-.77),(-2.76,-.98,-1.03),
                 (-3.23,-1.08,-1.07),(-3.67,-1.19,-1.34)], [.23,.23,.22,.22,.18], .24)
    bent_flange("Broken wing | aft frame",
                [(-1.63,.50,-.35),(-2.22,.56,-.48),(-2.68,.58,-.39),
                 (-3.07,.71,-.49),(-3.43,.85,-.53)], [.24,.23,.22,.21,.18], .25)
    b.begin("Broken wing | folded corner plate")
    scrap=[(-2.62,.45,-.245),(-3.05,.58,-.34),(-3.37,.71,-.39),(-3.24,.91,-.44),
           (-3.27,1.04,-.48),(-3.02,.99,-.42),(-3.01,1.18,-.46),
           (-2.83,1.23,-.42),(-2.85,1.05,-.39),(-2.58,1.07,-.32),(-2.46,.83,-.26)]
    surface("verd",scrap,.066,(0,0,1))
    for x,y,z in ((-2.70,.56,-.25),(-3.09,.70,-.33)):
        kit["can"](b,"rust",(x,y,z),(x,y,z+.036),[(.040,0),(.035,.036)],6)


with b.push(R("Z",-9) @ R("X",-64) @ R("Z",28)):
    old["body"]()
    old["exposed_decks"]()
    old["cabin"]()
    old["dish_and_masts"]()
    lookout()
    broken_root()

scene=bpy.context.scene
root,tris=b.finish("Snapped bridge tower",kit["materials"](),scene)
collection=bpy.data.collections["Snapped bridge tower"]
ink=bpy.data.collections["Ink preview (render only)"]
for ob in list(ink.objects):
    if any(s in ob.name for s in ("watch windows","corner lookout ports","outer plating","panel fasteners")) or ob.name.startswith("Deck "):
        ob.modifiers["ink"].strength=.009
    elif ob.name.startswith("Broken wing"):
        ob.modifiers["ink"].strength=.032
    collection.objects.link(ob)
    ink.objects.unlink(ob)
    ob.hide_set(True)
bpy.data.collections.remove(ink)
for ob in scene.objects:
    if ob.type=="EMPTY":
        ob.empty_display_size=.05
root.location=-(b.high+b.low)/2
bpy.context.view_layer.update()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(folder/"blend/snapped-bridge.blend"),compress=True)
print("BRIDGE",tuple(round(v,3) for v in b.high-b.low),"solid triangles",tris)
