"""Blender 5.1 background entry point. Rebuild the atlas, editable sources and Unity FBXs."""
from pathlib import Path
import base64, os, sys, tempfile, subprocess, shutil, json, math, collections
sys.dont_write_bytecode=True
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

ROOT=Path(__file__).resolve().parent
BLOCK=ROOT.parent/'blockout'
SLOT=ROOT.parents[3]
EXPORT=SLOT/'src/Asteroids3D/Assets/Visuals/Environment/Scenery/Shoal/Homestead'
ROWS=[r for r in json.loads((BLOCK/'manifest.json').read_text()) if r['id'] in (1,14,18,31)]
SIDE=4096
PAD=5
MATERIAL="Shoal Homestead Paint"
AXES=Matrix(((-1,0,0,0),(0,0,1,0),(0,1,0,0),(0,0,0,1)))
MAPS=('Base','Shadow','Light','Ink','Emission')


STENCILS={'Cargo wharf casting':'W4','Quay dispatch booth':'04','Guide access hood':'18',
          'Clipped reduction housing':'C2','Recovered power cassette':'76','Acquired courier bunk':'14','Converted pressure-can home':'7'}


def visible_chart(scene,deps,obj,faces,basis,lo,span,flip):
    # The highest surface records which texels are exposed around real fittings and footprints.
    cols,rows=np.maximum(3,np.ceil(span*18).astype(int))
    samples=np.zeros((rows,cols),dtype=np.uint8)
    indices={f.index for f in faces}
    for j in range(rows):
        y=lo[1]+(j+.5)/rows*span[1]
        origin=np.array([lo[0],-y if flip else y]) @ basis[:2,:2]
        step=basis[0,:2]*span[0]/cols
        for i in range(cols):
            xy=origin+(i+.5)*step
            hit,_,_,idx,other,_=scene.ray_cast(deps,Vector((*xy,100)),Vector((0,0,-1)))
            samples[j,i]=hit and other==obj and idx in indices
    return [cols.item(),rows.item(),base64.b64encode(np.packbits(samples).tobytes()).decode()]


def collect(row):
    bpy.ops.wm.open_mainfile(filepath=str(BLOCK/row['file']))
    charts=[]
    scene=bpy.context.scene;deps=bpy.context.evaluated_depsgraph_get()
    for ob in sorted(bpy.context.scene.objects,key=lambda o:o.name):
        me=ob.data
        pts=np.array([tuple(ob.matrix_world@v.co) for v in me.vertices])
        a,b=np.linalg.eigh(np.cov(pts[:,:2].T))
        direction=b[:,-1]
        if direction[0]<0:direction=-direction
        basis=np.array([[*direction,0],[-direction[1],direction[0],0],[0,0,1]])
        pts=pts@basis.T
        normal_matrix=basis@np.asarray(ob.matrix_world.to_3x3().inverted().transposed())
        groups=collections.defaultdict(list)
        for f in me.polygons:
            n=normal_matrix@f.normal
            axis=np.argmax(np.abs(n))
            groups[(f.material_index,int(axis),int(n[axis]>0))].append(f)
        for (mi,axis,positive),faces in groups.items():
            mat=me.materials[mi].name
            coords=pts[:,[(axis+1)%3,(axis+2)%3]].copy()
            if axis!=2:coords=pts[:,[1-axis,2]].copy()
            if not positive:coords[:,0]*=-1
            letter=STENCILS.get(ob.name) if axis==2 and positive and mat=='Hull' else None
            if letter:coords[:,1]*=-1
            poly=[coords[list(f.vertices)] for f in faces]
            vertices=np.concatenate(poly)
            lo=vertices.min(axis=0); span=np.maximum(vertices.max(axis=0)-lo,1e-6)
            visible=None
            if axis==2 and positive and (min(span)>.45 or ob.name.startswith('Bent face offcut')) and mat not in ('Basalt','Glass','Roof glass'):
                visible=visible_chart(scene,deps,ob,faces,basis,lo,span,bool(letter))
            drum=None
            if ob.name in ('Severed machine deck','Clipped reduction housing') and axis==2 and positive:
                sprocket=scene.objects['Closed drive sprocket']
                drum=basis[:2,:2]@np.asarray(sprocket.matrix_world.translation)[:2]
                if letter:drum[1]*=-1
                drum=(drum-lo).tolist()
            charts.append(dict(drum=drum,visible=visible,letter=letter,id=row['id'],obj=ob.name,mat=mat,axis=axis,positive=positive,
                span=span.tolist(),faces=[(f.index,(v-lo).round(6).tolist()) for f,v in zip(faces,poly)]))
    return charts


