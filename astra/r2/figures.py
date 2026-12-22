"""Original Petri coordinates, with three matched instants and held-out scores."""
import json,sys
from pathlib import Path
from math import sin,cos,pi,hypot
from PIL import Image
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import draw as p
from draw import setup,label,dot,rect,line,save,blend,white,panel,hero,prize,data,dim,bg
crews=['bastion','shoal','veil']
ink=['#FFAB69','#ED8EC9','#57DBB4']
gold='#FFE183'
def read(file):return json.loads(Path(file).read_text())
def direction(x,y,u,v,color):
    line((x,y),(u,v),color,2)
def map_panel(d,index,time,x,y,W,H):
    z=min(W/86,H/57)
    X=lambda u:x+W/2+(u-15)*z
    Y=lambda v:y+H/2-v*z
    rect((x,y,x+W,y+H),panel)
    j=min(range(len(d['frames'])),key=lambda k:abs(d['frames'][k]['t']-time))
    f=d['frames'][j]
    s=f['s']
    for r in d['rocks']:
        a,b=map(float,(X(r['x']),Y(r['y'])));R=r['r']*z
        if a-R<x or a+R>x+W or b-R<y or b+R>y+H:continue
        dot((a,b),R,'#22344B','#314560')
    goal=d['goals'][crews[index]]
    for n in range(14):
        a=n*pi/7
        r=z*goal['r'];u=X(goal['x']);v=Y(goal['y'])
        line((u+cos(a)*r,v+sin(a)*r),(u+cos(a+.24)*r,v+sin(a+.24)*r),dim,1.6)
    for k in range(1,len(s)):
        history=[g['s'][k] for g in d['frames'][:j+1] if g['s'][k]]
        for n in range(1,len(history)):
            f1,f2=history[n-1],history[n]
            color=gold if k==1 else ink[index]
            line((X(f1[0]),Y(f1[1])),(X(f2[0]),Y(f2[1])),blend(panel,color,.16+.56*n/len(history)),2 if k==1 else 1.4)
    C=s[1];cx=X(C[0]);cy=Y(C[1])
    for i,b,tension in f['ropes']:
        if not s[i]:continue
        line((X(s[i][0]),Y(s[i][1])),(cx,cy),gold if tension>0 else '#8A6780',2 if tension>0 else 1.1)
    for i,force in f.get('beams',[]):
        if not s[i]:continue
        ax=X(s[i][0]);ay=Y(s[i][1])
        for k in range(8):
            line((ax+(cx-ax)*k/8,ay+(cy-ay)*k/8),(ax+(cx-ax)*(k+.65)/8,ay+(cy-ay)*(k+.65)/8),prize,2)
    for k,a in enumerate(s):
        if k<2 or a is None:continue
        u=X(a[0]);v=Y(a[1])
        dot((u,v),z*1.14,ink[index],bg,.7)
        line((u,v),(u-sin(a[2])*z,v-cos(a[2])*z),bg,1.6)
    dot((cx,cy),z*3,None,gold,1)
    dot((cx,cy),z*1.45,gold,bg,.7)
    label(x+11,y+8,'%.1f s'%time,15,white,True)
def geometry():
    setup(1404,1054)
    label(28,18,'One prize, three ways to move it',36,white,True)
    label(30,73,'Same map, same four ships, same start. The right-hand circle is home. No intervention by the pilot.',20,data)
    trials=[read(f'demo_{j}_{n}_watch_410901.json') for j,n in enumerate(crews)]
    chart=list({(r['x'],r['y']):r for t in trials for r in t['rocks']}.values())
    for j,d in enumerate(trials):
        d['rocks']=chart
        x=30+452*j
        label(x,130,['Bastion pushes','Shoal tows','Veil repels'][j],23,ink[j],True)
        label(x,168,['The hulls meet at the gold rim.','The bright line carries tension.','A pressure field spans the gap.'][j],17,data)
        for i,t in enumerate([2.0,3.5,6.0]):map_panel(d,j,t,x,214+i*259,438,248)
    label(30,1001,'Seed 410901. The first two crews deliver. The last overshoots the dock and is still trying to correct at 15 seconds.',17,data)
    save('three.png')
