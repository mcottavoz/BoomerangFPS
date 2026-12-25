{
const $ = i => document.getElementById(i), V3 = THREE.Vector3, RAD = Math.PI / 180, Y = new V3(0, 1, 0);
const tactile = matchMedia('(pointer:coarse)').matches;
const { r: R, cam } = Vue.rendu($('vue'), 75, .03, 260);
const S = new THREE.Scene(); S.add(cam);
const PLANS = [['Jardin', 'Le Jardin'], ['Temple', 'Le Temple gelé'], ['Marche', 'Le Marché']];
const look = { niveau: 2, but: 7, sensi: 1, volume: 1, arene: 'Jardin', perso: 5, variante: 0, tenue: 0, boom: 5 };
try { Object.assign(look, JSON.parse(localStorage.getItem('bfps') || '{}')); } catch {}
if (!(look.niveau in [0, 1, 2, 3])) look.niveau = 2; if (![5, 7, 15].includes(look.but)) look.but = 7; for (const k of ['sensi', 'volume']) if (!(look[k] >= 0 && look[k] <= 3)) look[k] = 1;
if (!PLANS.some(p => p[0] === look.arene) || !PERSOS[look.perso] || !TENUES[look.tenue] || !BOOMS[look.boom]) Object.assign(look, { arene: 'Jardin', perso: 5, variante: 0, tenue: 0, boom: 5 });

// ─── Sons ───
let ctx = null, maitre = null; const clips = {};
const SFX = ['Lancer', 'Vol', 'Rattraper', 'Charge', 'Rebond', 'Impact', 'Elimination', 'Melee', 'Explosion', 'Gel', 'Division', 'Telekinesie', 'BouclierOn', 'BouclierCasse', 'Malus', 'LivreApparait', 'LivreRamasse', 'Tremplin', 'Portail', 'Pics', 'Saut', 'Atterrissage', 'Pas1', 'Pas2', 'Pas3', 'Degats', 'Mort', 'Reapparition', 'UIClic', 'Parade', 'Esquive', 'RattraperParfait', 'Victoire', 'Defaite', 'MusiqueCombat'];
function ouvrirSon() {
  if (ctx) { ctx.resume(); return; }
  try { ctx = new (window.AudioContext || window.webkitAudioContext)(); } catch { return; }
  maitre = ctx.createGain(); maitre.gain.value = look.volume; maitre.connect(ctx.destination);
  SFX.forEach(n => Vue.tampon('son_' + n).then(b => ctx.decodeAudioData(b.slice(0))).then(b => { clips[n] = b; if (n === 'MusiqueCombat') { const s = ctx.createBufferSource(), g = ctx.createGain(); s.buffer = b; s.loop = true; g.gain.value = .16; s.connect(g).connect(maitre); s.start(); } }).catch(() => {}));
}
const _d = new V3();
function son(n, pos, vol = 1, boucle = false) {
  if (!ctx || !clips[n]) return null;
  const s = ctx.createBufferSource(), g = ctx.createGain(), p = ctx.createStereoPanner ? ctx.createStereoPanner() : ctx.createGain();
  s.buffer = clips[n]; s.loop = boucle; s.connect(g).connect(p).connect(maitre);
  const h = { placer(q) { _d.copy(q).sub(cam.getWorldPosition(new V3())); const d = _d.length(); g.gain.value = vol * Math.max(0, 1 - Math.max(0, d - 3) / 35); if (p.pan) p.pan.value = d < .5 ? 0 : Math.max(-.8, Math.min(.8, _d.normalize().dot(new V3(1, 0, 0).applyQuaternion(cam.quaternion)))); }, stop() { try { s.stop(); } catch {} } };
  if (pos) h.placer(pos); else g.gain.value = vol;
  s.start(); return h;
}

// ─── État ───
const plansJson = fetch('plans.json').then(r => r.json()), icones = {};
let plan, monde = null, lum = null, boites = [], livres = [], cibles = [], pics = [], tremplins = [], portails = [], bras = null, vols = [], effets = [];
// Mêmes réglages que Combat/ReglesCombat.cs dans Unity
const REGLES = { parade: .35, rParade: 1.2, esquive: 14, invincible: .3, rEsquive: 1.5, parfait: .22, bonus: 2.5, protection: 1.5, soin: 25 };
// Entraînement : des mannequins immobiles. Sinon, un match à six où chacun joue pour soi.
const NIVEAUX = [null,
  { nom: 'Facile', vit: 3, prep: .95, pause: 4.5, err: 1.5, esq: .1, par: 0, deg: 28, tir: 14, visent: 1 },
  { nom: 'Normal', vit: 4, prep: .7, pause: 3, err: .8, esq: .3, par: .08, deg: 36, tir: 16, visent: 2 },
  { nom: 'Difficile', vit: 5, prep: .5, pause: 1.9, err: .35, esq: .5, par: .2, deg: 44, tir: 19, visent: 3 }];
let enCours = false, fini = null, horloge = 0, fige = false, heros = null;
// En ligne, « net » décrit le salon (voir plus bas). Chacun calcule son personnage ; le chef calcule aussi les robots.
let net = null;
const niv = () => net ? net.cfg.niveau || 2 : look.niveau, but = () => net ? net.cfg.but : look.but;
const ici = q => q === MOI || !q.distant, idDe = q => q === MOI ? net.id : q?.id ?? null, qui = id => id === net.id ? MOI : cibles.find(c => c.id === id) || null;
const actif = () => joue || (!!net && enCours); // en ligne, ouvrir le menu ne met pas en pause
const dire = m => net?.dire(m), v3 = v => [v.x, v.y, v.z].map(x => Math.round(x * 100) / 100), dir3 = v => [v.x, v.y, v.z].map(x => Math.round(x * 1e4) / 1e4);
const MOI = 'moi'; let finParade = -9, pretParade = 0, finInvincible = -9, pretEsquive = 0, appui = -9, appuiOk = false, bonus = -9, protege = -9, memoire = -9, volAvant = false, secousse = 0, serie = 0, finSerie = 0;
let joue = false, pret = false, ko = 0, charge = -1, inverse = false, lent = 0, gele = 0, bouclier = false, dansPortail = false, dernierSaut = -9, solDepuis = -9, pas = 0, enAir = 0, finUnique = 0, sonCharge = null, chute = 0;
const P = { geste: 'Idle', nGeste: 0, finGeste: 0, brule: 0, brulePar: null, ko: 0, morts: 0, pos: new V3(), v: new V3(), elan: new V3(), sol: false, yaw: 0, pitch: 0, pv: 100, mort: 0 };
const sorts = []; // indices dans SPELLS, 3 au maximum (le plus ancien part)
const touches = {}, joy = { x: 0, y: 0 };
let temps = 0;

// ─── Collisions : boîtes orientées ───
const _l = new V3(), _q = new V3();
function boite(c) { const q = new THREE.Quaternion().setFromEuler(new THREE.Euler(c.rx * RAD, c.r * RAD, 0, 'YXZ')); return { c: new V3(...c.c), h: new V3(...c.t).multiplyScalar(.5), q, i: q.clone().invert(), R: Math.hypot(...c.t) / 2, sol: c.sol }; }
function contact(b, p, r) { // sphère contre boîte → {n, d} ou null
  if (_l.copy(p).sub(b.c).lengthSq() > (b.R + r) ** 2) return null;
  _l.applyQuaternion(b.i); _q.set(Math.max(-b.h.x, Math.min(b.h.x, _l.x)), Math.max(-b.h.y, Math.min(b.h.y, _l.y)), Math.max(-b.h.z, Math.min(b.h.z, _l.z)));
  const n = _l.clone().sub(_q), d = n.length();
  if (d >= r) return null;
  if (d > 1e-5) return { n: n.divideScalar(d).applyQuaternion(b.q), d: r - d };
  const e = [b.h.x - Math.abs(_l.x), b.h.y - Math.abs(_l.y), b.h.z - Math.abs(_l.z)], k = e.indexOf(Math.min(...e)), m = new V3();
  m.setComponent(k, Math.sign(_l.getComponent(k)) || 1); return { n: m.applyQuaternion(b.q), d: e[k] + r };
}
function rayon(o, d, max) { // distance du premier obstacle
  let t = max; const a = new V3(), u = new V3();
  for (const b of boites) {
    a.copy(o).sub(b.c).applyQuaternion(b.i); u.copy(d).applyQuaternion(b.i); let t0 = 0, t1 = t, ok = true;
    for (const k of ['x', 'y', 'z']) { if (Math.abs(u[k]) < 1e-7) { if (Math.abs(a[k]) > b.h[k]) ok = false; continue; } let p = (-b.h[k] - a[k]) / u[k], q = (b.h[k] - a[k]) / u[k]; if (p > q) [p, q] = [q, p]; t0 = Math.max(t0, p); t1 = Math.min(t1, q); }
    if (ok && t0 <= t1) t = Math.min(t, t0);
  }
  return t;
}

// ─── Effets : éclats qui s'envolent ───
const geoEclat = new THREE.TetrahedronGeometry(.13), anneauGeo = new THREE.RingGeometry(.8, 1, 24);
function eclats(p, c, n = 10, f = 4) { for (let i = 0; i < n; i++) { const m = new THREE.Mesh(geoEclat, new THREE.MeshBasicMaterial({ color: c })); m.position.copy(p); S.add(m); effets.push({ m, v: new V3(Math.random() - .5, Math.random() * .8, Math.random() - .5).multiplyScalar(f * 2), t: .6, T: .6 }); } }
function onde(p, c, r) { const m = new THREE.Mesh(new THREE.IcosahedronGeometry(1, 1), new THREE.MeshBasicMaterial({ color: c, transparent: true, opacity: .5, depthWrite: false })); m.position.copy(p); S.add(m); effets.push({ m, r, t: .35, T: .35 }); }
let finMsg = 0;
function message(t, d = '', c = '#fff') { $('msg').innerHTML = ''; $('msg').append(t); if (d) { const s = document.createElement('small'); s.textContent = d; $('msg').append(s); } $('msg').style.color = c; $('msg').style.opacity = 1; finMsg = temps + 2.4; }

// ─── Installation d'une arène ───
const T3 = (c, d) => new THREE.MeshStandardMaterial({ color: c, roughness: .6, flatShading: true, emissive: d || 0 });
const cyl = (r, h, m, y = 0) => { const o = new THREE.Mesh(new THREE.CylinderGeometry(r, r, h, 20), m); o.position.y = y; o.receiveShadow = true; return o; };
const disqueOmbre = () => { const o = new THREE.Mesh(new THREE.CircleGeometry(.42, 20), new THREE.MeshBasicMaterial({ color: 0, transparent: true, opacity: .32, depthWrite: false })); o.rotation.x = -Math.PI / 2; return o; };
function fondSol(x, y, z) { return y - rayon(new V3(x, y, z), new V3(0, -1, 0), 60); }
let installation = 0;
async function installer(cle, liste) {
  const tour = ++installation;
  pret = false; $('go').disabled = true; $('go').textContent = 'Chargement de l’arène…';
  enCours = false; fini = null; $('fin').hidden = true;
  const p = (await plansJson).find(x => x.cle === cle), m = await Vue.arene(p);
  if (tour !== installation) return;
  if (monde) { S.remove(monde, lum); vols.forEach(finVol); } plan = p; monde = m; S.add(m); lum = Vue.ambiance(S, p, R);
  boites = p.collisions.map(boite); livres = []; cibles = []; pics = []; tremplins = []; portails = [];
  for (const t of p.tremplins) { const g = new THREE.Group(), pl = cyl(1.05, .08, T3(0x33e6ff, 0x116677), .14); g.add(cyl(1.3, .12, T3(0x404048), .06), pl); g.position.set(...t.p); m.add(g); tremplins.push({ ...t, p: new V3(...t.p), g, pl }); }
  for (const t of p.pics) { const g = new THREE.Group(), so = T3(0x404048), pt = new THREE.Group(); const s = new THREE.Mesh(new THREE.BoxGeometry(2.2, .1, 2.2), so); s.position.y = .05; for (let x = -1; x < 2; x++) for (let z = -1; z < 2; z++) { const c = new THREE.Mesh(new THREE.ConeGeometry(.16, .9, 6), T3(0xb9bfca)); c.position.set(x * .62, .45, z * .62); pt.add(c); } g.add(s, pt); g.position.set(...t.p); m.add(g); pics.push({ p: new V3(...t.p), d: t.decalage, pt, so, sortis: false }); }
  for (const t of p.portails) { const paire = [[t.a, t.ra], [t.b, t.rb]].map(([a, r]) => { const g = new THREE.Group(), so = T3(0x404048); for (const [x, y, w, h] of [[-1.2, .1, .3, 2.6], [1.2, .1, .3, 2.6], [0, 1.5, 2.7, .3]]) { const b = new THREE.Mesh(new THREE.BoxGeometry(w, h, .3), so); b.position.set(x, y, 0); g.add(b); } const v = new THREE.Mesh(new THREE.CircleGeometry(1.08, 24), new THREE.MeshBasicMaterial({ color: 0xa64dff, transparent: true, opacity: .75, side: 2 })); g.add(v); g.position.set(a[0], a[1] + 1.2, a[2]); g.rotation.y = r * RAD; m.add(g); return { p: g.position, v }; }); paire[0].vers = paire[1]; paire[1].vers = paire[0]; portails.push(...paire); }
  p.livres.forEach((l, k) => livres.push({ k, p: new V3(...l), g: null, i: -1, retour: 0 }));
  await Promise.all(livres.map((l, k) => nouveauLivre(l, net?.livres?.[k])));
  construireNav();
  // Seul : les 5 autres personnages, aux autres points d'apparition
  const autres = PERSOS.map((_, i) => i).filter(i => i !== look.perso);
  await Promise.all((liste || p.apparitions.slice(1, 6).map((a, k) => ({ perso: autres[k % 5], variante: Math.floor(Math.random() * 3), tenue: 1 + Math.floor(Math.random() * 10), boom: autres[k % 5], place: k + 1 }))).map((f, k) => creerCible(f, k)));
  if (tour !== installation) return; dernierTri = temps; // les ombres du décor sont calculées une fois, avec les modèles complets
  $('lieu').textContent = p.nom; placer(); await equiper(); pret = true; $('go').disabled = false; majMenu(); image(0);
}
async function creerCible(f, k) {
  const d = PERSOS[f.perso], arene = monde, per = await Vue.personnage({ perso: d.f, variante: f.variante, tenue: TENUES[f.tenue], boom: BOOMS[f.boom][0] }); if (arene !== monde || (f.id && cibles.some(c => c.id === f.id))) return;
  const g = new THREE.Group(), a = plan.apparitions[f.place % plan.apparitions.length]; per.objet.scale.setScalar(1.8 / 1.52); g.add(per.objet, disqueOmbre()); g.children[1].position.y = .03; monde.add(g);
  const c = { id: f.id, humain: f.humain, boom: BOOMS[f.boom][0], perso: f.perso, nom: f.nom || d.nom, per, g, depart: a, elan: new V3(), repos: k % 2 ? 'Idle' : 'Danse', k, ko: 0, morts: 0, nGeste: 0, snaps: [] };
  const jouer = per.anim.jouer.bind(per.anim); per.anim.jouer = (n, t, rejouer = true) => { if (rejouer || per.anim.nom !== n) c.nGeste = (c.nGeste + 1) % 1000; return jouer(n, t, rejouer); };
  if (f.humain) { g.add(etiquette(c)); c.bulle = new THREE.Mesh(new THREE.IcosahedronGeometry(1.15, 1), new THREE.MeshBasicMaterial({ color: 0x6cc8ff, transparent: true, opacity: .22, depthWrite: false })); c.bulle.position.y = 1; c.bulle.visible = false; g.add(c.bulle); }
  cibles.push(c); remettre(c); if (net) net.adopter(c);
}
// Pseudo au-dessus de la tête, caché par les murs comme le reste
function etiquette(c) {
  const t = document.createElement('canvas'), x = t.getContext('2d'); t.width = 320; t.height = 64; x.font = '700 38px Rubik, system-ui, sans-serif'; x.textAlign = 'center'; x.textBaseline = 'middle'; x.lineWidth = 9; x.lineJoin = 'round'; x.strokeStyle = '#1b1530'; x.strokeText(c.nom, 160, 32); x.fillStyle = '#fff8ec'; x.fillText(c.nom, 160, 32);
  const m = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(t), depthWrite: false })); m.scale.set(1.9, .38, 1); m.position.y = 2.35; return m;
}
async function nouveauLivre(l, sort) {
  l.i = sort ?? Math.floor(Math.random() * SPELLS.length); if (l.i < 0) { l.retour = Infinity; if (l.g) l.g.visible = false; return; } const i = l.i, arene = monde, g = await Vue.modele('Livre_' + SPELLS[i].f); if (arene !== monde || l.i !== i) return; if (l.g) monde.remove(l.g);
  l.g = new THREE.Group(); l.g.add(g.scene); l.g.position.copy(l.p).setY(l.p.y + 1.15); g.scene.scale.setScalar(1.25); l.anim = Vue.animer(g); l.anim.jouer('Flotte', 0); monde.add(l.g); l.ouvre = 0;
}
// Point d'apparition le plus loin des vivants
function apparition(sauf) {
  const la = [...cibles.filter(c => c !== sauf && !c.mort).map(c => c.g.position), ...(sauf === MOI || P.mort ? [] : [P.pos])]; let m = -1, r = plan.apparitions[0];
  for (const a of plan.apparitions) { const d = Math.min(99, ...la.map(q => Math.hypot(q.x - a[0], q.z - a[2]))) + Math.random() * 2; if (d > m) { m = d; r = a; } } return r;
}
function remettre(c, a = c.depart) {
  Object.assign(c, { pv: 100, mort: 0, gel: 0, brule: 0, arme: 0, fin: 0, finParade: -9, finInv: temps + 1, vise: null, choix: 0, sens: Math.random() < .5 ? 1 : -1, voit: false, vu: temps, regarde: 0, champ: null, finChamp: 0, pare: null, tir: temps + 1.5 + c.k * .6 + Math.random() * 2 }); c.elan.set(0, 0, 0);
  c.g.position.set(a[0], fondSol(a[0], a[1] + 1, a[2]), a[2]); c.g.rotation.y = Math.atan2(-a[0], -a[2]); c.per.anim.jouer(niv() ? 'Idle' : c.repos, 0); c.g.visible = true;
}
function placer() {
  const a = enCours && niv() && (P.morts || net?.place == null && net) ? apparition(MOI) : plan.apparitions[(net?.place ?? 0) % plan.apparitions.length]; if (net) net.place = null; P.brule = 0; P.pos.set(...a); P.pos.y = fondSol(a[0], a[1] + 1.5, a[2]) + .05; P.v.set(0, 0, 0); P.elan.set(0, 0, 0); P.pv = 100; P.mort = 0; dansPortail = false;
  P.yaw = Math.atan2(a[0], a[2]); P.pitch = 0; lent = gele = 0; protege = temps + REGLES.protection; if (!niv()) vols.filter(v => v.prop !== MOI).forEach(finVol); majPV();
}
let equipement = 0;
async function equiper() {
  const n = ++equipement, d = PERSOS[look.perso], b = await Vue.bras({ perso: d.f, variante: look.variante, boom: BOOMS[look.boom][0] });
  if (n !== equipement) return;
  if (bras) cam.remove(bras.pivot);
  b.pivot = new THREE.Group(); b.pivot.rotation.y = Math.PI; b.pivot.scale.setScalar(.35); b.pivot.add(b.objet); cam.add(b.pivot); b.anim.jouer('Idle', 0); bras = b; majSorts();
}
const accessoires = () => sorts.map(i => SPELLS[i].a).filter(Boolean);
function majSorts() { bras?.boom.userData.montrer(accessoires()); $('sorts').innerHTML = [0, 1, 2].map(k => `<div>${k in sorts ? `<img src="${icones[SPELLS[sorts[k]].f]}" alt="${SPELLS[sorts[k]].nom}">` : ''}</div>`).join(''); }
function majPV() { const i = $('pv').firstElementChild; i.style.width = P.pv + '%'; i.style.background = P.pv > 40 ? '#6fdc6a' : '#ff5a4a'; }

