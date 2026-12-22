import json; from PIL import Image, ImageDraw
P=json.load(open('out/ordinary_strict.json')); S=Image.new('RGB',(4*250,4*250),'#0b0e14')
for i,e in enumerate(P):
    im=Image.new('RGB',(244,244),'#0f131b'); d=ImageDraw.Draw(im); pts=[p for t in e['ships']+e['wrecks'] for p in t]; cx=(min(p[0] for p in pts)+max(p[0] for p in pts))/2; cy=(min(p[1] for p in pts)+max(p[1] for p in pts))/2; k=2.6
    X=lambda x:122+(x-cx)*k; Y=lambda y:122-(y-cy)*k
    for x,y,r in e['rocks']: d.ellipse([X(x)-r*k,Y(y)-r*k,X(x)+r*k,Y(y)+r*k],fill='#2a3242')
    for t in e['wrecks']: d.line([(X(a),Y(b)) for a,b in t],fill='#6f86a3',width=1); x,y=t[-1]; d.ellipse([X(x)-4,Y(y)-4,X(x)+4,Y(y)+4],outline='#9fb4c8')
    for t in e['ships']: d.line([(X(a),Y(b)) for a,b in t],fill='#ffb454',width=2); x,y=t[-1]; d.ellipse([X(x)-3,Y(y)-3,X(x)+3,Y(y)+3],fill='#ffb454')
    S.paste(im,(i%4*250+3,i//4*250+3))
S.save('ordinary_strict.png')
