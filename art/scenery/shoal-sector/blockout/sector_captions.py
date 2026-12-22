from pathlib import Path
import json,sys
from PIL import Image,ImageDraw,ImageFont

work=Path(sys.argv[1])
group=sys.argv[2]
out=Path(__file__).resolve().parent/'renders'
close=out/'closeups'
close.mkdir(exist_ok=True)
bg=(33,36,40);fg=(240,240,237);mid=(185,190,191)


def font(name,size):
    path=Path('C:/Windows/Fonts')/name
    return ImageFont.truetype(str(path),size) if path.is_file() else ImageFont.load_default(size=size)


def backdrop(p):
    with Image.open(p) as src:im=src.convert('RGBA')
    canvas=Image.new('RGB',im.size,bg);canvas.paste(im,(0,0),im)
    return canvas


for key,name,angle,w,x,y in json.loads((work/'labels.json').read_text()):
    src=backdrop(work/f'{key}.png')
    sheet=Image.new('RGB',(src.width,src.height+98),bg);sheet.paste(src,(0,98))
    draw=ImageDraw.Draw(sheet)
    draw.text((34,12),'SHOAL  /  '+group.upper(),fill=mid,font=font('consola.ttf',18))
    draw.text((33,38),name,fill=fg,font=font('segoeuib.ttf',38))
    draw.text((1564,15),angle.capitalize(),anchor='ra',fill=mid,font=font('segoeui.ttf',21))
    units=5 if w>20 else 1
    length=round(units*src.width/w)
    draw.line((1564-length,72,1564,72),fill=mid,width=2)
    for xx in [1564-length,1564]:draw.line((xx,64,xx,73),fill=mid,width=2)
    draw.text((1564,44),f'{units} u',anchor='ra',fill=mid,font=font('consola.ttf',18))
    draw.line((34,97,1564,97),fill=(80,85,88))
    xx=min(1508,max(96,x*src.width));yy=98+y*src.height
    text='Vanguard  /  2 u';f=font('segoeui.ttf',20)
    a,b,c,d=draw.textbbox((xx,yy),text,anchor='mm',font=f)
    draw.rectangle((a-6,b-3,c+6,d+3),fill=bg);draw.text((xx,yy),text,anchor='mm',fill=fg,font=f)
    sheet.save(close/f'{key}.png')
backdrop(work/'frame.png').save(out/f'{group}-game.png')
