"""Give every part a material family from its old colour, and flag stuck-on decals."""
import numpy as np,glob,json,colorsys,sys
from PIL import Image
from scipy import ndimage as nd
D=112
def family(c):
    r,g,b=[v/255 for v in c];h,s,v=colorsys.rgb_to_hsv(r,g,b);h*=360
    if v>.93 and s>.5 and 25<h<50:return 'lamp'
    if v<.27 :return 'dark' if s<.45 else 'brown'
    if s<.13:return 'cream' if v>.52 else 'dark'
    if 75<h<=140 and s>.3:return 'leaf'
    if 140<h<=195:return 'teal' if v>.38 else 'deep'
    if 195<h<265:return 'glass' if s>.22 else ('cream' if v>.55 else 'deep')
    if s>.66 and v>.62:return 'orange'
    if s<.42 and v>.5:return 'cream'
    if v>.5:return 'rust'
    return 'brown'
out={}
for f in sorted(glob.glob('g_*.npz')):
    n=f[2:-4];g=np.load(f);z=np.load(n+'.npz');P=z['P'];I=g['I'];R=np.where(I>=0,P[I],-1);k=P.max()+1
    old=g['old'];V=g['P'];F=z['F'];rows=[]
    order=np.argsort(R.ravel(),kind='stable');lab=R.ravel()[order];st=np.searchsorted(lab,np.arange(k));en=np.searchsorted(lab,np.arange(k),'right');flat=old.reshape(-1,3)
    for p in range(k):
        fs=np.nonzero(P==p)[0];v=V[np.unique(F[fs])];lo=v.min(0);hi=v.max(0);a=(en[p]-st[p])/D/D
        if a>4/D/D:
            q=flat[order[st[p]:en[p]]];q=q[q.sum(1)>75] if (q.sum(1)>75).sum()>3 else q;c=np.median(q,0)
        else:
            t=z['tile'][fs];q=z['col'][fs][t] if t.any() else z['col'][fs];q=q[q.sum(1)>60] if (q.sum(1)>60).any() else q;c=np.median(q,0)*1.25
        rows.append(dict(c=[int(x) for x in c],fam=family(np.clip(c,0,255)),area=round(float(a),4),box=[round(float(x),3) for x in (*lo,*hi)],tris=len(fs)))
    # decal: thin, small, almost wholly surrounded by one other part it rests on
    pad=np.pad(R,1,constant_values=-1);sl=nd.find_objects(R+1,max_label=k)
    for p in range(k):
        r=rows[p];w=r['box'];dz=w[5]-w[2];r['decal']=False
        if sl[p] is None or r['area']>1.6 or dz>.10 or r['fam']=='lamp':continue
        y,x=sl[p];box=R[max(0,y.start-3):y.stop+3,max(0,x.start-3):x.stop+3];m=box==p;ring=nd.binary_dilation(m,iterations=3)&~m
        u,c=np.unique(box[ring],return_counts=True)
        if u[c.argmax()]>=0 and c.max()/c.sum()>.62:r['decal']=True;r['on']=int(u[c.argmax()])
    out[n]=rows
    pal=dict(teal=(60,150,130),deep=(40,80,85),cream=(200,190,160),rust=(190,80,50),brown=(110,60,45),dark=(60,60,65),orange=(255,140,30),glass=(100,130,220),leaf=(90,220,60),lamp=(255,255,120))
    cm=np.array([pal[r['fam']] if not r['decal'] else (255,0,255) for r in rows]+[(0,0,0)],np.uint8);im=cm[R];Image.fromarray(im).save('f_'+n+'.png')
    from collections import Counter
    print(n,k,'decals',sum(r['decal'] for r in rows),dict(Counter(r['fam'] for r in rows)))
json.dump(out,open('parts.json','w'))
ims=[]
for f in sorted(glob.glob('f_*.png')):
    im=Image.open(f);im.thumbnail((460,330));ims.append(im)
W=Image.new('RGB',(4*460,6*340));[W.paste(m,((i%4)*460,(i//4)*340)) for i,m in enumerate(ims)];W.save('s_fam.jpg')
