# per face: part id, exact swatch if it uses the tile, else painted colour
import bpy,sys,bmesh,json,numpy as np,collections,glob,os
S=os.getcwd()+'/orig/'
im=bpy.data.images.load(S+'Shoal Salvage Paint.png');W,H=im.size;px=np.empty(W*H*4,'f');im.pixels.foreach_get(px);px=px.reshape(H,W,4);px=(px*255).round().astype(np.uint8)
np.save('atlas.npy',px)
rep=collections.Counter()
for f in sorted(glob.glob(S+'Salvage-*.fbx')):
    n=os.path.basename(f)[8:-4]
    for o in list(bpy.data.objects):bpy.data.objects.remove(o)
    bpy.ops.import_scene.fbx(filepath=f);o=[o for o in bpy.data.objects if o.type=='MESH'][0]
    bm=bmesh.new();bm.from_mesh(o.data);bm.transform(o.matrix_world);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-4);bmesh.ops.triangulate(bm,faces=bm.faces)
    uvl=bm.loops.layers.uv.active;bm.faces.ensure_lookup_table();part={}
    k=0
    for f0 in bm.faces:
        if f0 in part:continue
        st=[f0];part[f0]=k
        while st:
            g=st.pop()
            for e in g.edges:
                for h in e.link_faces:
                    if h not in part:part[h]=k;st.append(h)
        k+=1
    bm.verts.index_update()
    V=np.array([v.co[:] for v in bm.verts],'f');F=np.array([[v.index for v in g.verts] for g in bm.faces]);P=np.array([part[g] for g in bm.faces])
    UV=np.array([[l[uvl].uv[:] for l in g.loops] for g in bm.faces],'f');N=np.array([g.normal[:] for g in bm.faces],'f');A=np.array([g.calc_area() for g in bm.faces],'f')
    c=UV.mean(1);tx=(c[:,0]%1*W).astype(int).clip(0,W-1);ty=(c[:,1]%1*H).astype(int).clip(0,H-1)
    tile=(c[:,0]>1244/1600)&(c[:,0]<1346/1600)&(c[:,1]<1-428/1600)&(c[:,1]>1-498/1600)
    col=px[ty,tx,:3];os.makedirs('raw',exist_ok=True);np.savez('raw/'+n+'.npz',V=V,F=F,P=P,UV=UV,N=N,A=A,tile=tile,col=col)
    hastile=np.array([tile[P==j].any() for j in range(k)]);print('X',n,'parts',k,'with swatch',hastile.sum(),'up tile',(tile&(N[:,2]>.5)).sum(),'axis z?',V.min(0).round(1),V.max(0).round(1),flush=True)
    for t,a in zip(map(tuple,col[tile]),A[tile]):rep[t]+=a
for c,a in rep.most_common(60):print('C',tuple(int(x) for x in c),round(float(a),1))
