"""Blender 5.1 background entry point. Rebuild the atlas, editable sources and Unity FBXs."""
from pathlib import Path
import base64, os, sys, tempfile, subprocess, shutil, json, math, collections
sys.dont_write_bytecode=True
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

sys.path.insert(0,str(Path(__file__).resolve().parent))
from paint_groups import from_args
GROUP=from_args(sys.argv)
ROOT=Path(__file__).resolve().parent
BLOCK=ROOT.parent/'blockout'
SLOT=ROOT.parents[3]
EXPORT=SLOT/'src/Asteroids3D/Assets/Visuals/Environment/Scenery/Shoal/Homestead'
ROWS=[r for r in json.loads((BLOCK/'manifest.json').read_text()) if r['id'] in GROUP.ids]
SIDE=4096
PAD=5
MATERIAL=GROUP.material
AXES=Matrix(((-1,0,0,0),(0,0,1,0),(0,1,0,0),(0,0,0,1)))
MAPS=('Base','Shadow','Light','Ink','Emission')


STENCILS={'Ram inspection saddle':'B3','Ram inspection saddle':'B3','Folded navigation dayboard':'N4','Claim recorder':'C','Cantilevered loading deck':'H8','Access leaf':'S2','Stepped head inspection plate':'17','Auger tail guard':'42',"Prospector's pressure cabin":'A3','Radio watch and switchgear':'R4',
          'Family kitchen and dayroom':'C5','Cargo wharf casting':'W4','Quay dispatch booth':'04','Guide access hood':'18',
          'Clipped reduction housing':'C2','Recovered power cassette':'76','Acquired courier bunk':'14','Converted pressure-can home':'7'}


def visibility_mesh(scene):
    from mathutils.bvhtree import BVHTree
    points=[];polys=[];starts={}
    for obj in scene.objects:
        mesh=obj.data;offset=len(points);starts[obj.name]=len(polys)
        points.extend(obj.matrix_world@v.co for v in mesh.vertices)
        polys.extend(tuple(offset+i for i in face.vertices) for face in mesh.polygons)
    return BVHTree.FromPolygons(points,polys),starts


def visible_chart(tree,start,faces,basis,lo,span,flip):
    import zlib
    pixel=1/224
    cols,rows=np.ceil(span/pixel).astype(int)+1
    indices={start+f.index for f in faces}
    sign=-1 if flip else 1
    origin=lo[0]*basis[0,:2]+sign*lo[1]*basis[1,:2]
    dx=basis[0,:2]*pixel;dy=basis[1,:2]*(sign*pixel)
    def exposed(i,j):
        x=origin[0]+i*dx[0]+j*dy[0];y=origin[1]+i*dx[1]+j*dy[1]
        return tree.ray_cast((x,y,100),(0,0,-1))[2] in indices
    # Exact silhouette samples near changes; interiors share a coarse cell.
    step=8
    coarse=np.array([[exposed(i+step/2,j+step/2) for i in range(0,cols,step)]
                     for j in range(0,rows,step)])
    neighbors=np.pad(coarse,1,mode='edge')
    boundary=np.zeros_like(coarse)
    for j in range(3):
        for i in range(3):boundary |= coarse!=neighbors[j:j+len(coarse),i:i+coarse.shape[1]]
    samples=coarse.repeat(step,0).repeat(step,1)[:rows,:cols].copy()
    for tile_y,tile_x in zip(*boundary.nonzero()):
        y0=int(tile_y)*step;x0=int(tile_x)*step
        for j in range(y0,min(rows,y0+step)):
            for i in range(x0,min(cols,x0+step)):samples[j,i]=exposed(i,j)
    return [int(cols),int(rows),base64.b64encode(zlib.compress(np.packbits(samples).tobytes())).decode()]


WALKS={
    'Lower residential terrace':('Lower door gallery','West stair foot'),
    'Upper residential terrace':('Upper door gallery','West stair foot'),
    'Back row bearing terrace':('Back terrace gallery','Back terrace head'),
    'Northern landing extension':('North notch gallery',),
    'Cargo wharf casting':('Crew access apron',),
}


