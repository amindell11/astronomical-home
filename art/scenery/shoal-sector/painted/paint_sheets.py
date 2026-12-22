from pathlib import Path
from PIL import Image,ImageDraw,ImageFont,ImageOps
import numpy as np,json
import sys
sys.dont_write_bytecode=True
from paint_groups import from_args
out=Path(__file__).resolve().parent/'renders';src=Path(sys.argv[1])
def group_sheets(group):
    dest=out/group.folder;dest.mkdir(parents=True,exist_ok=True)
    rows=json.loads((out.parents[1]/'blockout/manifest.json').read_text())
    subjects=[('Shoal capital warship','REFERENCE'),('Bastion hangar','REFERENCE'),('Lantern Rock','REFERENCE')]
    subjects.extend((r['name'],f"{max(r['dimensions'].values()):.1f} u") for r in rows if r['id'] in group.ids)
    if group.name=='SmallCraft':
        subjects=[('Shoal capital warship','REFERENCE'),('Lantern Rock','REFERENCE'),('Houseboat','REFERENCE'),('Scrap Bales','REFERENCE')]+subjects[3:]
    if group.name=='Mining':subjects.append(('Meeting Hall  /  deck correction','34.4 u'))
    w,h=800,600;pad=14;cols=4 if group.name=='SmallCraft' else 3
    for locale in ('CoralSunset','CopperTurquoise'):
        backing=Image.fromarray(np.load(src/(locale+'.npy')))
        sky=ImageOps.fit(backing.crop((214,239,524,482)),(w,h)).convert('RGBA')
        title='Coral Sunset' if locale=='CoralSunset' else 'Copper Turquoise'
        for height in (30,9):
            sheet=Image.new('RGB',(cols*(w+pad)+pad,93+(h+48)*((len(subjects)+cols-1)//cols)),(27,31,34))
            draw=ImageDraw.Draw(sheet)
            draw.text((pad,17),f'Shoal {group.display_name}   /   {title}   /   {height}-unit field',font=ImageFont.truetype('segoeuib.ttf',39),fill=(233,228,211))
            for j,(name,info) in enumerate(subjects):
                x=pad+(j%cols)*(w+pad);y=82+j//cols*(h+48)
                with Image.open(src/f'{locale}-{j}-{height}.png') as frame:
                    tile=Image.alpha_composite(sky,frame.convert('RGBA').resize((w,h),Image.Resampling.LANCZOS))
                sheet.paste(tile,(x,y))
                draw.text((x,y+h+4),name,font=ImageFont.truetype('segoeuib.ttf',22),fill=(230,225,210))
                draw.text((x+w,y+h+8),info,font=ImageFont.truetype('consola.ttf',17),anchor='ra',fill=(183,185,169))
            sheet.save(dest/f'{locale}-{height}u.png')

    if group.name=='SmallCraft':
        native=Image.new('RGB',(4*375+12,2*284+70),(27,31,34));d=ImageDraw.Draw(native)
        d.text((12,12),'Small craft   /   native detail crops',font=ImageFont.truetype('segoeuib.ttf',26),fill=(234,229,215))
        for k,(locale,fx,fy) in enumerate([('CoralSunset',.51,.5),('CopperTurquoise',.61,.51),('CoralSunset',.5,.5),('CopperTurquoise',.63,.5),
                                            ('CoralSunset',.5,.5),('CopperTurquoise',.5,.5),('CoralSunset',.54,.5),('CopperTurquoise',.5,.5)]):
            with Image.open(src/f'{locale}-{k+4}-9.png') as frame:
                bg=ImageOps.fit(Image.fromarray(np.load(src/(locale+'.npy'))).crop((214,239,524,482)),frame.size).convert('RGBA')
                left=round(frame.width*fx-181);top=round(frame.height*fy-118)
                tile=Image.alpha_composite(bg,frame).crop((left,top,left+362,top+236))
            x=12+k%4*375;y=60+k//4*284;native.paste(tile,(x,y))
            d.text((x,y+242),subjects[k+4][0],font=ImageFont.truetype('segoeui.ttf',18),fill=(230,225,210))
        native.save(dest/'native-details.png')
        proof=Image.new('RGB',(1198,623),(27,31,34));d=ImageDraw.Draw(proof)
        d.text((12,12),'30-unit field   /   native pixels',font=ImageFont.truetype('segoeuib.ttf',27),fill=(234,229,215))
        for j,locale in enumerate(('CoralSunset','CopperTurquoise')):
            for k,(file,title) in enumerate(((f'{locale}-7-30.png','Lamp string'),(f'{locale}-net-phase-0.png','Cargo net'),(f'{locale}-net-phase-1.png','Cargo net  /  half-pixel camera offset'))):
                with Image.open(src/file) as frame:
                    bg=ImageOps.fit(Image.fromarray(np.load(src/(locale+'.npy'))).crop((214,239,524,482)),frame.size).convert('RGBA')
                    tile=Image.alpha_composite(bg,frame)
                    ww=510 if k==0 else 318;l=(tile.width-ww)//2;top=(tile.height-209)//2
                    tile=tile.crop((l,top,l+ww,top+209))
                x=[12,536,866][k];y=71+j*275;proof.paste(tile,(x,y))
                d.text((x,y+214),title,font=ImageFont.truetype('segoeui.ttf',17),fill=(230,225,210))
                if k==0:d.text((x,y+236),locale,font=ImageFont.truetype('consola.ttf',16),fill=(184,188,174))
        proof.save(dest/'game-detail.png')
    if group.name=='Mining':
        detail=Image.new('RGB',(3*610+14,2*510+74),(27,31,34));draw=ImageDraw.Draw(detail)
        draw.text((14,10),'Headframe Rock   /   9-unit field',font=ImageFont.truetype('segoeuib.ttf',34),fill=(234,229,215))
        for j,locale in enumerate(('CoralSunset','CopperTurquoise')):
            sky=ImageOps.fit(Image.fromarray(np.load(src/(locale+'.npy'))).crop((214,239,524,482)),(596,447)).convert('RGBA')
            for k,key in enumerate(('winder','shaft','chute')):
                with Image.open(src/f'{locale}-{key}.png') as frame:
                    tile=Image.alpha_composite(sky,frame.convert('RGBA').resize(sky.size,Image.Resampling.LANCZOS))
                x=14+k*610;y=65+j*510;detail.paste(tile,(x,y))
                draw.text((x,y+452),locale+'   /   '+key,font=ImageFont.truetype('segoeui.ttf',21),fill=(230,225,210))
        detail.save(dest/'headframe.png')
        cuts=[('CopperTurquoise','chute',.46,.51,'Headframe / chute'),('CoralSunset','4-9',.84,.45,'Sorter / discharge'),
              ('CopperTurquoise','5-9',.47,.58,'Claim 17 / rotary table'),('CoralSunset','6-9',.65,.48,'Claim 42 / auger'),
              ('CopperTurquoise','7-9',.72,.51,'Drums / bands and donor plate'),('CoralSunset','8-30',.67,.35,'Hall / shoulder repairs')]
        native=Image.new('RGB',(3*402+12,2*307+69),(27,31,34));draw=ImageDraw.Draw(native)
        draw.text((12,12),'Mining and hall correction   /   native render crops',font=ImageFont.truetype('segoeuib.ttf',26),fill=(234,229,215))
        for j,(locale,key,x,y,caption) in enumerate(cuts):
            with Image.open(src/f'{locale}-{key}.png') as frame:
                sky=ImageOps.fit(Image.fromarray(np.load(src/(locale+'.npy'))).crop((214,239,524,482)),frame.size).convert('RGBA')
                left=round(frame.width*x-195);top=round(frame.height*y-132)
                tile=Image.alpha_composite(sky,frame.convert('RGBA')).crop((left,top,left+390,top+264))
            X=12+(j%3)*402;Y=60+(j//3)*307;native.paste(tile,(X,Y))
            draw.text((X,Y+268),caption,font=ImageFont.truetype('segoeui.ttf',18),fill=(230,225,210))
        native.save(dest/'native-details.png')

    if group.name=='Homes':
        plate=Image.new('RGB',(3*670+14,2*545+74),(27,31,34));labels=ImageDraw.Draw(plate)
        labels.text((14,12),'Meeting Hall   /   9-unit field',font=ImageFont.truetype('segoeuib.ttf',34),fill=(233,228,211))
        for j,locale in enumerate(('CoralSunset','CopperTurquoise')):
            sky=ImageOps.fit(Image.fromarray(np.load(src/(locale+'.npy'))).crop((214,239,524,482)),(656,492)).convert('RGBA')
            for k,(key,caption) in enumerate((('stage','Stage and benches'),('court','Games court'),('entrance','Entrance and forward hold'))):
                with Image.open(src/f'{locale}-hall-{key}.png') as frame:tile=Image.alpha_composite(sky,frame.convert('RGBA').resize(sky.size,Image.Resampling.LANCZOS))
                x=14+k*670;y=65+j*545;plate.paste(tile,(x,y))
                labels.text((x,y+497),('Coral Sunset' if j==0 else 'Copper Turquoise')+'  /  '+caption,font=ImageFont.truetype('segoeui.ttf',20),fill=(230,225,210))
        plate.save(dest/'meeting-hall.png')
        title_font=ImageFont.truetype('segoeuib.ttf',26);label_font=ImageFont.truetype('segoeui.ttf',19)
        proof=Image.new('RGB',(3*404+12,2*315+65),(27,31,34));draw=ImageDraw.Draw(proof)
        draw.text((12,12),'Copper Turquoise   /   native detail crops',font=title_font,fill=(233,228,211))
        for k,(px,py) in enumerate(((.47,.50),(.51,.50),(.62,.70),(.68,.50),(.48,.62),(.48,.82))):
            with Image.open(src/f'CopperTurquoise-{k+3}-9.png') as frame:
                sky=ImageOps.fit(Image.fromarray(np.load(src/'CopperTurquoise.npy')).crop((214,239,524,482)),frame.size).convert('RGBA')
                tile=Image.alpha_composite(sky,frame)
                left=int(px*tile.width-196);top=int(py*tile.height-134)
                tile=tile.crop((left,top,left+392,top+268))
            x=12+(k%3)*404;y=60+(k//3)*315
            proof.paste(tile,(x,y));draw.text((x,y+273),subjects[k+3][0],font=label_font,fill=(230,225,210))
        proof.save(dest/'native-details.png')

    marks=json.loads((src/'marks.json').read_text())
    if marks:
        sheet=Image.new('RGB',(1024,76+370*((len(marks)+1)//2)),(27,31,34));draw=ImageDraw.Draw(sheet)
        draw.text((16,14),'Player-side markings   /   reimported FBXs',font=ImageFont.truetype('segoeuib.ttf',28),fill=(233,228,211))
        for j,(i,name,part,text) in enumerate(marks):
            x=12+506*(j%2);y=67+370*(j//2)
            with Image.open(src/f'stencil-{i}.png') as f:sheet.paste(f.resize((492,328),Image.Resampling.LANCZOS),(x,y))
            draw.text((x,y+332),name+'   /   '+text,font=ImageFont.truetype('segoeui.ttf',21),fill=(230,225,210))
        sheet.save(dest/'stencils.png')


group=from_args(sys.argv)
if group.name!='Homestead':
    group_sheets(group)
    sys.exit(0)

names=['Shoal capital warship  /  foredeck','Bastion  /  hangar rock','01  Lantern Rock  /  west',
       '01  Lantern Rock  /  southeast lobe','18  Chain Ferry  /  winch','Shoal capital warship  /  machinery',
       '14  Houseboat','31  Scrap Bales']
for h in [30,9]:
    w=1000;t=w*3//4;pad=20
    sheet=Image.new('RGB',(2*w+pad*3,130+4*(t+62)),(27,31,34));draw=ImageDraw.Draw(sheet)
    draw.text((pad,16),'SHOAL    /    HOMESTEAD',font=ImageFont.truetype('consolab.ttf',24),fill=(177,181,156))
    draw.text((pad,48),f'{"Game height" if h==30 else "Close view"}   ·   {h}-unit vertical field',font=ImageFont.truetype('segoeuib.ttf',40),fill=(232,228,211))
    for i,title in enumerate(names):
        x=pad+(i%2)*(w+pad);y=118+(i//2)*(t+62)
        sheet.paste(Image.open(src/f'{i}-{h}.png').resize((w,t),Image.Resampling.LANCZOS),(x,y))
        draw.text((x,y+t+5),title,font=ImageFont.truetype('segoeuib.ttf',23),fill=(224,222,209))
    sheet.save(out/f'shoal-{h}u.png')

# Copy pixels directly from the native 1440 x 1080 close renders.
crops=[('4-9',.69,.40,'Drive drum / sectors'),('4-9',.38,.64,'Winch deck / joints'),
       ('3-9',.32,.32,'Southeast basalt / bedding'),('1-9',.52,.45,'Bastion / ledges'),
       ('float-0',.50,.50,'Guide float / access hood'),('float-1',.54,.66,'Load float / pallet')]
cw,ch=360,260
proof=Image.new('RGB',(3*(cw+12)+12,2*(ch+43)+67),(27,31,34))
draw=ImageDraw.Draw(proof)
draw.text((12,12),'Native render crops   ·   9-unit field   ·   1:1',font=ImageFont.truetype('segoeuib.ttf',24),fill=(232,228,211))
for j,(index,x,y,title) in enumerate(crops):
    with Image.open(src/f'{index}.png') as frame:
        left=round(x*frame.width-cw/2);top=round(y*frame.height-ch/2)
        tile=frame.crop((left,top,left+cw,top+ch))
    dest=(12+(j%3)*(cw+12),54+(j//3)*(ch+43))
    proof.paste(tile,dest)
    draw.text((dest[0],dest[1]+ch+4),title,font=ImageFont.truetype('segoeui.ttf',18),fill=(224,222,209))
proof.save(out/'native-crops.png')
