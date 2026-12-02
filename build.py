import bpy as b,bmesh, math, random
from pathlib import Path
from mathutils import Vector
from math import sin,cos,pi
random.seed(1942)
s=b.context.scene
dest=next(Path('src').rglob('Shoal Capital Warship Wreck.fbx')).parent.resolve()
art=Path(b.data.filepath).parent
ink=b.data.materials['contour']
paint=b.data.materials.new('Wreck Frame')
lamp=b.data.materials.new('Salvage Marker')
def group(n):
 o=b.data.objects.new(n,None);s.collection.objects.link(o);return o
F=group('Forward section');A=group('Aft section');R=group('Salvage rigging')
def attach(o,p):
 m=o.matrix_world.copy();o.parent=p;o.matrix_world=m
def clip(o,point,n,discard=False):
 bm=bmesh.new();bm.from_mesh(o.data);m=o.matrix_world.copy();bm.transform(m)
 bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=point,plane_no=n,clear_outer=discard,dist=.00001)
 bm.transform(m.inverted());bm.to_mesh(o.data);bm.free()
def locate(o):
 return [o.matrix_world@Vector(v) for v in o.bound_box]
for o in list(s.objects):
 if o.type=='EMPTY' and o.empty_display_type=='IMAGE':b.data.objects.remove(o,do_unlink=True);continue
 if o.type!='MESH' or o.parent:continue
 base=o.name
 if base in ['Propellant tank 3','Propellant tank 4','Engine bell 2']:
  i=['Propellant tank 3','Propellant tank 4','Engine bell 2'].index(base);o.location+=Vector([(-4,-22,1),(34,31,-4),(-62,-32,0)][i]);o.rotation_euler.z+=[.34,-.8,.5][i];continue
 vs=locate(o)
 if min(v.x for v in vs)<6 and max(v.x for v in vs)>9:
  for orig in [o]+list(o.children):
   if orig.type!='MESH':continue
   dup=orig.copy();dup.data=orig.data.copy();s.collection.objects.link(dup);attach(dup,A)
   clip(dup,(9,0,0),(-1,.14,-.25),True);clip(orig,(6,0,0),(1,.16,.28),True)
 attach(o,F if min(v.x for v in vs)<6 else A)
b.context.view_layer.update()
def uvmap(o,style):
 uv=o.data.uv_layers.active or o.data.uv_layers.new()
 for f in o.data.polygons:
  axes=sorted(range(3),key=lambda i:abs(f.normal[i]))[:2]
  coords=[o.data.vertices[o.data.loops[l].vertex_index].co for l in f.loop_indices]
  if style=='gun':rect=(.103,.378,.144,.412)
  elif style=='section':rect=(.431,.238,.461,.605)
  elif style=='frame':rect=(.231,.403,.439,.431)
  elif style=='floor':rect=(.791,.313,.846,.398)
  elif style=='metal':rect=(.431,.238,.468,.33)
  elif style=='cloth':rect=(.566,.694,.596,.748)
  else:rect=(.243,.144,.296,.179)
  for l,v in zip(f.loop_indices,coords):
   loc=[(v[a]-min(q[a] for q in coords))/max(.00001,max(q[a] for q in coords)-min(q[a] for q in coords)) for a in axes]
   uv.data[l].uv=(rect[0]+loc[0]*(rect[2]-rect[0]),1-rect[1]-loc[1]*(rect[3]-rect[1]))
def finish(o,n,p,style):
 o.name=n;o.parent=p;o.data.materials.append(lamp if style=='lamp' else paint);uvmap(o,style)
 k=o.copy();k.data=o.data.copy();s.collection.objects.link(k);k.name=n+' outline';k.data.materials.clear();k.data.materials.append(ink)
