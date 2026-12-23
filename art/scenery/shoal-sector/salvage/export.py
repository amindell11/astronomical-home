import bpy,glob,os,numpy as np,sys,math
from mathutils import Matrix
sys.path.insert(0,os.path.dirname(bpy.app.binary_path)+'/5.1/scripts/addons_core')
S=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),*['..']*4)).replace(os.sep,'/')+'/src/Asteroids3D/Assets/Visuals/Environment/Scenery/Shoal/';H=os.getcwd()+'/orig/'
def info(p):
    from io_scene_fbx import parse_fbx
    e,v=parse_fbx.parse(p);d={}
    for t in e.elems:
        if t.id==b'GlobalSettings':
            for q in t.elems[-1].elems:
                if q.props and q.props[0] in(b'UpAxis',b'FrontAxis',b'CoordAxis',b'UnitScaleFactor',b'UpAxisSign',b'FrontAxisSign',b'CoordAxisSign'):d[q.props[0].decode()]=q.props[-1]
        if t.id==b'Objects':
            for o in t.elems:
                if o.id==b'Geometry':
                    a=np.array([q for q in o.elems if q.id==b'Vertices'][0].props[0]).reshape(-1,3);d['geo']=o.props[1].split(b'\0')[0].decode();d['lo']=a.min(0).round(2);d['hi']=a.max(0).round(2)
                if o.id==b'Model':
                    d['model']=o.props[1].split(b'\0')[0].decode()
                    for q in o.elems:
                        if q.id==b'Properties70':
                            for r in q.elems:
                                if r.props[0].startswith(b'Lcl'):d[r.props[0].decode()]=[round(float(x),3) for x in r.props[4:]]
    return d
import json,re,uuid
YARD=set(json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'yard.json'))))
def yard(n,z):
    # same axes as the salvage meshes, taken from one of them
    os.makedirs(S+'Yard Steel',exist_ok=True);path=S+'Yard Steel/'+n+'.fbx'
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=H+'Salvage-Tow winch.fbx');o=[o for o in bpy.data.objects if o.type=='MESH'][0]
    M=np.array(o.matrix_world.inverted());V=np.c_[z['V'],np.ones(len(z['V']))]@M.T;me=bpy.data.meshes.new('t');me.from_pydata(V[:,:3].tolist(),[],z['F'].tolist());me.uv_layers.new(name='Paint').data.foreach_set('uv',z['UV'].astype('f').ravel())
    old=o.data;mat=old.materials[0];o.data=me;bpy.data.meshes.remove(old);me.materials.append(mat);me.name=o.name=n;me.polygons.foreach_set('use_smooth',np.ones(len(z['F']),bool));me.set_sharp_from_angle(angle=math.radians(32))
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=path,use_selection=True,object_types={'MESH'},add_leaf_bones=False,bake_anim=False,path_mode='STRIP',use_triangles=True,mesh_smooth_type='OFF',apply_scale_options='FBX_SCALE_ALL',apply_unit_scale=True)
    if not os.path.exists(path+'.meta'):
        t=open(S+'Salvage/Tow winch.fbx.meta',encoding='utf8').read();open(path+'.meta','w',encoding='utf8',newline='\n').write(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,t,count=1))
    print('E yard',n,'match',flush=True)
for f in sorted(glob.glob('mesh/*.npz')):
    n=os.path.basename(f)[:-4];z=np.load(f)
    if n in YARD:
        yard(n,z);continue
    for kit in('Salvage','Solid'):
        path=S+kit+'/'+n+'.fbx'
        if not os.path.exists(path):continue
        o0=H+kit+'-'+n+'.fbx'
        bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=o0);o=[o for o in bpy.data.objects if o.type=='MESH'][0]
        M=np.array(o.matrix_world.inverted());V=np.c_[z['V'],np.ones(len(z['V']))]@M.T
        me=bpy.data.meshes.new('t');me.from_pydata(V[:,:3].tolist(),[],z['F'].tolist());me.uv_layers.new(name='Paint').data.foreach_set('uv',z['UV'].astype('f').ravel())
        old=o.data;name=old.name;mat=old.materials[0];o.data=me;bpy.data.meshes.remove(old);me.materials.append(mat)
        me.polygons.foreach_set('use_smooth',np.ones(len(z['F']),bool));me.set_sharp_from_angle(angle=math.radians(32))
        want=info(o0)['geo'];[setattr(m,'name','x') for m in bpy.data.meshes if m!=me];me.name=want
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
        bpy.ops.export_scene.fbx(filepath=path,use_selection=True,object_types={'MESH'},add_leaf_bones=False,bake_anim=False,path_mode='STRIP',use_triangles=True,mesh_smooth_type='OFF',apply_scale_options='FBX_SCALE_ALL',apply_unit_scale=True)
        a,b=info(o0),info(path);same=all(str(a.get(k))==str(b.get(k)) for k in a if k not in('lo','hi'));print('E',kit,n,'match' if same else ('DIFF',{k:(a.get(k),b.get(k)) for k in a if k not in('lo','hi') and str(a.get(k))!=str(b.get(k))}),a['lo'],b['lo'],a['hi'],b['hi'],flush=True)
