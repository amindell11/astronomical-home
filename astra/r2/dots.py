from PIL import Image,ImageDraw
import json
from pathlib import Path
def sheet(name):
    raw=json.loads(Path(name+'.json').read_text())
    size=200; ratio=3; gap=4; width=size*ratio
    img=Image.new('RGB',((size*4+gap*3)*ratio,(size*3+gap*2)*ratio),'#050A12')
    for i,item in enumerate(raw):
        tile=Image.new('RGB',(width,width),'#101A29')
        d=ImageDraw.Draw(tile)
        F=item['frames']; k=width/(76 if 'ships' in name else 58)
        x0=width*.5-(10 if 'ships' in name else 8)*k
        y0=width*.5
        for j in range(len(F[0])):
            a=None
            for t,f in enumerate(F):
                z=f[j]
                if z is None: break
                x=x0+z[0]*k;y=y0-z[1]*k
                grey=int(62+180*t/40)
                ink=(grey,min(255,grey+11),min(255,grey+24))
                if a is not None:d.line([a,(x,y)],ink,round(ratio*1.5))
                if t%5==0:
                    r=ratio*(3.4 if t==40 else 1.7)
                    d.ellipse([x-r,y-r,x+r,y+r],fill=ink)
                a=(x,y)
        img.paste(tile,(i%4*(size+gap)*ratio,i//4*(size+gap)*ratio))
    img.resize((img.width//ratio,img.height//ratio),Image.Resampling.LANCZOS).save(name+'.png')
for suffix in ['', '_live']:
    for name in ['prize','ships']:sheet(name+suffix)