// ─── Combat ───
const regard = () => new V3(0, 0, -1).applyEuler(new THREE.Euler(P.pitch, P.yaw, 0, 'YXZ'));
const oeil = () => P.pos.clone().setY(P.pos.y + 1.7);
function gestuelle(n, t) { P.geste = n; P.nGeste = (P.nGeste + 1) % 1000; P.finGeste = temps + t; }
function unique(n) { gestuelle(n, .45); finUnique = temps + bras.anim.jouer(n, .04); }
const reserve = {}; let dernierTri = -9;
const monVol = () => vols.some(v => !v.second && v.prop === MOI);
function bandeau(t, c) { $('coup').textContent = t; $('coup').style.color = c; $('coup').style.opacity = 1; finCoup = temps + 1; } let finCoup = 0;
function parer() { if (!joue || P.mort || temps < pretParade) return; finParade = temps + REGLES.parade; pretParade = temps + REGLES.rParade; charge = -1; sonCharge?.stop(); sonCharge = null; $('jauge').firstElementChild.style.width = 0; unique('Parade'); }
function esquiver() { if (!joue || P.mort || temps < pretEsquive) return; pretEsquive = temps + REGLES.rEsquive; finInvincible = temps + REGLES.invincible; const d = voulu(); if (d.lengthSq() < .01) d.set(0, 0, 1); d.normalize().applyAxisAngle(Y, P.yaw); P.elan.copy(d.multiplyScalar(P.sol ? REGLES.esquive : REGLES.esquive * .55)); son('Esquive', null, .6); gestuelle('Esquive', .4); }
function rappeler() { if (!joue || !sorts.some(i => SPELLS[i].f === 'Telekinesie')) return; for (const v of vols) if (v.prop === MOI && !v.second && !v.retour) { v.rapide = 1.7; retourner(v); son('Telekinesie', null, .7); } }
function enParade(vers) { if (temps > finParade) return false; const r = regard().setY(0).normalize(); return vers.clone().setY(0).normalize().dot(r) > .17; }
function pousser(o, f, h = 0) { const d = P.pos.clone().sub(o).setY(0); d.lengthSq() > .01 ? d.normalize() : d.set(0, 0, 0); P.elan.addScaledVector(d, f); if (h) { P.v.y = Math.max(P.v.y, h); P.sol = false; solDepuis = -9; P.pos.y += .06; } secousse = Math.min(1, secousse + .5); }
// Le boomerang part de la main : on le dirige vers ce que vise vraiment le centre de l'écran
function visee(depart) { const o = oeil(), r = regard(); let d = rayon(o, r, 25); for (const c of cibles) { if (c.mort) continue; const q = c.g.position.clone().setY(c.g.position.y + .95).sub(o), t = q.dot(r); if (t > 0 && t < d && q.addScaledVector(r, -t).length() < .7) d = t; } return o.addScaledVector(r, Math.max(3, d)).sub(depart).normalize(); }
function debut() { if (!joue || P.mort) return; if (tactile && monVol()) rappeler(); appuiOk = temps - appui > .45; appui = charge = temps; }
function relache() {
  if (charge < 0) return; const d = temps - charge; charge = -1; sonCharge?.stop(); sonCharge = null; $('jauge').firstElementChild.style.width = 0; if (!joue || P.mort) return;
  if (temps < bonus && !monVol()) { bonus = -9; return tirer(1); }
  if (d < .18) { if (vols.some(v => v.prop === MOI && v.p.distanceTo(P.pos) < 8)) return; unique('Melee'); son('Melee', null, .6); const o = oeil(), r = regard(); for (const c of cibles) { const q = c.g.position.clone().setY(c.g.position.y + .95).sub(o); if (!c.mort && q.length() < 2.6 && q.normalize().dot(r) > .75) { frapper(c, 25, MOI); reculer(c, P.pos, 1.2); } } return; }
  if (monVol()) { memoire = temps + .3; return; }
  tirer(Math.min(1, (d - .18) / 1));
}
function tirer(ratio) {
  protege = -9; const f = .5 + ratio, depart = oeil().add(new V3(.3, -.2, -.5).applyEuler(new THREE.Euler(P.pitch, P.yaw, 0, 'YXZ'))), dir = visee(depart); if (inverse) { dir.multiplyScalar(-1); inverse = false; }
  unique('Lancer'); son('Lancer', null, .7); lancer(depart, dir, 20 * f, 15 * f, false, MOI, .8 + .4 * ratio);
}
async function lancer(p, dir, vit, dist, second, prop = MOI, force = 1, recu = null) {
  const v = { prop, att: prop, deg: (prop === MOI ? 50 : (NIVEAUX[niv()] || NIVEAUX[2]).deg) * force, force, vus: new Set(), rapide: 1, p, o: p.clone(), dir, vit, dist, second, retour: false, t: 0, m: null, a: prop === MOI ? accessoires() : [], touches: new Set(), s: son('Vol', p, .5, true), explose: prop === MOI && accessoires().includes('Explosif') }; if (recu) Object.assign(v, recu); vols.push(v);
  if (net && !recu) { v.id = idDe(prop) + ':' + ++net.nVol; dire({ k: 'l', ...decrire(v) }); }
  // Modèles réutilisés d'un lancer à l'autre : pas de chargement, donc pas d'à-coup
  const nom = prop === MOI ? BOOMS[look.boom][0] : prop.boom, b = reserve[nom]?.pop() ?? await Vue.boomerang(nom); b.userData.nom = nom; b.userData.montrer(v.a); if (!vols.includes(v)) { (reserve[nom] ??= []).push(b); return; } b.scale.setScalar(1.7); b.position.copy(v.p); v.m = b; S.add(b);
}
const decrire = v => ({ v: v.id, q: idDe(v.prop), p: v3(v.p), d: dir3(v.dir), vit: v.vit, dist: v.dist, deg: v.deg, s: v.second, a: v.a });
function retourner(v, annoncer = true) { if (net && annoncer && ici(v.att)) dire({ k: 'b', v: v.id, r: v.rapide }); v.retour = true; v.att = v.prop; v.touches.clear(); }
// Parade réussie : repart plus vite vers son lanceur, qu'il peut blesser
function renvoyer(v, par) {
  const c = v.att, but = (c === MOI ? P.pos : c?.g.position ?? v.o).clone(); v.att = par; v.retour = false; v.touches.clear(); v.vus.clear(); v.o.copy(v.p); v.dist = Math.max(v.dist, 14); v.vit = Math.min(45, v.vit * 1.25);
  v.dir.copy(but).setY(but.y + 1).sub(v.p).normalize(); eclats(v.p, 0xffe27a, 14, 5); son('Parade', v.p);
  if (par === MOI) { v.deg = Math.max(v.deg, 50); pretParade = 0; secousse = Math.min(1, secousse + .45); bandeau('Parade !', '#ffd54a'); } else if (c === MOI) bandeau('Renvoyé !', '#ff8a7a');
  if (net) dire({ k: 'r', ...decrire(v), par: idDe(par), c: idDe(c) });
}
function reculer(c, o, f) { const d = c.g.position.clone().sub(o).setY(0).normalize(); for (let i = 0; i < 6; i++) { const p = c.g.position.clone().addScaledVector(d, f / 6), q = p.clone().setY(p.y + .9); if (boites.some(b => contact(b, q, .4))) break; if (fondSol(p.x, p.y + 1, p.z) < p.y - .4) break; c.g.position.copy(p); } }
function finVol(v) { v.s?.stop(); if (v.m) { S.remove(v.m); (reserve[v.m.userData.nom] ??= []).push(v.m); v.m = null; } vols = vols.filter(x => x !== v); }
function frapper(c, deg, par, brule = false) {
  if (c.distant) return reclamer(c, deg, par);
  if (c.mort || fini || (!brule && temps < c.finInv)) return; c.pv -= deg; if (brule) return void (c.pv <= 0 && tuer(c, par)); if (net) dire({ k: 'h', q: c.id, par: idDe(par) });
  const p = c.g.position.clone().setY(c.g.position.y + 1.1); eclats(p, 0xffd54a, 8); if (par === MOI) { $('mire').classList.add('ok'); setTimeout(() => $('mire').classList.remove('ok'), 130); }
  if (c.pv <= 0) tuer(c, par); else { son('Impact', p); c.arme = 0; c.fin = temps + Math.min(.45, c.per.anim.jouer('Touche', .05)); }
}
function tuer(c, par) {
  c.mort = temps + (niv() ? 3 : 4); if (!net) c.morts++; c.gel = c.brule = c.arme = 0; c.per.anim.jouer('Mort', .06); son('Elimination', c.g.position); if (net) return dire({ k: 'm', q: c.id, par: idDe(par) }); marquer(par, c); if (par === MOI) recompense(c);
}
function recompense(c) {
  message(`${c.nom} est K.-O. !`, '', '#ffd54a'); P.pv = Math.min(100, P.pv + REGLES.soin); majPV();
  serie = temps < finSerie ? serie + 1 : 1; finSerie = temps + 5; if (serie > 1) bandeau(serie === 2 ? 'Doublé !' : serie === 3 ? 'Triplé !' : serie + ' d’affilée !', '#ff9429');
}

