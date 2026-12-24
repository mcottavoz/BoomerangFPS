// Outils partagés par les pages 3D BoomerangFPS (chargement des modèles, assemblage d'un personnage, arènes).
const Vue = (() => {
  const loader = new THREE.GLTFLoader(), tampons = {};
  const versTampon = s => { const b = atob(s), u = new Uint8Array(b.length); for (let i = 0; i < b.length; i++) u[i] = b.charCodeAt(i); return u.buffer; };
  // Un paquet (<nom>.json) contient [{nom, b64}, ...] : modèles .glb et images .png
  const paquets = [];
  const tampon = async nom => { for (const p of [null, ...paquets]) { await p; if (tampons[nom]) return tampons[nom]; } await Promise.all(paquets); if (!tampons[nom]) throw Error(nom + ' introuvable'); return tampons[nom]; };
  const image = async nom => URL.createObjectURL(new Blob([await tampon(nom)], { type: 'image/png' }));
  const paquet = (nom, surProgres) => { const p = lire(nom, surProgres); paquets.push(p); return p; };
  async function lire(nom, surProgres) {
    const r = await fetch(nom + '.json'); if (!r.ok) throw Error(nom + ' introuvable');
    const lecteur = r.body.getReader(), morceaux = []; let recu = 0;
    for (;;) { const { done, value } = await lecteur.read(); if (done) break; morceaux.push(value); recu += value.length; surProgres?.(recu); }
    for (const { nom: n, b64 } of JSON.parse(await new Blob(morceaux).text())) tampons[n] = versTampon(b64);
  }
  const analyser = async nom => { const t = await tampon(nom); return new Promise((ok, ko) => loader.parse(t, '', ok, ko)); };
  const ombres = o => { o.traverse(n => { if (n.isMesh) { n.castShadow = n.receiveShadow = true; n.frustumCulled = false; } }); return o; };
  const modele = async nom => { const g = await analyser(nom); ombres(g.scene); return g; };
  const trouver = (o, nom) => { let r = null; o.traverse(n => { if (!r && n.name === nom) r = n; }); return r; };

  function rendu(canvas, fov, proche = .05, loin = 300) {
    const r = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true, preserveDrawingBuffer: true });
    r.setPixelRatio(Math.min(devicePixelRatio, 2)); r.outputEncoding = THREE.sRGBEncoding;
    r.shadowMap.enabled = true; r.shadowMap.type = THREE.PCFSoftShadowMap;
    const cam = new THREE.PerspectiveCamera(fov, 1, proche, loin);
    const taille = () => { const w = canvas.clientWidth, h = canvas.clientHeight; if (!w || !h) return; r.setSize(w, h, false); cam.aspect = w / h; cam.updateProjectionMatrix(); };
    const ro = new ResizeObserver(taille); ro.observe(canvas); taille();
    return { r, cam, ro };
  }

  const palettes = {};
  async function palette(perso, variante) {
    if (!variante) return null;
    const n = perso + '_' + variante;
    return palettes[n] ??= image(n).then(u => new THREE.TextureLoader().loadAsync(u)).then(t => { t.flipY = false; t.encoding = THREE.sRGBEncoding; t.magFilter = t.minFilter = THREE.NearestFilter; t.generateMipmaps = false; t.needsUpdate = true; return t; });
  }
  async function peindre(o, perso, variante) {
    const t = await palette(perso, variante); if (!t) return;
    o.traverse(n => { if (n.isMesh) { n.material = n.material.clone(); n.material.map = t; } });
  }

  const SORTS = ['Feu', 'Glace', 'Explosif', 'Multi', 'Chaos'];
  // Boomerang avec ses accessoires ; montrer(['Feu', ...]) allume ceux qu'on veut
  async function boomerang(nom, sorts = []) {
    const g = new THREE.Group(), [a, b] = await Promise.all([modele(nom), modele(nom + '_Sorts')]);
    g.add(a.scene, b.scene); g.userData.prise = trouver(a.scene, 'Prise');
    g.userData.montrer = l => SORTS.forEach(s => { trouver(b.scene, s).visible = l.includes(s); });
    g.userData.montrer(sorts);
    return g;
  }
  // Le repère "Prise" du boomerang doit tomber exactement sur la main
  function mettreEnMain(b, main) {
    const h = new THREE.Group(); h.add(b); b.userData.prise.updateMatrix();
    h.matrixAutoUpdate = false; h.matrix.copy(b.userData.prise.matrix).invert(); main.add(h); return h;
  }

  const BOUCLES = ['Idle', 'Course', 'Chute', 'Etourdi', 'Victoire', 'Danse', 'Vide', 'Flotte'];
  function animer(g) {
    const mixer = new THREE.AnimationMixer(g.scene), actions = {}; let courant = null;
    g.animations.forEach(c => { const a = mixer.clipAction(c); if (!BOUCLES.includes(c.name)) { a.setLoop(THREE.LoopOnce); a.clampWhenFinished = true; } actions[c.name] = a; });
    return {
      mixer, actions, get nom() { return courant?.getClip().name; },
      jouer(n, fondu = .15, rejouer = true) {
        const s = actions[n]; if (!s || (s === courant && !rejouer)) return 0;
        const avant = courant; s.reset().setEffectiveWeight(1).setEffectiveTimeScale(1).play();
        if (avant && avant !== s) { if (fondu) avant.crossFadeTo(s, fondu, false); else avant.stop(); }
        courant = s; return s.getClip().duration;
      },
      figer(n, ratio) { const s = actions[n]; if (courant !== s) this.jouer(n, .08); s.paused = true; s.time = ratio * s.getClip().duration * .98; },
    };
  }

  // look = {perso, variante, tenue:{f, os}, boom, sorts}
  async function personnage(look) {
    const g = await modele(look.perso); await peindre(g.scene, look.perso, look.variante);
    if (look.tenue?.f) { const t = await modele(look.tenue.f); trouver(g.scene, look.tenue.os || 'Head').add(t.scene); }
    const boom = await boomerang(look.boom, look.sorts || []); const main = mettreEnMain(boom, trouver(g.scene, 'BoomerangEnMain'));
    const visages = []; g.scene.traverse(n => { if (n.name.startsWith('Visage_')) visages.push(n); });
    return { objet: g.scene, anim: animer(g), boom, main, visages };
  }
  async function bras(look) {
    const g = await modele('Bras_' + look.perso); await peindre(g.scene, look.perso, look.variante);
    const boom = await boomerang(look.boom, look.sorts || []); const main = mettreEnMain(boom, trouver(g.scene, 'BoomerangEnMain'));
    g.scene.traverse(n => { if (n.isMesh) n.castShadow = n.receiveShadow = false; });
    return { objet: g.scene, anim: animer(g), boom, main };
  }

  // Arène : une InstancedMesh par sorte de pièce, une seule matière
  // Au-delà de LOIN mètres, les pièces qui ont une version allégée (<nom>_loin) l'utilisent : maj(position) refait le tri
  const LOIN = 15;
  async function arene(plan) {
    const g = new THREE.Group(), sortes = {}, tri = []; let matiere = null, tris = 0;
    plan.pieces.forEach(p => (sortes[p.n] ??= []).push(p));
    const m = new THREE.Matrix4(), q = new THREE.Quaternion(), Y = new THREE.Vector3(0, 1, 0);
    for (const [n, liste] of Object.entries(sortes)) {
      const s = (await analyser(n)).scene; s.updateMatrixWorld(true);
      s.traverse(o => {
        if (!o.isMesh) return;
        matiere ??= o.material;
        const im = new THREE.InstancedMesh(o.geometry, matiere, liste.length); im.castShadow = im.receiveShadow = true; im.frustumCulled = false;
        liste.forEach((p, i) => { m.compose(new THREE.Vector3(...p.p), q.setFromAxisAngle(Y, p.r * Math.PI / 180), new THREE.Vector3(...p.e)).multiply(o.matrixWorld); im.setMatrixAt(i, m); });
        if (tampons[n + '_loin']) tri.push({ n, liste, im, M: liste.map((_, i) => { const x = new THREE.Matrix4(); im.getMatrixAt(i, x); return x; }) });
        tris += (o.geometry.index ? o.geometry.index.count : o.geometry.attributes.position.count) / 3 * liste.length; g.add(im);
      });
    }
    for (const t of tri) (await analyser(t.n + '_loin')).scene.traverse(o => { if (o.isMesh) { t.loin = new THREE.InstancedMesh(o.geometry, matiere, t.liste.length); t.loin.count = 0; t.loin.receiveShadow = true; t.loin.frustumCulled = false; g.add(t.loin); } });
    g.userData.maj = c => { for (const t of tri) { let a = 0, b = 0; t.liste.forEach((p, i) => { const d = (p.p[0] - c.x) ** 2 + (p.p[1] - c.y) ** 2 + (p.p[2] - c.z) ** 2; if (d < LOIN * LOIN) t.im.setMatrixAt(a++, t.M[i]); else t.loin.setMatrixAt(b++, t.M[i]); }); t.im.count = a; t.loin.count = b; t.im.instanceMatrix.needsUpdate = t.loin.instanceMatrix.needsUpdate = true; } };
    g.userData.tris = Math.round(tris); return g;
  }
  const couleur = c => new THREE.Color(c[0], c[1], c[2]).convertSRGBToLinear();
  // Soleil, ciel et brume d'un plan ; ombres calculées une seule fois (le décor ne bouge pas)
  function ambiance(scene, plan, r) {
    const g = new THREE.Group(), e = plan.taille * .72;
    g.add(new THREE.HemisphereLight(couleur(plan.ciel), couleur(plan.terre), .95));
    const s = new THREE.DirectionalLight(couleur(plan.soleil), plan.intensite), [rx, ry] = plan.direction.map(a => a * Math.PI / 180);
    s.position.set(Math.sin(ry) * Math.cos(rx), Math.sin(rx), -Math.cos(ry) * Math.cos(rx)).multiplyScalar(60);
    s.castShadow = true; s.shadow.mapSize.set(2048, 2048); s.shadow.normalBias = .04; Object.assign(s.shadow.camera, { left: -e, right: e, top: e, bottom: -e, near: 5, far: 120 });
    g.add(s, s.target); scene.add(g); scene.background = couleur(plan.brouillard); scene.fog = new THREE.Fog(scene.background, 40, 140);
    r.shadowMap.autoUpdate = false; r.shadowMap.needsUpdate = true; return g;
  }
  return { paquet, tampon, image, modele, trouver, rendu, personnage, bras, boomerang, mettreEnMain, animer, arene, ambiance, couleur, SORTS };
})();
const PERSOS = [
  { nom: 'Mochi', f: 'Mochi', boom: 'Classico', variantes: ['Origine', 'Chocolat', 'Minuit'], c: '#ec8c68' },
  { nom: 'Capitaine Moustache', f: 'Capitaine_Moustache', boom: 'Croissant_Lunaire', variantes: ['Origine', 'Corsaire', 'Caramel'], c: '#8e959e' },
  { nom: 'Pixel', f: 'Pixel', boom: 'Eclair', variantes: ['Origine', 'Arctique', 'Néon'], c: '#e27a3a' },
  { nom: 'Nougat', f: 'Nougat', boom: 'Nuage', variantes: ['Origine', 'Sakura', 'Fumé'], c: '#c45e2e' },
  { nom: 'Biscotte', f: 'Biscotte', boom: 'Spirale', variantes: ['Origine', 'Vanille', 'Cacao'], c: '#c8864a' },
  { nom: 'Nova', f: 'Nova', boom: 'Etoile', variantes: ['Origine', 'Corail', 'Abysse'], c: '#b8a4dc' }];
