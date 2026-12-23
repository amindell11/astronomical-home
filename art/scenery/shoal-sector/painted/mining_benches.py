"""Clip coincident scenery skins in place. Use --small-craft for the eight ship and filler sources."""
from pathlib import Path
import json,sys,tempfile,subprocess,shutil
import numpy as np

ROOT=Path(__file__).resolve().parent
BLOCK=ROOT.parent/'blockout'
DRESSING={'Drill-and-split socket','Split basalt spoil','Sheared bench nose'}


def cut_plan(rocks,include_internal=False):
    import shapely
    from shapely import STRtree,Polygon
    owners=[];faces=[];verts=[];tri=[]
    for name,item in sorted(rocks.items()):
        v=np.asarray(item['v'])
        for face,*ix in item['t']:
            owners.append(name);faces.append(face);verts.append(ix);tri.append(v[ix])
    tri=np.array(tri);n=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1.e-16)
    cuts={};count=0
    for axis in range(3):
        ix=np.where(np.argmax(abs(n),axis=1)==axis)[0]
        poly=shapely.polygons(np.delete(tri[ix],axis,axis=2))
        a,b=STRtree(poly).query(poly);use=a<b;a,b=a[use],b[use];A,B=ix[a],ix[b]
        gap=np.max(abs(np.einsum('ijk,ik->ij',tri[B]-tri[A,:1],n[A])),axis=1)
        use=(np.sum(n[A]*n[B],axis=1)>.99994)&(gap<.0025);a,b,A,B=a[use],b[use],A[use],B[use]
        ar=shapely.area(shapely.intersection(poly[a],poly[b]))
        for j in np.where(ar>1.e-8)[0]:
            k,l=int(A[j]),int(B[j])
            if owners[k]==owners[l] and (not include_internal or faces[k]==faces[l]):continue
            behind,cover=l,poly[a[j]]
            if include_internal and np.dot(tri[l].mean(0)-tri[k].mean(0),n[k])>.00001:
                behind,cover=k,poly[b[j]]
            cuts.setdefault(behind,[]).append(cover)
            count+=int(ar[j]>.00005)
    plan={};area=0
    for k,over in cuts.items():
        axis=int(np.argmax(abs(n[k])));q=np.delete(tri[k],axis,axis=1);src=Polygon(q)
        rest=src.difference(shapely.union_all(over));frac=rest.area/src.area
        if frac>1-1.e-7:continue
        area+=(src.area-rest.area)/abs(n[k,axis]);survivors=[]
        if rest.area>2.e-7 and frac>1.e-5:
            for f in shapely.get_parts(shapely.constrained_delaunay_triangles(rest)):
                if f.area<2.e-7:continue
                xy=np.array(f.exterior.coords[:3]);weights=(xy-q[0])@np.linalg.inv(np.stack((q[1]-q[0],q[2]-q[0])))
                bary=np.column_stack((1-weights.sum(1),weights));P=bary@tri[k]
                if np.dot(np.cross(P[1]-P[0],P[2]-P[0]),n[k])<0:bary=bary[::-1]
                survivors.append(bary.tolist())
        plan.setdefault(owners[k],{}).setdefault(str(faces[k]),[]).append([verts[k],survivors])
    return {'pairs':count,'area':area,'plan':plan}


def rock_data(scene,all_meshes=False):
    out={}
    for ob in scene.objects:
        if not all_meshes and not ob.name.startswith('Exposed Shoal basalt'):continue
        m=ob.data;m.calc_loop_triangles()
        out[ob.name]={'v':[tuple(ob.matrix_world@v.co) for v in m.vertices],
                      't':[[t.polygon_index,*t.vertices] for t in m.loop_triangles]}
    return out


def plan_for(scene,folder,all_meshes=False):
    src=folder/'cut.json';src.write_text(json.dumps(rock_data(scene,all_meshes)))
    subprocess.run([shutil.which('python'),str(Path(__file__).resolve()),'--plan',str(src)]+(['--all-meshes'] if all_meshes else []),check=True)
    return json.loads(src.read_text())