// ─── Score et fin du match ───
const nomDe = q => q === MOI ? 'Toi' : q.nom, fiche = q => q === MOI ? P : q, TEINTES = ['#ffb03a', '#6cc8ff', '#ff7ba5', '#7ee08a', '#b996ff', '#f4efe2'], coul = q => net ? TEINTES[(net.places?.[idDe(q)] ?? 0) % 6] : PERSOS[q === MOI ? look.perso : q.perso].c, court = q => q === MOI || q.humain ? nomDe(q) : nomDe(q).split(' ')[0];
const classement = () => [MOI, ...cibles].sort((a, b) => fiche(b).ko - fiche(a).ko || fiche(a).morts - fiche(b).morts);
const pastille = q => { const i = document.createElement('i'); i.style.background = coul(q); return i; };
function marquer(par, victime) {
  if (par && !net) fiche(par).ko++; ko = P.ko; majScore();
  if (niv()) { const l = document.createElement('div'); l.append(par ? nomDe(par) + ' ▸ ' + nomDe(victime) : nomDe(victime) + ' est tombé'); if (par === MOI || victime === MOI) l.className = 'moi'; $('fil').append(l); while ($('fil').children.length > 4) $('fil').firstChild.remove(); setTimeout(() => l.remove(), 5000); }
  if (!net && look.niveau && par && fiche(par).ko >= look.but) terminer(par);
}
function majScore() {
  $('ko').textContent = `${P.ko} K.-O.`; $('lieu').textContent = niv() ? `Premier à ${but()}` : plan.nom;
  $('tab').replaceChildren(...(niv() ? classement() : []).map(q => { const d = document.createElement('div'); if (q === MOI) d.className = 'moi'; const n = document.createElement('b'); n.textContent = fiche(q).ko; const e = document.createElement('span'); e.textContent = court(q); d.append(pastille(q), e, n); return d; }));
}
async function terminer(g) {
  joue = false; enCours = false; charge = -1; sonCharge?.stop(); sonCharge = null; [...vols].forEach(finVol); if (document.pointerLockElement) document.exitPointerLock(); const moi = g === MOI;
  const f = fini = { g, t: horloge, pos: (moi ? P.pos : g.g.position).clone(), a: 0, per: moi ? null : g.per, danse: false }; f.pos.y = fondSol(f.pos.x, f.pos.y + 1, f.pos.z);
  // La caméra se place du côté le plus dégagé
  const h = f.pos.clone().setY(f.pos.y + 1.5); let m = -1; for (let i = 0; i < 16; i++) { const a = i * Math.PI / 8, d = Math.min(rayon(h, new V3(Math.sin(a), .1, Math.cos(a)).normalize(), 5), rayon(h, new V3(Math.sin(a + .3), .1, Math.cos(a + .3)).normalize(), 5), rayon(h, new V3(Math.sin(a - .3), .1, Math.cos(a - .3)).normalize(), 5)); if (d > m) { m = d; f.a = a; } } f.d = Math.min(3.6, m - .3);
  $('hud').hidden = true; $('fin').hidden = false; $('titre').textContent = moi ? 'Victoire !' : `${g.nom} gagne`; $('titre').style.color = moi ? '#ffd54a' : '#fff8ec';
  $('rang').replaceChildren(...classement().map((q, i) => { const l = document.createElement('tr'); if (q === MOI) l.className = 'moi'; [i + 1, nomDe(q), fiche(q).ko, fiche(q).morts].forEach((x, k) => { const c = document.createElement('td'); if (k === 1) c.append(pastille(q)); c.append(x); l.append(c); }); return l; }));
  $('encore').disabled = !!net && net.hote !== net.id; $('encore').textContent = !net ? 'Rejouer' : net.hote === net.id ? 'Relancer pour tous' : 'L’hôte peut relancer'; $('retour').textContent = net ? 'Salon' : 'Menu';
  $('encore').focus({ preventScroll: true }); son(moi ? 'Victoire' : 'Defaite', null, .8); if (!moi) { g.g.rotation.y = f.a; g.per.boom.visible = true; g.per.anim.jouer('Victoire', .2); return; }
  // Mon personnage, que je ne vois jamais en jeu
  const d = PERSOS[look.perso], per = await Vue.personnage({ perso: d.f, variante: look.variante, tenue: TENUES[look.tenue], boom: BOOMS[look.boom][0] }); if (fini !== f) return;
  retirerHeros(); heros = new THREE.Group(); per.objet.scale.setScalar(1.8 / 1.52); heros.add(per.objet, disqueOmbre()); heros.children[1].position.y = .03; heros.position.copy(f.pos); heros.rotation.y = f.a; S.add(heros); f.per = per; per.anim.jouer('Victoire', 0); f.t = horloge;
}
function retirerHeros() { if (heros) S.remove(heros); heros = null; }
function nouveauMatch() {
  fini = null; retirerHeros(); $('fin').hidden = true; $('fil').replaceChildren(); [...vols].forEach(finVol); P.ko = P.morts = ko = serie = 0; sorts.length = 0; bouclier = inverse = false; bonus = memoire = -9; pretParade = pretEsquive = 0; majSorts();
  for (const c of cibles) { c.ko = c.morts = 0; if (!c.distant) remettre(c, c.depart); else c.snaps.length = 0; } enCours = true; placer(); majScore();
}
function exploser(p, par = MOI) { if (net && ici(par)) dire({ k: 'x', p: v3(p), par: idDe(par) }); onde(p, 0xff8a2a, 4); eclats(p, 0xff6a1a, 22, 7); son('Explosion', p); const dm = p.distanceTo(P.pos); secousse = Math.min(1, secousse + Math.max(0, .8 * (1 - dm / 14))); if (dm < 4 && !P.mort) pousser(p, 8 * (1 - .6 * dm / 4), 7 * (1 - .6 * dm / 4)); if (par !== MOI && dm < 4) blesser(80 * (1 - dm / 4), par); for (const c of cibles) { if (c.distant) continue; const d = c.g.position.distanceTo(p); if (d < 4) { frapper(c, 80 * (1 - d / 4), par); reculer(c, p, 1.5); } } }
function blesser(n, par = null, brule = false) {
  if (P.mort || fini || temps < protege || (temps < finInvincible && !brule)) return;
  if (par && !brule) { const g = par.g.position; dirCoup = Math.atan2(-(g.x - P.pos.x), -(g.z - P.pos.z)); finDir = temps + 1; }
  if (bouclier && !brule) { bouclier = false; for (let i = sorts.length - 1; i >= 0; i--) if (SPELLS[sorts[i]].f === 'Bouclier') sorts.splice(i, 1); majSorts(); son('BouclierCasse'); message('Coup absorbé !', '', '#7cc8ff'); return; }
  P.pv = Math.max(0, P.pv - n); majPV(); $('rouge').style.opacity = brule ? .5 : 1; if (!brule || !P.pv) { secousse = Math.min(1, secousse + .35); son(P.pv ? 'Degats' : 'Mort'); gestuelle('Touche', .4); if (net) dire({ k: 'h', q: net.id, par: idDe(par) }); } if (P.pv) return;
  P.mort = temps + 2; P.brule = 0; if (!net) P.morts++; charge = -1; sonCharge?.stop(); sonCharge = null; message(par ? `Éliminé par ${par.nom}` : 'Éliminé', 'Retour dans 2 s', '#ff8a7a'); if (net) dire({ k: 'm', q: net.id, par: idDe(par) }); else marquer(par, MOI);
}
let dirCoup = 0, finDir = -9;
function ramasser(l) {
  if (net) { if (temps > (l.demande || 0)) { l.demande = temps + 1; dire({ k: 'p', i: l.k }); } return; } ouvrirLivre(l); prendre(l);
}
function ouvrirLivre(l) { l.anim?.jouer('Ouvre', .05); l.ouvre = temps + 1.05; l.retour = net ? Infinity : temps + 9; son('LivreRamasse', l.p); }
function prendre(l) {
  const s = SPELLS[l.i]; message(s.nom, s.d, s.c);
  const deja = sorts.indexOf(l.i); if (deja >= 0) sorts.splice(deja, 1); if (sorts.length >= 3) sorts.shift(); if (!sorts.some(i => SPELLS[i].f === 'Bouclier')) bouclier = false; sorts.push(l.i); majSorts();
  if (s.f === 'Lenteur') { lent = temps + 5; son('Malus', null, .7); } if (s.f === 'Inversion') { inverse = true; son('Malus', null, .7); }
  if (s.f === 'Bouclier') { bouclier = true; son('BouclierOn', null, .7); } if (s.f === 'Telekinesie') { son('Telekinesie', null, .7); }
}

