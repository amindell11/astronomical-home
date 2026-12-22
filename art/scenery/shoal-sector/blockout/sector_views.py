"""Draw the current sources at matched scale, beside the reference ship and at game zoom."""
import json
from pathlib import Path
import shutil
import sys
import tempfile
import subprocess
import bpy
from mathutils import Vector
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
import build as kit
from sector_build import ROOT,GROUPS
from style_cameras import THREE,OVER,photo,pack,instance,clear,X,Y,Z

GROUP_LAYOUT={
    'homes':[(2,-7.8,5,-8),(3,-17.7,-6.7,16),(5,-1.5,-8.4,2),(6,17.3,6.7,-12),(7,17.7,-7.0,13)],
    'mining':[(8,-13.0,2,3),(9,15,7.5,-15),(10,8.8,-5.5,15),(11,20.0,-6.8,-24)],
    'ships':[(13,-11.3,3.2,-13),(14,3.5,6.5,18),(15,12,-3.6,30),(16,-4.2,-5.9,7)],
    'wrecks':[(18,-11.4,4.5,1),(19,13.5,3.6,-9),(21,-19.5,-8.7,31),(22,-14.1,-7.2,-25),(23,-7.0,-8,9),(24,3.1,-9.2,18),(25,16.3,-8,-17)],
    'filler':[(26,-8,3.5,-17),(27,2.8,1.5,22),(28,-10.8,-6.1,-18),(29,10.0,6.0,29),(30,11.8,-3.3,-12),(31,2.6,-7.5,9)]}
PILOT={'homes':(8.3,-.4),'mining':(5.8,1.25),'ships':(.62,-.65),'wrecks':(.4,-3.6),'filler':(-.9,-1.9)}


def collect(i,row,work,views,density):
    if i: bpy.ops.wm.open_mainfile(filepath=str(ROOT/row['file']))
    else:kit.vanguard()
    for view in views:density[f'{i:02d}-{view}']=kit.photograph(i,view,work)
    pack(work/f'{i}.blend')


def group_review(group,rows,work):
    density={};labels=[]
    collect(0,None,work,['overhead','three-quarter'],density)
    for r in rows:
        i=r['id']
        if r['group']!=group:continue
        collect(i,r,work,['overhead','three-quarter'],density)
        if i in [13,14,15]:continue
        if i==1:
            focus=json.loads(bpy.context.scene['review_stations'])['main']
            for view in ['overhead','three-quarter']:
                clear();instance(work/'1.blend')
                rot=OVER if view=='overhead' else Vector((.99,0,1.24)).to_track_quat('Z','Y')
                center=Vector(focus[:3])+Vector((-.58,.03,.38));width=18.4
                vpos=center+(rot@X)*width*.35-(rot@Y)*width*.16+(rot@Z)*4.2
                instance(work/'0.blend',vpos,98)
                key=f"01-west-district-{view}"
                photo(work/f'{key}.png',center,rot,width,1600,1060)
                labels.append((key,'Lantern Rock  /  west district',view,width,.85,.875))
            continue
        clear();obj=instance(work/f'{i}.blend')
        coords=[THREE.inverted()@v.co for v in obj.data.vertices]
        lo,hi=kit.bounds(coords);mid=(lo+hi)*.5
        w,h=hi.x-lo.x,hi.y-lo.y
        gap=max(.49,.075*w);span=w+gap+1.9
        width=max(span*1.12,(h+.44)*1.65,5.0)
        subject_center=Vector((-span*.5+w*.5,0,0))
        obj.location=THREE@(subject_center-mid)
        ref=Vector((subject_center.x+w*.5+gap+.85,-min(width*.095,.85),0))
        instance(work/'0.blend',THREE@ref)
        key=Path(r['file']).stem
        photo(work/f'{key}.png',(0,0,0),THREE,width,1600,980)
        labels.append((key,r['name'],'three-quarter',width,.5+ref.x/width,min(.95,.5-ref.y/width*1600/980+1.0/width*1600/980+.04)))
    (work/'density.json').write_text(json.dumps(density))
    subprocess.run([shutil.which('python'),str(ROOT/'sheets.py'),str(work),group],check=True)
    clear()
    for i,x,y,az in GROUP_LAYOUT[group]:instance(work/f'{i}.blend',(x,y,0),az)
    x,y=PILOT[group]
    instance(work/'0.blend',(x,y,1.4),-11)
    photo(work/'frame.png',(0,0,0),OVER,30*1920/1080,1920,1080)
    (work/'labels.json').write_text(json.dumps(labels))
    subprocess.run([shutil.which('python'),str(ROOT/'sector_captions.py'),str(work),group],check=True)


def render_groups(groups):
    rows=json.loads((ROOT/'manifest.json').read_text())
    for group in groups:
        with tempfile.TemporaryDirectory(prefix='.kit-photo-',dir=ROOT) as tmp:
            work=Path(tmp)
            if group!='all':group_review(group,rows,work);continue
            density={}
            for i,r in [(0,None)]+[(r['id'],r) for r in rows]:
                if i:bpy.ops.wm.open_mainfile(filepath=str(ROOT/r['file']))
                else:kit.vanguard()
                density[f'{i:02d}-overhead']=kit.photograph(i,'overhead',work)
            (work/'density.json').write_text(json.dumps(density))
            subprocess.run([shutil.which('python'),str(ROOT/'sheets.py'),str(work),'all'],check=True)


def render_all():render_groups([*GROUPS,'all'])


if __name__=='__main__':render_groups(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [*GROUPS,'all'])