def pack(charts):
    for density in (104,96,88,80,72,64,56,48):
        for c in charts:
            c['density']=15 if c['mat']=='Basalt' else density
            c['w'],c['h']=[max(2,math.ceil(k*c['density'])+1)+2*PAD for k in c['span']]
        shelves=[]
        for c in sorted(charts,key=lambda c:(-c['h'],-c['w'])):
            w,h=c['w'],c['h']
            shelf=next((s for s in shelves if s[0]+w<=SIDE and s[2]>=h),None)
            if shelf is None:
                y=sum(s[2] for s in shelves)
                if y+h>SIDE or w>SIDE:break
                shelf=[0,y,h];shelves.append(shelf)
            c['x'],c['y']=shelf[:2];shelf[0]+=w
        else:return density
    raise ValueError('Chart packing exceeded 4096')


def image_path(layer):return EXPORT/f'Shoal_Homestead_{layer}.png'


def paint_material():
    m=bpy.data.materials.new(MATERIAL);m.use_nodes=True
    nodes=m.node_tree.nodes;links=m.node_tree.links
    shader=nodes.get('Principled BSDF');shader.inputs['Roughness'].default_value=.91
    def mix(label,operation,base,mask,color,strength):
        node=nodes.new('ShaderNodeMixRGB');node.label=label;node.blend_type=operation
        links.new(base,node.inputs[1]);node.inputs[2].default_value=(*color,1)
        weight=nodes.new('ShaderNodeMath');weight.operation='MULTIPLY';weight.inputs[1].default_value=strength
        links.new(mask,weight.inputs[0]);links.new(weight.outputs[0],node.inputs[0]);return node.outputs[0]
    maps={}
    for name in MAPS:
        node=nodes.new('ShaderNodeTexImage');node.label=name;node.image=bpy.data.images.load(str(image_path(name)))
        node.image.colorspace_settings.name='sRGB' if name=='Base' else 'Non-Color'
        maps[name]=node.outputs['Color']
    col=mix('Pocket shadows','MIX',maps['Base'],maps['Shadow'],(0,0,0),.58)
    col=mix('Rubbed edges','MIX',col,maps['Light'],(.52,.42,.27),.48)
    col=mix('Seam ink','MIX',col,maps['Ink'],(.017,.013,.012),.80)
    links.new(col,shader.inputs['Base Color'])
    emission=nodes.new('ShaderNodeVectorMath');emission.operation='MULTIPLY';emission.label='Amber lamp tint'
    emission.inputs[1].default_value=(1,.31855,.01370)
    links.new(maps['Emission'],emission.inputs[0]);links.new(emission.outputs[0],shader.inputs['Emission Color'])
    shader.inputs['Emission Strength'].default_value=.65
    for node in nodes:
        if node.type=='TEX_IMAGE':
            node.location=(-950,400-MAPS.index(node.label)*250)
    return m