// ─── Un pas de simulation ───
function voulu() { const av = (touches.KeyW || touches.ArrowUp ? 1 : 0) - (touches.KeyS || touches.ArrowDown ? 1 : 0) - joy.y, dr = (touches.KeyD || touches.ArrowRight ? 1 : 0) - (touches.KeyA || touches.ArrowLeft ? 1 : 0) + joy.x; return new V3(dr, 0, -av); }
function bouger(dt) {
  const d = voulu(); if (d.lengthSq() > 1) d.normalize(); d.applyAxisAngle(Y, P.yaw).multiplyScalar(6 * (temps < gele ? .2 : temps < lent ? .4 : 1));
  P.elan.multiplyScalar(Math.max(0, 1 - (P.sol ? 25 : 3) * dt / Math.max(P.elan.length(), .01)));
  if (temps - dernierSaut < .15 && temps - solDepuis < .15) { P.v.y = Math.sqrt(2 * 20 * 1.5); dernierSaut = solDepuis = -9; P.sol = false; son('Saut', null, .35); }
  P.v.y = P.sol ? -2 : P.v.y - 20 * dt;
  P.pos.x += (d.x + P.elan.x) * dt; P.pos.z += (d.z + P.elan.z) * dt; P.pos.y += P.v.y * dt;
  const avant = P.sol; P.sol = false; const c = new V3();
  for (let k = 0; k < 2; k++) for (const b of boites) for (const h of [.4, .95, 1.4]) {
    const t = contact(b, c.copy(P.pos).setY(P.pos.y + h), .4); if (!t) continue;
    if (t.n.y > .6) { P.pos.y += t.d / t.n.y; if (P.v.y <= 0) P.sol = true; } else { if (t.n.y < -.5 && P.v.y > 0) P.v.y = 0; if (Math.abs(t.n.y) < .5) t.n.setY(0).normalize(); P.pos.addScaledVector(t.n, t.d); }
  }
  if (P.sol) solDepuis = temps; if (!P.sol) { enAir += dt; } else { if (!avant && enAir > .35) son('Atterrissage', null, .5); enAir = 0; }
  const v = d.length(); if (P.sol && v > 1) { pas += v * dt; if (pas > 1.9) { pas = 0; son('Pas' + (1 + Math.floor(Math.random() * 3)), null, .22); } } P.vit = P.sol ? v : 0;
  for (const t of tremplins) if (temps - (t.t || -9) > .4 && Math.hypot(P.pos.x - t.p.x, P.pos.z - t.p.z) < 1.1 && P.pos.y - t.p.y < .6 && P.pos.y > t.p.y - .2) { t.t = temps; P.v.y = t.haut; P.elan.set(t.cible[0] - t.p.x, 0, t.cible[2] - t.p.z).normalize().multiplyScalar(t.elan); P.sol = false; solDepuis = -9; P.pos.y += .1; son('Tremplin', t.p); }
  // Comme dans Unity (OnTriggerEnter) : il faut ressortir du portail avant de pouvoir le reprendre
  const dedans = portails.find(q => Math.hypot(P.pos.x - q.p.x, P.pos.z - q.p.z) < 1 && Math.abs(P.pos.y + 1 - q.p.y) < 1.6);
  if (!dedans) dansPortail = false; else if (!dansPortail) { P.pos.copy(dedans.vers.p).setY(dedans.vers.p.y - 1.15); dansPortail = true; son('Portail'); }
  for (const l of livres) if (!l.retour && l.g && Math.hypot(P.pos.x - l.p.x, P.pos.z - l.p.z) < 1 && Math.abs(P.pos.y - l.p.y) < 1.6) ramasser(l);
  if (P.pos.y < -12) { protege = finInvincible = -9; bouclier = false; blesser(999); P.pos.y = -11; P.v.set(0, 0, 0); }
}
function voler(v, dt) {
  v.t += dt; let r = v.dist - v.p.distanceTo(v.o);
  if (!v.retour && r <= 0) { if (v.second) return finVol(v); if (v.a.includes('Multi') && !v.divise && v.att === MOI && v.prop === MOI) { v.divise = true; son('Division', v.p); [-20, 0, 20].forEach(a => lancer(v.p.clone(), v.dir.clone().applyAxisAngle(Y, a * RAD), v.vit, v.dist * .8, true, MOI, v.force)); dire({ k: 'f', v: v.id }); return finVol(v); } retourner(v); }
  if (v.retour) { const chez = v.prop === MOI ? P.pos : v.prop.g.position; v.dir.copy(chez).setY(chez.y + 1.2).sub(v.p); if (v.dir.length() < 1) { finVol(v); if (net && ici(v.prop)) dire({ k: 'f', v: v.id }); if (v.prop === MOI && !P.mort) { unique('Rattrape'); son('Rattraper', null, .7); } return; } v.dir.normalize(); }
  v.p.addScaledVector(v.dir, v.vit * (v.retour ? 1.3 * v.rapide : 1) * dt);
  if (!v.retour) for (const b of boites) { const t = contact(b, v.p, .22); if (!t) continue; v.p.addScaledVector(t.n, t.d); eclats(v.p, 0xffffff, 5, 2.5); son('Rebond', v.p, .8); if (v.explose) { v.explose = false; exploser(v.p.clone()); } if (v.second) return finVol(v); retourner(v); break; }
  if (!ici(v.att)) { suivreVol(v, dt); return; } // c'est son lanceur qui dit s'il touche
  if (v.att !== MOI && !P.mort && !v.touches.has(MOI) && Math.hypot(v.p.x - P.pos.x, v.p.z - P.pos.z) < .62 && v.p.y > P.pos.y - .1 && v.p.y < P.pos.y + 1.95) {
    if (enParade(v.p.clone().sub(P.pos).addScaledVector(v.dir, -1))) return renvoyer(v, MOI);
    v.touches.add(MOI); if (temps > finInvincible) { const pv = P.pv; blesser(v.deg, v.att); if (fini) return; if (P.pv < pv) pousser(v.att.g.position, 6); if (!v.retour) retourner(v), v.touches.add(MOI); }
  }
  for (const c of cibles) {
    if (c.absent || c.mort || v.touches.has(c) || v.att === c || (v.prop === c && v.retour)) continue; const g = c.g.position; if (Math.hypot(v.p.x - g.x, v.p.z - g.z) > .75 || v.p.y < g.y - .1 || v.p.y > g.y + 2.1) continue;
    if (c.distant) { v.touches.add(c); if (v.explose) { v.explose = false; exploser(v.p.clone(), v.att); } eclats(v.p, 0xffd54a, 6); reclamer(c, v.deg, v.att, v); if (!v.second) { retourner(v); v.touches.add(c); } continue; }
    if (temps < c.finParade) return renvoyer(v, c); v.touches.add(c); if (temps < c.finInv) continue;
    if (v.explose) { v.explose = false; exploser(v.p.clone()); } frapper(c, v.deg, v.att); if (fini) return; reculer(c, v.p.clone().addScaledVector(v.dir, -1), .7);
    if (v.a.includes('Feu')) { c.brule = temps + 3; c.brulePar = v.att; } if (v.a.includes('Glace') && !c.mort) { c.gel = temps + 1.5; c.arme = 0; c.per.anim.jouer('Etourdi', .1); son('Gel', g); } if (!v.second) { retourner(v); v.touches.add(c); }
  }
  suivreVol(v, dt);
}
function suivreVol(v, dt) { v.s?.placer(v.p); if (v.m) { v.m.position.copy(v.p); v.m.rotation.y += 12.5 * dt; } }
// ─── Où peut-on marcher ? Grille remplie de proche en proche depuis les points d'apparition ───
const NAV = { t: .75, n: 0, m: 0, h: null, file: null };
const VOISINS = [[1, 0], [-1, 0], [0, 1], [0, -1], [1, 1], [1, -1], [-1, 1], [-1, -1]];
const cx = i => (i % NAV.n) * NAV.t - NAV.m, cz = i => Math.floor(i / NAV.n) * NAV.t - NAV.m;
const cell = (x, z) => { const a = Math.round((x + NAV.m) / NAV.t), b = Math.round((z + NAV.m) / NAV.t); return a < 0 || b < 0 || a >= NAV.n || b >= NAV.n ? -1 : a + b * NAV.n; };
function construireNav() {
  NAV.m = plan.taille / 2 + 3; NAV.n = Math.ceil(NAV.m * 2 / NAV.t) + 1; const N = NAV.n * NAV.n, h = NAV.h = new Float32Array(N).fill(NaN), f = NAV.file = new Int32Array(N), q = new V3(); let a = 0, b = 0;
  for (const p of plan.apparitions) { const i = cell(p[0], p[2]); if (isNaN(h[i])) { h[i] = fondSol(cx(i), p[1] + 1, cz(i)); f[b++] = i; } }
  while (a < b) {
    const i = f[a++]; for (let k = 0; k < 4; k++) {
      const x = cx(i) + VOISINS[k][0] * NAV.t, z = cz(i) + VOISINS[k][1] * NAV.t, j = cell(x, z); if (j < 0 || !isNaN(h[j])) continue;
      const y = fondSol(x, h[i] + 1.2, z); if (Math.abs(y - h[i]) > .55 || pics.some(p => Math.abs(p.p.x - x) < 1.5 && Math.abs(p.p.z - z) < 1.5)) continue;
      if (boites.some(o => [.65, 1.05, 1.45].some(e => contact(o, q.set(x, y + e, z), .36)))) continue; h[j] = y; f[b++] = j;
    }
  }
}
const passe = (i, j) => j >= 0 && Math.abs(NAV.h[i] - NAV.h[j]) < .55; // faux aussi quand l'une des deux n'est pas praticable
function voisin(i, k) { const [x, z] = VOISINS[k], a = i % NAV.n + x, b = Math.floor(i / NAV.n) + z; if (a < 0 || b < 0 || a >= NAV.n || b >= NAV.n) return -1; const j = a + b * NAV.n; return passe(i, j) && (k < 4 || (passe(i, i + x) && passe(i, i + z * NAV.n))) ? j : -1; }
function caseProche(p) { const c = cell(p.x, p.z); let m = 1e9, r = -1; for (let z = -4; z <= 4; z++) for (let x = -4; x <= 4; x++) { const j = c + x + z * NAV.n; if (j < 0 || j >= NAV.h.length || isNaN(NAV.h[j])) continue; const d = Math.hypot(cx(j) - p.x, cz(j) - p.z) + 2 * Math.abs(NAV.h[j] - p.y); if (d < m) { m = d; r = j; } } return r; }
function champVers(i) { const d = new Uint16Array(NAV.h.length).fill(65535), f = NAV.file; let a = 0, b = 0; if (i >= 0) { d[i] = 0; f[b++] = i; } while (a < b) { const j = f[a++]; for (let k = 0; k < 8; k++) { const v = voisin(j, k); if (v >= 0 && d[v] === 65535) { d[v] = d[j] + 1; f[b++] = v; } } } return d; }

