import re,uuid,os,hashlib
E=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),*['..']*4)).replace(os.sep,'/')+'/src/Asteroids3D/Assets/Visuals/Environment/Scenery/Shoal/'
kit=open(E+'Homestead/Shoal Wrecks Paint.mat',encoding='utf8').read()
def guid(p):return re.search(r'guid: (\w+)',open(p+'.meta',encoding='utf8').read())[1]
for k in('Base','Shadow','Light','Ink','Emission'):
    p=E+f'Salvage/Shoal_Salvage_{k}.png'
    if not os.path.exists(p+'.meta'):
        t=open(E+f'Homestead/Shoal_Wrecks_{k}.png.meta',encoding='utf8').read();open(p+'.meta','w',encoding='utf8',newline='\n').write(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,t,count=1))
    kit=kit.replace(guid(E+f'Homestead/Shoal_Wrecks_{k}.png'),guid(p))
def put(path,name,**kv):
    t=kit.replace('m_Name: Shoal Wrecks Paint','m_Name: '+name)
    for a,b in kv.items():
        t,n=re.subn(r'(    - '+a+r': ).*',lambda m:m[1]+b,t);assert n==1,(a,n)
    open(E+path,'w',encoding='utf8',newline='\n').write(t)
put('Salvage/Shoal Salvage.mat','Shoal Salvage')
L='{r: %s, g: %s, b: %s, a: 1}'
put('Solid/Shoal Solid.mat','Shoal Solid')
put('Solid/Shoal Hull Cover.mat','Shoal Hull Cover',_BaseColor=L%((1.22,)*3),_ContourMaskWrite='1')