def trim_mesh(ob,plan):
    import bpy
    old=ob.data;old.calc_loop_triangles()
    pts=[v.co[:] for v in old.vertices];keys={tuple(np.round(v,6)):i for i,v in enumerate(pts)}
    tris={}
    for t in old.loop_triangles:tris.setdefault(t.polygon_index,[]).append(t)
    polygons=[];mats=[];smooth=[];normals=[]
    for f in old.polygons:
        edits={tuple(ix):new for ix,new in plan.get(str(f.index),[])}
        out=[]
        if not edits:
            out.append(f.vertices[:]);normals.extend([old.corner_normals[i].vector[:] for i in f.loop_indices])
        else:
            for t in tris[f.index]:
                p=np.array([pts[i] for i in t.vertices])
                for weights in edits.get(t.vertices[:],[np.eye(3)]):
                    face=[]
                    for v in np.asarray(weights)@p:
                        key=tuple(np.round(v,6))
                        if key not in keys:keys[key]=len(pts);pts.append(v.tolist())
                        face.append(keys[key])
                    if len(set(face))==3:
                        out.append(face);corners=np.array([old.corner_normals[i].vector[:] for i in t.loops])
                        mixed=np.asarray(weights)@corners
                        normals.extend(mixed/np.maximum(np.linalg.norm(mixed,axis=1,keepdims=True),1.e-15))
        polygons.extend(out);mats.extend([f.material_index]*len(out));smooth.extend([f.use_smooth]*len(out))
    used=sorted(set(i for f in polygons for i in f));index={v:i for i,v in enumerate(used)}
    m=bpy.data.meshes.new(old.name+' cut');m.from_pydata([pts[i] for i in used],[],[[index[i] for i in f] for f in polygons])
    for mat in old.materials:m.materials.append(mat)
    m.polygons.foreach_set('material_index',np.array(mats,'i'));m.polygons.foreach_set('use_smooth',np.array(smooth,bool))
    m.normals_split_custom_set(normals)
    name=old.name;ob.data=m;bpy.data.meshes.remove(old);m.name=name;m.update()


def clean():
    import bpy
    from collections import Counter
    manifest=BLOCK/'manifest.json';rows=json.loads(manifest.read_text())
    wrecks='--wrecks' in sys.argv
    small='--small-craft' in sys.argv or wrecks
    ids=tuple(range(19,26)) if wrecks else (13,15,16,26,27,28,29,30) if small else (8,10,11)
    with tempfile.TemporaryDirectory(dir=ROOT) as d:
        folder=Path(d);staged=[]
        for r in rows:
            if r['id'] not in ids:continue
            src=BLOCK/r['file'];bpy.ops.wm.open_mainfile(filepath=str(src));sc=bpy.context.scene
            data=plan_for(sc,folder,small);removed=Counter();tri=Counter()
            for ob in list(sc.objects):
                tag=ob.name.split('.')[0]
                if tag in DRESSING:
                    ob.data.calc_loop_triangles();removed[tag]+=1;tri[tag]+=len(ob.data.loop_triangles)
                    bpy.data.objects.remove(ob,do_unlink=True)
                elif ob.name in data['plan']:trim_mesh(ob,data['plan'][ob.name])
            if not removed and not data['pairs']:
                print('CLEAR',r['name'],flush=True);continue
            post=plan_for(sc,folder,small);assert post['pairs']==0,(r['name'],post['pairs'])
            total=0;pts=[]
            for ob in sc.objects:
                ob.data.calc_loop_triangles();total+=len(ob.data.loop_triangles)
                pts.extend([tuple(ob.matrix_world@v.co) for v in ob.data.vertices])
            assert np.allclose(np.ptp(pts,axis=0),[r['dimensions'][k] for k in 'xyz'],atol=.001)
            print('CLEAN',r['name'],r['triangles'],total,dict(removed),dict(tri),'overlaps',data['pairs'],post['pairs'],'area',data['area'],flush=True)
            r['triangles']=total;bpy.context.preferences.filepaths.save_version=0
            dest=folder/src.name;bpy.ops.wm.save_as_mainfile(filepath=str(dest),relative_remap=False,compress=True);staged.append((dest,src))
        if staged:
            for dest,src in staged:dest.replace(src)
            manifest.write_text(json.dumps(rows,indent=2)+'\n')


if __name__=='__main__':
    if '--plan' in sys.argv:
        path=Path(sys.argv[sys.argv.index('--plan')+1]);path.write_text(json.dumps(cut_plan(json.loads(path.read_text()),'--all-meshes' in sys.argv)))
    else:clean()