def walking_routes(scene,ob,project):
    names=WALKS.get(ob.name,(ob.name,) if ob.name in {n for v in WALKS.values() for n in v} else ())
    routes=[]
    for name in names:
        walk=scene.objects[name]
        points=[walk.matrix_world@v.co for v in walk.data.vertices]
        path=[project((points[i+2]+points[i+3])*.5) for i in range(0,len(points),4)]
        routes.append(path)
    if ob.name=='Cargo wharf casting':
        routes.append([routes[0][-1],project(scene.objects['Dock capture shoe'].matrix_world.translation)])
    return routes


def geology(ob):
    world=[tuple(ob.matrix_world@v.co) for v in ob.data.vertices]
    polys=ob.data.polygons
    normals=[np.asarray((ob.matrix_world.to_3x3()@f.normal).normalized()) for f in polys]
    neighbors=collections.defaultdict(list)
    for f in polys:
        for key in f.edge_keys:neighbors[key].append(f.index)
    data={}
    for f in polys:
        breaks=[]
        for key in f.edge_keys:
            other=next((j for j in neighbors[key] if j!=f.index),None)
            if other is None:breaks.append(0);continue
            dot=np.dot(normals[f.index],normals[other])
            breaks.append(float(max(0,1-dot)) if normals[f.index][2]>=normals[other][2] else 0.)
        data[f.index]=[[world[k] for k in f.vertices],normals[f.index].tolist(),breaks]
    return data


def deck_edges(scene,row):
    names=(*WALKS,'Shore manifold plinth','Relay terrace','Water station • cut steel shoe','Refuge seat')
    if row['id']!=1:
        names=[ob.name for ob in scene.objects if ob.name.startswith(('Bolted bearing sill','Pump skid','Hydroponic pressure trough','Relay pedestal','Water skid','Racked planting tray','Hydraulic power skid','Rack bed sleeper','Cantilevered loading deck'))]
    outlines=[]
    for name in names:
        ob=scene.objects[name];face=max((f for f in ob.data.polygons if f.normal.z>.95),key=lambda f:f.area)
        outlines.append([tuple(ob.matrix_world@ob.data.vertices[k].co) for k in face.vertices])
    return outlines