const BOOMS = [['Classico', 'Classico'], ['Croissant_Lunaire', 'Croissant Lunaire'], ['Eclair', 'Éclair'], ['Nuage', 'Nuage'], ['Spirale', 'Spirale'], ['Etoile', 'Étoile']];
const TENUES = [['', 'Aucune'], ['Casquette', 'Casquette'], ['Couronne', 'Couronne'], ['HautDeForme', 'Haut-de-forme'], ['ChapeauPaille', 'Chapeau de paille'], ['Lunettes', 'Lunettes de soleil'], ['Bandeau', 'Bandeau ninja'], ['Viking', 'Casque viking'], ['Bonnet', 'Bonnet à pompon'], ['CasqueAudio', 'Casque audio'], ['Cape', 'Cape']]
  .map(([f, nom]) => ({ f, nom, os: f === 'Cape' ? 'Chest' : 'Head' }));
const SPELLS = [
  { f: 'Feu', nom: 'Boomerang enflammé', d: 'Le boomerang brûle les ennemis touchés pendant 3 s.', a: 'Feu', c: '#ff6a1a' },
  { f: 'Explosif', nom: 'Boomerang explosif', d: "Explosion de 4 m de rayon à l'impact.", a: 'Explosif', c: '#ff4a22' },
  { f: 'Glace', nom: 'Boomerang de glace', d: 'Laisse une traînée gelée qui fige les ennemis.', a: 'Glace', c: '#7fd0ff' },
  { f: 'Multi', nom: 'Multi-boomerang', d: 'Se divise en 3 boomerangs en bout de course.', a: 'Multi', c: '#27e0e0' },
  { f: 'Telekinesie', nom: 'Télékinésie', d: 'Touche E : rappelle le boomerang en plein vol.', c: '#a45cff' },
  { f: 'Bouclier', nom: 'Bouclier', d: 'Absorbe le prochain coup reçu.', c: '#4aa8ff' },
  { f: 'Inversion', nom: 'Inversion', d: 'Malus : le prochain lancer part à l’envers.', malus: 1, c: '#ff3d86' },
  { f: 'Lenteur', nom: 'Malédiction de lenteur', d: 'Malus : tu marches à 40 % pendant 5 s.', malus: 1, c: '#7ea02c' }];