def bar(n,p,a,c,w,h,style='frame',round=False):
 a,c=Vector(a),Vector(c);v=c-a
 if round:b.ops.mesh.primitive_cylinder_add(vertices=10,radius=w*.5,depth=v.length,location=(a+c)/2)
 else:b.ops.mesh.primitive_cube_add(size=1,location=(a+c)/2)
 o=b.context.object;o.rotation_euler=v.to_track_quat('Z' if round else 'X','Y' if round else 'Z').to_euler()
 if not round:
  from mathutils import Matrix
  o.data.transform(Matrix.Diagonal(Vector((v.length,w,h,1))))
  bm=bmesh.new();bm.from_mesh(o.data)
  bmesh.ops.bevel(bm,geom=list(bm.edges),offset=min(.19,w*.18,h*.18),segments=1,affect='EDGES')
  bm.to_mesh(o.data);bm.free()
 finish(o,n,p,style)
def mesh(n,p,verts,faces,style):
 m=b.data.meshes.new(n);m.from_pydata(verts,[],faces);m.update();o=b.data.objects.new(n,m);s.collection.objects.link(o);finish(o,n,p,style)
def carve(names,poly,floor):
 for o in list(s.objects):
  if o.type!='MESH' or not any(o.name.startswith(n) for n in names):continue
  m=o.matrix_world.copy();bm=bmesh.new();bm.from_mesh(o.data);bm.transform(m)
  planes=[(Vector((a[0],a[1],0)),Vector((a[1]-c[1],c[0]-a[0],0)).normalized()) for a,c in zip(poly,poly[1:]+poly[:1])]
  fs=list(bm.faces)
  for pt,n in planes+[(Vector((0,0,floor)),Vector((0,0,1)))]:
   geom=set(fs)
   for f in fs:geom.update(f.edges);geom.update(f.verts)
   if not geom:break
   res=bmesh.ops.bisect_plane(bm,geom=list(geom),plane_co=pt,plane_no=n,dist=.00001)
   fs=[f for f in res['geom'] if isinstance(f,bmesh.types.BMFace) and (f.calc_center_median()-pt).dot(n)>-.00001]
  bmesh.ops.delete(bm,geom=fs,context='FACES');bm.transform(m.inverted());bm.to_mesh(o.data);bm.free()
def pocket(names,p,poly,z,high,petals=False):
 carve(names,poly,z-.15);N=len(poly)
 mesh('Compartment floor',p,[(x,y,z) for x,y in poly],[list(range(N))],'floor')
 for i,(a,c) in enumerate(zip(poly,poly[1:]+poly[:1])):
  verts=[(*a,z-.2),(*c,z-.2),(*c,high),(*a,high)]
  mesh('Cut plating return',p,verts,[(0,1,2,3)],'metal')
  bar('Cut skin lip',p,(*a,high),(*c,high),.65,.55,'metal')
  if petals:
   x,y=(a[0]+c[0])/2,(a[1]+c[1])/2
   norm=Vector((c[1]-a[1],a[0]-c[0])).normalized()
   mesh('Peeled skin',p,[(*a,high),(*c,high),(x+norm.x*(1+(i%3)),y+norm.y*(1+(i%3)),high+random.uniform(.7,2.7))],[(0,1,2)],'skin')
def ellipse(x,y,w,h,n):
 return [(x+w*cos(2*pi*i/n),y+h*sin(2*pi*i/n)) for i in range(n)]
for n,x,y,w,h,z,high in [('Bow section',-96,0,5,5,-3,3),('Bow section',-65,11,4,3,0,4),('Turret',-63,1,2,1.7,7.9,10.6),('Command block',22,0,5,2.6,7.5,10.3),('Command block',21,10,4,3,6,11),('Cage frame',-13,-17,3,2.7,1,5)]:
 pocket([n],F if x<0 else A,ellipse(x,y,w,h,8),z,high,True)
 bar('Impact cavity bearer',F if x<0 else A,(x-w*.75,y-h*.19,z+.6),(x+w*.75,y+h*.28,z+.6),.65,.8,'metal')
for p,n,x0,x1,y0,y1,z in [(F,'Cage frame',-52,-4,13,18,5),(F,'Cage frame',-53,-4,-18,-13,4),(A,'Thrust frame',62,84,-15,15,6)]:
 poly=[(x0,y0),(x1,y0),(x1,y1),(x0,y1)]
 pocket([n],p,poly,z-4,z)
 for i in range(x0+3,x1,6):bar('Ring frame',p,(i,y0,z-1),(i+.6,y1,z-1),1,1.7)
 for y in range(y0+2,y1,6):bar('Stringer',p,(x0,y,z-.7),(x1,y+.2,z-.7),.8,1)
