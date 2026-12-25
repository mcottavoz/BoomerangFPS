"""Pages 3D de démonstration (essai jouable, persos, décor, livres, sons). Lancer après les générateurs, puis : python3 -m http.server"""
import os,json,base64,shutil
P=os.path.dirname(os.path.abspath(__file__))+'/'; V=P+'../GenerateurPersonnages/v5/'
b=lambda f:base64.b64encode(open(V+f,'rb').read()).decode()
C=["Mochi","Capitaine_Moustache","Pixel","Nougat","Biscotte","Nova"]; B=["Classico","Croissant_Lunaire","Eclair","Nuage","Spirale","Etoile"]
T=[(f[:-4],'Tenues/'+f) for f in sorted(os.listdir(V+'Tenues'))]; L=[('Livre_'+f[:-4],'Livres/'+f) for f in sorted(os.listdir(V+'Livres'))]; I=[('Icone_'+f[:-4],'Icones/'+f) for f in sorted(os.listdir(V+'Icones'))]
bo=lambda l:[x for n in l for x in((n,f'Boomerangs/{n}.glb'),(n+'_Sorts',f'Boomerangs/{n}_Sorts.glb'))]
pe=lambda l,bras=1:[x for n in l for x in [(n,f'Personnages/{n}.glb')]+([('Bras_'+n,f'BrasFPS/{n}.glb'),(n+'_1',f'Palettes/{n}_1.png'),(n+'_2',f'Palettes/{n}_2.png')] if bras else [])]
def pk(f,l): open(P+f+'.json','w').write('[\n'+',\n'.join(json.dumps({'nom':n,'b64':b(s)}) for n,s in l)+'\n]')
for p in('persos','kit','livres','demo','sons'):
    for d in('m','s'): shutil.rmtree(P+p+'/'+d,ignore_errors=True)
    if p!='sons': shutil.copy(P+'commun/vue.js',P+p+'/vue.js')
kit=json.load(open(V+'kit.json')); plans=[json.load(open(V+f'Plans/{n}.json')) for n in('Jardin','Temple','Marche')]; U={x['n'] for q in plans for x in q['pieces']}
pk('persos/nova',pe(['Nova','Pixel'])+bo(['Etoile','Eclair'])); pk('persos/autres',pe([c for c in C if c not in('Nova','Pixel')])+bo([x for x in B if x not in('Etoile','Eclair')])+T)
for p in('demo','kit'):
    pk(p+'/decor',[(k['nom'],f"Kit/{k['nom']}.glb") for k in kit if p=='kit' or k['nom'] in U]+([(n[:-4]+'_loin','KitLoin/'+n) for n in sorted(os.listdir(V+'KitLoin')) if n[:-4] in U] if p=='demo' else [])+L); pk(p+'/persos',pe(C,p=='demo')+bo(B)+(T+I if p=='demo' else []))
    open(P+p+'/plans.json','w').write('[\n'+',\n'.join(json.dumps(q,ensure_ascii=False,separators=(',',':')) for q in plans)+'\n]')
json.dump(kit,open(P+'kit/pieces.json','w'),ensure_ascii=False)
pk('livres/livres',L+I); pk('livres/boomerangs',bo(B))
S=json.load(open(V+'sons.json')); pk('demo/sons',[('son_'+s['nom'],f"mp3/{s['nom']}.mp3") for s in S])
open(P+'sons/sons.json','w').write('[\n'+',\n'.join(json.dumps({**s,'b64':b(f"mp3/{s['nom']}.mp3")},ensure_ascii=False) for s in S)+'\n]')
for p in('persos','kit','livres','demo','sons'): print(p,{f:os.path.getsize(P+p+'/'+f)//1024 for f in sorted(os.listdir(P+p))})