// ─── Adversaires : ils se déplacent, se visent entre eux, et arment leur bras avant de lancer (le temps de réagir) ───
const posDe = q => q === MOI ? P.pos : q.g.position, vivant = q => q === MOI ? !P.mort && temps > protege : !q.mort;
const _m = new V3(), _w = new V3();
function choisirCible(c, n) {
  let m = 1e9; c.vise = null; for (const q of [MOI, ...cibles]) { if (q === c || q.absent || (q.distant && !q.snaps.length) || !vivant(q)) continue; const h = q === MOI || q.humain;
    let s = posDe(q).distanceTo(c.g.position) + Math.random() * 6; if (h && cibles.filter(o => o !== c && !o.mort && o.vise === q).length >= n.visent) s += 30; if (q === c.evite) s += 15; if (s < m) { m = s; c.vise = q; } }
  c.choix = temps + 3 + Math.random() * 3; c.finChamp = 0; c.vu = temps; c.evite = null;
}
function penser(c, dt) {
  const n = NIVEAUX[niv()]; if (!n || !actif() || c.gel) return; const g = c.g.position;
  if (fige) c.vise = P.mort ? null : MOI; else if (!c.vise || c.vise.absent || (c.vise !== MOI && !cibles.includes(c.vise)) || !vivant(c.vise) || (temps > c.choix && !c.arme)) choisirCible(c, n);
  // Un boomerang arrive : parade, esquive, ou rien (selon le niveau)
  if (!fige) for (const v of vols) {
    if (v.att === c || v.prop === c && v.retour || !v.m) continue; _m.copy(g).setY(g.y + 1).sub(v.p); const d = _m.length(); if (c.pare === v && d < 2.6) { c.pare = null; c.finParade = temps + .35; c.arme = 0; c.fin = temps + c.per.anim.jouer('Parade', .05); }
    if (d > 5.5 || v.vus.has(c) || _m.normalize().dot(v.dir) < .95) continue; v.vus.add(c); const h = Math.random();
    if (h < n.par) c.pare = v; else if (h < n.par + n.esq) { const s = Math.random() < .5 ? 1 : -1; for (const e of [s, -s]) { const j = cell(g.x - v.dir.z * e * 1.6, g.z + v.dir.x * e * 1.6); if (j < 0 || isNaN(NAV.h[j]) || Math.abs(NAV.h[j] - g.y) > .6) continue; c.elan.set(-v.dir.z * e, 0, v.dir.x * e).normalize().multiplyScalar(9); c.finInv = temps + .3; c.arme = 0; c.fin = temps + Math.min(.4, c.per.anim.jouer('Esquive', .05)); son('Esquive', g, .5); break; } }
  }
  _w.set(0, 0, 0); const q = c.vise; let l = 0;
  if (q) {
    const o = posDe(q), h = _m.copy(o).sub(g).setY(0).clone(); l = h.length(); h.normalize();
    if (temps > c.regarde) { c.regarde = temps + .2; const y = _m.copy(o).setY(o.y + 1).sub(g); y.y -= 1.25; const d = y.length(); c.voit = d < 18 && rayon(_l2.copy(g).setY(g.y + 1.25), y.normalize(), d) > d - .6; if (c.voit) c.vu = temps; else if (temps - c.vu > 5 && !fige) { c.evite = q; c.vise = null; } }
    if (c.arme) {
      c.g.rotation.y = Math.atan2(h.x, h.z);
      if (temps >= c.arme) { c.arme = 0; c.tir = temps + n.pause * (.7 + Math.random() * .8); const p = g.clone().setY(g.y + 1.25).addScaledVector(h, .6), but = o.clone().setY(o.y + 1.05), e = fige ? 0 : n.err; but.x += (Math.random() - .5) * e * l / 6; but.z += (Math.random() - .5) * e * l / 6; but.y += (Math.random() - .5) * e * .3; son('Lancer', p); lancer(p, but.sub(p).normalize(), n.tir, 18, false, c); }
    } else {
      if (temps > c.tir && c.voit && l < 15 && !vols.some(v => v.prop === c) && !((q === MOI || q.humain) && cibles.some(x => x.arme && x.vise === q && x !== c))) { c.arme = temps + n.prep; c.fin = c.arme + .5; c.per.anim.jouer('Lancer', .1); c.per.anim.actions.Lancer.setEffectiveTimeScale(.4 / n.prep); if (q === MOI) son('Charge', g, .5); }
      else if (!fige) {
        if (!c.voit || l > 10) { // suivre le chemin
          if (temps > c.finChamp || !c.champ) { c.champ = champVers(caseProche(o)); c.finChamp = temps + .5 + Math.random() * .2; }
          const i = caseProche(g); if (i >= 0) { let b = i, d = c.champ[i]; for (let k = 0; k < 8; k++) { const v = voisin(i, k); if (v >= 0 && c.champ[v] < d) { d = c.champ[v]; b = v; } } _w.set(cx(b) - g.x, 0, cz(b) - g.z); if (_w.lengthSq() > .001) _w.normalize(); }
        } else { // en vue : tourner autour, sans se coller
          if (Math.random() < dt * .5) c.sens *= -1; _w.set(-h.z * c.sens, 0, h.x * c.sens); if (l < 4.5) _w.addScaledVector(h, -.9); else if (l > 7.5) _w.addScaledVector(h, .4); _w.normalize();
          const j = cell(g.x + _w.x * .9, g.z + _w.z * .9); if (j < 0 || isNaN(NAV.h[j]) || Math.abs(NAV.h[j] - g.y) > .6) { c.sens *= -1; _w.set(0, 0, 0); }
        }
      }
    }
  }
  const agite = temps < c.fin; const marche = _w.lengthSq() > 0 && !(agite && !c.arme && c.elan.lengthSq() < 1); if (!marche) _w.set(0, 0, 0);
  if (!c.arme && q) { const a = c.voit ? Math.atan2(posDe(q).x - g.x, posDe(q).z - g.z) : marche ? Math.atan2(_w.x, _w.z) : c.g.rotation.y; let d = (a - c.g.rotation.y) % (2 * Math.PI); if (d > Math.PI) d -= 2 * Math.PI; if (d < -Math.PI) d += 2 * Math.PI; c.g.rotation.y += d * Math.min(1, dt * 9); }
  if (marche || c.elan.lengthSq() > .1) {
    g.addScaledVector(_w, n.vit * dt).addScaledVector(c.elan, dt); c.elan.multiplyScalar(Math.max(0, 1 - 5 * dt));
    for (const b of boites) for (const e of [.65, 1.3]) { const t = contact(b, _m.copy(g).setY(g.y + e), .34); if (t && Math.abs(t.n.y) < .6) { t.n.setY(0).normalize(); g.addScaledVector(t.n, t.d); } }
    for (const x of cibles) if (x !== c && !x.mort) { const d = Math.hypot(g.x - x.g.position.x, g.z - x.g.position.z); if (d < .9 && d > .01) { g.x += (g.x - x.g.position.x) / d * (.9 - d) * .5; g.z += (g.z - x.g.position.z) / d * (.9 - d) * .5; } }
    const y = fondSol(g.x, g.y + .9, g.z); if (y > g.y - 2) g.y += (y - g.y) * Math.min(1, dt * 14); else { const j = caseProche(g); if (j >= 0) g.set(cx(j), NAV.h[j], cz(j)); }
  }
  if (!agite) { c.fin = 0; c.per.anim.jouer(marche ? 'Course' : 'Idle', .15, false); }
}
const _l2 = new V3();
function pas_(dt) {
  temps += dt;
  if (P.mort) { if (temps > P.mort) { placer(); son('Reapparition', null, .7); } } else if (actif()) bouger(dt);
  if (temps < P.brule && !P.mort) blesser(10 * dt, P.brulePar, true);
  [...vols].forEach(v => vols.includes(v) && voler(v, dt));
  const enVol = monVol(); if (volAvant && !enVol && joue && !P.mort) { if (appuiOk && temps - appui <= REGLES.parfait) { bonus = temps + REGLES.bonus; charge = -1; son('RattraperParfait', null, .8); bandeau('Rattrapage parfait !', '#ffd54a'); } if (charge >= 0) charge = Math.max(charge, temps - .18); if (temps < memoire) { memoire = -9; const b = temps < bonus; bonus = -9; tirer(b ? 1 : .3); } } volAvant = enVol;
  for (const c of cibles) {
    if (c.distant) { if (!fini) net.suivre(c, dt); continue; }
    if (c.mort) { if (temps > c.mort) { remettre(c, niv() ? apparition(c) : c.depart); son('Reapparition', c.g.position, .5); } continue; }
    if (temps < c.brule) { frapper(c, 10 * dt, c.brulePar, true); if (Math.random() < dt * 14) eclats(c.g.position.clone().setY(c.g.position.y + 1), 0xff7a1a, 1, 1.5); if (c.mort) continue; }
    if (fini) return;
    penser(c, dt); c.per.boom.visible = !vols.some(v => v.prop === c);
    if (c.gel ? temps > c.gel : !niv() && c.fin && temps > c.fin) { c.gel = c.fin = 0; c.per.anim.jouer(niv() ? 'Idle' : c.repos, .2); }
  }
  for (const l of livres) { if (l.ouvre && temps > l.ouvre) { l.ouvre = 0; l.g.visible = false; } if (!net && l.retour && temps > l.retour) { l.retour = 0; nouveauLivre(l); son('LivreApparait', l.p, .6); } }
  net?.pas(dt);
  for (const p of pics) { const t = ((net ? net.t() : temps) + p.d) % 4.2, s = t < 3 ? Math.max(0, 1 - t / .3) : Math.min(1, (t - 3) / .08), o = s > .5; if (o && !p.sortis) { son('Pics', p.p, .8); p.coup = false; } p.sortis = o; p.pt.position.y = -.95 + .95 * s; p.so.color.setHex(o || (t > 2.2 && Math.sin(t * t * 9) > 0) ? 0xff4422 : 0x404048);
    if (o && !p.coup && actif() && Math.abs(P.pos.x - p.p.x) < 1.2 && Math.abs(P.pos.z - p.p.z) < 1.2 && P.pos.y - p.p.y < 1) { p.coup = true; blesser(40); } }
  effets = effets.filter(e => { e.t -= dt; if (e.t <= 0) { S.remove(e.m); return false; } if (e.v) { e.v.y -= 12 * dt; e.m.position.addScaledVector(e.v, dt); e.m.rotation.x += 9 * dt; e.m.scale.setScalar(e.t / e.T); } else { e.m.scale.setScalar(e.r * (1 - (e.t / e.T) ** 3)); e.m.material.opacity = .5 * e.t / e.T; } return true; });
}
function image(dt) {
  if (!monde) return; horloge += dt;
  if (fini) { const f = fini, a = f.a + .35 * Math.sin((horloge - f.t) * .4); cam.position.set(f.pos.x + Math.sin(a) * f.d, f.pos.y + 1.5, f.pos.z + Math.cos(a) * f.d); cam.lookAt(f.pos.x, f.pos.y + (innerWidth > 760 ? 1 : .2), f.pos.z); if (innerWidth > 760) cam.rotateY(.42); if (f.per && !f.danse && horloge - f.t > 2.2) { f.danse = true; f.per.anim.jouer('Danse', .3); } if (heros) f.per?.anim.mixer.update(dt); }
  else if (actif()) { cam.position.copy(P.pos).setY(P.pos.y + (P.mort ? .5 : 1.7)); cam.rotation.set(P.pitch, P.yaw, P.mort ? .5 : 0, 'YXZ'); if (secousse > 0) { const a = secousse * secousse, q = temps * 60; cam.position.x += Math.sin(q * 1.3) * a * .05; cam.position.y += Math.sin(q * 1.7) * a * .05; cam.rotation.z += Math.sin(q) * a * .035; secousse = Math.max(0, secousse - dt * 2.5); } }
  else { const a = horloge * .06 + .6, r = plan.taille * .62; cam.position.set(Math.sin(a) * r, 15, Math.cos(a) * r); cam.lookAt(0, 0, 0); }
  if (bras) {
    bras.pivot.visible = joue && !P.mort; const vide = monVol(); if (temps >= finUnique) { bras.boom.visible = !vide; } else if (!vide) bras.boom.visible = true;
    const c = charge >= 0 && !vide && temps - charge > .18 ? (temps < bonus ? 1 : Math.min(1, temps - charge - .18)) : 0;
    if (c && joue) { if (!sonCharge) sonCharge = son('Charge', null, .4); bras.anim.figer('Charge', c); $('jauge').firstElementChild.style.width = c * 100 + '%'; }
    else if (temps >= finUnique) bras.anim.jouer(vide ? 'Vide' : P.vit > .8 ? 'Course' : 'Idle', .12, false);
    bras.anim.mixer.update(dt);
  }
  for (const [i, p, d] of [['jp', pretParade, REGLES.rParade], ['je', pretEsquive, REGLES.rEsquive]]) { const q = Math.min(1, 1 - (p - temps) / d); $(i).style.visibility = q < 1 ? 'visible' : 'hidden'; $(i).firstElementChild.style.width = q * 100 + '%'; }
  $('dir').style.opacity = Math.max(0, finDir - temps); if (finDir > temps) $('dir').style.transform = `rotate(${P.yaw - dirCoup}rad)`;
  if (temps > finCoup) $('coup').style.opacity = 0; $('hud').classList.toggle('protege', temps < protege && !P.mort); $('hud').classList.toggle('gele', temps < gele && !P.mort);
  cibles.forEach(c => c.per.anim.mixer.update(dt)); livres.forEach(l => { l.anim?.mixer.update(dt); if (l.g && !l.ouvre) l.g.rotation.y += dt * 1.2; });
  portails.forEach(q => q.v.material.opacity = .6 + .2 * Math.sin(temps * 4)); tremplins.forEach(t => t.pl.scale.y = temps - (t.t || -9) < .3 ? .4 : 1);
  if (!R.shadowMap.needsUpdate && Math.abs(temps - dernierTri) > .4) { dernierTri = temps; monde.userData.maj(cam.position); }
  $('rouge').style.opacity = Math.max(0, $('rouge').style.opacity - dt * 1.6); if (temps > finMsg) $('msg').style.opacity = 0;
  R.render(S, cam);
}