cx,cy=45,0
poly=[(cx+3.1,cy+3.1),(cx+3.1,cy-3.1)]+[(cx+18*cos(i*pi/20),cy+18*sin(i*pi/20)) for i in range(-5,6)]
pocket(['Reactor','Thrust frame'],A,poly,4,8)
for ang in [-.69,-.33,0,.36,.72]:bar('Reactor spoke',A,(cx+3,cy+3*sin(ang),6),(cx+17*cos(ang),17*sin(ang),7),1,1.6)
for p,x,sg in [(F,4,-1),(A,7.7,1)]:
 for i in range(12):
  t=2*pi*i/12;u=t+2*pi/12
  q=(x+random.uniform(-2,2),10*cos(t),-2+5*sin(t));v=(x+random.uniform(-2,2),10*cos(u),-2+5*sin(u))
  bar('Fractured pressure ring',p,q,v,1,1.2)
  mesh('Torn plating tongue',p,[q,v,(x-sg*random.uniform(1,4),10*cos((t+u)/2),-2+6*sin((t+u)/2))],[(0,1,2)],'skin')
  bar('Severed pipe',p,(x+sg*3,q[1]*.8,q[2]),(x-sg,q[1]*.8,q[2]+.4),.7,.7,'metal',True)
 bar('Recessed bulkhead',p,(x+sg*3,-9,-2),(x+sg*3,9,-2),1,8,'section')
 for y in [-6,-1,4]:bar('Bulkhead web',p,(x+sg*2,y,-6),(x+sg*2,y,2),.8,1.2)
for o in list(s.objects):
 if o.type!='MESH' or not o.name.startswith('Turret'):continue
 m=o.matrix_world.copy()
 for v in o.data.vertices:
  q=m@v.co
  if q.x<-71 and abs(q.y)<5.4 and q.z>6.3:
   t=(-71-q.x)/12
   if q.y<0:q.x=-71-2.2*t
   else:q.z+=4*t*t;q.y+=2.8*t*t
   v.co=m.inverted()@q
A.location=(10,2,-1);A.rotation_euler=(.045,-.035,.075)
b.context.view_layer.update()
for y in [-8,8]:
 start=Vector((4,y,1));end=A.matrix_world@Vector((11,y,1))
 for i in range(8):
  def sag(t):return start.lerp(end,t)+Vector((0,-sin(pi*t)*1.8,-sin(pi*t)*3))
  bar('Salvage hawser',R,sag(i/8),sag((i+1)/8),.8,.8,'frame',True)
 for t in [0,.5,1]:
  q=sag(t);bar('Salvage beacon',R,q,q+Vector((0,0,1)),.8,.8,'lamp',True)
for y in [-8,-3]:
 bar('Gantry leg',A,(14,y,4),(9,-5.5,13),1,1.2)
bar('Gantry jib',A,(17,-5.5,10),(4,-5.5,14),1,1.2)
bar('Winch bed',A,(18,-15.6,3.2),(24,-15.6,3.2),3.8,1.2,'metal')
bar('Winch drum',A,(21,-17,5.3),(21,-14.2,5.3),3.3,3.3,'frame',True)
mesh('Lashed tarp',A,[(67,-14,7),(73,-14,7),(73,-11,8.5),(67,-11,9),(67,-8,7),(73,-8,7)],[(0,1,2,3),(3,2,5,4)],'cloth')
for i,(x,y) in enumerate([(-62,25),(8,-25),(48,26),(-3,23)]):
 g=group('Sheared rib' if i==3 else 'Plate fragment')
 if i<3:mesh('Torn armour',g,[(0,0,0),(5,-1,.5),(7,2,.3),(4,3,1),(1,2,.3)],[(0,1,2,3,4)],'skin')
 bar('Plate stiffener',g,(0,1,-.4),(5,1,-.2),.8,.8);g.scale=(1.35,1.35,1);g.location=(x,y,0);g.rotation_euler=(.22,.3,i*.8)
