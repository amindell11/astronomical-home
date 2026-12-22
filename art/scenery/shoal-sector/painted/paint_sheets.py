from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
out=Path(__file__).resolve().parent/'renders';src=Path(sys.argv[1])
names=['Shoal capital warship  /  foredeck','Bastion  /  hangar rock','01  Lantern Rock  /  west',
       '01  Lantern Rock  /  southeast lobe','18  Chain Ferry  /  winch','Shoal capital warship  /  machinery',
       '14  Houseboat','31  Scrap Bales']
for h in [30,9]:
    w=1000;t=w*3//4;pad=20
    sheet=Image.new('RGB',(2*w+pad*3,130+4*(t+62)),(27,31,34));draw=ImageDraw.Draw(sheet)
    draw.text((pad,16),'SHOAL    /    HOMESTEAD',font=ImageFont.truetype('consolab.ttf',24),fill=(177,181,156))
    draw.text((pad,48),f'{"Game height" if h==30 else "Close view"}   ·   {h}-unit vertical field',font=ImageFont.truetype('segoeuib.ttf',40),fill=(232,228,211))
    for i,title in enumerate(names):
        x=pad+(i%2)*(w+pad);y=118+(i//2)*(t+62)
        sheet.paste(Image.open(src/f'{i}-{h}.png').resize((w,t),Image.Resampling.LANCZOS),(x,y))
        draw.text((x,y+t+5),title,font=ImageFont.truetype('segoeuib.ttf',23),fill=(224,222,209))
    sheet.save(out/f'shoal-{h}u.png')

# Copy pixels directly from the native 1440 x 1080 close renders.
crops=[('4-9',.69,.40,'Drive drum / sectors'),('4-9',.38,.64,'Winch deck / joints'),
       ('3-9',.32,.32,'Southeast basalt / bedding'),('1-9',.52,.45,'Bastion / ledges'),
       ('float-0',.50,.50,'Guide float / access hood'),('float-1',.54,.66,'Load float / pallet')]
cw,ch=360,260
proof=Image.new('RGB',(3*(cw+12)+12,2*(ch+43)+67),(27,31,34))
draw=ImageDraw.Draw(proof)
draw.text((12,12),'Native render crops   ·   9-unit field   ·   1:1',font=ImageFont.truetype('segoeuib.ttf',24),fill=(232,228,211))
for j,(index,x,y,title) in enumerate(crops):
    with Image.open(src/f'{index}.png') as frame:
        left=round(x*frame.width-cw/2);top=round(y*frame.height-ch/2)
        tile=frame.crop((left,top,left+cw,top+ch))
    dest=(12+(j%3)*(cw+12),54+(j//3)*(ch+43))
    proof.paste(tile,dest)
    draw.text((dest[0],dest[1]+ch+4),title,font=ImageFont.truetype('segoeui.ttf',18),fill=(224,222,209))
proof.save(out/'native-crops.png')
