"""Strip outline shells and stuck-on marks, then rebuild the few cartoon shapes. raw/ -> ./"""
import numpy as np,glob,os,json,sys
stage=sys.argv[1]
def sub(z,keep):
    F=z['F'][keep];u,inv=np.unique(F,return_inverse=True);P=np.unique(z['P'][keep],return_inverse=True)[1]
    return dict(V=z['V'][u],F=inv.reshape(-1,3),P=P,UV=z['UV'][keep],N=z['N'][keep],A=z['A'][keep],tile=z['tile'][keep],col=z['col'][keep])
if stage=='shell':
    for f in sorted(glob.glob('raw/*.npz')):
        z=dict(np.load(f));k=z['P'].max()+1;ink=z['tile']&(np.abs(z['col'].astype(int)-[10,9,17]).max(1)<4)
        a=np.bincount(z['P'],z['A'],k);b=np.bincount(z['P'][ink],z['A'][ink],k)
        c=z['V'][z['F']].astype(float);nc=np.array([np.average(c[:,:,j].mean(1),weights=None) for j in range(3)]);cen=np.stack([np.bincount(z['P'],c[:,:,j].mean(1)*z['A'],k)/np.maximum(a,1e-9) for j in range(3)],1)
        c-=cen[z['P']][:,None];vol=np.bincount(z['P'],np.einsum('ij,ij->i',c[:,0],np.cross(c[:,1],c[:,2])),k)/6
        lo=np.full((k,3),1e9);hi=-lo
        for j in range(3):np.minimum.at(lo[:,j],z['P'],z['V'][z['F']][:,:,j].min(1));np.maximum.at(hi[:,j],z['P'],z['V'][z['F']][:,:,j].max(1))
        pos=np.nonzero(vol>0)[0];shell=(b>.5*a)&(vol<=0);turn=np.zeros(k,bool)
        for i in np.nonzero(vol<-1e-6)[0]:
            d=np.r_['1',lo[pos]-lo[i],hi[i]-hi[pos]]
            if ((d>-.01)&(d<.16)).all(1).any():shell[i]=1
            elif not shell[i]:turn[i]=1
        t=turn[z['P']];z['F'][t]=z['F'][t][:,::-1];z['UV'][t]=z['UV'][t][:,::-1];z['N'][t]*=-1;print('kept inside-out',turn.sum(),end=' ')
        r=sub(z,~shell[z['P']]);np.savez(os.path.basename(f),**r);print(os.path.basename(f),len(z['F']),'->',len(r['F']),'parts',k,'->',r['P'].max()+1)
    sys.exit()
rows=json.load(open('parts.json'))
def tube(path,r,n=8,start=0):
    path=np.asarray(path,float);V=[];F=[]
    for i,p in enumerate(path):
        t=path[min(i+1,len(path)-1)]-path[max(i-1,0)];t/=np.linalg.norm(t);a=np.cross(t,[0,1,0]);a/=np.linalg.norm(a);b=np.cross(a,t)
        rr=r[i] if np.ndim(r) else r
        for k in range(n):q=2*np.pi*k/n;V.append(p+rr*(np.cos(q)*a+np.sin(q)*b))
    for i in range(len(path)-1):
        for k in range(n):
            a,b=i*n+k,i*n+(k+1)%n;F+=[[a,a+n,b],[b,a+n,b+n]]
    F+=[[0,k,k+1] for k in range(1,n-1)];m=(len(path)-1)*n;F+=[[m,m+k+1,m+k] for k in range(1,n-1)]
    V=np.array(V);F=np.array(F)
    c=V[F];nn=np.cross(c[:,1]-c[:,0],c[:,2]-c[:,0]);
    if ((c.mean(1)-V.mean(0))*nn).sum()<0:F=F[:,::-1]
    return V,F
def drum(x0,x1,c,R,pitch,n=20):
    prof=[]
    k=int((x1-x0)/pitch);xs=np.linspace(x0,x1,2*k+1);rs=np.where(np.arange(2*k+1)%2,R,R-pitch*.30)
    return tube([[x,*c] for x in xs],rs,n)
def add(z,V,F,part):
    n=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]);a=np.linalg.norm(n,axis=1);m=len(F);o=len(z['V'])
    z['F']=np.r_[z['F'],F+o];z['V']=np.r_[z['V'],V].astype('f');z['P']=np.r_[z['P'],np.full(m,part)];z['N']=np.r_[z['N'],n/np.maximum(a,1e-9)[:,None]].astype('f');z['A']=np.r_[z['A'],a/2].astype('f')
    z['UV']=np.r_[z['UV'],np.zeros((m,3,2),'f')];z['tile']=np.r_[z['tile'],np.ones(m,bool)];z['col']=np.r_[z['col'],np.zeros((m,3),np.uint8)]
