import json
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
out=Path(__file__).resolve().parent
groups=json.loads((out/'labels.json').read_text())
font=lambda size:ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf',size)
strips=[]
for i,g in enumerate(groups):
    shot=Image.open(out/f'row-{i+1}.png').convert('RGB')
    strip=Image.new('RGB',(shot.width,shot.height+105),(17,19,36))
    d=ImageDraw.Draw(strip)
    d.text((26,4),g['title'],font=font(32),fill='#f3e9d6')
    strip.paste(shot,(0,48))
    for j,item in enumerate(g['items']):
        x=round(shot.width*item['x'])
        others=[round(shot.width*e['x']) for e in g['items']]
        limit=min(2*(shot.width-x)-5,2*x-5,2*(others[j+1]-x)*.5-5 if j+1<len(others) else 999, x-others[j-1]-5 if j else 999)
        name=item['name']
        f=font(24)
        if d.textlength(name,font=f)>limit:
            name='\n'.join(name.rsplit(' ',1))
        while max(d.textlength(line,font=f) for line in name.splitlines())>limit and f.size>15:f=font(f.size-1)
        d.multiline_text((x,shot.height+48),name,font=f,fill='#f1e7d5',anchor='ma',align='center',spacing=0)
    strips.append(strip)
result=Image.new('RGB',(2200,sum(im.height for im in strips)+12*(len(strips)-1)),(50,54,65))
y=0
for strip in strips:
    result.paste(strip,(0,y))
    y+=strip.height+12
result.save(out/'Shoal parts.jpg',quality=94)
strips[0].save(out/'Wreck props.jpg',quality=94)
