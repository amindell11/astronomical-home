from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
out=Path(__file__).resolve().parent
font=lambda n:ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf",n)
entries=[('tower','Snapped bridge tower'),('shuttle','Stripped shuttle'),('hull','Hull section'),('engine','Engine block'),('girders','Girder cluster'),('pod','Salvage pod')]
w,h=960,350
sheet=Image.new('RGB',(2*w,3*(h+80)),(17,19,36))
d=ImageDraw.Draw(sheet)
for i,(tag,name) in enumerate(entries):
    x=(i%2)*w;y=(i//2)*(h+80)
    d.text((x+16,y+5),name,font=font(28),fill='#e9e0ce')
    im=Image.open(out/(tag+'-pair.png')).convert('RGB').resize((w,h),Image.Resampling.LANCZOS)
    sheet.paste(im,(x,y+39))
    for j,caption in enumerate(['Previous','Refit']):
        d.text((x+w*(.25+.5*j),y+h+40),caption,anchor='ma',font=font(19),fill='#b9c4c3')
sheet.save(out/'Wreck field comparison.jpg',quality=95)
mirror=Image.open(out/'mirror-pair.png').convert('RGB')
m=Image.new('RGB',(mirror.width,mirror.height+48),(17,19,36))
m.paste(mirror,(0,0));d=ImageDraw.Draw(m)
for i,label in enumerate(('Previous mirror','Rebuilt mirror')):
    d.text((mirror.width*(.25+i*.5),mirror.height+3),label,font=font(24),fill='#ebe3ce',anchor='ma')
m.save(out/'Mirror comparison.jpg',quality=95)