final={}
for n,R in rows.items():
    z=dict(np.load(n+'.npz'));k=len(R);drop=np.zeros(k,bool);fam=[r['fam'] for r in R];new=[]
    for i,r in enumerate(R):
        b=r['box'];w=sorted((b[3]-b[0],b[4]-b[1]));thin=b[5]-b[2]<.13;asp=w[1]/max(w[0],.001)
        if r['decal'] and r['fam'] in ('orange','rust','teal','cream','leaf','glass','deep') and asp<5 and r['tris']<60:drop[i]=1
        if r['fam']=='orange' and thin and r['area']<.6 and n!='Grow dome':drop[i]=1
    def where(f):return [i for i,r in enumerate(R) if f(r,r['box'])]
    if n=='Salvage capstan':
        ro=where(lambda r,b:r['tris']>2000);drop[ro]=1
        v=np.concatenate([z['V'][np.unique(z['F'][z['P']==i])] for i in ro]);  # view y = z; image x is -X
        g=np.load('g_'+n+'.npz');s=np.array([g['sx'],g['sy']])
        b=np.array([R[ro[0]]['box'][j] for j in range(6)]);np.save('rope.npy',v)
        px=v[:,0]*s[0];py=-v[:,2]*s[1];
        flank=px<=np.percentile(px,80)
        # drum: the wound part spans the widest band in view-y
        bins=np.arange(px.min(),px.max(),.1);wid=np.array([np.ptp(py[(px>=q)&(px<q+.1)]) if ((px>=q)&(px<q+.1)).sum()>5 else 0 for q in bins]);on=bins[wid>3.2];x0,x1=on.min(),on.max()+.1
        body=(px>x0)&(px<x1);cy=np.median((py[body].min(),3.0 if 0 else np.percentile(py[body],1)));top=np.percentile(py[body],.5);bot=np.percentile(py[body&(py<top+6)],60)
        d=v[body];cz=(d[:,1].min()+d[:,1].max())/2;Rr=np.ptp(d[:,1])/2;cyv=d[:,2].max()-Rr if s[1]>0 else d[:,2].min()+Rr
        a,bx=sorted((x0*s[0],x1*s[0]));print('drum',a,bx,cz,cyv,Rr)
        new.append((*drum(a,bx,(cz,cyv),Rr*.97,.235,24),'wire'))
        tail=v[(px>x1-.2)|(np.abs(v[:,2]-cyv)>Rr+.12)]
        # centreline by marching along the tail in x
        tx=tail[:,0]*s[0];order=np.argsort(tx);t=tail[order];tx=tx[order];pts=[]
        for q in np.arange(tx.min()+.15,tx.max(),.28):
            m=np.abs(tx-q)<.24
            if m.sum()>4:pts.append(t[m].mean(0))
        start=[pts[0][0],cz,cyv-np.sign(cyv-pts[0][2])*Rr*.75];pts=np.array([start]+pts);print('tail',len(pts),pts[[0,1,-1]].round(2).tolist())
        toM=lambda q:np.array([q[0]*s[0],q[2]*g['side'],-q[1]*s[1]]);e=pts[-1]
        def gap(r):
            q=r['box'];l,h=np.sort([toM(q[:3]),toM(q[3:])],axis=0);return np.linalg.norm(np.maximum(0,np.maximum(l-e,e-h))+0),(l+h)/2
        cand=sorted((gap(r)[0],i) for i,r in enumerate(R) if i not in ro and r['area']>.05 and gap(r)[1][0]*np.sign(e[0]-pts[0][0])>e[0]*np.sign(e[0]-pts[0][0])-.1)
        print('hook',[(round(float(d),2),i,R[i]['fam'],gap(R[i])[1].round(2).tolist()) for d,i in cand[:5]])
        c=gap(R[cand[0][1]])[1];pts=np.vstack([pts,(e+c)/2,c])
        for _ in range(2):pts[1:-1]=(pts[:-2]+2*pts[1:-1]+pts[2:])/4
        new.append((*tube(pts,.13,8),'wire'))
    if n=='Salvage pod':drop[where(lambda r,b:b[4]>1.75 or r['tris']==472)]=1
    if n=='Claim beacon':drop[[i for i,r in enumerate(R) if r['fam']=='orange' and r['box'][1]<-.3]]=1;drop[where(lambda r,b:b[4]<-.9 and b[5]>.3 and r['tris']<20)]=1
    if n=='Mess hab':drop[where(lambda r,b:-.8<=b[0] and b[3]<.7 and b[2]>.5)]=1
    if n=='Grow dome':
        drop[where(lambda r,b:r['area']>3 and r['fam']=='dark')]=1
        for i,r in enumerate(R):
            if r['fam']=='orange':fam[i]='brown'
    if n in ('Ruptured drive section','Hull section','Sheared keel fin','Split thrust saddle','Bastioned Bow','Coolant receiver'):
        drop[where(lambda r,b:b[5]-b[2]<.23 and .004<r['area']<.5 and r['fam'] in('rust','orange','cream') and r['tris']<=20)]=1
    if n=='Salvage capstan':
        for i,r in enumerate(R):
            if r['fam']=='orange':fam[i]='brown'
    if n=='Salvage capstan':pass
    keep=~drop[z['P']];ids=np.unique(z['P'][keep]);z=sub(z,keep);f2=[fam[i] for i in ids]
    for V,F,m in new:add(z,V,F,len(f2));f2.append(m)
    z['fam']=np.array(f2);np.savez(n+'.npz',**z);print(n,'dropped',drop.sum(),'tris',len(z['F']))
