from pathlib import Path
import numpy as np,cv2
from PIL import Image
d=next(Path('src').rglob('Capital Warship/Deck.png')).parent
ref=np.asarray(Image.open('C:/Users/amind/.codex/visualizations/2026/12/01/shoal-warship-imagegen/wreck-concepts/wreck-3.png').convert('RGB'))
work=Path('scratch/warship/wreck/round3')
old=d/'Wreck Deck.png'
if not (work/'source.png').exists():(work/'source.png').write_bytes(old.read_bytes())
im=np.asarray(Image.open(work/'source.png').convert('RGB')).copy()
H,W=im.shape[:2]
# Repaint the shadow and old barrel silhouettes on the deck below the removed guns.
mask=np.zeros((H,W),dtype=np.uint8)
cv2.rectangle(mask,(int(W*13/205),int(H*.37)),(int(W*33.5/205),int(H*.63)),255,-1)
small=cv2.resize(im,(W//4,H//4),interpolation=cv2.INTER_AREA)
clean=cv2.inpaint(small,cv2.resize(mask,(W//4,H//4)),7,cv2.INPAINT_TELEA)
blend=(cv2.GaussianBlur(mask,(0,0),5).astype(float)/255)[:,:,None]
im=(im*(1-blend)+cv2.resize(clean,(W,H),interpolation=cv2.INTER_CUBIC)*blend).astype(np.uint8)
for x,y,hw,hh,u,v,uw,vh in [(-96,0,7.8,7.6,36,148,36,33),(-65,11,8,5.2,239,64,36,23),(-63,1,4,4,201,126,16,16),(-13,-17,5.8,4.1,360,221,22,17),(22,0,8,4,648,144,33,17),(21,10,6,5,620,103,28,24)]:
 a,b=round((x+102.5-hw)*W/205),round((x+102.5+hw)*W/205)
 c,e=round((.5-(y+hh)/42.59)*H),round((.5-(y-hh)/42.59)*H)
 a=max(0,a);c=max(0,c);b=min(W,b);e=min(H,e)
 X,Y=np.meshgrid(np.linspace(-1,1,b-a),np.linspace(-1,1,e-c))
 sample=cv2.remap(ref,((u+X*uw)*ref.shape[1]/1000).astype('float32'),((v+Y*vh)*ref.shape[1]/1000).astype('float32'),cv2.INTER_CUBIC)
 alpha=np.clip((1-np.sqrt(X**2+Y**2))/.23,0,1)[:,:,None]
 im[c:e,a:b]=im[c:e,a:b]*(1-alpha)+sample*alpha
Image.fromarray(im).save(old)



