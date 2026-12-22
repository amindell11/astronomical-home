"""Data-only figures. Read original frame arrays, preserve aspect ratio and world distances."""
from draw import *
from math import hypot
from pathlib import Path
amber='#FFA45B'
yellow='#FFE884'
def ring(p,r,co,dash=False):
    if dash:
        for j in range(12):
            a=j*pi/6
            line((p[0]+cos(a)*r,p[1]+sin(a)*r),(p[0]+cos(a+.24)*r,p[1]+sin(a+.24)*r),co,2)
    else:
        dot(p,r,None,co,1.5)
def points(t,bounds,x0,y0,width,h,tick,tail=4,profile='haul',blind=False):
    F=t['frames']; f=choose(F,tick)
    left,right,low,high=bounds
    scale=min(width/(right-left),h/(high-low))
    def xy(x,y):
        return (x0+width*.5+(x-(left+right)/2)*scale,y0+h*.5+((high+low)/2-y)*scale)
    rect((x0,y0,x0+width,y0+h),panel)
    def paint(o,co):
        x,y=xy(o['x'],o['y'])
        dot((x,y),scale*o['r'],blend(panel,co,.1))
        ring((x,y),scale*o['r'],co,True)
    if profile=='feint':
        a,b=t['rocks'][0:2]
        line(xy(a['x'],a['y']),xy(b['x'],b['y']),'#3D5573',1)
        for o in t['rocks']:
            if o['y']<57:
                x,y=xy(o['x'],o['y']);rock(x,y,o['r']*scale)
    else:
        paint(t['home'],amber)
        if t.get('recovery') and profile!='close':paint(t['recovery'],hero)
    path=[q for q in F if f['t']-tail<=q['t']<=f['t']]
    ids=list(range(1,len(f['s'])))
    if profile!='haul':ids+=[0]
    if profile!='feint':ids=ids[1:]+[1]+([0] if 0 not in ids and profile=='steal' else [])
    for i in ids:
        color=white if blind else hero if i==0 else yellow if i==1 and profile!='feint' else amber
        samples=[q['s'][i] for q in path if q['s'][i]]
        if not samples:continue
        for j in range(1,len(samples)):
            p,q=samples[j-1],samples[j]
            line(xy(*p[:2]),xy(*q[:2]),blend(panel,color,.16+.83*j/len(samples)),2.8 if color in [yellow,hero] else 1.65)
        if not f['s'][i]:continue
        p=samples[-1];x,y=xy(*p[:2])
        radius=max(4,t['radii'][i]*scale*.88)
        if color==yellow:
            if profile=='rim':
                ring((x,y),scale*3,blend(color,panel,.18),True)
            else: ring((x,y),radius+3.2,color)
        dot((x,y),radius,color,panel,.8)
        if color not in (yellow,white):line((x,y),(x-radius*.83*sin(p[2]),y-radius*.83*cos(p[2])),panel,1.7)
    if not blind:
        label(x0+11,y0+8,f"{max(0,f['t']):.1f} s",16,data,True)
    return f
def series(name,title,legend,rows,bounds,profile,footer,sub,tail=5,h=322):
    H=2*h+297
    setup(1352,H)
    label(32,18,title,34,white,True)
    label(33,70,legend,18,data)
    for i,(filename,description,times) in enumerate(rows):
        t=plottable(filename)
        y0=103+i*(h+52)
        label(32,y0,description,22,prize if not i else data,True)
        for col,T in enumerate(times):
            points(t,bounds,32+col*432,y0+38,424,h,T,tail,profile)
    label(32,H-74,footer,18,data)
    label(32,H-41,sub,16,'#94A7BA')
    save(name+'.png')
if __name__=='__main__':
    series('haul','Four engines. One disabled hull.',
        'The gold ship has no thrust. Orange ships can move it only by contact. The dashed circle is their dock.',
        [('paired-dipole-watch-0-1127.json','Curve around the hull and push from behind',[1.7,4.1,6.7]),
         ('paired-offset-watch-0-1127.json','Control   /   steer toward a point just behind the hull',[1.7,4.1,6.7])],
        (-14,59,-34,25),'haul','Two ships share the push while the others swing wide. In the control, all four crowd the hull and take it past the dock.',
        'Petri seed 1127. Same starting poses and engines. The control got within 7.2 units of the center in 20 seconds. Docking requires 5.',7,334)
    series('steal','Bring it back intact',
        'Blue is the pilot. Both sides want the same gold hull. The pilot fires no shots and uses no dash in either trial.',
        [('steal-dipole-shove-0-1303.json','Curve around the hull   /   recovered at the blue dock',[2.5,8,16.9]),
         ('steal-dipole-nudge-0-1303.json','Fly to a point behind it   /   delivered to the orange dock',[2.5,8,9.28])],
         (-65,65,-31,62),'steal','One defender loops far out of the fight. The other three push against the pilot, who keeps turning the nose back into the hull.',
         'Petri seed 1303. Same four opponents. The trails show the previous eight seconds. The last column shows each delivery.',8,310)
    series('feint','The pilot never crossed',
        'Blue dashes backwards behind the right rock. Every defender has the same sensors and gun in both runs. No pilot shots.',
        [('feint_live-coast-803.json','Guess which side the pilot is on from their last velocity',[2.52,5.52,8.52]),
         ('feint_live-last-803.json','Control   /   use the side of the last actual sighting',[2.52,5.52,8.52])],
         (-21,52,-4,59),'feint','Some defenders see the pilot again before others. The pilot stayed at least 2.69 units short of the first line.',
         'Petri seed 803. The first opening reached 4.37 units beyond a clean fit. Both crews had to turn under their own power.',3.6,342)

