"""Render measured Petri trajectory files, including the paired 200-pixel test."""
from pathlib import Path
from math import cos, sin, pi
import json
import sys
from PIL import Image, ImageDraw, ImageFont, ImageColor

S = 2
bg, panel, data, dim, hero, guard, prize, white = '#0A111E','#101B2B','#96AABD','#647C94','#6DD9FF','#FFAD64','#58E0BB','#EDF4FA'
def ink(x): return ImageColor.getrgb(x) if isinstance(x,str) else x
def blend(a,b,f): return tuple(round(x+(y-x)*f) for x,y in zip(ink(a),ink(b)))
def pp(p): return tuple(round(x*S) for x in p)
def setup(w,h):
    global pic,d
    pic=Image.new('RGB',(S*w,S*h),bg)
    d=ImageDraw.Draw(pic)
def save(name):
    pic.resize((pic.width//S,pic.height//S),Image.Resampling.LANCZOS).save(name)
def label(x,y,txt,size=18,color=white,bold=False,anchor='la'):
    f='seguisb' if bold else 'segoeui'
    try: font=ImageFont.truetype(f+'.ttf',S*size)
    except OSError: font=ImageFont.truetype('DejaVuSans-Bold.ttf' if bold else 'DejaVuSans.ttf',S*size)
    d.text(pp((x,y)),str(txt),font=font,fill=color,anchor=anchor)
def line(a,b,color,w=1):
    d.line((pp(a),pp(b)),fill=color,width=max(1,round(w*S)))
def dot(p,r,color,edge=None,w=1):
    x,y=p
    d.ellipse(pp((x-r,y-r,x+r,y+r)),fill=color,outline=edge,width=max(1,round(w*S)))
def rect(coords,col):
    d.rectangle(pp(coords),fill=col)
def rock(x,y,r,base=panel):
    dot((x,y),r,'#35465D','#50637C',.8)
    dot((x-r*.28,y-r*.25),r*.24,'#293951')
    dot((x+r*.37,y+r*.23),r*.17,'#2A3B52')
def choose(F,t):
    return min(F,key=lambda z:abs(z['t']-t))
def plottable(path):
    return json.loads(Path(path).read_text(encoding='utf-8'))
def cut_panel(t,x,y,w,h,time,tail=6,blind=False,allspace=False):
    F=t['frames']; f=choose(F,time)
    r=t['rocks']; cx=t['mid']['x']
    y0,y1=(-5,80) if allspace else (27,79)
    z=min(w/42,h/(y1-y0))
    def xy(a,b): return x+w*.5+(a-cx)*z,y+h*.5+((y0+y1)*.5-b)*z
    rect((x,y,x+w,y+h),panel)
    if not blind:
        for o,k in zip(r[::2],r[1::2]):
            a=xy(o['x'],o['y']);b=xy(k['x'],k['y'])
            for i in range(int(b[0]-a[0])//11):
                line((a[0]+i*11,a[1]),(a[0]+i*11+4,a[1]),'#2C4055')
        a,b=xy(cx-6,72),xy(cx+6,72)
        line(a,b,'#376B6D',1.3)
    for o in r:
        px,py=xy(o['x'],o['y']);rock(px,py,o['r']*z)
    hist=[a for a in F if f['t']-tail<=a['t']<=f['t']]
    for i,s in enumerate(f['s']):
        if not s or (i==0 and not allspace):continue
        co=(white if blind else (guard if i else hero))
        prev=None
        for j,g in enumerate(hist):
            if g['s'][i]:
                cur=xy(*g['s'][i][:2])
                if prev: line(prev,cur,blend(panel,co,.14+.72*j/len(hist)),1.6 if blind else 2.1)
                prev=cur
        px,py=xy(*s[:2]);R=(1.08 if blind else t['radii'][i]*.87)*z
        dot((px,py),R,co,bg,.75)
        if not blind:line((px,py),(px-R*.84*sin(s[2]),py-R*.84*cos(s[2])),bg,2)
    a=f['prize'];px,py=xy(a['x'],a['y']);R=.86*z
    d.polygon([pp(p) for p in [(px,py-R),(px+R,py),(px,py+R),(px-R,py)]],fill=prize,outline=bg,width=S)
    if not blind:
        for e in t['events']:
            if e['e']=='kill' and 0<time-e['t']<tail and e['id']>0:
                px,py=xy(e['x'],e['y'])
                for s in [-1,1]:
                    line((px-5,py-s*5),(px+5,py+s*5),'#E18579',2)
    return f
def wall(root='mouth_scout',seed=101):
    paths=[plottable(f'{root}-{m}-center-{seed}.json') for m in ['mouth','looseMouth']]
    setup(806,498)
    for n,t in enumerate(paths):
        for j,T in enumerate([0]+[q['at']+7 for q in t['row']['checkpoints']]):
            cut_panel(t,j*202,n*250,200,248,T,7.1,True)
    save('thumbnail.png')
    setup(1352,1090)
    label(32,20,'Shoot one ship. Watch the others.',34,white,True)
    label(33,74,'Matched starts  /  pilot fires at one minion at a time  /  enemy guns muted  /  seven seconds of travel per panel',19,data)
    for n,t in enumerate(paths):
        y=139+n*444
        label(32,y-17,['Only count openings the crew can span','Control   /   count every opening, even when it cannot be sealed'][n],22,[prize,data][n],True)
        for j,T in enumerate([0]+[q['at']+7 for q in t['row']['checkpoints']]):
            x=32+j*325
            f=cut_panel(t,x,y+30,312,363,T,7.1)
            label(x+8,y+43,['5 ships','4 ships','3 ships','2 ships'][j],17,white,True)
            label(x+301,y+43,f"{max(0,f['t']):.1f} s",16,data,False,'ra')
    label(32,1020,'Orange discs are defenders. The green diamond is the moving relic. A red cross marks the last kill.',18,data)
    label(32,1050,f'Openings are 25, 20 and 15 units wide, bottom to top. The shooter is below the frame. Petri seed {seed}.',17,dim)
    save('wall.png')
if __name__=='__main__':
    wall(*sys.argv[1:])

