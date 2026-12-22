from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
out=Path(__file__).resolve().parent/'renders';src=Path(sys.argv[1])
names=['Capital warship  /  foredeck','Capital warship  /  machinery','01  Lantern Rock','14  Houseboat','18  Chain Ferry','31  Scrap Bales']
for h in [30,9]:
    w=1000;t=w*3//4;pad=20
    sheet=Image.new('RGB',(2*w+pad*3,130+3*(t+62)),(27,31,34));draw=ImageDraw.Draw(sheet)
    draw.text((pad,16),'SHOAL    /    HOMESTEAD',font=ImageFont.truetype('consolab.ttf',24),fill=(177,181,156))
    draw.text((pad,48),f'{"Game height" if h==30 else "Close view"}   ·   {h}-unit vertical field',font=ImageFont.truetype('segoeuib.ttf',40),fill=(232,228,211))
    for i,title in enumerate(names):
        x=pad+(i%2)*(w+pad);y=118+(i//2)*(t+62)
        sheet.paste(Image.open(src/f'{i}-{h}.png').resize((w,t),Image.Resampling.LANCZOS),(x,y))
        draw.text((x,y+t+5),title,font=ImageFont.truetype('segoeuib.ttf',23),fill=(224,222,209))
    sheet.save(out/f'shoal-{h}u.png')