// ─── Commandes ───
function montrerMenu() { if (fini && net) enCours = false; joue = false; charge = -1; sonCharge?.stop(); sonCharge = null; for (const k in touches) touches[k] = false; joy.x = joy.y = 0; fini = null; retirerHeros(); $('fin').hidden = true; $('menu').hidden = false; $('hud').hidden = true; majMenu(); if (document.pointerLockElement) document.exitPointerLock(); }
function jouer() { if (!pret && !net) return; ouvrirSon(); if (net && !enCours) return net.demarrer(); if (!pret) return; const neuf = !enCours; if (neuf) nouveauMatch(); joue = true; $('menu').hidden = true; $('hud').hidden = false; $('doigts').hidden = !tactile; $('touches').hidden = tactile; $('go').blur(); verrou(); if (neuf) message(niv() ? `Premier à ${but()} K.-O. !` : 'Charge ton lancer', tactile ? 'Garde le bouton Lancer appuyé' : 'Garde le clic gauche appuyé, puis relâche'); }
function verrou() { if (tactile) return; try { const p = $('vue').requestPointerLock(); p?.catch?.(() => {}); } catch {} }
$('go').onclick = jouer; $('encore').onclick = jouer; $('retour').onclick = montrerMenu; $('bm').onclick = montrerMenu;
let verrouille = false; document.addEventListener('pointerlockchange', () => { const v = !!document.pointerLockElement; if (verrouille && !v && joue) montrerMenu(); verrouille = v; });
addEventListener('keydown', e => { if (e.code === 'Escape' && joue) return montrerMenu(); if (!joue) return; touches[e.code] = true; if (!e.repeat && e.code.startsWith('Shift')) esquiver(); if (e.code === "KeyE" && !e.repeat) rappeler(); if (e.code === 'Space') { if (!e.repeat) dernierSaut = temps; e.preventDefault(); } if (e.code.startsWith('Arrow')) e.preventDefault(); });
addEventListener('keyup', e => { touches[e.code] = false; }); addEventListener('blur', () => { for (const k in touches) touches[k] = false; });
const tourner = (x, y, s) => { P.yaw -= x * s; P.pitch = Math.max(-1.45, Math.min(1.45, P.pitch - y * s)); };
let doigtVue = null, doigtJoy = null;
$('vue').addEventListener('pointerdown', e => {
  if (!joue) return; if (e.pointerType === 'touch') { if (e.clientX < innerWidth * .4 && doigtJoy === null) { doigtJoy = e.pointerId; bougeJoy(e); } else doigtVue = { id: e.pointerId, x: e.clientX, y: e.clientY }; }
  else { if (!document.pointerLockElement) { verrou(); doigtVue = { id: e.pointerId, x: e.clientX, y: e.clientY }; } if (e.button === 0) debut(); if (e.button === 2) parer(); }
});
addEventListener('pointermove', e => { if (!joue) return; if (document.pointerLockElement) tourner(e.movementX, e.movementY, .0022 * look.sensi); else if (e.pointerId === doigtJoy) bougeJoy(e); else if (doigtVue?.id === e.pointerId) { tourner(e.clientX - doigtVue.x, e.clientY - doigtVue.y, .006 * look.sensi); doigtVue.x = e.clientX; doigtVue.y = e.clientY; } });
const lacher = e => { if (e.pointerId === doigtJoy) { doigtJoy = null; joy.x = joy.y = 0; $('manche').firstElementChild.style.transform = ''; } else { if (doigtVue?.id === e.pointerId) doigtVue = null; if (e.pointerType !== 'touch' && e.button === 0) relache(); } };
addEventListener('pointerup', lacher); addEventListener('pointercancel', lacher);
function bougeJoy(e) { const b = $('manche').getBoundingClientRect(); let x = (e.clientX - b.x - b.width / 2) / 50, y = (e.clientY - b.y - b.height / 2) / 50; const l = Math.max(1, Math.hypot(x, y)); joy.x = x / l; joy.y = y / l; $('manche').firstElementChild.style.transform = `translate(${joy.x * 36}px,${joy.y * 36}px)`; }
$('bl').addEventListener('pointerdown', e => { e.stopPropagation(); debut(); }); for (const t of ['pointerup', 'pointercancel']) $('bl').addEventListener(t, relache); $('bs').addEventListener('pointerdown', () => { dernierSaut = temps; }); $('bp').addEventListener('pointerdown', parer); $('be').addEventListener('pointerdown', esquiver);
$('mode').onclick = e => { const b = e.target.closest('button'); if (b && net) return net.regler({ niveau: +b.dataset.m }); if (!b || +b.dataset.m === look.niveau) return; look.niveau = +b.dataset.m; if (pret) { enCours = false; [...vols].forEach(finVol); cibles.forEach(c => remettre(c)); } majMenu(); };
$('but').onchange = e => { if (net) return net.regler({ but: +e.target.value }); look.but = +e.target.value; enCours = false; majMenu(); }; $('sensi').oninput = e => { look.sensi = +e.target.value; memoriser(); }; $('volume').oninput = e => { look.volume = +e.target.value; if (maitre) maitre.gain.value = look.volume; memoriser(); };
$('vue').addEventListener('contextmenu', e => e.preventDefault());