def choice():
    d=read('pace_results.json')['links']['8']
    setup(1310,706)
    label(30,20,'Same gun target. Where should you fly?',34,white,True)
    label(32,74,'Recoveries in 256 paired starts per crew. The pilot shoots the escort nearest the prize and holds the target.',19,data)
    x0=287;z=2.45
    for i,(text,co) in enumerate([('Fly at that escort',hero),('Fly at the prize',gold)]):
        x=32+i*258
        dot((x+7,139),6,co);label(x+22,126,text,17,co,True)
    label(989,126,'Change in recovery rate',17,data,True)
    for k in range(0,257,64):
        x=x0+k*z;label(x,173,k,15,data,False,'ma')
        line((x,204),(x,570),'#27364B',1)
    for i,c in enumerate(crews):
        y=226+i*122;A=d[c];m,l,h,*_=A['gain']
        label(32,y+11,c.capitalize(),24,white,True)
        for j,q in enumerate(A['wins']):
            yy=y+34*j
            color=[hero,gold][j]
            rect((x0,yy,x0+q*z,yy+20),color)
            label(x0+q*z+10,yy-4,q,18,color,True)
        label(990,y-4,f'{100*m:+.1f} points',23,prize if m>0 else ink[0],True)
        label(990,y+32,f'95% interval  {100*l:+.1f} to {100*h:+.1f}',16,data)
    line((31,593),(1275,593),'#34435C',1)
    label(31,610,'The pilot does better chasing the tow ship against Shoal and approaching the prize against Bastion and Veil.',19,white,True)
    label(31,651,'Same speed request on both axes. Different wreck attachments. Seeds 415301 to 415556. Intervals resample paired maps.',16,data)
    save('where.png')
if __name__=='__main__':geometry();choice()


def cause():
    stats=read('death_results.json')
    setup(1270,672)
    label(30,19,'Different wrecks did not explain the advantage',32,white,True)
    label(32,73,'Apply the same four pilot choices to all four experiments. Compare choosing by crew with one fixed pilot.',19,data)
    x0=550;scale=24
    for x in [0,5,10,15,20]:
        X=x0+x*scale
        line((X,173),(X,480),'#29384D',1)
        label(X,144,str(x),17,data,False,'ma')
    label(31,144,'What happens after a kill',17,data,True)
    label(335,144,'Wins / fixed',17,data,True)
    label(1088,144,'Gain',17,data,True)
    for i,(arm,name) in enumerate([('vanish','Crew disappears'),('drift','Loose wrecks'),('stick','All wrecks latch'),('links','Different attachments')]):
        a=stats['arms'][arm];m,l,h=a['linksGain'][:3];y=213+72*i
        x=X=x0+scale*100*m;left=x0+100*scale*l;right=x0+100*scale*h
        col=prize if arm=='links' else hero
        label(31,y-15,name,20,white,True)
        label(335,y-15,' / '.join(str(sum(r[j] for r in a['linkCounts'])) for j in [0,1]),20,white)
        line((left,y),(right,y),col,3)
        for u in (left,right):line((u,y-6),(u,y+6),col,2)
        dot((x,y),8,col,bg,2)
        label(1088,y-15,f'+{100*m:.1f} pp',20,col,True)
    line((32,505),(1230,505),'#34445C')
    label(32,529,'Extra gain from different attachments versus disappearance',20,white,True)
    label(32,568,'−2.34 percentage points. The 95% interval runs from −7.29 to +2.60.',19,prize,True)
    label(32,612,'128 new maps per crew, 384 flights per policy. Intervals resample whole maps. Choices frozen before validation.',16,data)
    save('why.png')
if __name__=='__main__':cause()


def waves():
    results=read('more_results.json')
    setup(1312,800)
    label(32,18,'Reinforcements break the sweep',34,white,True)
    label(33,70,'Same 128 maps per crew. Blue must recover the disabled hull alive in 60 seconds.',19,data)
    groups=['lastWave','repeatWaves']
    for j,idx in enumerate(groups):
        x=32+j*637
        label(x,132,['One crew','Two more arrive when two remain'][j],22,[hero,ink[0]][j],True)
        label(x,177,'Each block is 384 trials',16,data)
        pos=224
        for k,name in enumerate(['pressTrack','cut']):
            stats=results[idx]['matrix'][name]
            cols=[sum(s[field] for s in stats) for field in ['wins','deliveries','deaths','timeouts']]
            label(x,pos,['Shoot until clear, then collect','Pick one escort, then press'][k],18,white,True)
            left=x
            for n,co in zip(cols,[prize,ink[0],'#E45D7D','#41536B']):
                right=left+594*n/384;rect((left,pos+39,right,pos+84),co)
                if n>=25:label((left+right)/2,pos+48,n,18,bg if co!='#41536B' else white,True,'ma')
                left=right
            label(x,pos+102,f'{cols[0]} recoveries',18,prize,True)
            label(x+208,pos+102,f'{cols[2]} pilot deaths',17,'#FF92A3')
            pos+=172
    for i,(name,co) in enumerate(zip(['Recovered','Crew delivered','Pilot died','Unresolved'],[prize,ink[0],'#E45D7D','#41536B'])):
        x=33+i*306;dot((x+7,595),6,co);label(x+23,582,name,17,data)
    line((32,644),(1279,644),'#34435C')
    label(33,667,'With reinforcements, choosing a different pilot for each crew did not improve recoveries.',20,white,True)
    label(33,710,'127 recoveries against 134. The tailored pilots lost 146 lives, against 173 for the fixed pilot.',18,data)
    label(33,752,'Seeds 418101 to 418228. The next pair arrives two seconds after the live crew falls to two or fewer.',16,data)
    save('waves.png')
if __name__=='__main__':waves()

