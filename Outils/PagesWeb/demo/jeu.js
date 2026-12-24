{
const $ = i => document.getElementById(i), V3 = THREE.Vector3, RAD = Math.PI / 180, Y = new V3(0, 1, 0);
const tactile = matchMedia('(pointer:coarse)').matches;
const { r: R, cam } = Vue.rendu($('vue'), 75, .03, 260);
const S = new THREE.Scene(); S.add(cam);
const PLANS = [['Jardin', 'Le Jardin'], ['Temple', 'Le Temple gelé'], ['Marche', 'Le Marché']];
const look = { attaque: 1, arene: 'Jardin', perso: 5, variante: 0, tenue: 0, boom: 5 };
try { Object.assign(look, JSON.parse(localStorage.getItem('bfps') || '{}')); } catch {}
if (!PLANS.some(p => p[0] === look.arene) || !PERSOS[look.perso] || !TENUES[look.tenue] || !BOOMS[look.boom]) Object.assign(look, { arene: 'Jardin', perso: 5, variante: 0, tenue: 0, boom: 5 });

// ─── Sons ───
let ctx = null; const clips = {};
const SFX = ['Lancer', 'Vol', 'Rattraper', 'Charge', 'Rebond', 'Impact', 'Elimination', 'Melee', 'Explosion', 'Gel', 'Division', 'Telekinesie', 'BouclierOn', 'BouclierCasse', 'Malus', 'LivreApparait', 'LivreRamasse', 'Tremplin', 'Portail', 'Pics', 'Saut', 'Atterrissage', 'Pas1', 'Pas2', 'Pas3', 'Degats', 'Mort', 'Reapparition', 'UIClic', 'Parade', 'Esquive', 'RattraperParfait', 'MusiqueCombat'];
function ouvrirSon() {
  if (ctx) { ctx.resume(); return; }
  try { ctx = new (window.AudioContext || window.webkitAudioContext)(); } catch { return; }
  SFX.forEach(n => Vue.tampon('son_' + n).then(b => ctx.decodeAudioData(b.slice(0))).then(b => { clips[n] = b; if (n === 'MusiqueCombat') { const s = ctx.createBufferSource(), g = ctx.createGain(); s.buffer = b; s.loop = true; g.gain.value = .16; s.connect(g).connect(ctx.destination); s.start(); } }).catch(() => {}));
}
const _d = new V3();
function son(n, pos, vol = 1, boucle = false) {
  if (!ctx || !clips[n]) return null;
  const s = ctx.createBufferSource(), g = ctx.createGain(), p = ctx.createStereoPanner ? ctx.createStereoPanner() : ctx.createGain();
  s.buffer = clips[n]; s.loop = boucle; s.connect(g).connect(p).connect(ctx.destination);
  const h = { placer(q) { _d.copy(q).sub(cam.getWorldPosition(new V3())); const d = _d.length(); g.gain.value = vol * Math.max(0, 1 - Math.max(0, d - 3) / 35); if (p.pan) p.pan.value = d < .5 ? 0 : Math.max(-.8, Math.min(.8, _d.normalize().dot(new V3(1, 0, 0).applyQuaternion(cam.quaternion)))); }, stop() { try { s.stop(); } catch {} } };
  if (pos) h.placer(pos); else g.gain.value = vol;
  s.start(); return h;
}

// ─── État ───
const plansJson = fetch('plans.json').then(r => r.json()), icones = {};
let plan, monde = null, lum = null, boites = [], livres = [], cibles = [], pics = [], tremplins = [], portails = [], bras = null, vols = [], effets = [];
// Mêmes réglages que Combat/ReglesCombat.cs dans Unity
const REGLES = { parade: .35, rParade: 1.2, esquive: 14, invincible: .3, rEsquive: 1.5, parfait: .22, bonus: 2.5, protection: 1.5, soin: 25 };
const MOI = 'moi'; let finParade = -9, pretParade = 0, finInvincible = -9, pretEsquive = 0, appui = -9, appuiOk = false, bonus = -9, protege = -9, memoire = -9, volAvant = false, secousse = 0, serie = 0, finSerie = 0;
let joue = false, pret = false, ko = 0, charge = -1, inverse = false, lent = 0, bouclier = false, dansPortail = false, dernierSaut = -9, solDepuis = -9, pas = 0, enAir = 0, finUnique = 0, sonCharge = null, chute = 0;
const P = { pos: new V3(), v: new V3(), elan: new V3(), sol: false, yaw: 0, pitch: 0, pv: 100, mort: 0 };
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
async function installer(cle) {
  pret = false; $('go').disabled = true; $('go').textContent = 'Chargement de l’arène…';
  const p = (await plansJson).find(x => x.cle === cle), m = await Vue.arene(p);
  if (cle !== look.arene) return;
  if (monde) { S.remove(monde, lum); vols.forEach(finVol); } plan = p; monde = m; S.add(m); lum = Vue.ambiance(S, p, R);
  boites = p.collisions.map(boite); livres = []; cibles = []; pics = []; tremplins = []; portails = [];
  for (const t of p.tremplins) { const g = new THREE.Group(), pl = cyl(1.05, .08, T3(0x33e6ff, 0x116677), .14); g.add(cyl(1.3, .12, T3(0x404048), .06), pl); g.position.set(...t.p); m.add(g); tremplins.push({ ...t, p: new V3(...t.p), g, pl }); }
  for (const t of p.pics) { const g = new THREE.Group(), so = T3(0x404048), pt = new THREE.Group(); const s = new THREE.Mesh(new THREE.BoxGeometry(2.2, .1, 2.2), so); s.position.y = .05; for (let x = -1; x < 2; x++) for (let z = -1; z < 2; z++) { const c = new THREE.Mesh(new THREE.ConeGeometry(.16, .9, 6), T3(0xb9bfca)); c.position.set(x * .62, .45, z * .62); pt.add(c); } g.add(s, pt); g.position.set(...t.p); m.add(g); pics.push({ p: new V3(...t.p), d: t.decalage, pt, so, sortis: false }); }
  for (const t of p.portails) { const paire = [[t.a, t.ra], [t.b, t.rb]].map(([a, r]) => { const g = new THREE.Group(), so = T3(0x404048); for (const [x, y, w, h] of [[-1.2, .1, .3, 2.6], [1.2, .1, .3, 2.6], [0, 1.5, 2.7, .3]]) { const b = new THREE.Mesh(new THREE.BoxGeometry(w, h, .3), so); b.position.set(x, y, 0); g.add(b); } const v = new THREE.Mesh(new THREE.CircleGeometry(1.08, 24), new THREE.MeshBasicMaterial({ color: 0xa64dff, transparent: true, opacity: .75, side: 2 })); g.add(v); g.position.set(a[0], a[1] + 1.2, a[2]); g.rotation.y = r * RAD; m.add(g); return { p: g.position, v }; }); paire[0].vers = paire[1]; paire[1].vers = paire[0]; portails.push(...paire); }
  for (const l of p.livres) livres.push({ p: new V3(...l), g: null, i: -1, retour: 0 });
  await Promise.all(livres.map(nouveauLivre));
  // Mannequins : les 5 autres personnages, aux autres points d'apparition
  const autres = PERSOS.map((_, i) => i).filter(i => i !== look.perso);
  await Promise.all(p.apparitions.slice(1).map(async (a, k) => {
    const q = autres[k % autres.length], d = PERSOS[q], per = await Vue.personnage({ perso: d.f, variante: Math.floor(Math.random() * 3), tenue: TENUES[1 + Math.floor(Math.random() * 10)], boom: d.boom });
    const g = new THREE.Group(); per.objet.scale.setScalar(1.8 / 1.52); g.add(per.objet, disqueOmbre()); g.children[1].position.y = .03;
    g.position.set(...a); g.position.y = fondSol(a[0], a[1] + 1, a[2]); g.rotation.y = Math.atan2(-a[0], -a[2]); m.add(g);
    per.anim.jouer(k % 2 ? 'Idle' : 'Danse', 0); cibles.push({ boom: d.boom, nom: d.nom, per, g, pv: 100, mort: 0, gel: 0, brule: 0, tir: 3 + k * 1.3 + Math.random() * 2, arme: 0, repos: k % 2 ? 'Idle' : 'Danse', fin: 0, k });
  }));
  if (cle !== look.arene) return; dernierTri = temps; // les ombres du décor sont calculées une fois, avec les modèles complets
  $('lieu').textContent = p.nom; placer(); await equiper(); pret = true; $('go').disabled = false; $('go').textContent = 'Jouer'; image(0);
}
async function nouveauLivre(l) {
  l.i = Math.floor(Math.random() * SPELLS.length); const i = l.i, g = await Vue.modele('Livre_' + SPELLS[i].f); if (l.g) monde.remove(l.g);
  l.g = new THREE.Group(); l.g.add(g.scene); l.g.position.copy(l.p).setY(l.p.y + 1.15); g.scene.scale.setScalar(1.25); l.anim = Vue.animer(g); l.anim.jouer('Flotte', 0); monde.add(l.g); l.ouvre = 0;
}
function placer() {
  const a = plan.apparitions[0]; P.pos.set(...a); P.pos.y = fondSol(a[0], a[1] + 1.5, a[2]) + .05; P.v.set(0, 0, 0); P.elan.set(0, 0, 0); P.pv = 100; P.mort = 0; dansPortail = false;
  P.yaw = Math.atan2(a[0], a[2]); P.pitch = 0; lent = 0; protege = temps + REGLES.protection; vols.filter(v => v.prop !== MOI).forEach(finVol); majPV();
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
function unique(n) { finUnique = temps + bras.anim.jouer(n, .04); }
const reserve = {}; let dernierTri = -9;
const monVol = () => vols.some(v => !v.second && v.prop === MOI);
function bandeau(t, c) { $('coup').textContent = t; $('coup').style.color = c; $('coup').style.opacity = 1; finCoup = temps + 1; } let finCoup = 0;
function parer() { if (!joue || P.mort || temps < pretParade) return; finParade = temps + REGLES.parade; pretParade = temps + REGLES.rParade; charge = -1; sonCharge?.stop(); sonCharge = null; $('jauge').firstElementChild.style.width = 0; unique('Parade'); }
function esquiver() { if (!joue || P.mort || temps < pretEsquive) return; pretEsquive = temps + REGLES.rEsquive; finInvincible = temps + REGLES.invincible; const d = voulu(); if (d.lengthSq() < .01) d.set(0, 0, 1); d.normalize().applyAxisAngle(Y, P.yaw); P.elan.copy(d.multiplyScalar(P.sol ? REGLES.esquive : REGLES.esquive * .55)); son('Esquive', null, .6); }
function rappeler() { if (!joue || !sorts.some(i => SPELLS[i].f === 'Telekinesie')) return; for (const v of vols) if (v.prop === MOI && !v.second && !v.retour) { retourner(v); v.rapide = 1.7; son('Telekinesie', null, .7); } }
function enParade(vers) { if (temps > finParade) return false; const r = regard().setY(0).normalize(); return vers.clone().setY(0).normalize().dot(r) > .17; }
function pousser(o, f, h = 0) { const d = P.pos.clone().sub(o).setY(0); d.lengthSq() > .01 ? d.normalize() : d.set(0, 0, 0); P.elan.addScaledVector(d, f); if (h) { P.v.y = Math.max(P.v.y, h); P.sol = false; solDepuis = -9; P.pos.y += .06; } secousse = Math.min(1, secousse + .5); }
// Le boomerang part de la main : on le dirige vers ce que vise vraiment le centre de l'écran
function visee(depart) { const o = oeil(), r = regard(); let d = rayon(o, r, 25); for (const c of cibles) { if (c.mort) continue; const q = c.g.position.clone().setY(c.g.position.y + .95).sub(o), t = q.dot(r); if (t > 0 && t < d && q.addScaledVector(r, -t).length() < .7) d = t; } return o.addScaledVector(r, Math.max(3, d)).sub(depart).normalize(); }
function debut() { if (!joue || P.mort) return; if (tactile && monVol()) rappeler(); appuiOk = temps - appui > .45; appui = charge = temps; }
function relache() {
  if (charge < 0) return; const d = temps - charge; charge = -1; sonCharge?.stop(); sonCharge = null; $('jauge').firstElementChild.style.width = 0; if (!joue || P.mort) return;
  if (temps < bonus && !monVol()) { bonus = -9; return tirer(1); }
  if (d < .18) { if (vols.some(v => v.prop === MOI && v.p.distanceTo(P.pos) < 8)) return; unique('Melee'); son('Melee', null, .6); const o = oeil(), r = regard(); for (const c of cibles) { const q = c.g.position.clone().setY(c.g.position.y + .95).sub(o); if (!c.mort && q.length() < 2.6 && q.normalize().dot(r) > .75) { frapper(c, 25); reculer(c, P.pos, 1.2); } } return; }
  if (monVol()) { memoire = temps + .3; return; }
  tirer(Math.min(1, (d - .18) / 1));
}
function tirer(ratio) {
  protege = -9; const f = .5 + ratio, depart = oeil().add(new V3(.3, -.2, -.5).applyEuler(new THREE.Euler(P.pitch, P.yaw, 0, 'YXZ'))), dir = visee(depart); if (inverse) { dir.multiplyScalar(-1); inverse = false; }
  unique('Lancer'); son('Lancer', null, .7); lancer(depart, dir, 20 * f, 15 * f, false, MOI, .8 + .4 * ratio);
}
async function lancer(p, dir, vit, dist, second, prop = MOI, force = 1) {
  const v = { prop, att: prop, force, rapide: 1, p, o: p.clone(), dir, vit, dist, second, retour: false, t: 0, m: null, a: prop === MOI ? accessoires() : [], touches: new Set(), s: son('Vol', p, .5, true), explose: prop === MOI && accessoires().includes('Explosif') }; vols.push(v);
  // Modèles réutilisés d'un lancer à l'autre : pas de chargement, donc pas d'à-coup
  const nom = prop === MOI ? BOOMS[look.boom][0] : prop.boom, b = reserve[nom]?.pop() ?? await Vue.boomerang(nom); b.userData.nom = nom; b.userData.montrer(v.a); if (!vols.includes(v)) { (reserve[nom] ??= []).push(b); return; } b.scale.setScalar(1.7); b.position.copy(v.p); v.m = b; S.add(b);
}
function retourner(v) { v.retour = true; v.att = v.prop; v.touches.clear(); }
// Parade réussie : repart plus vite vers son lanceur, qu'il peut blesser
function renvoyer(v) { const c = v.att, but = c === MOI ? P.pos.clone().addScaledVector(regard(), 9) : c.g.position.clone(); v.att = MOI; v.retour = false; v.touches.clear(); v.o.copy(v.p); v.dist = Math.max(v.dist, 14); v.vit = Math.min(45, v.vit * 1.25); v.dir.copy(but).setY(but.y + 1).sub(v.p).normalize(); pretParade = 0; secousse = Math.min(1, secousse + .45); eclats(v.p, 0xffe27a, 14, 5); son('Parade'); bandeau('Parade !', '#ffd54a'); }
function reculer(c, o, f) { const d = c.g.position.clone().sub(o).setY(0).normalize(); for (let i = 0; i < 6; i++) { const p = c.g.position.clone().addScaledVector(d, f / 6), q = p.clone().setY(p.y + .9); if (boites.some(b => contact(b, q, .4))) break; if (fondSol(p.x, p.y + 1, p.z) < p.y - .4) break; c.g.position.copy(p); } }
function finVol(v) { v.s?.stop(); if (v.m) { S.remove(v.m); (reserve[v.m.userData.nom] ??= []).push(v.m); v.m = null; } vols = vols.filter(x => x !== v); }
function frapper(c, deg, brule = false) {
  if (c.mort) return; c.pv -= deg; if (brule) return void (c.pv <= 0 && tuer(c));
  const p = c.g.position.clone().setY(c.g.position.y + 1.1); eclats(p, 0xffd54a, 8); $('mire').classList.add('ok'); setTimeout(() => $('mire').classList.remove('ok'), 130);
  if (c.pv <= 0) tuer(c); else { son('Impact', p); c.fin = temps + c.per.anim.jouer('Touche', .05); }
}
function tuer(c) { c.mort = temps + 4; c.gel = c.brule = 0; c.per.anim.jouer('Mort', .06); son('Elimination', c.g.position); $('ko').textContent = `${++ko} K.-O.`; message(`${c.nom} est K.-O. !`, '', '#ffd54a'); P.pv = Math.min(100, P.pv + REGLES.soin); majPV(); serie = temps < finSerie ? serie + 1 : 1; finSerie = temps + 5; if (serie > 1) bandeau(serie === 2 ? 'Doublé !' : serie === 3 ? 'Triplé !' : serie + ' d’affilée !', '#ff9429'); }
function exploser(p) { onde(p, 0xff8a2a, 4); eclats(p, 0xff6a1a, 22, 7); son('Explosion', p); const dm = p.distanceTo(P.pos); secousse = Math.min(1, secousse + Math.max(0, .8 * (1 - dm / 14))); if (dm < 4 && !P.mort) pousser(p, 8 * (1 - .6 * dm / 4), 7 * (1 - .6 * dm / 4)); for (const c of cibles) { const d = c.g.position.distanceTo(p); if (d < 4) { frapper(c, 80 * (1 - d / 4)); reculer(c, p, 1.5); } } }
function blesser(n) { if (P.mort || temps < protege || temps < finInvincible) return; if (bouclier) { bouclier = false; for (let i = sorts.length - 1; i >= 0; i--) if (SPELLS[sorts[i]].f === 'Bouclier') sorts.splice(i, 1); majSorts(); son('BouclierCasse'); message('Coup absorbé !', '', '#7cc8ff'); return; } P.pv = Math.max(0, P.pv - n); majPV(); $('rouge').style.opacity = 1; secousse = Math.min(1, secousse + .35); son(P.pv ? 'Degats' : 'Mort'); if (!P.pv) { P.mort = temps + 2; message('Éliminé', 'Retour dans 2 s', '#ff8a7a'); } }
function ramasser(l) {
  const s = SPELLS[l.i]; l.anim.jouer('Ouvre', .05); l.ouvre = temps + 1.05; l.retour = temps + 9; son('LivreRamasse', l.g.position); message(s.nom, s.d, s.c);
  const deja = sorts.indexOf(l.i); if (deja >= 0) sorts.splice(deja, 1); if (sorts.length >= 3) sorts.shift(); if (!sorts.some(i => SPELLS[i].f === 'Bouclier')) bouclier = false; sorts.push(l.i); majSorts();
  if (s.f === 'Lenteur') { lent = temps + 5; son('Malus', null, .7); } if (s.f === 'Inversion') { inverse = true; son('Malus', null, .7); }
  if (s.f === 'Bouclier') { bouclier = true; son('BouclierOn', null, .7); } if (s.f === 'Telekinesie') { son('Telekinesie', null, .7); }
}

// ─── Un pas de simulation ───
function voulu() { const av = (touches.KeyW || touches.ArrowUp ? 1 : 0) - (touches.KeyS || touches.ArrowDown ? 1 : 0) - joy.y, dr = (touches.KeyD || touches.ArrowRight ? 1 : 0) - (touches.KeyA || touches.ArrowLeft ? 1 : 0) + joy.x; return new V3(dr, 0, -av); }
function bouger(dt) {
  const d = voulu(); if (d.lengthSq() > 1) d.normalize(); d.applyAxisAngle(Y, P.yaw).multiplyScalar(6 * (temps < lent ? .4 : 1));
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
  if (P.pos.y < -12) { P.pv = 0; blesser(1); placer(); }
}
function voler(v, dt) {
  v.t += dt; let r = v.dist - v.p.distanceTo(v.o);
  if (!v.retour && r <= 0) { if (v.second) return finVol(v); if (v.a.includes('Multi') && !v.divise && v.att === MOI) { v.divise = true; son('Division', v.p); [-20, 0, 20].forEach(a => lancer(v.p.clone(), v.dir.clone().applyAxisAngle(Y, a * RAD), v.vit, v.dist * .8, true, MOI, v.force)); return finVol(v); } retourner(v); }
  if (v.retour) { const chez = v.prop === MOI ? P.pos : v.prop.g.position; v.dir.copy(chez).setY(chez.y + 1.2).sub(v.p); if (v.dir.length() < 1) { finVol(v); if (v.prop === MOI && !P.mort) { unique('Rattrape'); son('Rattraper', null, .7); } return; } v.dir.normalize(); }
  v.p.addScaledVector(v.dir, v.vit * (v.retour ? 1.3 * v.rapide : 1) * dt);
  if (!v.retour) for (const b of boites) { const t = contact(b, v.p, .22); if (!t) continue; v.p.addScaledVector(t.n, t.d); eclats(v.p, 0xffffff, 5, 2.5); son('Rebond', v.p, .8); if (v.explose) { v.explose = false; exploser(v.p.clone()); } if (v.second) return finVol(v); retourner(v); break; }
  if (v.att !== MOI && !P.mort && !v.touches.has(MOI) && Math.hypot(v.p.x - P.pos.x, v.p.z - P.pos.z) < .62 && v.p.y > P.pos.y - .1 && v.p.y < P.pos.y + 1.95) {
    if (enParade(v.p.clone().sub(P.pos).addScaledVector(v.dir, -1))) return renvoyer(v);
    v.touches.add(MOI); if (temps > finInvincible) { const pv = P.pv; blesser(40 * v.force); if (P.pv < pv) pousser(v.att.g.position, 6); if (!v.retour) retourner(v), v.touches.add(MOI); }
  }
  for (const c of cibles) { if (c.mort || v.touches.has(c) || v.att !== MOI) continue; const g = c.g.position; if (Math.hypot(v.p.x - g.x, v.p.z - g.z) > .75 || v.p.y < g.y - .1 || v.p.y > g.y + 2.1) continue;
    v.touches.add(c); if (v.explose) { v.explose = false; exploser(v.p.clone()); } frapper(c, 50 * v.force); reculer(c, v.p.clone().addScaledVector(v.dir, -1), .7); if (v.a.includes('Feu')) c.brule = temps + 3; if (v.a.includes('Glace') && !c.mort) { c.gel = temps + 1.5; c.per.anim.jouer('Etourdi', .1); son('Gel', g); } if (!v.second) { retourner(v); v.touches.add(c); } }
  v.s?.placer(v.p); if (v.m) { v.m.position.copy(v.p); v.m.rotation.y += 12.5 * dt; }
}
// Adversaires : ils se tournent vers toi, arment leur bras (0,7 s pour réagir), puis lancent
function attaquer(c) {
  if (!look.attaque || !joue || P.mort || c.gel) { c.arme = 0; return; }
  const g = c.g.position, d = P.pos.clone().sub(g), h = d.clone().setY(0), l = h.length(); if (l > 17) { c.arme = 0; return; }
  c.g.rotation.y = Math.atan2(h.x, h.z);
  if (c.arme) { if (temps < c.arme) return; c.arme = 0; c.tir = temps + 3.2 + Math.random() * 3; const p = g.clone().setY(g.y + 1.25).addScaledVector(h.normalize(), .6), but = P.pos.clone().setY(P.pos.y + 1.05); son('Lancer', p); lancer(p, but.sub(p).normalize(), 15, 18, false, c); return; }
  if (temps < c.tir || vols.some(v => v.prop === c) || cibles.some(o => o.arme)) return;
  const o = g.clone().setY(g.y + 1.25); if (rayon(o, d.clone().setY(d.y - .2).normalize(), l) < l - .6) { c.tir = temps + .6; return; }
  c.arme = temps + .7; c.fin = c.arme + .5; c.per.anim.jouer('Lancer', .1); c.per.anim.actions.Lancer.setEffectiveTimeScale(.55); son('Charge', g, .5);
}
function pas_(dt) {
  temps += dt;
  if (P.mort) { if (temps > P.mort) { placer(); son('Reapparition', null, .7); } } else if (joue) bouger(dt);
  [...vols].forEach(v => vols.includes(v) && voler(v, dt));
  const enVol = monVol(); if (volAvant && !enVol && joue && !P.mort) { if (appuiOk && temps - appui <= REGLES.parfait) { bonus = temps + REGLES.bonus; charge = -1; son('RattraperParfait', null, .8); bandeau('Rattrapage parfait !', '#ffd54a'); } if (charge >= 0) charge = Math.max(charge, temps - .18); if (temps < memoire) { memoire = -9; const b = temps < bonus; bonus = -9; tirer(b ? 1 : .3); } } volAvant = enVol;
  for (const c of cibles) {
    if (c.mort) { if (temps > c.mort) { c.mort = 0; c.pv = 100; c.per.anim.jouer(c.repos, 0); son('Reapparition', c.g.position, .5); } continue; }
    if (temps < c.brule) { frapper(c, 10 * dt, true); if (Math.random() < dt * 14) eclats(c.g.position.clone().setY(c.g.position.y + 1), 0xff7a1a, 1, 1.5); if (c.mort) continue; }
    attaquer(c);
    if (c.gel ? temps > c.gel : c.fin && temps > c.fin) { c.gel = c.fin = 0; c.per.anim.jouer(c.repos, .2); }
  }
  for (const l of livres) { if (l.ouvre && temps > l.ouvre) { l.ouvre = 0; l.g.visible = false; } if (l.retour && temps > l.retour) { l.retour = 0; nouveauLivre(l); son('LivreApparait', l.p, .6); } }
  for (const p of pics) { const t = (temps + p.d) % 4.2, s = t < 3 ? Math.max(0, 1 - t / .3) : Math.min(1, (t - 3) / .08), o = s > .5; if (o && !p.sortis) { son('Pics', p.p, .8); p.coup = false; } p.sortis = o; p.pt.position.y = -.95 + .95 * s; p.so.color.setHex(o || (t > 2.2 && Math.sin(t * t * 9) > 0) ? 0xff4422 : 0x404048);
    if (o && !p.coup && joue && Math.abs(P.pos.x - p.p.x) < 1.2 && Math.abs(P.pos.z - p.p.z) < 1.2 && P.pos.y - p.p.y < 1) { p.coup = true; blesser(40); } }
  effets = effets.filter(e => { e.t -= dt; if (e.t <= 0) { S.remove(e.m); return false; } if (e.v) { e.v.y -= 12 * dt; e.m.position.addScaledVector(e.v, dt); e.m.rotation.x += 9 * dt; e.m.scale.setScalar(e.t / e.T); } else { e.m.scale.setScalar(e.r * (1 - (e.t / e.T) ** 3)); e.m.material.opacity = .5 * e.t / e.T; } return true; });
}
function image(dt) {
  if (!monde) return;
  if (joue) { cam.position.copy(P.pos).setY(P.pos.y + (P.mort ? .5 : 1.7)); cam.rotation.set(P.pitch, P.yaw, P.mort ? .5 : 0, 'YXZ'); if (secousse > 0) { const a = secousse * secousse, q = temps * 60; cam.position.x += Math.sin(q * 1.3) * a * .05; cam.position.y += Math.sin(q * 1.7) * a * .05; cam.rotation.z += Math.sin(q) * a * .035; secousse = Math.max(0, secousse - dt * 2.5); } }
  else { const a = temps * .06 + .6, r = plan.taille * .62; cam.position.set(Math.sin(a) * r, 15, Math.cos(a) * r); cam.lookAt(0, 0, 0); }
  if (bras) {
    bras.pivot.visible = joue && !P.mort; const vide = monVol(); if (temps >= finUnique) { bras.boom.visible = !vide; } else if (!vide) bras.boom.visible = true;
    const c = charge >= 0 && !vide && temps - charge > .18 ? (temps < bonus ? 1 : Math.min(1, temps - charge - .18)) : 0;
    if (c && joue) { if (!sonCharge) sonCharge = son('Charge', null, .4); bras.anim.figer('Charge', c); $('jauge').firstElementChild.style.width = c * 100 + '%'; }
    else if (temps >= finUnique) bras.anim.jouer(vide ? 'Vide' : P.vit > .8 ? 'Course' : 'Idle', .12, false);
    bras.anim.mixer.update(dt);
  }
  for (const [i, p, d] of [['jp', pretParade, REGLES.rParade], ['je', pretEsquive, REGLES.rEsquive]]) { const q = Math.min(1, 1 - (p - temps) / d); $(i).style.visibility = q < 1 ? 'visible' : 'hidden'; $(i).firstElementChild.style.width = q * 100 + '%'; }
  if (temps > finCoup) $('coup').style.opacity = 0; $('hud').classList.toggle('protege', temps < protege && !P.mort);
  cibles.forEach(c => c.per.anim.mixer.update(dt)); livres.forEach(l => { l.anim?.mixer.update(dt); if (l.g && !l.ouvre) l.g.rotation.y += dt * 1.2; });
  portails.forEach(q => q.v.material.opacity = .6 + .2 * Math.sin(temps * 4)); tremplins.forEach(t => t.pl.scale.y = temps - (t.t || -9) < .3 ? .4 : 1);
  if (!R.shadowMap.needsUpdate && Math.abs(temps - dernierTri) > .4) { dernierTri = temps; monde.userData.maj(cam.position); }
  $('rouge').style.opacity = Math.max(0, $('rouge').style.opacity - dt * 1.6); if (temps > finMsg) $('msg').style.opacity = 0;
  R.render(S, cam);
}

// ─── Commandes ───
function montrerMenu() { joue = false; charge = -1; sonCharge?.stop(); sonCharge = null; for (const k in touches) touches[k] = false; joy.x = joy.y = 0; $('menu').hidden = false; $('hud').hidden = true; if (document.pointerLockElement) document.exitPointerLock(); }
function jouer() { if (!pret) return; ouvrirSon(); joue = true; $('menu').hidden = true; $('hud').hidden = false; $('doigts').hidden = !tactile; $('touches').hidden = tactile; $('go').blur(); verrou(); if (!ko) message('Charge ton lancer', tactile ? 'Garde le bouton Lancer appuyé' : 'Garde le clic gauche appuyé, puis relâche'); }
function verrou() { if (tactile) return; try { const p = $('vue').requestPointerLock(); p?.catch?.(() => {}); } catch {} }
$('go').onclick = jouer; $('bm').onclick = montrerMenu;
let verrouille = false; document.addEventListener('pointerlockchange', () => { const v = !!document.pointerLockElement; if (verrouille && !v && joue) montrerMenu(); verrouille = v; });
addEventListener('keydown', e => { if (e.code === 'Escape' && joue) return montrerMenu(); if (!joue) return; touches[e.code] = true; if (!e.repeat && e.code.startsWith('Shift')) esquiver(); if (e.code === "KeyE" && !e.repeat) rappeler(); if (e.code === 'Space') { if (!e.repeat) dernierSaut = temps; e.preventDefault(); } if (e.code.startsWith('Arrow')) e.preventDefault(); });
addEventListener('keyup', e => { touches[e.code] = false; }); addEventListener('blur', () => { for (const k in touches) touches[k] = false; });
const tourner = (x, y, s) => { P.yaw -= x * s; P.pitch = Math.max(-1.45, Math.min(1.45, P.pitch - y * s)); };
let doigtVue = null, doigtJoy = null;
$('vue').addEventListener('pointerdown', e => {
  if (!joue) return; if (e.pointerType === 'touch') { if (e.clientX < innerWidth * .4 && doigtJoy === null) { doigtJoy = e.pointerId; bougeJoy(e); } else doigtVue = { id: e.pointerId, x: e.clientX, y: e.clientY }; }
  else { if (!document.pointerLockElement) { verrou(); doigtVue = { id: e.pointerId, x: e.clientX, y: e.clientY }; } if (e.button === 0) debut(); if (e.button === 2) parer(); }
});
addEventListener('pointermove', e => { if (!joue) return; if (document.pointerLockElement) tourner(e.movementX, e.movementY, .0022); else if (e.pointerId === doigtJoy) bougeJoy(e); else if (doigtVue?.id === e.pointerId) { tourner(e.clientX - doigtVue.x, e.clientY - doigtVue.y, .006); doigtVue.x = e.clientX; doigtVue.y = e.clientY; } });
const lacher = e => { if (e.pointerId === doigtJoy) { doigtJoy = null; joy.x = joy.y = 0; $('manche').firstElementChild.style.transform = ''; } else { if (doigtVue?.id === e.pointerId) doigtVue = null; if (e.pointerType !== 'touch' && e.button === 0) relache(); } };
addEventListener('pointerup', lacher); addEventListener('pointercancel', lacher);
function bougeJoy(e) { const b = $('manche').getBoundingClientRect(); let x = (e.clientX - b.x - b.width / 2) / 50, y = (e.clientY - b.y - b.height / 2) / 50; const l = Math.max(1, Math.hypot(x, y)); joy.x = x / l; joy.y = y / l; $('manche').firstElementChild.style.transform = `translate(${joy.x * 36}px,${joy.y * 36}px)`; }
$('bl').addEventListener('pointerdown', e => { e.stopPropagation(); debut(); }); for (const t of ['pointerup', 'pointercancel']) $('bl').addEventListener(t, relache); $('bs').addEventListener('pointerdown', () => { dernierSaut = temps; }); $('bp').addEventListener('pointerdown', parer); $('be').addEventListener('pointerdown', esquiver);
$('mode').onclick = e => { const b = e.target.closest('button'); if (!b) return; look.attaque = +b.dataset.m; majMenu(); };
$('vue').addEventListener('contextmenu', e => e.preventDefault());

// ─── Menu ───
const memoriser = () => { try { localStorage.setItem('bfps', JSON.stringify(look)); } catch {} };
$('arenes').innerHTML = PLANS.map(p => `<button data-a="${p[0]}">${p[1]}</button>`).join(''); $('persos').innerHTML = PERSOS.map((p, i) => `<button data-p="${i}">${p.nom.split(' ')[0]}</button>`).join('');
$('tenue').innerHTML = TENUES.map((t, i) => `<option value="${i}">${t.nom}</option>`).join(''); $('boom').innerHTML = BOOMS.map((b, i) => `<option value="${i}">${b[1]}</option>`).join('');
function majMenu() {
  document.querySelectorAll('#mode button').forEach(b => b.setAttribute('aria-pressed', +b.dataset.m === look.attaque)); document.querySelectorAll('#arenes button').forEach(b => b.setAttribute('aria-pressed', b.dataset.a === look.arene)); document.querySelectorAll('#persos button').forEach(b => b.setAttribute('aria-pressed', +b.dataset.p === look.perso));
  $('variante').innerHTML = PERSOS[look.perso].variantes.map((v, i) => `<option value="${i}">${v}</option>`).join(''); $('variante').value = look.variante; $('tenue').value = look.tenue; $('boom').value = look.boom;
  $('desc').textContent = { Jardin: 'Fontaine centrale, haies en labyrinthe, cerisiers et étang.', Temple: 'Podium central, lacs gelés, pics et braseros.', Marche: 'Ruelles, étals, portails et toits à conquérir.' }[look.arene]; memoriser();
}
const charger = cle => installer(cle).catch(e => { $('go').textContent = 'Erreur : ' + e.message; });
$('arenes').onclick = e => { const b = e.target.closest('button'); if (!b || b.dataset.a === look.arene) return; look.arene = b.dataset.a; majMenu(); charger(look.arene); };
$('persos').onclick = e => { const b = e.target.closest('button'); if (!b) return; look.perso = +b.dataset.p; look.boom = look.perso; look.variante = 0; majMenu(); equiper(); };
for (const k of ['variante', 'tenue', 'boom']) $(k).onchange = e => { look[k] = +e.target.value; majMenu(); equiper(); };
$('aide').textContent = tactile ? 'Rond à gauche pour marcher, glisse à droite pour viser. Appui court sur Lancer : coup au corps à corps.' : 'ZQSD : marcher. Espace : sauter. Clic maintenu : lancer. Clic court : coup au corps à corps. Clic droit : parer. Maj : esquiver. E : rappeler (télékinésie).';
majMenu();
let avant = 0, reste = 0;
function boucle(t) { requestAnimationFrame(boucle); if (window.__stop) return; const dt = Math.min(.1, (t - avant) / 1000 || 0); avant = t; if (!monde) return; reste += dt; while (reste >= 1 / 60) { pas_(1 / 60); reste -= 1 / 60; } image(dt); }
window.__dbg = { get tris() { return R.info.render.triangles; }, pas(s) { for (let i = 0; i < Math.max(1, Math.round(s * 60)); i++) pas_(1 / 60); }, parer, esquiver, lancer, get t() { return { bonus, pretParade, protege, temps }; }, set protege(v) { protege = v; }, P, look, installer, jouer, debut, relache, touches, avancer(s) { for (let i = 0; i < s * 60; i++) pas_(1 / 60); image(s); }, image, ramasser, get e() { return { joue, pret, ko, vols, cibles, livres, tremplins, portails, pics, sorts, boites, temps }; }, saut() { dernierSaut = temps; } };
let mo = [0, 0]; const suivi = k => n => { mo[k] = n; $('go').textContent = `Chargement… ${((mo[0] + mo[1]) / 1048576).toFixed(1)} Mo`; };
Vue.paquet('sons').catch(() => {});
Promise.all([Vue.paquet('decor', suivi(0)), Vue.paquet('persos', suivi(1))]).then(async () => { for (const s of SPELLS) icones[s.f] = await Vue.image('Icone_' + s.f); charger(look.arene); requestAnimationFrame(boucle); }).catch(e => { $('go').textContent = 'Erreur : ' + e.message; });
}
