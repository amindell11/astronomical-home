import sys,json,math
from PIL import Image, ImageDraw, ImageFont
d=sys.argv[1]; mode=sys.argv[2]  # before | after
ships=["Bulwark","BulwarkElite","BulwarkMinion","BulwarkRival","Crimson","Nightshade","NightshadeElite","NightshadeMinion","NightshadeRival","Valis","ValisElite","ValisMinion","ValisRival","Vanguard"]
G=600; cell=0.01; Z=2
font=ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf",14); big=ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf",24)
def px(x,y,box): return ((x/cell+G/2-box[0])*Z, (G/2-y/cell-box[1])*Z)
def red(j): return j['crosses'] or not j['found'] or math.hypot(j['nx']-j['x'],j['ny']-j['y'])>0.04
tiles=[]; report=[]
for n in ships:
  a=json.load(open(f'{d}/{n}.json')); m=Image.open(f'{d}/{n}-mask.png').convert('L')
  bb=m.getbbox(); box=(max(0,bb[0]-90),max(0,bb[1]-90),min(G,bb[2]+90),min(G,bb[3]+90))
  m=m.crop(box); img=Image.new('RGB',(m.width*Z,m.height*Z),(12,13,20)); img.paste((70,74,90),mask=m.resize(img.size,Image.NEAREST))
  dr=ImageDraw.Draw(img); dr.text((8,4),n,fill=(235,235,240),font=big)
  for j in a['jets']:
    bad=red(j)
    if mode=='after' and j['found']: x,y=j['nx'],j['ny']; bad=False
    else: x,y=j['x'],j['y']
    col=(235,70,70) if bad else (80,220,120)
    x0,y0=px(x,y,box)
    if j['name'].startswith('Roll'):
      dr.ellipse((x0-7,y0-7,x0+7,y0+7),outline=col,width=2); x1,y1=px(x+j['dx']*0.25,y,box); dr.line((x0,y0,x1,y1),fill=col,width=1)
    else:
      x1,y1=px(x+j['dx']*0.6,y+j['dy']*0.6,box); dr.line((x0,y0,x1,y1),fill=col,width=3); ang=math.atan2(y1-y0,x1-x0)
      for s in (2.6,-2.6): dr.line((x1,y1,x1-11*math.cos(ang+s),y1-11*math.sin(ang+s)),fill=col,width=3)
      dr.ellipse((x0-4,y0-4,x0+4,y0+4),fill=col)
    dr.text((x0+7,y0+3),j['name'],fill=col,font=font)
    if mode=='before' and bad:
      why=[]
      if j['crosses']: why.append('wrong direction: flame crosses the hull')
      elif not j['onHull']: why.append('floating')
      else: why.append('buried')
      fix=f"move to ({j['nx']:.2f},{j['ny']:.2f})" if j['found'] else 'no clear spot within 0.6 u: needs a hand placement'
      report.append(f"{n} {j['name']} at ({j['x']:.2f},{j['y']:.2f}): {why[0]}; {fix}")
  tiles.append(img)
W=max(t.width for t in tiles); H=max(t.height for t in tiles); cols=5; rows=(len(tiles)+cols-1)//cols
sheet=Image.new('RGB',(cols*W,rows*H+50),(12,13,20))
for i,t in enumerate(tiles): sheet.paste(t,((i%cols)*W,50+(i//cols)*H))
title={'before':"RCS audit, current main, top view at 2x. Arrow = flame direction (0.6 u). Red = flame crosses the hull, nozzle floating, or nozzle buried >4 cm. Circles = roll jets (flame straight into/out of the screen; tick = side drawn).",
       'after':"RCS audit after the proposed moves (same view)."}[mode]
ImageDraw.Draw(sheet).text((12,12),title,fill=(220,220,230),font=ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf",22))
sheet.save(f'{d}/../rcs-audit-{mode}-labelled.png')
if mode=='before': open(f'{d}/../rcs-audit-report.txt','w',encoding='utf-8').write("\n".join(report)); print(len(report))
