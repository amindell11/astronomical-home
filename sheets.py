from pathlib import Path
from PIL import Image,ImageDraw,ImageOps
d=Path('scratch/warship/wreck/round3')
ref=Path('C:/Users/amind/.codex/visualizations/2026/12/01/shoal-warship-imagegen/wreck-concepts/wreck-3.png')
def sheet(name,paths,labels,w,h,cols):
 out=Image.new('RGB',(cols*w,((len(paths)+cols-1)//cols)*(h+28)),(25,29,33));draw=ImageDraw.Draw(out)
 for i,(path,label) in enumerate(zip(paths,labels)):
  im=ImageOps.contain(Image.open(path).convert('RGB'),(w,h));x=i%cols*w;y=i//cols*(h+28);out.paste(im,(x+(w-im.width)//2,y+28+(h-im.height)//2));draw.text((x+10,y+6),label)
 out.save(d/name,quality=95)
sheet('01-match.png',[ref,d/'parallel.png'],['Picked concept','Unity | parallel comparison pose'],3344,1117,1)
sheet('02-tilts.jpg',sorted(d.glob('pose?.png')),['Pitch +20','Pitch -35','Roll +35','Pitch +45 / roll +25','Pitch -30 / roll -45'],1200,900,2)
sheet('03-slices.jpg',sorted(d.glob('slice?.png')),['Bow','Turret and tank cage','Forward break','Aft break and bridge','Reactor','Engine block'],1280,720,2)
sheet('04-faces.jpg',sorted(d.glob('face?.png')),['Forward section','Aft section'],960,700,2)
sheet('05-rounds.jpg',[p/f'slice{i}.png' for i in [0,4] for p in [d.parent/'round2',d]],['Round 2 | bow','Round 3 | bow','Round 2 | reactor','Round 3 | reactor'],1280,720,2)
out=Image.new('RGB',(1200,800))
for i,path in enumerate(sorted(d.glob('0?-*'))):out.paste(ImageOps.contain(Image.open(path),(400,400)),(i%3*400,i//3*400))
out.save(d/'summary.jpg')
