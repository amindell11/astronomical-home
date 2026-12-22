"""Caption and composite the style-test camera frames without changing their scale."""
import json
from pathlib import Path
import sys
from PIL import Image,ImageDraw,ImageFont

root=Path(__file__).resolve().parent
work=Path(sys.argv[1])
out=root/'renders/style-test'
bg=(34,37,40)
fg=(238,238,234)
mid=(188,190,189)
rule=(84,89,90)


def font(file,size):
    path=Path('C:/Windows/Fonts')/file
    return ImageFont.truetype(str(path),size) if path.exists() else ImageFont.load_default(size=size)


title=font('segoeuib.ttf',39)
meta=font('consola.ttf',20)
label=font('segoeui.ttf',22)
strong=font('segoeuib.ttf',24)


def render(key):
    with Image.open(work/(key+'.png')) as source:
        im=source.convert('RGBA')
    back=Image.new('RGB',im.size,bg)
    back.paste(im,(0,0),im)
    return back


comparison_only='--compare-only' in sys.argv
for key,name,angle,width,marks in ([] if comparison_only else json.loads((work/'captions.json').read_text())):
    src=render(key)
    w,h=src.size
    head=103
    sheet=Image.new('RGB',(w,h+head),bg)
    sheet.paste(src,(0,head))
    d=ImageDraw.Draw(sheet)
    d.text((34,12),'SHOAL  /  STYLE TEST',font=meta,fill=mid)
    d.text((33,37),name,font=title,fill=fg)
    d.text((w-35,18),angle.replace('-',' ').capitalize(),font=label,fill=mid,anchor='ra')
    scale=round(w/width)
    d.line((w-36-scale,74,w-36,74),fill=mid,width=2)
    for x in [w-36-scale,w-36]:d.line((x,67,x,75),fill=mid,width=2)
    d.text((w-40,47),'1 u',font=meta,fill=mid,anchor='ra')
    d.line((34,head-1,w-34,head-1),fill=rule)
    for x,y,text in marks:
        cx,cy=x*w,head+y*h
        ext=d.textbbox((cx,cy),text,font=label,anchor='mm')
        left,top,right,bottom=ext
        d.rounded_rectangle((left-7,top-4,right+7,bottom+4),radius=3,fill=bg)
        d.text((cx,cy),text,font=label,anchor='mm',fill=fg)
    sheet.save(out/(key+'.png'),optimize=True)


rows=json.loads((root/'manifest.json').read_text())
names={r['id']:r['name'] for r in rows}
dims={r['id']:max(r['dimensions'].values()) for r in rows}
rows=[]
for i in [1,13,14,15]:
    for version in ['before','after']:
        with Image.open(work/f'{version}-{i}.png') as src:
            l,t,r,b=src.getchannel('A').getbbox()
            assert l>1 and t>1 and r<src.width-1 and b<src.height-1,(i,version,l,t,r,b)
    pair=[render(version+'-'+str(i)) for version in ['before','after']]
    images=[im.resize((741,round(im.height*741/im.width)),Image.Resampling.LANCZOS) for im in pair]
    rows.append((i,images))
sheet=Image.new('RGB',(1600,144+sum(p[0].height+62 for _,p in rows)),bg)
d=ImageDraw.Draw(sheet)
d.text((36,14),'SHOAL  /  STYLE TEST',font=meta,fill=mid)
d.text((34,40),'Settlement and working vessels',font=title,fill=fg)
d.text((1564,55),'Equal overhead scale within each pair',font=label,fill=mid,anchor='ra')
for x,name in [(409,'ROUND 3'),(1191,'ROUND 4')]:d.text((x,102),name,font=meta,anchor='ma',fill=mid)
y=142
for i,pair in rows:
    d.line((36,y,1564,y),fill=rule)
    d.text((36,y+9),f'{i:02d}   '+names[i],font=strong,fill=fg)
    d.text((1560,y+13),f'{dims[i]:g} u',font=meta,fill=mid,anchor='ra')
    for x,im in zip([38,820],pair):sheet.paste(im,(x,y+51))
    y+=pair[0].height+62
sheet.save(out/'before-after.png',optimize=True)
if not comparison_only:
    for frame in ['game-frame','game-frame-main']:
        render(frame).save(out/f'{frame}.png',optimize=True)