for x0,x1,y0,y1 in [(-52,-5,-15,-2),(-52,-5,2,15)]:
 mesh('Lower cage compartment',F,[(x0,y0,-7.5),(x1,y0,-7.5),(x1,y1,-7.5),(x0,y1,-7.5)],[(0,1,2,3)],'floor')
for y in [-1,1]:
 for x in [-41,-20]:
  for i in range(10):
   t=pi*i/10;u=pi*(i+1)/10
   q=(x+6.8*cos(t),-6.4-5.2*sin(t)+y*.4,-.7-3.8*sin(t))
   v=(x+6.8*cos(u),-6.4-5.2*sin(u)+y*.4,-.7-3.8*sin(u))
   bar('Empty tank saddle',F,q,v,.85,1)
for i in range(16):
 t=2*pi*i/16;u=2*pi*(i+1)/16
 bar('Bell mounting flange',A,(86-2.1*sin(t),5.7*cos(t),-1.2+5.7*sin(t)),(86-2.1*sin(u),5.7*cos(u),-1.2+5.7*sin(u)),1.2,1,'metal')
for x,y in [(19,-16.8),(23,-16.8),(19,-14.4),(23,-14.4)]:
 bar('Winch pedestal',A,(x,y,2.1),(x,y,3.3),.8,.8,'metal')
for p,x,sg in [(F,4,-1),(A,7.7,1)]:
 for i in [0,2,3,5,7,8,10]:
  t=2*pi*i/12;u=t+.38
  v=[(x+sg*2.8,10.5*cos(t),-2+5.3*sin(t)),(x+sg*2.8,10.5*cos(u),-2+5.3*sin(u)),(x-sg*2.8,11.1*cos(u),-2+6.2*sin(u)),(x-sg*1.7,12*cos(t),-2+6.8*sin(t))]
  mesh('Splayed armour edge',p,v,[(0,1,2,3)],'metal')
for index,(x,y,z) in enumerate([(67,-13,7.7),(74,-9,7.7)]):
 bar('Tarp lashing',A,(x,y,6.9),(x-1,y+3,8.7),.55,.55,'metal',True)
for p,x,sg in [(F,4,-1),(A,7.7,1)]:
 for y in [-7,-3,2,6]:
  bar('Fracture deck',p,(x+sg*2,y,-1.8),(x-sg*.5,y+.4,-2),3.2,.7,'metal')
turret=b.data.objects['Turret'];turret.data.materials.append(paint)
m=turret.matrix_world;uv=turret.data.uv_layers.active
for face in turret.data.polygons:
 q=m@face.center
 if q.x<-74 and q.z>6.3:
  face.material_index=len(turret.data.materials)-1
  for l in face.loop_indices:
   v=m@turret.data.vertices[turret.data.loops[l].vertex_index].co
   uv.data[l].uv=(.10+.044*max(0,min(1,(v.x+83)/13)),.61+.025*sin(v.z))
for matname in ['Deck','Flank','Keel','Interior','Wreck Frame']:
 mat=b.data.materials.get(matname)
 img=dest/(('Wreck '+matname) if matname!='Wreck Frame' else matname)
 img=img.with_suffix('.png')
 if not img.exists():continue
 mat.use_nodes=True
 node=next((n for n in mat.node_tree.nodes if n.type=='TEX_IMAGE'),None)
 if not node:
  node=mat.node_tree.nodes.new('ShaderNodeTexImage')
  bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
  mat.node_tree.links.new(node.outputs['Color'],bs.inputs['Base Color'])
 node.image=b.data.images.load(str(img));node.image.pack()
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(art/'shoal-capital-warship-wreck.blend'))
b.ops.export_scene.fbx(filepath=str(dest/'Shoal Capital Warship Wreck.fbx'),object_types={'EMPTY','MESH'},bake_anim=False,add_leaf_bones=False,use_triangles=True)
print('TRIS',sum(len(p.vertices)-2 for o in s.objects if o.type=='MESH' for p in o.data.polygons))







