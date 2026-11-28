import sys
exec(open('puff.py').read())
import os
FW=FH=128
def bake(kind,out):
    global W,H; 
    os.makedirs(out,exist_ok=True)
    bands=Image.new('RGB',(FW*4,FH*2)); glow=Image.new('L',(FW*4,FH*2))
    for f in range(8):
        rim=shape(kind,f,1,1); mid=shape(kind,f,.72,1)*rim; core=shape(kind,f,.42,1)*mid
        rgb=np.dstack([rim,mid,core])*255
        im=Image.fromarray(rgb.astype(np.uint8)).resize((FW,FH),Image.LANCZOS)
        x,y=(f%4)*FW,(f//4)*FH; bands.paste(im,(x,y))
        g=im.split()[0].filter(ImageFilter.GaussianBlur(9)); glow.paste(g,(x,y))
    bands.save(f'{out}/Rcs_{kind}_Bands.png'); glow.save(f'{out}/Rcs_{kind}_Glow.png')
for k in ('stub','fan'): bake(k,'/tmp/claude-0/rcs/bake')
