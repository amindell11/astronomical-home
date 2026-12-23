"""Pack every painted piece into one atlas by silhouette, and work out each corner's UV."""
import numpy as np,cv2,glob,json,sys
from scipy import ndimage as nd
from scipy.signal import fftconvolve
from PIL import Image
S=4096;C=8;OUT=sys.argv[1]
ns=[f[2:-4] for f in sorted(glob.glob('p_*.npz'))];isl=[]
for n in ns:
    p=np.load('p_'+n+'.npz');m=p['on']>0;lab,k=nd.label(cv2.dilate(m.astype(np.uint8),np.ones((9,9))),np.ones((3,3)))
    for i,s in enumerate(nd.find_objects(lab)):
        q=lab[s]==i+1
        if (m[s]&q).sum()>6:isl.append(dict(n=n,i=i+1,s=s,m=q))
def attempt(den):
    k=den/56;occ=np.zeros((S//C,S//C),bool);order=sorted(isl,key=lambda d:-d['m'].sum())
    for d in order:
        h,w=[int(np.ceil(v*k)) for v in d['m'].shape];mm=cv2.resize(d['m'].astype('f'),(w,h),interpolation=cv2.INTER_AREA)>.01;best=None
        for rot in(0,1):
            q=np.rot90(mm) if rot else mm;H,W=q.shape;c=np.zeros((-(-H//C),-(-W//C)),bool);yy,xx=np.nonzero(q);c[yy//C,xx//C]=1
            if c.shape[0]>occ.shape[0] or c.shape[1]>occ.shape[1]:continue
            f=fftconvolve(occ.astype('f'),c[::-1,::-1].astype('f'),'valid')<.5
            if f.any():
                y,x=np.nonzero(f);j=np.lexsort((x,y+c.shape[0]))[0];v=(y[j]+c.shape[0],x[j]);
                if best is None or v<best[0]:best=(v,rot,y[j],x[j],c)
        if best is None:return False
        _,rot,y,x,c=best;occ[y:y+c.shape[0],x:x+c.shape[1]]|=c;d.update(rot=rot,x=int(x*C),y=int(y*C),w=w,h=h)
    return occ.mean()
for den in range(56,30,-1):
    r=attempt(den)
    if r:break
print('density',den,'fill',r,'islands',len(isl))
maps={k:np.zeros((S,S,3) if k in('Base','Emission') else (S,S),np.uint8) for k in('Base','Shadow','Light','Ink','Emission')};maps['Base'][:]=(70,66,56);filled=np.zeros((S,S),bool)
for n in ns:
    p=np.load('p_'+n+'.npz')
    for d in [d for d in isl if d['n']==n]:
        m=cv2.resize(d['m'].astype('f'),(d['w'],d['h']),interpolation=cv2.INTER_AREA)>.5
        for k in maps:
            q=cv2.resize(p[k][d['s']],(d['w'],d['h']),interpolation=cv2.INTER_AREA if den<56 else cv2.INTER_CUBIC);M=m
            if d['rot']:q=np.rot90(q);M=np.rot90(M)
            t=maps[k][d['y']:d['y']+q.shape[0],d['x']:d['x']+q.shape[1]];t[M]=q[M]
        filled[d['y']:d['y']+M.shape[0],d['x']:d['x']+M.shape[1]]|=M
ix=nd.distance_transform_edt(~filled,return_distances=False,return_indices=True);maps['Base']=maps['Base'][ix[0],ix[1]]
for k,v in maps.items():Image.fromarray(v).save(f'{OUT}/Shoal_Salvage_{k}.png')
import os;os.makedirs('mesh',exist_ok=True)
for n in ns:
    z=np.load(n+'.npz');g=np.load('g_'+n+'.npz');P=g['P'];lo=g['lo'];px=(P[:,:2]-lo)*56  # pixels in the 56 px/u raster
    mine=[d for d in isl if d['n']==n];lab=np.zeros(np.load('p_'+n+'.npz')['on'].shape,np.int32)
    for j,d in enumerate(mine):t=lab[d['s']];t[d['m']]=j+1
    near=nd.distance_transform_edt(lab==0,return_distances=False,return_indices=True)
    uv=np.zeros((len(z['F']),3,2));
    for p in range(z['P'].max()+1):
        fs=np.nonzero(z['P']==p)[0];c=px[np.unique(z['F'][fs])].mean(0);v=px[np.unique(z['F'][fs])];
        r=np.clip(v[:,1].astype(int),0,lab.shape[0]-1),np.clip(v[:,0].astype(int),0,lab.shape[1]-1);l=lab[r];l=l[l>0]
        if len(l):j=np.bincount(l).argmax()
        else:y,x=int(np.clip(c[1],0,lab.shape[0]-1)),int(np.clip(c[0],0,lab.shape[1]-1));j=lab[near[0][y,x],near[1][y,x]]
        d=mine[j-1];q=px[z['F'][fs]];kx=d['w']/d['m'].shape[1];ky=d['h']/d['m'].shape[0];X=(q[...,0]-d['s'][1].start)*kx;Y=(q[...,1]-d['s'][0].start)*ky
        if d['rot']:X,Y=Y,d['w']-X
        uv[fs]=np.stack([(X+d['x'])/S,1-(Y+d['y'])/S],-1)
    np.savez('mesh/'+n+'.npz',V=z['V'],F=z['F'],UV=uv,P=z['P'])
Image.fromarray(maps['Base']).resize((1400,1400)).save('s_atlas.jpg')