// ─── Menu ───
const memoriser = () => { try { localStorage.setItem('bfps', JSON.stringify(look)); } catch {} };
$('arenes').innerHTML = PLANS.map(p => `<button data-a="${p[0]}">${p[1]}</button>`).join(''); $('persos').innerHTML = PERSOS.map((p, i) => `<button data-p="${i}">${p.nom.split(' ')[0]}</button>`).join('');
$('tenue').innerHTML = TENUES.map((t, i) => `<option value="${i}">${t.nom}</option>`).join(''); $('boom').innerHTML = BOOMS.map((b, i) => `<option value="${i}">${b[1]}</option>`).join('');
function majMenu() {
  const cfg = net ? net.cfg : look, hote = !net || net.hote === net.id, match = net?.etat === 'match', vue = net ? (match && enCours ? 'match' : 'salon') : look.enLigne && window.SALONS ? 'entree' : 'solo'; $('carte').dataset.vue = vue;
  if (net) { $('go').disabled = !match && !hote || net.charge; $('go').textContent = net.charge ? 'Chargement de l’arène…' : enCours ? 'Reprendre' : match ? 'Rejoindre la partie' : hote ? 'Lancer la partie' : 'L’hôte va lancer la partie'; }
  else if (pret) { $('go').disabled = false; $('go').textContent = enCours ? 'Reprendre' : 'Jouer'; }
  $('but').value = cfg.but; $('but').disabled = net ? !hote || match : !look.niveau; $('sensi').value = look.sensi; $('volume').value = look.volume; $('mode').firstElementChild.textContent = net ? 'Sans robots' : 'Entraînement';
  document.querySelectorAll('#mode button').forEach(b => { b.setAttribute('aria-pressed', +b.dataset.m === cfg.niveau); b.disabled = !hote; }); document.querySelectorAll('#arenes button').forEach(b => { b.setAttribute('aria-pressed', b.dataset.a === cfg.arene); b.disabled = !hote; }); document.querySelectorAll('#persos button').forEach(b => b.setAttribute('aria-pressed', +b.dataset.p === look.perso));
  document.querySelectorAll('#ou button').forEach(b => b.setAttribute('aria-pressed', (b.dataset.o === '1') === (vue === 'entree')));
  if (net) { $('code').textContent = net.code; $('joueurs').replaceChildren(...net.joueurs.map((j, k) => { const l = document.createElement('li'), i = document.createElement('i'), n = document.createElement('span'), e = document.createElement('small'); i.style.background = TEINTES[k]; n.textContent = j.nom; e.textContent = [j.id === net.id && 'toi', j.id === net.hote && 'hôte', j.absent && 'absent'].filter(Boolean).join(', '); l.append(i, n, e); return l; })); }
  $('variante').innerHTML = PERSOS[look.perso].variantes.map((v, i) => `<option value="${i}">${v}</option>`).join(''); $('variante').value = look.variante; $('tenue').value = look.tenue; $('boom').value = look.boom;
  $('desc').textContent = { Jardin: 'Fontaine centrale, haies en labyrinthe, cerisiers et étang.', Temple: 'Podium central, lacs gelés, pics et braseros.', Marche: 'Ruelles, étals, portails et toits à conquérir.' }[cfg.arene]; memoriser();
}
const charger = (cle, liste) => installer(cle, liste).catch(e => { $('go').textContent = 'Erreur : ' + e.message; });
$('arenes').onclick = e => { const b = e.target.closest('button'); if (b && net) return net.regler({ arene: b.dataset.a }); if (!b || b.dataset.a === look.arene) return; look.arene = b.dataset.a; majMenu(); charger(look.arene); };
$('persos').onclick = e => { const b = e.target.closest('button'); if (!b || +b.dataset.p === look.perso) return; look.perso = +b.dataset.p; look.boom = look.perso; look.variante = 0; majMenu(); equiper(); net?.monLook(); };
for (const k of ['variante', 'tenue', 'boom']) $(k).onchange = e => { look[k] = +e.target.value; majMenu(); equiper(); net?.monLook(); };
// ─── En ligne ───
const GESTES = ['Idle', 'Course', 'Saut', 'Chute', 'Lancer', 'Rattrape', 'Melee', 'Parade', 'Esquive', 'Touche', 'Etourdi', 'Mort', 'Victoire', 'Danse'], horl = () => performance.now() / 1000, VERSION = 1; // à augmenter (ici et dans serveur.js) quand les messages changent
// Contact annoncé à celui qui est visé : c'est lui qui sait s'il a paré ou esquivé
function reclamer(c, deg, par, v = null) { if (c.mort || c.absent) return; dire({ k: 'c', q: c.id, par: idDe(par), deg, p: v3(v ? v.p : posDe(par)), ...(v ? { v: v.id, d: dir3(v.dir), a: v.a } : {}) }); }
function subir(m) {
  const q = qui(m.q), par = qui(m.par), v = m.v ? vols.find(x => x.id === m.v) : null; if (!q || !ici(q)) return; const o = new V3(...m.p), d = m.d ? new V3(...m.d) : null, a = m.a || [];
  if (q === MOI) {
    if (P.mort) return; if (d && enParade(d.clone().multiplyScalar(-1))) { if (v) { v.p.copy(o); renvoyer(v, MOI); } else { pretParade = 0; bandeau('Parade !', '#ffd54a'); son('Parade'); } return; }
    if (temps < finInvincible || temps < protege) return; const pv = P.pv; blesser(m.deg, par); if (P.pv >= pv || P.mort) return; pousser(d ? o.addScaledVector(d, -1) : o, 6);
    if (a.includes('Feu')) { P.brule = temps + 3; P.brulePar = par; } if (a.includes('Glace')) { gele = temps + 1.5; son('Gel', null, .8); bandeau('Gelé !', '#7fd0ff'); }
  } else {
    if (q.mort) return; if (d && temps < q.finParade && v) { v.p.copy(o); return renvoyer(v, q); } if (temps < q.finInv) return; frapper(q, m.deg, par); if (q.mort) return; reculer(q, d ? o.addScaledVector(d, -1) : o, d ? .7 : 1.2);
    if (a.includes('Feu')) { q.brule = temps + 3; q.brulePar = par; } if (a.includes('Glace')) { q.gel = temps + 1.5; q.arme = 0; q.per.anim.jouer('Etourdi', .1); son('Gel', q.g.position); }
  }
}
// Un boomerang décrit par un autre joueur
function volRecu(m, att) {
  const prop = qui(m.q); if (!prop) return; let v = vols.find(x => x.id === m.v); const a = (Array.isArray(m.a) ? m.a : []).filter(x => Vue.SORTS.includes(x));
  const etat = { id: m.v, a, att, deg: m.deg, retour: false, vus: new Set(), touches: new Set(), explose: false, vit: Math.min(45, m.vit), dist: m.dist, second: !!m.s }, p = new V3(...m.p), d = new V3(...m.d);
  if (v) { Object.assign(v, etat); v.p.copy(p); v.o.copy(p); v.dir.copy(d); } else lancer(p, d, etat.vit, etat.dist, etat.second, prop, 1, etat);
}
const RECUS = {
  toi(m) { net.id = m.id; net.jeton = m.jeton; if (net.dec == null) net.dec = m.t - horl(); net.essais = 0; try { sessionStorage.setItem('salon', JSON.stringify({ code: net.code, jeton: m.jeton })); } catch {} },
  pong(m) { const d = horl() - m.c; if (d < net.rtt * 1.05 || horl() - net.mesure > 60) { net.rtt = d; net.dec = m.t + d / 2 - horl(); net.mesure = horl(); } },
  refus(m) { const r = m.r; quitterSalon(); $('avis').textContent = r; },
  salon(m) {
    const avant = net.etat; Object.assign(net, { code: m.code, etat: m.etat, hote: m.hote, chef: m.chef, cfg: m.cfg, joueurs: m.joueurs }); cibles.forEach(net.adopter);
    try { history.replaceState(null, '', '?salon=' + m.code); } catch {}
    if (avant === 'match' && m.etat === 'salon') { enCours = false; montrerMenu(); } if (fini && m.etat === 'match') return; majMenu(); if (net.hote === net.id && $('fin').hidden === false) { $('encore').disabled = false; $('encore').textContent = 'Relancer pour tous'; }
    if (m.etat === 'salon' && look.arene !== m.cfg.arene && !enCours) { look.arene = m.cfg.arene; charger(look.arene, []); }
  },
  async debut(m) {
    net.livres = m.livres; net.place = m.places[net.id]; net.places = m.places; net.scores = m.scores; net.cfg = { arene: m.arene, but: m.but, niveau: m.niveau }; net.etat = 'match'; net.charge = true; const tour = net.tour = (net.tour || 0) + 1; majMenu(); [...vols].forEach(finVol);
    if (m.encours && enCours) { peupler(m.entites); noter(m.scores); net.charge = false; return majMenu(); } // retour après une coupure
    if (plan?.cle === m.arene && pret && look.arene === m.arene) { cibles.forEach(c => monde.remove(c.g)); cibles = []; livres.forEach((l, k) => { l.retour = 0; l.demande = 0; nouveauLivre(l, m.livres[k]); }); await peupler(m.entites); }
    else { look.arene = m.arene; await charger(m.arene, liste(m.entites)); } if (!net || net.tour !== tour) return;
    net.charge = false; await peupler(net.dernier || m.entites); net.dernier = null; const vrai = net.scores; nouveauMatch(); noter(vrai); entrer(true);
  },
  peuple(m) { net.places = m.places; net.scores = m.scores; if (net.charge) net.dernier = m.entites; else peupler(m.entites).then(() => net && noter(net.scores)); },
  e(m) { const t = net.t(); for (const e of m.l) { const c = qui(e[0]); if (!c || c === MOI || !c.distant) continue; c.age = Math.max(t - e[1], (c.age ?? 0) * .98); c.snaps.push(e); if (c.snaps.length > 20) c.snaps.shift(); } },
  l(m) { if (net.charge) return; const q = qui(m.q); if (!q || q === MOI) return; volRecu(m, q); if (!m.s) son('Lancer', new V3(...m.p)); },
  b(m) { const v = vols.find(x => x.id === m.v); if (v && !ici(v.att)) { v.rapide = Math.min(2, m.r || 1); retourner(v, false); } },
  f(m) { const v = vols.find(x => x.id === m.v); if (v && v.prop !== MOI && !ici(v.att)) finVol(v); }, // sauf si je viens de le renvoyer : il est à moi
  r(m) { if (net.charge) return; const q = qui(m.par), prop = qui(m.q); if (!q || !prop) return; volRecu(m, q); const p = new V3(...m.p); eclats(p, 0xffe27a, 14, 5); son('Parade', p); if (m.c === net.id) bandeau('Renvoyé !', '#ff8a7a'); },
  c(m) { if (!net.charge && !fini) subir(m); },
  h(m) { const c = qui(m.q); if (!c || c === MOI) return; const p = c.g.position.clone().setY(c.g.position.y + 1.1); if (m.par === net.id) { son('Impact', p); $('mire').classList.add('ok'); setTimeout(() => $('mire').classList.remove('ok'), 130); } else { eclats(p, 0xffd54a, 6); son('Impact', p, .7); } },
  x(m) { const q = qui(m.par); if (q && !net.charge) exploser(new V3(...m.p), q); },
  p(m) { const l = livres[m.i]; if (!l || !l.g) return; l.i = m.sort; ouvrirLivre(l); if (m.q === net.id) prendre(l); },
  n(m) { const l = livres[m.i]; if (l) { l.retour = 0; l.demande = 0; nouveauLivre(l, m.sort); son('LivreApparait', l.p, .6); } },
  m(m) { net.scores = m.scores; if (net.charge) return; noter(m.scores); const q = qui(m.q), par = m.par && qui(m.par); if (!q) return; if (q !== MOI && q.distant) { q.mort = temps + 1e6; q.nMort = q.snaps.at(-1)?.[1] ?? 0; q.per.anim.jouer('Mort', .06); son('Elimination', q.g.position); } marquer(par, q); if (par === MOI) recompense(q); },
  fin(m) { net.scores = m.scores; noter(m.scores); const g = qui(m.g); if (g && enCours) terminer(g); },
};
function noter(s) { for (const [id, [k, d]] of Object.entries(s || {})) { const q = qui(id); if (q) { const f = fiche(q); f.ko = k; f.morts = d; } } ko = P.ko; if (plan) majScore(); }
const liste = l => l.filter(e => e.id !== net.id).map(e => ({ ...e, place: net.places[e.id] ?? 0 }));
async function peupler(entites) { const l = liste(entites); for (const c of [...cibles]) if (!l.some(e => e.id === c.id)) { monde.remove(c.g); cibles = cibles.filter(x => x !== c); vols.filter(v => v.prop === c || v.att === c).forEach(finVol); } for (const e of l) { const c = cibles.find(x => x.id === e.id); if (c) c.absent = e.absent; } await Promise.all(l.filter(e => !cibles.some(c => c.id === e.id)).map(creerCible)); if (net) { for (const e of l) { const c = cibles.find(x => x.id === e.id); if (c) c.absent = e.absent; } noter(net.scores); } }
// Entrer dans la partie : à la demande du joueur, ou tout seul quand l'hôte lance
function entrer(neuf) { enCours = joue = true; $('menu').hidden = true; $('fin').hidden = true; $('hud').hidden = false; $('doigts').hidden = !tactile; $('touches').hidden = tactile; verrou(); if (neuf) message(`Premier à ${but()} K.-O. !`, tactile ? 'Garde le bouton Lancer appuyé' : document.pointerLockElement ? 'Garde le clic gauche appuyé, puis relâche' : 'Clique pour viser', '#fff'); majMenu(); }
function connecter(premier) {
  let file = [premier]; const n = net = { id: null, etat: 'salon', cfg: { arene: look.arene, niveau: look.niveau, but: look.but }, joueurs: [], hote: null, chef: null, debut: horl(), nVol: Math.floor(Math.random() * 1e5), rtt: 9, mesure: -99, essais: 0, code: premier.code || '', dernierE: 0, dernierP: 0, scores: {},
    t: () => horl() + (n.dec || 0), dire(m) { const t = JSON.stringify(m); if (n.ws?.readyState === 1) n.ws.send(t); },
    adopter(c) { const d = c.humain || n.chef !== n.id; if (c.distant && !d) { const { x, y, z } = c.g.position, p = c.pv; if (!c.mort) { remettre(c, [x, y, z]); c.pv = p || 100; } else c.mort = temps + 2; } c.distant = d; },
    regler(x) { if (n.hote === n.id && n.etat !== 'match') n.dire({ k: 'regler', cfg: { ...n.cfg, ...x } }); },
    monLook() { n.dire({ k: 'look', look: monLook() }); },
    demarrer() { n.dire({ k: 'lancer' }); },
    // Position affichée : un peu dans le passé, entre deux états reçus, pour que ça reste fluide malgré la connexion
    suivre(c, dt) {
      const l = c.snaps; c.g.visible = !c.absent && l.length > 0; if (!l.length) return; const T = n.t() - Math.min(.6, c.age + .05); while (l.length > 2 && l[1][1] <= T) l.shift(); const a = l[0], b = l[1] || a, k = b === a ? 0 : Math.max(0, Math.min(1, (T - a[1]) / Math.max(.001, b[1] - a[1]))), s = k > .5 ? b : a, g = c.g.position;
      if (Math.hypot(b[2] - a[2], b[3] - a[3], b[4] - a[4]) > 4) g.set(s[2], s[3], s[4]); else g.set(a[2] + (b[2] - a[2]) * k, a[3] + (b[3] - a[3]) * k, a[4] + (b[4] - a[4]) * k);
      let d = (b[5] - a[5]) % (2 * Math.PI); if (d > Math.PI) d -= 2 * Math.PI; if (d < -Math.PI) d += 2 * Math.PI; c.g.rotation.y = a[5] + d * k; c.pv = s[8]; const mort = !!(s[9] & 1);
      if (mort) { if (!c.mort) c.mort = temps + 1e6; } else if (c.mort && s[1] > (c.nMort || 0) + .3) { c.mort = 0; son('Reapparition', g, .5); }
      if (!c.mort || mort) { const nom = GESTES[s[6]] || 'Idle'; if (s[7] !== c.recu) { c.recu = s[7]; if (!(nom === 'Mort' && c.per.anim.nom === 'Mort')) c.per.anim.jouer(nom, .1, true); } else if (c.per.anim.nom !== nom) c.per.anim.jouer(nom, .12, false); }
      if (c.bulle) c.bulle.visible = !!(s[9] & 2) && !c.mort; if (s[9] & 4 && Math.random() < dt * 14) eclats(g.clone().setY(g.y + 1), 0xff7a1a, 1, 1.5); c.per.boom.visible = !vols.some(v => v.prop === c && !v.second);
      if (s[10] !== c.sorts) { c.sorts = s[10]; c.per.boom.userData.montrer(SPELLS.filter((x, i) => s[10] >> i & 1).map(x => x.a).filter(Boolean)); }
    },
    pas() {
      if (horl() - n.dernierP > (n.mesure < 0 ? .3 : 4)) { n.dernierP = horl(); n.dire({ k: 'ping', c: horl() }); } if (!enCours || fini || n.charge || horl() - n.dernierE < .045) return; n.dernierE = horl(); const t = Math.round(n.t() * 1000) / 1000, r = x => Math.round(x * 100) / 100, l = [];
      const geste = P.mort ? 'Mort' : temps < P.finGeste ? P.geste : !P.sol && temps - solDepuis > .12 ? (P.v.y > 0 ? 'Saut' : 'Chute') : P.vit > .8 ? 'Course' : 'Idle';
      l.push([n.id, t, r(P.pos.x), r(P.pos.y), r(P.pos.z), r((P.yaw + Math.PI) % (2 * Math.PI)), GESTES.indexOf(geste), P.nGeste, Math.round(P.pv), (P.mort ? 1 : 0) | (bouclier ? 2 : 0) | (temps < P.brule ? 4 : 0), sorts.reduce((a, i) => a | 1 << i, 0)]);
      for (const c of cibles) if (!c.distant) l.push([c.id, t, r(c.g.position.x), r(c.g.position.y), r(c.g.position.z), r(c.g.rotation.y), Math.max(0, GESTES.indexOf(c.per.anim.nom)), c.nGeste, Math.round(c.pv), (c.mort ? 1 : 0) | (temps < c.brule ? 4 : 0), 0]);
      n.dire({ k: 'e', l });
    } };
  const ouvrir = () => {
    const ws = n.ws = new WebSocket((window.JEU || location.origin.replace(/^http/, 'ws')) + '/salons'); ws.onopen = () => { ws.send(JSON.stringify(file.shift() || { v: VERSION, k: 'rejoindre', code: n.code, jeton: n.jeton, pseudo: look.pseudo, look: monLook() })); if (document.hidden) n.dire({ k: 'absent', v: true }); $('avis').textContent = ''; };
    ws.onmessage = e => { if (net !== n || n.ws !== ws) return; let m; try { m = JSON.parse(e.data); } catch { return; } if (Object.hasOwn(RECUS, m.k)) RECUS[m.k](m); };
    ws.onclose = () => { if (net !== n || n.ws !== ws) return; if (!n.jeton && horl() - n.debut < 90) { $('avis').textContent = 'Le serveur se réveille… (une minute au plus)'; setTimeout(() => net === n && ouvrir(), 2000); return; } if (!n.jeton || ++n.essais > 8) { quitterSalon(); $('avis').textContent = n.jeton ? 'Connexion perdue.' : 'Le serveur ne répond pas. Réessaie dans une minute.'; return; } $('avis').textContent = 'Connexion coupée, nouvel essai…'; if (joue) message('Connexion coupée', 'Nouvel essai…', '#ff8a7a'); setTimeout(() => net === n && ouvrir(), 400 * n.essais); };
  };
  ouvrir(); majMenu();
}
const monLook = () => ({ perso: look.perso, variante: look.variante, tenue: look.tenue, boom: look.boom });
function quitterSalon() { const n = net; if (!n) return; n.dire({ k: 'quitter' }); net = null; try { n.ws?.close(); } catch {} try { sessionStorage.removeItem('salon'); history.replaceState(null, '', location.pathname); } catch {} enCours = false; montrerMenu(); charger(look.arene); }
document.addEventListener('visibilitychange', () => { if (!net) return; dire({ k: 'absent', v: document.hidden }); if (!document.hidden && enCours && !fini && !P.mort) placer(); });
const lirePseudo = () => { look.pseudo = $('pseudo').value.trim().slice(0, 14); memoriser(); ouvrirSon(); $('avis').textContent = 'Connexion…'; return { pseudo: look.pseudo, look: monLook() }; };
$('ou').onclick = e => { const b = e.target.closest('button'); if (!b || net) return; look.enLigne = b.dataset.o === '1'; $('avis').textContent = ''; majMenu(); };
$('creer').onclick = () => { if (!net) connecter({ v: VERSION, k: 'creer', ...lirePseudo(), cfg: { arene: look.arene, niveau: look.niveau, but: look.but } }); };
$('rejoindre').onsubmit = e => { e.preventDefault(); const c = $('saisie').value.trim().toUpperCase(); if (net) return; if (c.length !== 4) { $('avis').textContent = 'Le code fait 4 lettres.'; $('saisie').focus(); return; } connecter({ v: VERSION, k: 'rejoindre', code: c, ...lirePseudo() }); };
$('quitter').onclick = quitterSalon;
$('lien').onclick = async () => { const u = window.JEU ? net.code : location.origin + location.pathname + '?salon=' + net.code; try { await navigator.clipboard.writeText(u); $('lien').textContent = window.JEU ? 'Code copié' : 'Lien copié'; } catch { $('lien').textContent = u; } setTimeout(nomLien, 2500); };
const nomLien = () => { $('lien').textContent = window.JEU ? 'Copier le code' : 'Copier le lien'; }; nomLien();
// Programme Windows : bouton pour fermer, et réveil du serveur dès l'ouverture
if (window.JEU) { $('sortir').hidden = false; $('sortir').onclick = () => window.close(); fetch(window.JEU.replace(/^ws/, 'http') + '/sante', { mode: 'no-cors' }).catch(() => {}); }
$('pseudo').value = look.pseudo || ''; $('ou').hidden = !window.SALONS;
{ const c = new URLSearchParams(location.search).get('salon'); if (window.SALONS && c) { look.enLigne = true; $('saisie').value = c.slice(0, 4).toUpperCase(); } }
$('aide').textContent = tactile ? 'Rond à gauche pour marcher, glisse à droite pour viser. Appui court sur Lancer : coup au corps à corps.' : 'ZQSD : marcher. Espace : sauter. Clic maintenu : lancer. Clic court : coup au corps à corps. Clic droit : parer. Maj : esquiver. E : rappeler (télékinésie).';
majMenu();
let avant = 0, reste = 0;
function boucle(t) { requestAnimationFrame(boucle); if (window.__stop) return; const dt = Math.min(.1, (t - avant) / 1000 || 0); avant = t; if (!monde || !pret) return; reste += dt; while (reste >= 1 / 60) { if (joue || !enCours || net) pas_(1 / 60); reste -= 1 / 60; } image(dt); }
window.__dbg = { get net() { return net; }, subir, get gele() { return gele; }, get brule() { return P.brule - temps; }, montrerMenu, set sorts(l) { sorts.splice(0, 9, ...l); majSorts(); }, set fige(v) { fige = v; }, get fini() { return fini; }, NAV, classement, fiche, nomDe, terminer, nouveauMatch, MOI, caseProche, champVers, get tris() { return R.info.render.triangles; }, pas(s) { for (let i = 0; i < Math.max(1, Math.round(s * 60)); i++) pas_(1 / 60); }, parer, esquiver, lancer, get t() { return { bonus, pretParade, protege, temps }; }, set protege(v) { protege = v; }, P, look, installer, jouer, debut, relache, touches, avancer(s) { for (let i = 0; i < s * 60; i++) pas_(1 / 60); image(s); }, image, ramasser, get e() { return { joue, pret, ko, vols, cibles, livres, tremplins, portails, pics, sorts, boites, temps }; }, saut() { dernierSaut = temps; } };
let mo = [0, 0]; const suivi = k => n => { mo[k] = n; $('go').textContent = `Chargement… ${((mo[0] + mo[1]) / 1048576).toFixed(1)} Mo`; };
Vue.paquet('sons').catch(() => {});
Promise.all([Vue.paquet('decor', suivi(0)), Vue.paquet('persos', suivi(1))]).then(async () => { for (const s of SPELLS) icones[s.f] = await Vue.image('Icone_' + s.f); if (!net) charger(look.arene); requestAnimationFrame(boucle);
  // Page rechargée en pleine partie : on reprend sa place
  try { const a = JSON.parse(sessionStorage.getItem('salon')); if (window.SALONS && a?.jeton && !net) { connecter({ v: VERSION, k: 'rejoindre', ...a, pseudo: look.pseudo, look: monLook() }); } } catch {} }).catch(e => { $('go').textContent = 'Erreur : ' + e.message; });
}
