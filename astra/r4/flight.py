from light import *

def stack(packets,n,file):
    w,h=packets[0]['W'],packets[0]['H']
    img=Image.new('RGB',((n*(w+7)-7)*p.S,(len(packets)//n*(h+7)-7)*p.S),'#040811')
    for i,r in enumerate(packets):img.paste(paint(r,False),pp((i%n*(w+7),i//n*(h+7))))
    img.resize((img.width//p.S,img.height//p.S),Image.Resampling.LANCZOS).save(file)
stack(json.loads(Path('trails.json').read_text()),4,'flight.png')
r=json.loads(Path('photo.json').read_text())
stack(r['cross']+r['no'],4,'flight-sequence.png')

