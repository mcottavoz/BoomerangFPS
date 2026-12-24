"""Copie les fichiers générés (v5/) dans Assets/ et écrit leurs .meta (réglages d'import, GUID fixes).
À lancer APRÈS les générateurs, Unity fermé. Attention : remplace Assets/Art/KitDecor en entier."""
import os,shutil,json,hashlib,unicodedata,subprocess
ICI=os.path.dirname(os.path.abspath(__file__))+'/'; V=ICI+'v5/'; R=ICI+'../../'; A=R+'Assets/'
sa=lambda s:unicodedata.normalize('NFKD',s).encode('ascii','ignore').decode()
nouveaux=[]
def pose(src,dst):
    os.makedirs(os.path.dirname(A+dst),exist_ok=True); shutil.copyfile(src,A+dst); nouveaux.append(dst)
for d,o in (('Personnages','Resources/Personnages'),('Boomerangs','Resources/Boomerangs'),('BrasFPS','Resources/BrasFPS'),('Tenues','Resources/Tenues'),('Palettes','Resources/Palettes'),('Livres','Resources/Livres'),('Effets','Resources/Effets'),('Sons','Resources/Sons'),('Icones','Art/IconesSorts'),('KitLoin','Art/KitDecorLoin')):
    for f in sorted(os.listdir(V+d)): pose(V+d+'/'+f,o+'/'+f)
kit=json.load(open(V+'kit.json')); cat={k['nom']:sa(k['cat']) for k in kit}
shutil.rmtree(A+'Art/KitDecor')
for f in os.listdir(A+'Art/KitDecorLoin'):
    if f.split('.')[0]+'.glb' not in os.listdir(V+'KitLoin'): os.remove(A+'Art/KitDecorLoin/'+f)
for k in kit: pose(V+f"Kit/{k['nom']}.glb",f"Art/KitDecor/{cat[k['nom']]}/{k['nom']}.glb")
for p in ('Jardin','Temple','Marche'):
    d=json.load(open(V+f'Plans/{p}.json'))
    assert not (d['balayeurs'] or d['plateformes'] or d['ecraseurs'])
    for k in ('balayeurs','plateformes','ecraseurs'): del d[k]
    for x in d['pieces']: x['n']=cat[x['n']]+'/'+x['n']
    for k in ('apparitions','livres'): d[k]=[{'p':x} for x in d[k]]
    os.makedirs(A+'Data/Plans',exist_ok=True); f=f'Data/Plans/{p}.json'
    lignes=[]
    for k,v in d.items():
        if isinstance(v,list) and v and isinstance(v[0],dict): t='[\n    '+',\n    '.join(json.dumps(i,ensure_ascii=False) for i in v)+'\n  ]'
        else: t=json.dumps(v,ensure_ascii=False)
        lignes.append(f'  "{k}": {t}')
    open(A+f,'w').write('{\n'+',\n'.join(lignes)+'\n}\n'); json.load(open(A+f)); nouveaux.append(f)
guid=lambda p:hashlib.md5(('BoomerangFPS/'+p).encode()).hexdigest()
FIN="  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
def meta(p,corps): open(A+p+'.meta','w',newline='\n').write(f"fileFormatVersion: 2\nguid: {guid(p)}\n"+corps)
GLB="""ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 2
"""+FIN+"""  script: {fileID: 11500000, guid: 715df9372183c47e389bb6e19fbc3b52, type: 3}
  editorImportSettings:
    generateSecondaryUVSet: 0
  importSettings:
    nodeNameMethod: 1
    animationMethod: 1
    generateMipMaps: 0
    texturesReadable: 0
    defaultMinFilterMode: 9728
    defaultMagFilterMode: 9728
    anisotropicFilterLevel: 1
  instantiationSettings:
    mask: -1
    layer: 0
    skinUpdateWhenOffscreen: 1
    lightIntensityFactor: 1
    sceneObjectCreation: 2
  assetDependencies: []
  reportItems: []
"""
def TEX(sprite): return f"""TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  textureSettings:
    serializedVersion: 2
    filterMode: {1 if sprite else 0}
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: {1 if sprite else 0}
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  alphaUsage: 1
  alphaIsTransparency: {1 if sprite else 0}
  textureType: {8 if sprite else 0}
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 512
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: {1 if sprite else 0}
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
"""+FIN
def SON(m): return f"""AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {2 if m else 0}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 0.7
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: {1 if m else 0}
  ambisonic: 0
  3D: 1
"""+FIN
dossiers=set()
for p in nouveaux:
    e=p.rsplit('.',1)[1]
    meta(p, GLB if e=='glb' else TEX('IconesSorts' in p) if e=='png' else SON('Musique' in p) if e in('wav','ogg') else "TextScriptImporter:\n  externalObjects: {}\n"+FIN)
    d=os.path.dirname(p)
    while d not in('Resources','Art','Data',''): dossiers.add(d); d=os.path.dirname(d)
dossiers.add('Scripts/Combat')
for d in dossiers:
    meta(d,"folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n"+FIN)
for s in ('Game/CataloguePersonnages','Game/AssembleurPersonnage','Game/SonsJeu','Player/ApparencePersonnage','Player/BrasPremierePersonne','UI/ApercuPersonnageMenu','Boomerang/ApparenceBoomerang','Spells/VisuelsSpells','Editor/PlansDecor','Game/Journal','Combat/ReglesCombat','Combat/ZonesAuSol','Combat/CombatJoueur','Combat/SecousseCamera','Network/JoueurReseau.Combat','Network/SteamBoomerang','Boomerang/BoomerangPredit','Editor/VerifierProjet'):
    p=f'Scripts/{s}.cs'; assert os.path.exists(A+p),p
    meta(p,"MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n"+FIN)
L={'BoomerangExplosif':'Explosif','BoomerangFeu':'Feu','Bouclier':'Bouclier','Glace':'Glace','Inversion':'Inversion','Lenteur':'Lenteur','MultiBoomerang':'Multi','Telekinesie':'Telekinesie'}
for a,i in L.items():
    f=A+f'Scripts/Spells/Spell_{a}.asset'; b=open(f,'rb').read().decode(); import re
    b,n=re.subn(r'icone: \{[^}]*\}',f"icone: {{fileID: 21300000, guid: {guid(f'Art/IconesSorts/{i}.png')}, type: 3}}",b); assert n==1
    open(f,'wb').write(b.encode())
print(len(nouveaux),len(dossiers))
