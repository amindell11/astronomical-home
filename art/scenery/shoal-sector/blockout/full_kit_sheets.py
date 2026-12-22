from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys,json,math
ROOT=Path(__file__).resolve().parent
OUT=ROOT/'renders/full-kit';CACHE=ROOT/'.full-kit-tiles'
rows=json.loads((ROOT/'manifest.json').read_text())
items={f"{r['id']:02d}":r for r in rows}
refs={'warship':'Shoal capital warship','hangar':'Bastion inhabited hangar (+Y)'}
group=sys.argv[1]


def font(file,size):
    p=Path('C:/Windows/Fonts')/file
    return ImageFont.truetype(str(p),size) if p.exists() else ImageFont.load_default(size=size)


def sheet(file,heading,sub,keys,mode,cols,tw):
    th=3*tw//4;m=24;gap=10;caption=42;header=115
    canvas=Image.new('RGB',(2*m+cols*tw+(cols-1)*gap,header+math.ceil(len(keys)/cols)*(th+caption+gap)+18),(31,34,39))
    d=ImageDraw.Draw(canvas);fg=(242,242,238);light=(184,190,193)
    d.text((m,10),'ASTRONOMICAL   /   SHOAL',font=font('consola.ttf',19),fill=light)
    d.text((m,35),heading,font=font('segoeuib.ttf',38),fill=fg)
    d.text((m,83),sub,font=font('segoeui.ttf',19),fill=light)
    for j,k in enumerate(keys):
        x=m+(j%cols)*(tw+gap);y=header+j//cols*(th+caption+gap)
        with Image.open(CACHE/f'{k}-{mode}.png') as src:canvas.paste(src.resize((tw,th),Image.Resampling.LANCZOS),(x,y))
        if k in refs:name=refs[k];sz='REFERENCE'
        else:
            r=items[k];name=k+'   '+r['name'];sz=f"{max(r['dimensions'].values()):.1f}".removesuffix('.0')+' u'
        d.text((x,y+th+5),name,font=font('segoeuib.ttf',22),fill=fg)
        d.text((x+tw,y+th+8),sz,anchor='ra',font=font('consola.ttf',18),fill=light)
    canvas.save(file)


if group=='all':
    sheet(OUT/'game-height.png','The full kit at game height','30-unit vertical field throughout. Same light and scale in all 32 views.',
          [*refs,*items],'game',4,660)
else:
    keys=[k for k,r in items.items() if r['group']==group]
    sheet(OUT/f'{group}.png',group.capitalize(),'Overhead  /  Fitted individually  /  Labels give the longest dimension.',
          keys,'fit',2 if len(keys)<=4 else 3,640)
    folder=OUT/'group-checks';folder.mkdir(exist_ok=True)
    sheet(folder/f'{group}-game.png',group.capitalize()+' at game height','30-unit vertical field throughout. Shoal +Z and Bastion player-facing +Y.',
          [*refs,*keys],'game',3,560)
