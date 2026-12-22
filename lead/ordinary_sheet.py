import json; from PIL import Image, ImageDraw, ImageFont
P=json.load(open('out/ordinary_strict.json')); K=json.load(open('out/ordinary_strict_key.json')); F=lambda s,b=False: ImageFont.truetype('C:/Windows/Fonts/segoeui'+('b' if b else '')+'.ttf',s); n=250; S=Image.new('RGB',(230+4*n+16,70+3*n+44),'#0b0e14'); D=ImageDraw.Draw(S)
D.text((18,14),'What they are doing before they notice you',font=F(26,True),fill='#f1f4f8')
T={'shoal-day':('Shoal','#ff9ecb','Shoving loose\nwrecks into a pile'),'bastion-day':('Bastion','#ffb27a','Patrolling a line\nbetween two rocks'),'veil-day':('Veil','#7ee6c0','Watching one rock\nfrom several angles')}
for r,(k,(name,col,txt)) in enumerate(T.items()):
    D.text((18,70+r*n+70),name,font=F(24,True),fill=col); D.multiline_text((18,70+r*n+104),txt,font=F(16),fill='#9fb0c4',spacing=4)
    for c,e in enumerate([e for e,q in zip(P,K) if q==k]):
        im=Image.new('RGB',(n-8,n-8),'#0f131b'); d=ImageDraw.Draw(im); pts=[p for t in e['ships']+e['wrecks'] for p in t]; cx=(min(p[0] for p in pts)+max(p[0] for p in pts))/2; cy=(min(p[1] for p in pts)+max(p[1] for p in pts))/2; s=2.6; X=lambda x:n/2-4+(x-cx)*s; Y=lambda y:n/2-4-(y-cy)*s
        for x,y,q in e['rocks']: d.ellipse([X(x)-q*s,Y(y)-q*s,X(x)+q*s,Y(y)+q*s],fill='#2a3242')
        for t in e['wrecks']: d.line([(X(a),Y(b)) for a,b in t],fill='#6f86a3'); x,y=t[-1]; d.ellipse([X(x)-4,Y(y)-4,X(x)+4,Y(y)+4],outline='#b9c9da')
        for t in e['ships']: d.line([(X(a),Y(b)) for a,b in t],fill=col,width=2); x,y=t[-1]; d.ellipse([X(x)-3.5,Y(y)-3.5,X(x)+3.5,Y(y)+3.5],fill='#ffffff')
        S.paste(im,(230+c*n,70+r*n))
D.text((18,70+3*n+10),'Ten seconds of flight, same ships and the same drifting wrecks (circles) in every picture. Simulated in Petri, not the game.',font=F(15),fill='#9fb0c4'); S.save('ordinary_sheet.png')
