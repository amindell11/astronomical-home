"""Rasterise one salvage mesh from the player's side: part id, face normal and height per pixel."""
import numpy as np,sys,glob
from multiprocessing import Pool
D=112
def view(n):
    z=np.load(n+'.npz');V,F,UV,N,A,t=z['V'],z['F'],z['UV'],z['N'],z['A'],z['tile']
    ok=~t&(A>.02);side=np.sign((N[ok,1]*A[ok]).sum())
    p=V[F[ok]].reshape(-1,3);u=UV[ok].reshape(-1,2)
    ok&=(N[:,1]*side>.3);q=V[F[ok]].reshape(-1,3)[:,[0,2]];w=UV[ok].reshape(-1,2);k=np.ones(len(q),bool)
    for _ in range(8):
        M=np.linalg.lstsq(np.c_[q[k],np.ones(k.sum())],w[k],rcond=None)[0];e=np.abs(np.c_[q,np.ones(len(q))]@M-w).max(1);k=e<=max(np.percentile(e,70),1e-4)
    return side,M
def raster(n,D=D):
    z=np.load(n+'.npz');side,M=view(n);sx=np.sign(M[0,0]);sy=np.sign(M[1,1])
    V=z['V'];F=z['F'];P=np.c_[V[:,0]*sx,-V[:,2]*sy,V[:,1]*side]
    N=np.c_[z['N'][:,0]*sx,-z['N'][:,2]*sy,z['N'][:,1]*side]
    lo=P[:,:2].min(0)-6/56;sz=np.ceil((P[:,:2].max(0)+6/56-lo)*D).astype(int)
    q=P.copy();q[:,:2]=(P[:,:2]-lo)*D-.5
    H=np.full((sz[1],sz[0]),-1e9,'f');I=np.full((sz[1],sz[0]),-1,np.int32)
    for f in np.nonzero(N[:,2]>.02)[0]:
        a,b,c=q[F[f]];x0,y0=np.maximum(np.ceil(np.minimum(np.minimum(a,b),c)[:2]).astype(int),0);x1,y1=np.floor(np.maximum(np.maximum(a,b),c)[:2]).astype(int)
        if x1<x0 or y1<y0:continue
        det=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(det)<1e-9:continue
        yy,xx=np.ogrid[y0:y1+1,x0:x1+1]
        u=((b[1]-c[1])*(xx-c[0])+(c[0]-b[0])*(yy-c[1]))/det;v=((c[1]-a[1])*(xx-c[0])+(a[0]-c[0])*(yy-c[1]))/det;w=1-u-v
        h=u*a[2]+v*b[2]+w*c[2];s=H[y0:y1+1,x0:x1+1];m=(u>=-1e-6)&(v>=-1e-6)&(w>=-1e-6)&(h>s)
        s[m]=h[m];I[y0:y1+1,x0:x1+1][m]=f
    return dict(H=H,I=I,lo=lo,P=P,N=N,M=M,sx=sx,sy=sy,side=side)
def go(n):
    r=raster(n);z=np.load(n+'.npz');at=np.load('atlas.npy')
    # original painting resampled to the same raster
    I=r['I'];h,w=I.shape;yy,xx=np.nonzero(I>=0);X=((xx+.5)/D+r['lo'][0])*r['sx'];Z=-((yy+.5)/D+r['lo'][1])*r['sy']
    uv=np.c_[X,Z,np.ones(len(X))]@r['M'];S=at.shape[0]
    old=np.zeros((h,w,3),np.uint8);old[yy,xx]=at[(uv[:,1]*S).astype(int).clip(0,S-1),(uv[:,0]*S).astype(int).clip(0,S-1),:3]
    np.savez('g_'+n+'.npz',old=old,**r);return n,I.shape,r['M'].round(4).tolist(),r['side'],len(np.unique(z['P'][I[I>=0]]))
if __name__=='__main__':
    ns=[f[:-4] for f in sorted(glob.glob('*.npz')) if f[1]!='_']
    if len(sys.argv)>1:ns=sys.argv[1:]
    with Pool(10) as p:
        for r in p.imap_unordered(go,ns):print(*r,flush=True)
