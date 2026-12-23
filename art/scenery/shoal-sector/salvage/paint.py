"""Paint the refitted salvage in the kit's palette, working from the player's-eye rasters."""
import numpy as np,cv2,json,sys,zlib,os
from PIL import Image,ImageDraw,ImageFont
from scipy import ndimage as nd
from multiprocessing import Pool
D=112;HERE=os.path.dirname(os.path.abspath(__file__));K=HERE+'/../painted/paintings/homestead-swatches.png'
SW=np.asarray(Image.open(K).convert('RGB')).astype('f');half=SW.shape[0]//2
def calm(ix,iy,f):
    t=SW[iy*half+4:iy*half+half-4,ix*half+4:ix*half+half-4];h,w=t.shape[:2];t=t[int(f[1]*h):int(f[3]*h),int(f[0]*w):int(f[2]*w)];t=t-cv2.GaussianBlur(t,(0,0),60);g=t.mean(2,keepdims=True);return g+(t-g)*.45
CALM=[calm(0,0,(.17,.34,.77,.66)),calm(1,0,(.13,.34,.64,.56)),calm(0,1,(.22,.39,.75,.58))]
C=dict(teal=(98,111,92),deep=(63,72,66),cream=(134,124,95),rust=(127,87,64),brown=(104,81,60),dark=(60,56,48),orange=(152,112,66),glass=(92,104,106),leaf=(92,108,62),lamp=(34,25,18),wire=(119,109,91))
# main coat per model, share of plates repainted off it, and any family swaps
M={'Ruptured drive section':dict(coat=(96,108,90),calm=1),'Broken mirror':dict(coat=(102,110,90)),'Split thrust saddle':dict(coat=(115,112,88),calm=1),
 'Sheared keel fin':dict(coat=(92,108,95),calm=1),'Hangar bay':dict(coat=(108,112,89),calm=.8),'Hull section':dict(coat=(88,104,94),calm=.85),'Bastioned Bow':dict(coat=(100,111,91),calm=1),
 'Engine block':dict(coat=(92,102,90)),'Coolant receiver':dict(coat=(94,106,93),calm=1),'Snapped bridge tower':dict(coat=(113,113,90),calm=.8),'Turbine':dict(coat=(104,108,86),calm=.7),
 'Salvage capstan':dict(coat=(104,111,89),calm=.6),'Breaker rig':dict(coat=(96,108,94)),'Girder cluster':dict(coat=(95,107,92)),'Stripped shuttle':dict(coat=(103,110,92))}
STENCIL={'Mess hab':('MESS 2',(-.4,0),.52),'Breaker rig':None}
YARD=set(json.load(open(HERE+'/yard.json')))
for q in YARD:M.setdefault(q,dict(coat=(97,109,91)))
def noise(shape,cell,seed):
    r=np.random.default_rng(seed);h,w=shape;g=r.random((int(h/cell)+3,int(w/cell)+3)).astype('f');return cv2.resize(g,(int(g.shape[1]*cell),int(g.shape[0]*cell)),interpolation=cv2.INTER_CUBIC)[:h,:w]
