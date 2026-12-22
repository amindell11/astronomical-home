"""Resize the individually fitted whole views to a single physical scale on the sheet."""
from pathlib import Path
import json,math,shutil,sys
from PIL import Image,ImageDraw,ImageFont

root=Path(__file__).resolve().parent
work=Path(sys.argv[1]);preview=sys.argv[2]=='preview'
out=root/'renders/world-standard'
rows=json.loads((work/'meta.json').read_text())
common=math.ceil(max(r['fit'] for r in rows))
w,h=(480,360) if preview else (720,540)
header=127;line=42;margin=24;gap=12
paper=(30,33,38);fg=(241,241,238);muted=(186,192,198)
sheet=Image.new('RGB',(margin*2+w*3+gap*2,header+len(rows)*(h+line)+22),paper)
draw=ImageDraw.Draw(sheet)


def font(file,size):
    p=Path('C:/Windows/Fonts')/file
    return ImageFont.truetype(str(p),size) if p.exists() else ImageFont.load_default(size=size)


title=font('segoeuib.ttf',39);label=font('segoeuib.ttf',23);note=font('consola.ttf',18)
draw.text((margin,12),'ASTRONOMICAL  /  SCENERY',font=note,fill=muted)
draw.text((margin,35),'Shoal shape comparison',font=title,fill=fg)
for j,t in enumerate([f'Whole  /  {common} u tall','Game  /  30 u tall','Close  /  9 u tall']):
    draw.text((margin+j*(w+gap),93),t,font=label,fill=fg)
for i,r in enumerate(rows):
    top=header+i*(h+line)
    draw.text((margin,top+5),r['name'],font=label,fill=fg)
    for j,mode in enumerate(['whole','game','close']):
        source=work/f"{r['key']}-{mode}.png"
        with Image.open(source) as im:im=im.convert('RGB')
        k=r['fit']/common if mode=='whole' else 1
        tile=Image.new('RGB',(w,h),im.getpixel((0,0)))
        scaled=im.resize((max(1,round(w*k)),max(1,round(h*k))),Image.Resampling.LANCZOS)
        tile.paste(scaled,((w-scaled.width)//2,(h-scaled.height)//2))
        sheet.paste(tile,(margin+j*(w+gap),top+line))
        if not preview and r['key'].isdigit():shutil.copyfile(source,out/source.name)
sheet.save(out/('assessment.png' if preview else 'comparison.png'))
