from PIL import Image, ImageDraw, ImageFont
import json
K=json.load(open('../wonder/blind_key.json')); rows=[('trailer2','Follows your trail','Shoal'),('overrun','Charges past you and swings back','Bastion'),('pacer','Flies alongside you','Veil')]
f=lambda s,b=False: ImageFont.truetype('segoeuib.ttf' if b else 'segoeui.ttf',s)
P=250; S=Image.new('RGB',(4*(P+10)+30,3*(P+62)+92),'#0a101c'); d=ImageDraw.Draw(S)
d.text((20,14),'Three ways to be chased',font=f(28,True),fill='#f2f6fc'); d.text((20,52),'Blue is you, running. Orange is the squad. Same ships every time, only the chase changes.',font=f(16),fill='#a9b8cc')
y=92
for k,h,n in rows:
    d.text((20,y),n,font=f(19,True),fill='#ffb454'); d.text((20+d.textlength(n,font=f(19,True))+12,y+2),h,font=f(17),fill='#dfe7f2'); y+=32
    for i,p in enumerate(sorted(a for a in K if K[a]==k)): S.paste(Image.open(f'../wonder/blind/{p}.png').convert('RGB').resize((P,P),Image.LANCZOS),(20+i*(P+10),y))
    y+=P+30
S.save('chase_sheet.png')