def fbm(shape,cell,seed):return .55*noise(shape,cell,seed)+.29*noise(shape,cell/2.3,seed+1)+.16*noise(shape,cell/5.1,seed+2)
def lerp(b,a,c):b+=(np.asarray(c,'f')-b)*a[...,None]
def paint(n):
    g=np.load('g_'+n+'.npz');z=np.load(n+'.npz');I=g['I'];on=I>=0;P=z['P'];k=P.max()+1;R=np.where(on,P[I],-1);H=g['H'].copy();N=np.zeros((*I.shape,3),'f');N[on]=g['N'][I[on]]
    fam=['teal' if f=='glass' and n!='Broken mirror' else str(f) for f in z['fam']];cfg=M.get(n,{});rng=np.random.default_rng(zlib.crc32(n.encode()));shape=I.shape;sd=int(rng.integers(1e6))
    sl=nd.find_objects(R+1,max_label=k);area=np.bincount(R[on],minlength=k)/D/D
    # silhouette-free height: outside counts as far below
    lowz=H[on].min();H[~on]=lowz-3
    # distance to the part border, and how much higher the neighbour across it stands
    best=np.zeros(shape,'f');edge=np.zeros(shape,bool)
    for dy,dx in ((0,1),(1,0),(0,-1),(-1,0)):
        o=np.roll(R,(dy,dx),(0,1));oh=np.roll(H,(dy,dx),(0,1));m=(o!=R)&on;edge|=m;d=np.where(m,oh-H,0);best=np.where(np.abs(d)>np.abs(best),d,best)
    dist,ix=nd.distance_transform_edt(~edge,return_indices=True);dist=(dist/D).astype('f');step=best[ix[0],ix[1]];del ix
    # creases inside one part
    ang=np.zeros(shape,'f')
    for dy,dx in ((0,1),(1,0)):
        o=np.roll(R,(dy,dx),(0,1));dn=1-(np.roll(N,(dy,dx),(0,1))*N).sum(-1);ang=np.maximum(ang,np.where((o==R)&on,dn,0))
    crease=cv2.GaussianBlur(np.clip(ang*2.2,0,1),(0,0),1.0)*2
    breadth=np.zeros(k,'f');torn=np.zeros(k,'f');jag=np.zeros(k,'f');axis=np.zeros((k,2),'f');mid=np.zeros((k,2),'f');length=np.zeros(k,'f');flat=np.zeros(k,'f')
    for p in range(k):
        if sl[p] is None:continue
        m=R[sl[p]]==p;breadth[p]=2*dist[sl[p]][m].max();yy,xx=np.nonzero(m)
        if len(xx)<20:continue
        flat[p]=np.median(N[sl[p]][m][:,2])
        q=np.c_[xx,yy]/D;c=q.mean(0);w,v=np.linalg.eigh(np.cov(q.T)+1e-9*np.eye(2));axis[p]=v[:,1];mid[p]=c+[sl[p][1].start/D,sl[p][0].start/D];length[p]=np.ptp(q@v[:,1])
        cn,_=cv2.findContours(m.astype(np.uint8),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE);cn=max(cn,key=cv2.contourArea);hull=cv2.convexHull(cn);ap=cv2.approxPolyDP(cn,3,True)
        per=cv2.arcLength(cn,True)/max(cv2.arcLength(hull,True),1);jag[p]=per;torn[p]=np.clip((per-1.10)/.25,0,1)*(len(ap)>8)
    plate=np.array([area[p]>.55 and breadth[p]>.42 and fam[p] in('teal','cream','rust','deep','dark','orange') for p in range(k)])
    skin=np.array([plate[p] and fam[p] in('teal','cream','rust') for p in range(k)])
    torn*=skin*(n not in YARD)
    # coats: one paint scheme per hull with the odd replaced plate, not a chequerboard
    coat=np.zeros((k+1,3),'f')
    for p in range(k):
        f=fam[p];c=np.array(cfg.get('coat',C['teal']) if f=='teal' else C[f],'f');r=np.random.default_rng(sd+p)
        if skin[p] and cfg.get('calm') and f in('cream','rust') and area[p]>.8:
            u=r.random()
            if u<cfg['calm']*(.80 if f=='cream' else .62):c=np.array(cfg['coat'],'f')*r.uniform(.94,1.05)
            elif f=='cream':c=np.array((126,110,80),'f')
        if n=='Bastioned Bow' and f in('deep','dark','glass','cream','rust') and plate[p] and area[p]<1.6 and flat[p]<.985:c=np.array(cfg['coat'],'f')*r.uniform(.86,1.02) # nose facets
        if f in('rust','brown') and breadth[p]<.5:c=np.array([(110,85,62),(121,94,68),(97,77,59)][p%3],'f')
        if n=='Broken mirror' and f in('glass','cream') and 1.0<area[p]<3.6 and 1.0<breadth[p]:
            c=np.array((104,113,110),'f')*r.uniform(.86,1.08)+([10,6,-6] if r.random()<.25 else 0)
            if r.random()<.10:c=np.array((62,64,60),'f')
        if f=='leaf':c=np.array([(82,98,58),(98,113,66),(109,115,72),(74,88,60)][p%4],'f')
        coat[p]=c*(1+r.normal(0,.022))+r.normal(0,1.2,3)
    base=coat[R]
    # brushwork
    yy,xx=np.mgrid[:shape[0],:shape[1]].astype('f');off=np.random.default_rng(sd).integers(0,4000,(k+1,2)).astype('f');sel=np.array([2 if fam[p] in('brown','dark','deep') else 1 if fam[p] in('cream','orange','rust') else 0 for p in range(k)]+[0])
    mx=xx*.62+off[R,0];my=yy*.62+off[R,1]
    for s in range(3):
        t=CALM[s];q=cv2.remap(t,(mx%(2*t.shape[1]-2)).astype('f'),(my%(2*t.shape[0]-2)).astype('f'),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT_101);m=sel[R]==s;base[m]+=np.clip(q[m],-20,20)*.85
    del mx,my
    B=breadth[R]*on;Bp=plate[R]&on;T=torn[R]*on;small=np.clip(B/.5,.25,1);A=np.zeros(shape,'f');Sh=np.zeros(shape,'f');Li=np.zeros(shape,'f');Ink=np.zeros(shape,'f')
    broad=fbm(shape,D*2.6,sd+5);mott=fbm(shape,D*.55,sd+9);fine=fbm(shape,D*.13,sd+13)
    base*=(1+(broad-.5)*.16)[...,None]
    rim=np.exp(-dist/.28);lerp(base,np.clip((broad-.58)*1.5,0,.20)*Bp,(146,138,112));lerp(base,np.clip((.46-mott)*1.8,0,.34)*(.22+.78*rim)*on,(66,58,47))
    if 'wire' in fam:
        gr=np.clip((nd.maximum_filter1d(H,int(.24*D)|1,axis=1)-H)/.065,0,1)*np.array([f=='wire' for f in fam]+[False])[R];Sh=np.maximum(Sh,gr*.75);Ink=np.maximum(Ink,np.clip(gr*2-1.1,0,1)*.7);Li=np.maximum(Li,(gr<.12)*np.array([f=='wire' for f in fam]+[False])[R]*.16*(.4+fine))
    # tilted facets and recessed bays
    base*=(.80+.20*np.clip(N[...,2],0,1)**.7)[...,None]
    small4=cv2.resize(H,None,fx=1/8,fy=1/8,interpolation=cv2.INTER_AREA);ref=nd.maximum_filter(small4,size=int(1.6*D/8)|1);ref=cv2.resize(cv2.GaussianBlur(ref,(0,0),int(.5*D/8)),(shape[1],shape[0]))
    deep=np.clip((ref-H-.55)/2.6,0,1)*on;lerp(base,deep*.50,(50,45,38))
    for s,w,lim in((.07,1.5,.30),(.30,.75,.9)):
        o=np.clip(cv2.GaussianBlur(np.maximum(H,lowz-.5),(0,0),s*D)-H,0,lim)/lim;Sh=np.maximum(Sh,np.clip(o*w,0,1)*on)
    # borders: contact dark under a higher neighbour, lit lip and wear on an exposed edge, a fine seam between flush plates
    under=(step>.06)&on;over=(step<-.06)&on;seam=on&~under&~over
    Ink=np.maximum(Ink,under*np.clip(.050*small+.009-dist,0,.012)/.012*.74);Sh=np.maximum(Sh,under*np.exp(-dist/.11)*.72)
    rimw=(.020+.016*np.clip(B,0,1));Ink=np.maximum(Ink,over*np.clip(rimw*small+.006-dist,0,.010)/.010*.50)
    Ink=np.maximum(Ink,seam*np.clip(.020*small+.008-dist,0,.010)/.010*.62)
    gy,gx=np.gradient(cv2.GaussianBlur(dist,(0,0),2));face=np.clip((gy*.8+gx*.45)*D,0,1)
    lip=np.exp(-((dist-(rimw+.022))/.014)**2)*np.clip(small*1.2-.2,0,1);Li=np.maximum(Li,(over|seam)*lip*(.16+.30*face)*(.5+.8*mott))
    Ink=np.maximum(Ink,np.clip(crease,0,1)*.30*np.clip(B*2,0,1));Li=np.maximum(Li,nd.shift(np.clip(crease,0,1),(3,2),order=0)*.20)
    # wear: rubbed corners everywhere, deep primer bands and bright steel where a skin is torn
    wk=np.clip((mott-.50)*4,0,1);w=np.where(T>0,.25+.75*T,.10+.34*wk)*np.clip(B/.35,0,1)*(over|(seam&(mott>.60)))
    fleck=.35+.9*fine;reveal=w*(.055+.24*broad**2+.10*T)*fleck+.012*w
    prim=np.clip((reveal-dist)*D/2+.5,0,1)*np.clip(w*2.2,0,1);lerp(base,prim*.80,(134,84,55));rust=np.exp(-np.clip(dist-reveal,0,9)/.10)*(1-prim)*w;lerp(base,rust*.34,(99,64,45))
    raw=np.clip((reveal*(.18+.55*fine)-dist)*D/2+.4,0,1)*np.clip(w*1.7-.12,0,1);lerp(base,raw*.85,(171,154,124));Li=np.maximum(Li,raw*.24);Ink=np.maximum(Ink,np.exp(-((dist-reveal)/.012)**2)*np.clip(w-.3,0,1)*.42*(prim>.02))
    # flakes lifted off broad plates
    fl=np.clip((fbm(shape,D*.24,sd+21)-.835+.115*np.clip(1-dist/.34,0,1))*16,0,1)*Bp*(sel[R]!=2);lerp(base,fl*.70,(126,84,58));Ink=np.maximum(Ink,cv2.dilate(fl,np.ones((3,3)))*(1-fl)*.30)
    # joints and rivets on fitted plates
    j=Image.new('L',(shape[1],shape[0]));jd=ImageDraw.Draw(j);riv=[]
    for p in np.nonzero(skin&(flat>.35))[0]:
        if area[p]<2.6 or breadth[p]<1.3:continue
        r=np.random.default_rng(sd+7*p);t=axis[p];nn=np.array([-t[1],t[0]]);L=length[p];c=mid[p];W=breadth[p]
        cuts=[r.uniform(-.14,.14)*L] if L<4.5 else [-.2*L+r.uniform(-.06,.06)*L,.2*L+r.uniform(-.06,.06)*L]
        for q in cuts:
            a=c+t*q;s=[a-nn*W*1.2,a+nn*W*1.2];jd.line([tuple(v*D) for v in s],fill=int(p%250)+5,width=max(2,round(.030*D)))
            for e in np.arange(-W*1.1,W*1.1,.42):riv.append((p,*(a+nn*e+t*.10)));riv.append((p,*(a+nn*e-t*.10)))
        if W>2.3 and r.random()<.7:
            a=c+nn*W*r.uniform(-.12,.12);e0=cuts[-1];s=[a+t*e0,a+t*L];jd.line([tuple(v*D) for v in s],fill=int(p%250)+5,width=max(2,round(.026*D)))
    J=(np.asarray(j)==(R%250)+5)&on&(dist>.05);Jf=cv2.GaussianBlur(J.astype('f'),(0,0),.8);Ink=np.maximum(Ink,Jf*.66);Li=np.maximum(Li,nd.shift(Jf,(3,3),order=0)*.24)
    # rivets follow the border of a plate too
    for p in np.nonzero(plate&(flat>.45))[0]:
        if area[p]<.8 or (sd+p*31)%5==0:continue
        y,x=sl[p];m=((R[y,x]==p)&(dist[y,x]>.115)).astype(np.uint8);cn,_=cv2.findContours(m,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)
        for c in cn:
            if len(c)<D:continue
            stepn=int(D*(.40 if area[p]<4 else .55))
            for q in c[::stepn,0]:riv.append((p,(q[0]+x.start)/D,(q[1]+y.start)/D))
    rb=Image.new('L',(shape[1],shape[0]));rl=Image.new('L',rb.size);a,b=ImageDraw.Draw(rb),ImageDraw.Draw(rl)
    for p,x,y in riv:
        X,Y=x*D,y*D
        if not(2<X<shape[1]-3 and 2<Y<shape[0]-3) or R[int(Y),int(X)]!=p or T[int(Y),int(X)]>.4 and dist[int(Y),int(X)]<.2:continue
        q=.030*D;a.ellipse((X-q,Y-q,X+q,Y+q),fill=200);b.ellipse((X-q*.7,Y-q*.8,X+q*.2,Y),fill=150)
    rb=np.asarray(rb)/255.;lerp(base,rb.astype('f')*.62,(58,50,41));Li=np.maximum(Li,np.asarray(rl)/255.*.60)
    # soot and grease run back from recesses and hot ends
    grime=cv2.GaussianBlur((under&(dist<.05)).astype('f'),(0,0),.22*D);lerp(base,np.clip(grime*2.4,0,.34)*fbm(shape,D*.3,sd+31)*1.3*on,(56,48,40))
    # winding, lamps
    fa=np.array([['x','wire','lamp','leaf'].index(f) if f in('wire','lamp','leaf') else 0 for f in fam]+[0])[R]
    Em=np.zeros(shape,'f')
    for p in range(k):
        if fam[p]!='lamp' or sl[p] is None:continue
        y,x=sl[p];m=R[y,x]==p;r=np.random.default_rng(sd+p*3);power=r.choice([.85,.7,.55,.18,.05],p=[.3,.25,.2,.15,.1]) if area[p]>.004 else .6
        d=np.clip((dist[y,x]-.008)/.03,0,1);v=(yy[y,x]-yy[y,x].min())/max(1,np.ptp(yy[y,x]));gl=power*d*(.55+.45*(1-v));Em[y,x]=np.where(m,gl,Em[y,x]);b=base[y,x];b[m]=(np.array([30,21,15])+gl[...,None]*[48,24,9])[m]
    Ink*=(fa!=2)
    if STENCIL.get(n):
        text,(ox,oy),size=STENCIL[n];lay=Image.new('L',(shape[1],shape[0]));ImageDraw.Draw(lay).text((shape[1]/2+ox*D,shape[0]/2+oy*D),text,font=ImageFont.truetype('consolab.ttf',int(size*D)),fill=255,anchor='mm')
        s=np.asarray(lay)/255.*np.clip((fine-.22)*5,0,1);lerp(base,s.astype('f')*.85,(62,54,42))
    base=np.clip(base,8,205)
    out=dict(Base=base,Shadow=np.clip(Sh,0,1)*225,Light=np.clip(Li,0,1)*255,Ink=np.clip(Ink,0,1)*255,Emission=Em[...,None]*np.array([171,138,80],'f'))
    # bleed paint past the silhouette so mipmaps stay clean
    ind=nd.distance_transform_edt(~on,return_distances=False,return_indices=True);base=base[ind[0],ind[1]];out['Base']=base
    for q in out:
        im=out[q].astype('f');im=cv2.resize(im,(shape[1]//2,shape[0]//2),interpolation=cv2.INTER_AREA);out[q]=np.clip(im+.5,0,255).astype(np.uint8)
    on2=cv2.resize(on.astype('f'),(shape[1]//2,shape[0]//2),interpolation=cv2.INTER_AREA)
    np.savez_compressed('p_'+n+'.npz',on=(on2*255).astype(np.uint8),**out)
    # quick look, same mix as the game's paint shader
    lin=lambda v:(v/255.)**2.2;c=lin(out['Base'].astype('f'))*(1-.58*out['Shadow'][...,None]/255);l=.48*out['Light'][...,None]/255;c=c+(lin(np.array([191,174,142]))-c)*l;i=.8*out['Ink'][...,None]/255;c=c+(lin(np.array([35,30,29]))-c)*i
    c+=lin(np.array([255,153,31]))*.65*(out['Emission'][...,:1]/255.)
    c=np.clip(c,0,1)**(1/2.2)*255*on2[...,None]+np.array([34,40,54])*(1-on2[...,None]);Image.fromarray(c.astype(np.uint8)).save('q_'+n+'.png');return n
if __name__=='__main__':
    import glob
    ns=sys.argv[1:] or [f[2:-4] for f in glob.glob('g_*.npz')]
    ns.sort(key=lambda n:n!='Ruptured drive section')
    with Pool(6) as p:
        for r in p.imap_unordered(paint,ns):print(r,flush=True)
