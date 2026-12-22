import json,math; from PIL import Image,ImageDraw,ImageFont
O=json.load(open('carrier/frames.json')); F=lambda s,b=0: ImageFont.truetype('C:/Windows/Fonts/segoeui'+('b' if b else '')+'.ttf',s); n=270; T=[0,.9,2.5,61]; S=Image.new('RGB',(190+4*n+14,112+2*n+58),'#0b0e14'); D=ImageDraw.Draw(S)
D.text((18,12),'You start the turn. The enemy finishes it.',font=F(26,1),fill='#f1f4f8'); D.text((18,48),'Bastion want a shield plate covering the right-hand side. They don\'t care which plate.',font=F(16),fill='#9fb0c4')
for c,t in enumerate(['Start','0.9 seconds','2.5 seconds','A minute later']): D.text((190+c*n+4,84),t,font=F(17,1),fill='#c9d5e2')
for r,o in enumerate(O):
    D.multiline_text((18,112+r*n+90),o['n'].replace('shove','\nshove'),font=F(20,1),fill='#ffd166',spacing=2); D.multiline_text((18,112+r*n+150),'They keep\nthe new side' if r==0 else 'They put it\nback',font=F(16),fill='#9fb0c4',spacing=3)
    for c,t in enumerate(T):
        f=min(o['frames'],key=lambda q:abs(q['t']-t)); im=Image.new('RGB',(n-8,n-8),'#0f131b'); d=ImageDraw.Draw(im); k=4.6; X=lambda x:n/2-4+x*k; Y=lambda y:n/2-4-y*k; dot=lambda x,y,q,**a: d.ellipse([X(x)-q*k,Y(y)-q*k,X(x)+q*k,Y(y)+q*k],**a)
        d.pieslice([X(0)-26*k,Y(0)-26*k,X(0)+26*k,Y(0)+26*k],-20,20,fill='#17202c')
        for j in range(4):
            a=f['a']+j*math.pi/2; x,y=11.4*math.cos(a),11.4*math.sin(a); d.line([X(0),Y(0),X(x),Y(y)],fill='#3a4658',width=4); dot(x,y,4.25,fill='#ffd166' if j==f['i'] else '#5b6b82')
        dot(0,0,2.2,fill='#8494aa')
        for s in f['s']:
            x,y,yaw=s[1],s[2],s[3]; h=s[0]==0
            if abs(x)>27 or abs(y)>27: continue
            nx,ny=-math.sin(yaw),math.cos(yaw); L=2.6; d.polygon([(X(x+nx*L),Y(y+ny*L)),(X(x-nx*L*.7+ny*1.5),Y(y-ny*L*.7-nx*1.5)),(X(x-nx*L*.7-ny*1.5),Y(y-ny*L*.7+nx*1.5))],fill='#62c8ff' if h else '#ff7a5c')
        S.paste(im,(190+c*n,112+r*n))
D.text((18,112+2*n+8),'Blue is you, red is Bastion. The yellow plate is painted so you can follow it. It moves to the top when the turn holds.',font=F(15),fill='#9fb0c4'); D.text((18,112+2*n+30),'You leave right after the shove. Simulated in Petri, not the game.',font=F(15),fill='#9fb0c4'); S.save('carrier_sheet.png')
