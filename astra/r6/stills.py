from picture import *

def chart(obj):
    fig=Figure(540,510)
    X=lambda x:270+x*20
    Y=lambda y:222-y*20
    for x in range(-12,13,2):
        for y in range(-14,12,2):fig.disk(X(x),Y(y),1.8,GRID)
    x,y,r=obj['pylon']
    fig.disk(X(x),Y(y),r*20,'#233B52','#6B869E',2)
    fig.disk(X(x),Y(y),r*14,None,'#3C5970',1.5)
    for i in range(12):
        a=i*math.pi/6;u=math.cos(a);v=math.sin(a)
        fig.line([(X(x+r*.82*u),Y(y+r*.82*v)),(X(x+r*.91*u),Y(y+r*.91*v))],'#617B91',2.6)
    fig.disk(X(x),Y(y),15,'#152739','#6285A5',1.5)
    x,y,r=obj['wreck']
    fig.diamond(X(x),Y(y),r*19.8)
    for x,y,a,r in obj['guards']:
        fig.disk(X(x),Y(y),r*20,'#174E6C',BLUE,2.6)
        fig.disk(X(x),Y(y),r*13,'#62CEEF')
    return fig.im
images=[chart(obj)for obj in json.loads(Path('shape.json').read_text())]
both=Image.new('RGB',p(1092,510),'#54667C')
for i,im in enumerate(images):
    both.paste(im,p(552*i,0))
    im.resize((540,510),Image.Resampling.LANCZOS).save(['left.png','right.png'][i])
both.resize((1092,510),Image.Resampling.LANCZOS).save('shape.png')