def collect(row):
    bpy.ops.wm.open_mainfile(filepath=str(BLOCK/row['file']))
    charts=[]
    scene=bpy.context.scene;tree,starts=visibility_mesh(scene)
    for ob in sorted(bpy.context.scene.objects,key=lambda o:o.name):
        me=ob.data
        pts=np.array([tuple(ob.matrix_world@v.co) for v in me.vertices])
        a,b=np.linalg.eigh(np.cov(pts[:,:2].T))
        direction=b[:,-1]
        if direction[0]<0:direction=-direction
        if ob.name=='Folded navigation dayboard':direction=np.array([1.,0.])
        basis=np.array([[*direction,0],[-direction[1],direction[0],0],[0,0,1]])
        rock=geology(ob) if any(m.name=='Basalt' for m in me.materials) else None
        if GROUP.name=='Wrecks':
            from wreck_surfaces import shell_faces
            roles,lips=shell_faces(ob,pts)
        else:roles,lips={},{}
        pts=pts@basis.T
        normal_matrix=basis@np.asarray(ob.matrix_world.to_3x3().inverted().transposed())
        groups=collections.defaultdict(list)
        for f in me.polygons:
            n=normal_matrix@f.normal
            axis=np.argmax(np.abs(n))
            station=0
            if GROUP.name=='Wrecks' and ob.name.startswith(('Curved shell stringer','Rolled rib flange')):
                station=int((pts[list(f.vertices),0].mean()-pts[:,0].min())/2.5)
            groups[(f.material_index,int(axis),int(n[axis]>0),roles.get(f.index,''),station)].append(f)
        for (mi,axis,positive,role,station),faces in groups.items():
            mat=me.materials[mi].name
            if ob.name.startswith('Loaded ore') and GROUP.name=='SmallCraft':mat='Ore'
            coords=pts[:,[(axis+1)%3,(axis+2)%3]].copy()
            if axis!=2:coords=pts[:,[1-axis,2]].copy()
            if not positive:coords[:,0]*=-1
            mark_material='Patch' if ob.name in ('Stepped head inspection plate','Access leaf') else 'Hull'
            letter=STENCILS.get(ob.name) if axis==2 and positive and mat==mark_material else None
            flip=bool(letter or (row['id']==2 and ob.name=='Housing over forepeak' and axis==2 and positive and mat=='Hull'))
            if flip:coords[:,1]*=-1
            poly=[coords[list(f.vertices)] for f in faces]
            vertices=np.concatenate(poly)
            rotation=None
            if GROUP.name in ('Mining','SmallCraft','Wrecks') and axis!=2 and mat!='Basalt':
                # Fit the side chart to an inclined stay or cable rather than reserving its empty corners.
                direction=np.linalg.eigh(np.cov(vertices.T))[1][:,-1]
                local=np.array([direction,[-direction[1],direction[0]]]).T
                rotated=vertices@local
                if np.prod(np.ptp(rotated,axis=0))<.75*np.prod(np.ptp(vertices,axis=0)):
                    poly=[q@local for q in poly];vertices=rotated;rotation=local
            lo=vertices.min(axis=0); span=np.maximum(vertices.max(axis=0)-lo,1e-6)
            visible=None
            if axis==2 and positive and (min(span)>.45 or ob.name.startswith('Bent face offcut')) and mat not in ('Basalt','Glass','Roof glass'):
                visible=visible_chart(tree,starts[ob.name],faces,basis,lo,span,flip)
            drum=None
            if ob.name in ('Severed machine deck','Clipped reduction housing') and axis==2 and positive:
                sprocket=scene.objects['Closed drive sprocket']
                drum=basis[:2,:2]@np.asarray(sprocket.matrix_world.translation)[:2]
                if letter:drum[1]*=-1
                drum=(drum-lo).tolist()
            def project(world):
                xy=basis[:2,:2]@np.asarray(world)[:2]
                if letter:xy[1]*=-1
                return (xy-lo).tolist()
            routes=walking_routes(scene,ob,project) if row['id']==1 and axis==2 and positive else []
            slopes=[round(float((ob.matrix_world.to_3x3()@f.normal).normalized().z),3) for f in faces] if mat=='Basalt' else []
            extra={}
            if GROUP.name=='Wrecks':
                extra.update(role=role,center=list(ob.matrix_world.translation))
                if role:
                    keys={k for f in faces for k in f.edge_keys if k in lips}
                    def local_edge(key):
                        q=coords[list(key)]
                        return ((q@rotation if rotation is not None else q)-lo).round(6).tolist()
                    extra['lips']=[[local_edge(key),lips[key]] for key in sorted(keys)]

            if (row['id'] in (2,7,8,9,10,11,12) or GROUP.name in ('SmallCraft','Wrecks')) and axis==2 and positive:
                basis2=basis[:2,:2].copy()
                if flip:basis2[1]*=-1
                extra['world_xy']=[(lo@basis2).tolist(),*basis2.tolist()]
            if row['id']==7 and ob.name.startswith('Cargo sling mesh') and 'world_xy' not in extra:
                vertices=np.concatenate([list(f.vertices) for f in faces])
                q=coords[vertices]-lo
                xy=(pts[vertices]@basis)[:,:2]
                linear=np.linalg.lstsq(np.column_stack((q,np.ones(len(q)))),xy,rcond=None)[0]
                extra['world_xy']=linear[[2,0,1]].tolist()
            if row['id']==7 and ob.name.startswith('Cargo sling mesh'):
                xy=(pts@basis)[:,:2]
                extra['cord_axis']=int(np.argmax(np.ptp(xy,axis=0)))
            if row['id'] in range(8,13):
                extra['center']=list(ob.matrix_world.translation)
            if GROUP.name=='SmallCraft':
                extra['center']=list(ob.matrix_world.translation)
                if mat=='Ore':extra['ore_faces']=[rock[f.index][:2] for f in faces]
            if mat=='Basalt':
                extra['stone']=[rock[f.index] for f in faces]
                extra['pads']=deck_edges(scene,row)
            if row['id']==18 and axis==2 and positive:
                # In-plane coordinates relative to the removable gearbox cover.
                lid=scene.objects['Split gearbox lid']
                lid_points=np.array([tuple(lid.matrix_world@v.co)[:2] for v in lid.data.vertices])
                direction=np.linalg.eigh(np.cov(lid_points.T))[1][:,-1]
                if direction[1]<0:direction=-direction
                lid_origin=lid_points.mean(0)
                local_origin=np.array(project(lid_origin))
                extra['cover_axes']=[local_origin.tolist(),(np.array(project(lid_origin+direction))-local_origin).tolist()]
            charts.append(dict(**extra,routes=routes,slopes=slopes,drum=drum,visible=visible,letter=letter,id=row['id'],obj=ob.name,mat=mat,axis=axis,positive=positive,
                span=span.tolist(),faces=[(f.index,(v-lo).round(6).tolist()) for f,v in zip(faces,poly)]))
    return charts