def set_uv(row,charts):
    bpy.ops.wm.open_mainfile(filepath=str(BLOCK/row['file']))
    mat=paint_material()
    for c in charts:
        ob=bpy.data.objects[c['obj']];me=ob.data
        if not me.get('homestead_uv'):
            while me.uv_layers:me.uv_layers.remove(me.uv_layers[0])
            me.uv_layers.new(name='PaintUV');me['homestead_uv']=True
        uv=me.uv_layers.active.data
        for idx,coords in c['faces']:
            pix=np.asarray(coords)*c['density']+[c['x']+PAD+.5,c['y']+PAD+.5]
            for li,(u,v) in zip(me.polygons[idx].loop_indices,pix):
                uv[li].uv=(u/SIDE,1-v/SIDE)
    for ob in bpy.context.scene.objects:
        ob.data.materials.clear();ob.data.materials.append(mat)
        for f in ob.data.polygons:f.material_index=0
    for image in bpy.data.images:
        if image.filepath and image.name.startswith('Shoal_Homestead_'):
            image.filepath='//'+os.path.relpath(bpy.path.abspath(image.filepath),ROOT).replace(os.sep,'/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/(row['name']+'.blend')),relative_remap=False,compress=True)


def export(row):
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/(row['name']+'.blend')))
    objects=list(bpy.context.scene.objects)
    assert all(o.data.uv_layers.keys()==['PaintUV'] and o.data.materials[0].name==MATERIAL for o in objects)
    assert all(i.has_data or Path(bpy.path.abspath(i.filepath)).is_file() for i in bpy.data.images if i.filepath)
    bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.object.join();ob=bpy.context.object
    ob.data.transform(AXES@ob.matrix_world);ob.matrix_world=Matrix.Identity(4)
    ob.name=row['name'];ob.data.name=row['name']
    me=ob.data;me.calc_loop_triangles()
    # Freeze Blender's tessellation so FBX preserves the same diagonal and corner UVs.
    corner_uv=me.uv_layers.active.data
    tris=[tuple(t.vertices) for t in me.loop_triangles]
    loops=[i for t in me.loop_triangles for i in t.loops]
    uv=[tuple(corner_uv[i].uv) for i in loops]
    normals=[tuple(me.corner_normals[i].vector) for i in loops]
    tri_mesh=bpy.data.meshes.new(row['name']+' triangles')
    tri_mesh.from_pydata([tuple(v.co) for v in me.vertices],[],tris)
    tri_mesh.materials.append(me.materials[0])
    tri_mesh.uv_layers.new(name='PaintUV').data.foreach_set('uv',np.asarray(uv,dtype='f').ravel())
    tri_mesh.normals_split_custom_set(normals);ob.data=me=tri_mesh
    expected=np.asarray([tuple(v.co) for v in me.vertices])
    def measure_uv(mesh):
        mesh.calc_loop_triangles()
        uvs=mesh.uv_layers.active.data
        def signature(t):
            a=sorted(tuple(round(f,5) for f in uvs[k].uv) for k in t.loops)
            return tuple(a)
        return collections.Counter(signature(t) for t in mesh.loop_triangles)
    signature=measure_uv(me)
    path=EXPORT/(row['name']+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,
        mesh_smooth_type='OFF',add_leaf_bones=False,bake_anim=False,path_mode='STRIP',use_triangles=True)
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False)
    ob,=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert ob.data.materials.keys()==[MATERIAL] and ob.data.uv_layers.keys()==['PaintUV']
    assert measure_uv(ob.data)==signature,(row['name'],'UV round trip')
    points=[ob.matrix_world@v.co for v in ob.data.vertices];tree=KDTree(len(points))
    for i,p in enumerate(points):tree.insert(p,i)
    tree.balance()
    error=max(tree.find(p)[2] for p in expected)
    assert error<.001,(row['name'],error)
    dims=np.ptp(np.array(points),axis=0)
    ref=row['dimensions'];assert np.allclose(dims,[ref[k] for k in ('x','z','y')],atol=.001)
    assert len(ob.data.polygons)==row['triangles'],(row['name'],len(ob.data.polygons))
    print('REIMPORT OK',row['name'],dims,'maximum vertex error',error,flush=True)


def main():
    EXPORT.mkdir(exist_ok=True,parents=True)
    charts=sum((collect(r) for r in ROWS),[])
    density=pack(charts)
    print('ATLAS',density,'metal; 15 rock;',len(charts),'charts',flush=True)
    with tempfile.TemporaryDirectory(dir=ROOT) as d:
        src=Path(d)/'charts.json';src.write_text(json.dumps(charts,separators=(',',':')))
        subprocess.run([shutil.which('python'),str(ROOT/'paint_charts.py'),str(src),str(EXPORT)],check=True)
    for row in ROWS:
        set_uv(row,[c for c in charts if c['id']==row['id']])
        export(row)


if __name__=='__main__':main()
