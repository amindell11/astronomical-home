"""Compare the six fitted renders at a common number of pixels per Blender unit."""
from pathlib import Path
import json
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).resolve().parents[1]/"renders"
order = ("radiator","lift","mirror","lifeboats","capstan","receiver")
reports = {tag:json.loads((folder/(tag+".json")).read_text()) for tag in order}
font = lambda n: ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf",n)
bg = (17,19,36)
for view,suffix,output in (("oblique","","fighter-scale"),("overhead","-top","fighter-scale-overhead")):
    title = "Shoal wreck props" if view=="oblique" else "Shoal wreck props from above"
    cell_w=830
    ratio = cell_w/max(v["width"][view] for v in reports.values())
    pictures={}
    for tag,report in reports.items():
        im=Image.open(folder/(tag+suffix+".png")).convert("RGB")
        w=round(report["width"][view]*ratio)
        pictures[tag]=im.resize((w,round(w*im.height/im.width)),Image.Resampling.LANCZOS)
    row_heights=[max(pictures[a].height,pictures[b].height)+62 for a,b in zip(order[::2],order[1::2])]
    sheet=Image.new("RGB",(2*cell_w+52,100+sum(row_heights)),bg)
    draw=ImageDraw.Draw(sheet)
    draw.text((20,12),title,font=font(39),fill="#ece4d2")
    draw.text((22,60),"Common scale throughout. White fighter = 2 units. Prop spans include loose pieces.",font=font(21),fill="#bcb7a9")
    y=100
    for i,tag in enumerate(order):
        row=i//2
        x=16+(i%2)*(cell_w+20)
        report=reports[tag]; im=pictures[tag]
        sheet.paste(im,(x+(cell_w-im.width)//2,y+49+(row_heights[row]-55-im.height)//2))
        draw.text((x+12,y+7),report["name"],font=font(28),fill="#ece4d2")
        dims=report["xyz"]
        text=f"{max(dims):.1f} u  /  {max(dims)/report['fighter']:.1f} fighters"
        draw.text((x+cell_w-12,y+12),text,anchor="ra",font=font(21),fill="#c8baa3")
        if i%2:
            y+=row_heights[row]
            if i<5:
                draw.line((20,y-1,sheet.width-20,y-1),fill="#333447")
    sheet.save(folder/(output+".jpg"),quality=94,subsampling=0)
