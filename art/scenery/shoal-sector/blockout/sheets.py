"""Lay out orthographic Blender renders at one pixels-per-unit scale per study sheet."""
import json
from pathlib import Path
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent
IMAGES = Path(sys.argv[1])
OUT = ROOT/'renders'
OUT.mkdir(exist_ok=True)
MANIFEST = {row['id']:row for row in json.loads((ROOT/'manifest.json').read_text())}
DENSITY = json.loads((IMAGES/'density.json').read_text())
FONT_DIR = Path('C:/Windows/Fonts')


def font(file,size):
    path=FONT_DIR/file
    return ImageFont.truetype(str(path),size) if path.is_file() else ImageFont.load_default(size=size)


HEADING=font('segoeuib.ttf',48)
NAME=font('segoeuib.ttf',23)
SMALL_NAME=font('segoeuib.ttf',19)
DETAIL=font('consola.ttf',18)
META=font('segoeui.ttf',21)
KICKER=font('consola.ttf',20)
BG=(33,36,40)
TEXT=(242,242,239)
MUTED=(183,188,191)
RULE=(84,91,94)
ROWS={
    'homes':[[1,2],[3,4,5,6,7,0]],
    'mining':[[8,9,0],[10,11,12]],
    'ships':[[13,14],[15,16,0]],
    'wrecks':[[18,19],[20,23,25],[21,22,24,0]],
    'filler':[[26,29],[27,28,30,31,0]],
    'all':[[1,2,3,4],[5,6,7,8,9],[10,11,12,13,14,15,16],
           [18,19,20],[21,22,23,24,25],[26,27,28,29,30,31,0]]
}
ASSETS={}
for path in IMAGES.glob('*.png'):
    with Image.open(path) as img:
        box=img.getchannel('A').getbbox()
        if not box:raise ValueError(f"Empty render: {path.name}")
        ASSETS[path.stem]=img.convert('RGBA').crop(box)


def title(i):
    return MANIFEST[i]['name'] if i else 'Vanguard'


def key(i,view):
    return f'{i:02d}-{view}'


def world_size(i,view):
    name=key(i,view)
    return [v/DENSITY[name] for v in ASSETS[name].size]


def fmt(x):
    return f'{x:.1f}'.removesuffix('.0')


def size_label(i):
    if not i:return '2 u  /  reference'
    return f"{fmt(max(MANIFEST[i]['dimensions'].values()))} u"


def sheet(group,view):
    rows=ROWS[group]
    labels=SMALL_NAME if group=='all' else NAME
    gap=14 if group=='all' else 18
    margin=38
    available=1600-2*margin
    def min_width(i):
        name=title(i)
        return max(labels.getlength(name),DETAIL.getlength(size_label(i)))+18
    def width(i,scale):
        views=['overhead','three-quarter'] if group!='all' else ['overhead']
        return max(min_width(i),max(world_size(i,v)[0] for v in views)*scale+22)
    left,right=0,160
    for _ in range(30):
        mid=(left+right)/2
        if all(sum(width(i,mid) for i in row)+(len(row)-1)*gap<=available for row in rows):left=mid
        else:right=mid
    scale=left
    pad=24
    row_images=[]
    for row in rows:
        art_height=max(round(world_size(i,view)[1]*scale) for i in row)
        row_images.append(max(art_height,64)+2*pad+65)
    header=151
    canvas=Image.new('RGB',(1600,header+sum(row_images)+26),BG)
    draw=ImageDraw.Draw(canvas)
    draw.text((margin,22),'SHOAL   /   SECTOR SCENERY',font=KICKER,fill=MUTED)
    heading='All 30 blockouts' if group=='all' else group.capitalize()
    draw.text((margin,44),heading,font=HEADING,fill=TEXT)
    description='Overhead' if view=='overhead' else 'Three-quarter'
    draw.text((margin,111),description+'   /   Longest dimension in game units',font=META,fill=MUTED)
    units=1 if scale>=60 else 5 if scale>=20 else 10
    rule_px=round(units*scale)
    right=1600-margin
    draw.text((right,61),f'{units} u',anchor='ra',font=DETAIL,fill=MUTED)
    draw.line((right-rule_px,96,right,96),fill=MUTED,width=2)
    for x in [right-rule_px,right]:draw.line((x,89,x,97),fill=MUTED,width=2)
    y=header
    for row,height in zip(rows,row_images):
        draw.line((margin,y,1600-margin,y),fill=RULE,width=1)
        widths=[width(i,scale) for i in row]
        extra=(available-sum(widths)-(len(row)-1)*gap)/len(row)
        x=margin
        for i,cell in zip(row,widths):
            cell+=extra
            center=x+cell/2
            name=key(i,view)
            src=ASSETS[name]
            target=[max(1,round(v*scale/DENSITY[name])) for v in src.size]
            resized=src.resize(tuple(target),Image.Resampling.LANCZOS)
            top=y+pad+(height-2*pad-65-target[1])/2
            canvas.paste(resized,(round(center-target[0]/2),round(top)),resized)
            line=y+height-61
            draw.text((center,line),title(i),anchor='ma',font=labels,fill=TEXT)
            detail=(f'{i:02d}  /  ' if i else '')+size_label(i)
            draw.text((center,line+29),detail,anchor='ma',font=DETAIL,fill=MUTED)
            x+=cell+gap
        y+=height
    canvas.save(OUT/f'{group}-{view}.png',optimize=True)


for group in ROWS:
    sheet(group,'overhead')
    if group!='all':sheet(group,'three-quarter')

def comparison():
    pairs=[1,2,3,4,5,14,21,22,29]
    # Each row uses one camera scale for both dates. Small items get their own row scale.
    margin=42
    width=1600
    heights=[]
    scales=[]
    for i in pairs:
        sizes=[world_size(i,v) for v in ('before','overhead')]
        scale=min(680/max(s[0] for s in sizes),330/max(s[1] for s in sizes))
        scales.append(scale)
        heights.append(round(max(s[1] for s in sizes)*scale)+90)
    page=Image.new('RGB',(width,150+sum(heights)+22),BG)
    draw=ImageDraw.Draw(page)
    draw.text((margin,20),'SHOAL   /   SECTOR SCENERY',font=KICKER,fill=MUTED)
    draw.text((margin,44),'Owner markup revisions',font=HEADING,fill=TEXT)
    draw.text((width-margin,68),'Overhead  /  Equal scale within each pair',anchor='ra',font=META,fill=MUTED)
    for x,label in [(400,'ROUND 1'),(1200,'ROUND 2')]:draw.text((x,111),label,font=KICKER,fill=MUTED,anchor='ma')
    y=150
    for i,h,scale in zip(pairs,heights,scales):
        draw.line((margin,y,width-margin,y),fill=RULE)
        draw.text((margin,y+9),f'{i:02d}   {title(i)}',font=NAME,fill=TEXT)
        draw.text((width-margin,y+13),size_label(i)+'   /   overhead',anchor='ra',font=DETAIL,fill=MUTED)
        for x,view in [(400,'before'),(1200,'overhead')]:
            name=key(i,view)
            src=ASSETS[name]
            size=tuple(max(1,round(v*scale/DENSITY[name])) for v in src.size)
            img=src.resize(size,Image.Resampling.LANCZOS)
            page.paste(img,(round(x-size[0]/2),round(y+51+(h-66-size[1])/2)),img)
        y+=h
    page.save(OUT/'round2-compare.png',optimize=True)


comparison()