def pack(charts):
    global SIDE
    densities=(104,96,88,80,72,64,56,48) if GROUP.name=='Homestead' else range(56,41,-1)
    attempts=((2048,56),(4096,56)) if GROUP.name=='SmallCraft' else [(4096,d) for d in densities]
    for SIDE,density in attempts:
        for c in charts:
            c['density']=GROUP.rock_density if c['mat']=='Basalt' else density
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
        else:
            for c in charts:c['side']=SIDE
            return density
    raise ValueError('Chart packing exceeded 4096')


def image_path(layer):return EXPORT/f'{GROUP.prefix}_{layer}.png'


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


def set_uv(row,charts,records=()):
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
        if image.filepath and image.name.startswith(GROUP.prefix+'_'):
            image.filepath='//'+os.path.relpath(bpy.path.abspath(image.filepath),ROOT).replace(os.sep,'/')
    if GROUP.name!='Homestead':
        bpy.context.scene['paint_stencils']=json.dumps([r for r in records if r[0]==row['id']])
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


def existing_charts(row,select):
    charts=[c for c in collect(row) if select(c)]
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/(row['name']+'.blend')))
    for c in charts:
        mesh=bpy.data.objects[c['obj']].data;uv=mesh.uv_layers['PaintUV'].data
        local=[];atlas=[]
        for idx,coords in c['faces']:
            local.extend(coords);atlas.extend(tuple(uv[j].uv) for j in mesh.polygons[idx].loop_indices)
        local=np.asarray(local);atlas=np.asarray(atlas)*SIDE;atlas[:,1]=SIDE-atlas[:,1]
        dim=int(np.argmax(np.ptp(local,axis=0)));lo=np.argmin(local[:,dim]);hi=np.argmax(local[:,dim])
        den=round((atlas[hi,dim]-atlas[lo,dim])/(local[hi,dim]-local[lo,dim]))
        origin=np.rint(np.mean(atlas-local*den-PAD-.5,axis=0)).astype(int)
        assert np.max(abs(atlas-local*den-origin-PAD-.5))<.001,(row['name'],c['obj'])
        c['density']=den;c['x'],c['y']=map(int,origin)
        c['w'],c['h']=[max(2,math.ceil(k*den)+1)+2*PAD for k in c['span']]
    return charts


def retouch_homes():
    if GROUP.name!='Homes':raise ValueError('Select the homes group')
    from paint_groups import hall_correction,retouch_chart
    hall_only='--hall-correction' in sys.argv
    charts=sum((existing_charts(r,hall_correction if hall_only else retouch_chart)
                for r in ROWS if r['id'] in ((2,) if hall_only else (2,6,7))),[])
    with tempfile.TemporaryDirectory(dir=ROOT) as d:
        src=Path(d)/'charts.json';src.write_text(json.dumps(charts,separators=(',',':')))
        subprocess.run([shutil.which('python'),'-u',str(ROOT/'paint_charts.py'),str(src),str(EXPORT),
                        '--group','homes','--hall-correction' if hall_only else '--homes-finishes'],check=True)
        marks=json.loads(src.with_name('lettering.json').read_text())
    if hall_only:return
    row=next(r for r in ROWS if r['id']==2);path=ROOT/(row['name']+'.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path))
    bpy.context.scene['paint_stencils']=json.dumps([m for m in marks if m[0]==2])
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True)


