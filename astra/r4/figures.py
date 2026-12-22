from light import *
from draw import prize,panel,guard
from summary import data as table
packets=json.loads(Path('photo.json').read_text())

def graphic(w=1484,h=890):
    pic=Image.new('RGB',(w*p.S,h*p.S),'#0A111E')
    def overlay(k,i,x,y,width,height):
        im=paint(packets[k][i],False)
        pic.paste(im.resize((width*p.S,height*p.S),Image.Resampling.LANCZOS),pp((x,y)))
        p.pic=pic;p.d=ImageDraw.Draw(pic)
    p.pic=pic;p.d=ImageDraw.Draw(pic)
    return overlay

def crossing():
    overlay=graphic()
    label(30,16,'Leave it halfway. The guards push it home.',34,white,True)
    label(31,67,'Same hook and same one-second burn. The cable lets go on its own at 6.8 s.',20,data)
    for j,(co,txt) in enumerate([(hero,'Pilot'),('#FF995D','Bastion'),(white,'Lifeboat')]):
        dot((1100+j*111,81),5.4,co);label(1112+j*111,69,txt,16,data)
    for i,caption in enumerate(['Under tow','Cable expires','They move in','In the far shadow']):
        x=167+325*i;label(x,120,caption,17,white,True)
        label(x+312,120,f"{packets['cross'][i]['t']:.1f} s",16,data,False,'ra')
    for j,k in enumerate(['cross','no']):
        y=151+j*253
        label(29,y+10,['Can push','Shield only'][j],20,white,True)
        label(30,y+104,'Settled',16,data);label(29,y+130,['76 / 80','9 / 80'][j],27,[prize,dim][j],True)
        for i in range(4):overlay(k,i,167+325*i,y,313,237)
    line((30,673),(1453,673),'#28445A',1.3)
    label(31,692,'Which crossings did the crew finish?',22,white,True)
    label(31,735,'Flights settled out of 80',16,data)
    dot((45,782),5,prize);label(60,771,'They can push',16,white)
    dot((45,815),5,'#7388A4');label(60,804,'They can only shield',16,white)
    for j,(txt,n,m) in enumerate([('Let the cable expire',76,9),('At the far guard',50,12),('At the center hub',40,13),('At the far berth',8,3)]):
        x=317+j*289;label(x,735,txt,17,data)
        for k,(value,col) in enumerate([(n,prize),(m,'#7388A4')]):
            y=777+k*33;rect((x,y,x+210,y+10),'#23374B')
            rect((x,y,x+210*value/80,y+10),col);label(x+223,y-8,str(value),17,col,True)
    label(31,853,'Examples above use map 427407. A white diamond marks the lifeboat. Its rim turns green below 10% light. The dotted lines mark the destination.',16,dim)
    save('handoff.png')

def day():
    overlay=graphic(1414,809)
    label(28,15,'One crew, two directions of danger',33,white,True)
    label(30,67,'The same pilot never fires. At the middle deck, a turn of the nose changes what needs shielding.',19,data)
    for i,txt in enumerate(['Gun pointed away','Gun pointed in','Captain loses power','Gun turned away again']):
        label(29+342*i,119,txt,18,white,True)
        overlay('day',i,30+342*i,155,332,290)
    label(30,464,'The orange diamond is the disabled captain. Heat comes from above. The blue pilot is at lower left.',17,data)
    label(30,524,'With the captain still flying',22,white,True)
    a=table('sight')['threat']
    for j,(k,caption) in enumerate([('prior','Before'),('during','Facing the deck'),('post','After')]):
        x=358+338*j
        label(x,570,caption,17,data)
        for n,(metric,col) in enumerate([('shade','#FFD184'),('direct',hero)]):
            u=a[k+'_'+metric].mean()
            y=620+44*n
            rect((x,y,x+231,y+11),'#283749')
            if u>0:rect((x,y,x+231*u,y+11),col)
            label(x+245,y-10,f'{100*u:.0f}%',19,col,True)
    label(30,608,'Sunlight blocked',18,'#FFD184',True)
    label(30,652,'Pilot sightlines blocked',18,hero,True)
    label(30,728,'Top row shows a forced drive failure on map 426501. The separate 64-map comparison below keeps the captain alive.',16,dim)
    label(30,757,'The same ships with their steering objective switched off blocked 31% of the sunlight before the pilot turned and 0% of the gun lines.',16,dim)
    save('whole-day.png')
if __name__=='__main__':crossing();day()