def repair_cloth_and_cargo():
    global SIDE
    if GROUP.name!='SmallCraft':raise ValueError('Select the smallcraft group')
    SIDE=2048
    def selected(c):
        tag=c['obj'].split('.')[0]
        return (c['id']==29 and c['axis']==2 and c['positive'] and tag in
                ('Reclaimed berth identification panel','Replacement lower edge')) or (
                c['id']==30 and tag in ('Freight container','Upper freight container','Container end casting'))
    charts=sum((existing_charts(r,selected) for r in ROWS if r['id'] in (29,30)),[])
    for c in charts:c['side']=SIDE
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/'Lantern String.blend'))
    boxes=[]
    for obj in bpy.context.scene.objects:
        if not obj.name.startswith('Industrial worklight housing'):continue
        me=obj.data;uv=me.uv_layers['PaintUV'].data
        for f in me.polygons:
            xy=np.asarray([uv[j].uv[:] for j in f.loop_indices])*SIDE;xy[:,1]=SIDE-xy[:,1]
            boxes.append([*np.floor(xy.min(0)-2).astype(int).tolist(),*np.ceil(xy.max(0)+2).astype(int).tolist()])
    with tempfile.TemporaryDirectory(dir=ROOT) as work:
        path=Path(work)/'charts.json';path.write_text(json.dumps(charts,separators=(',',':')))
        path.with_name('reflectors.json').write_text(json.dumps(boxes))
        subprocess.run([shutil.which('python'),str(ROOT/'paint_charts.py'),str(path),str(EXPORT),
                        '--group','smallcraft','--craft-repairs'],check=True)


def main():
    if '--craft-repairs' in sys.argv:return repair_cloth_and_cargo()
    if '--homes-finishes' in sys.argv or '--hall-correction' in sys.argv:return retouch_homes()
    if '--stone-and-winch' in sys.argv and GROUP.name!='Homestead':raise ValueError('The selective pass belongs to Homestead')
    EXPORT.mkdir(exist_ok=True,parents=True)
    charts=sum((collect(r) for r in ROWS),[])
    density=pack(charts)
    if '--maps-only' in sys.argv:
        for row in ROWS:
            bpy.ops.wm.open_mainfile(filepath=str(ROOT/(row['name']+'.blend')))
            for c in (c for c in charts if c['id']==row['id']):
                mesh=bpy.data.objects[c['obj']].data;uv=mesh.uv_layers['PaintUV'].data
                for idx,coords in c['faces']:
                    atlas=np.asarray([uv[k].uv[:] for k in mesh.polygons[idx].loop_indices])*SIDE
                    atlas[:,1]=SIDE-atlas[:,1]
                    expected=np.asarray(coords)*c['density']+[c['x']+PAD+.5,c['y']+PAD+.5]
                    if not np.allclose(atlas,expected,rtol=0,atol=.001):
                        raise ValueError(f"{row['name']}: fresh packing differs from saved UVs on {c['obj']}. Use a matching layout.")
    print('ATLAS',SIDE,'pixels;',density,'metal;',GROUP.rock_density,'rock;',len(charts),'charts',flush=True)
    with tempfile.TemporaryDirectory(dir=ROOT) as d:
        src=Path(d)/'charts.json';src.write_text(json.dumps(charts,separators=(',',':')))
        args=[shutil.which('python'),str(ROOT/'paint_charts.py'),str(src),str(EXPORT),'--group',GROUP.name]
        if '--stone-and-winch' in sys.argv:args.append('--stone-and-winch')
        subprocess.run(args,check=True)
        records=json.loads(src.with_name('lettering.json').read_text()) if GROUP.name!='Homestead' else []
    if '--maps-only' in sys.argv or '--stone-and-winch' in sys.argv:return
    for row in ROWS:
        set_uv(row,[c for c in charts if c['id']==row['id']],records)
        export(row)


if __name__=='__main__':main()
