// Serveur de BoomerangFPS : relie les joueurs d'un même salon. Le jeu lui-même est un programme (dossier Jeu).
// Avec PAGE=1, il sert aussi la version navigateur, pratique pour essayer sans rien installer.
//
// Qui décide quoi :
// - chaque joueur calcule SON personnage (déplacement, vie, parade, esquive) ;
// - celui qui lance décide si son boomerang touche, celui qui est visé décide s'il a paré ou esquivé ;
// - un joueur, le « chef », calcule aussi les robots ; s'il part ou change d'onglet, un autre prend le relais ;
// - le serveur garde ce qui doit être unique : les scores, les livres ramassés, la fin du match.
const http = require('http'), fs = require('fs'), path = require('path'), crypto = require('crypto');
const { WebSocketServer } = require('ws');

const PORT = process.env.PORT || 8080, PUBLIC = path.join(__dirname, 'public');
const VERSION = 1; // la même que dans jeu.js
const PLACES = 6, SALONS_MAX = 100, ATTENTE_RETOUR = +process.env.ATTENTE_RETOUR || 20000, LIVRE_RETOUR = 9000, NB_SORTS = 8;
const ARENES = { Jardin: 0, Temple: 0, Marche: 0 }, BUTS = [5, 7, 15];
for (const p of JSON.parse(require('zlib').gunzipSync(fs.readFileSync(path.join(PUBLIC, 'plans.json.gz'))))) ARENES[p.cle] = p.livres.length;
const NOMS = ['Mochi', 'Capitaine Moustache', 'Pixel', 'Nougat', 'Biscotte', 'Nova'];

// ─── Fichiers ───
const TYPES = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.json': 'application/json' };
const fichiers = {};
for (const f of fs.readdirSync(PUBLIC)) {
  const gz = f.endsWith('.gz'), nom = gz ? f.slice(0, -3) : f; let corps = fs.readFileSync(path.join(PUBLIC, f));
  if (nom === 'index.html') corps = Buffer.from(corps.toString().replace('<script src="jeu.js">', '<script>window.SALONS = true</script>\n<script src="jeu.js">'));
  fichiers['/' + nom] = { corps, gz, type: TYPES[path.extname(nom)] || 'application/octet-stream', etag: '"' + crypto.createHash('sha1').update(corps).digest('hex').slice(0, 16) + '"' };
}
const serveur = http.createServer((q, r) => {
  const chemin = q.url.split('?')[0];
  if (chemin === '/sante') return r.end('ok');
  if (!process.env.PAGE) { r.setHeader('Content-Type', 'text/plain; charset=utf-8'); return r.end('Serveur de BoomerangFPS. Il relie les joueurs, le jeu se lance depuis ton PC.'); }
  const f = fichiers[chemin === '/' ? '/index.html' : chemin];
  if (!f || (q.method !== 'GET' && q.method !== 'HEAD')) { r.statusCode = 404; return r.end('Introuvable'); }
  r.setHeader('Content-Type', f.type); r.setHeader('ETag', f.etag); r.setHeader('Cache-Control', 'no-cache'); r.setHeader('X-Content-Type-Options', 'nosniff');
  if (q.headers['if-none-match'] === f.etag) { r.statusCode = 304; return r.end(); }
  if (f.gz) r.setHeader('Content-Encoding', 'gzip'); r.setHeader('Content-Length', f.corps.length);
  r.end(q.method === 'HEAD' ? undefined : f.corps);
});

// ─── Salons ───
const salons = new Map(), hasard = n => crypto.randomInt(n), entier = (v, max, d = 0) => Number.isInteger(v) && v >= 0 && v < max ? v : d;
const LETTRES = 'ABCDEFGHJKMNPQRSTUVWXYZ'; // sans I, L, O : trop faciles à confondre
const nouveauCode = () => { let c; do c = Array.from({ length: 4 }, () => LETTRES[hasard(LETTRES.length)]).join(''); while (salons.has(c)); return c; };
const lirePseudo = p => String(p ?? '').replace(/[\p{C}<>]/gu, '').replace(/\s+/g, ' ').trim().slice(0, 14) || 'Joueur';
const lireLook = l => ({ perso: entier(l?.perso, 6, 5), variante: entier(l?.variante, 3), tenue: entier(l?.tenue, 11), boom: entier(l?.boom, 6, 5) });
const maintenant = () => performance.now() / 1000;

class Salon {
  constructor() { this.code = nouveauCode(); this.joueurs = []; this.robots = []; this.cfg = { arene: 'Jardin', niveau: 2, but: 7 }; this.etat = 'salon'; this.hote = this.chef = null; this.n = 0; this.etats = new Map(); this.livres = []; this.minuteurs = new Set(); salons.set(this.code, this); }
  envoyer(m, sauf) { const t = JSON.stringify(m); for (const j of this.joueurs) if (j !== sauf) j.ecrire(t); }
  plusTard(f, ms) { const t = setTimeout(() => { this.minuteurs.delete(t); f(); }, ms); this.minuteurs.add(t); }
  entites() { return [...this.joueurs, ...this.robots]; }
  trouver(id) { return this.entites().find(e => e.id === id); }
  fiche(e) { return { id: e.id, nom: e.nom, humain: !!e.jeton, absent: !!e.absent, ...e.look }; }
  scores() { return Object.fromEntries(this.entites().map(e => [e.id, [e.ko, e.morts]])); }
  resume() { return { k: 'salon', code: this.code, etat: this.etat, hote: this.hote?.id, chef: this.chef?.id, cfg: this.cfg, joueurs: this.joueurs.map(j => this.fiche(j)) }; }
  partie() { return { arene: this.cfg.arene, but: this.cfg.but, niveau: this.cfg.niveau, entites: this.entites().map(e => this.fiche(e)), places: Object.fromEntries(this.entites().map(e => [e.id, e.place])), livres: this.livres, scores: this.scores() }; }

  // L'hôte règle le salon, le chef calcule les robots : deux rôles séparés, le second ne peut pas être absent
  roles() {
    if (!this.joueurs.includes(this.hote)) this.hote = this.joueurs.find(j => !j.absent) || this.joueurs[0] || null;
    if (!this.chef || this.chef.absent || !this.joueurs.includes(this.chef)) this.chef = this.joueurs.find(j => !j.absent) || null;
  }
  // Six en tout : les robots remplissent les places libres
  remplir() {
    const voulus = this.cfg.niveau ? PLACES - this.joueurs.length : 0;
    while (this.robots.length > voulus) { const r = this.robots.pop(); this.etats.delete(r.id); }
    while (this.robots.length < voulus) {
      const pris = this.entites().map(e => e.look.perso), libres = NOMS.map((_, i) => i).filter(i => !pris.includes(i)), nomsPris = this.robots.map(r => r.look.perso);
      const perso = libres.length ? libres[hasard(libres.length)] : NOMS.map((_, i) => i).find(i => !nomsPris.includes(i)) ?? 0;
      this.robots.push({ id: 'r' + ++this.n, nom: NOMS[perso], look: { perso, variante: hasard(3), tenue: 1 + hasard(10), boom: perso }, ko: 0, morts: 0, place: this.place() });
    }
  }
  place() { const p = this.entites().map(e => e.place); for (let i = 0; i < PLACES; i++) if (!p.includes(i)) return i; return 0; }
  lancer() {
    for (const t of this.minuteurs) clearTimeout(t); this.minuteurs.clear(); this.etats.clear(); this.robots = []; this.etat = 'match';
    for (const j of this.joueurs) { j.ko = j.morts = 0; j.place = undefined; } const ordre = [...this.joueurs]; ordre.forEach(j => { j.place = this.place(); });
    this.livres = Array.from({ length: ARENES[this.cfg.arene] }, () => hasard(NB_SORTS)); this.remplir(); this.roles();
    this.envoyer(this.resume()); this.envoyer({ k: 'debut', ...this.partie() });
  }
  changer() { // quelqu'un entre ou sort
    this.roles(); if (!this.joueurs.length) return this.fermer();
    if (this.etat === 'match') { this.remplir(); this.envoyer({ k: 'peuple', entites: this.entites().map(e => this.fiche(e)), places: Object.fromEntries(this.entites().map(e => [e.id, e.place])), scores: this.scores() }); }
    this.envoyer(this.resume());
  }
  sortir(j) { clearTimeout(j.depart); j.salon = null; this.joueurs = this.joueurs.filter(x => x !== j); this.etats.delete(j.id); this.changer(); }
  fermer() { for (const t of this.minuteurs) clearTimeout(t); salons.delete(this.code); }
  mort(q, par) {
    const t = maintenant(); if (this.etat !== 'match' || t - (q.derniereMort || -9) < 1) return; q.derniereMort = t; q.morts++; if (par && par !== q) par.ko++; else par = null;
    this.envoyer({ k: 'm', q: q.id, par: par?.id ?? null, scores: this.scores() });
    if (par && par.ko >= this.cfg.but) { this.etat = 'fin'; this.envoyer({ k: 'fin', g: par.id, scores: this.scores() }); this.envoyer(this.resume()); }
  }
  // Les positions partent groupées, 30 fois par seconde au plus : un seul message par joueur
  vider() { if (!this.etats.size) return; const l = [...this.etats.values()]; this.etats.clear(); this.envoyer({ k: 'e', l }); }
}
setInterval(() => { for (const s of salons.values()) s.vider(); }, 33);

class Joueur {
  constructor(ws, m) { this.ws = ws; this.nom = lirePseudo(m.pseudo); this.look = lireLook(m.look); this.jeton = crypto.randomBytes(12).toString('hex'); this.ko = this.morts = 0; this.absent = false; }
  ecrire(t) { if (this.ws?.readyState === 1 && this.ws.bufferedAmount < 1e6) this.ws.send(t); }
  dire(m) { this.ecrire(JSON.stringify(m)); }
  entrer(s) {
    this.salon = s; this.id = 'j' + ++s.n; const meme = n => s.joueurs.some(j => j.nom === n); let nom = this.nom; for (let i = 2; meme(nom); i++) nom = `${this.nom.slice(0, 12)} ${i}`; this.nom = nom;
    if (s.etat === 'match') { const r = s.robots.pop(); if (r) s.etats.delete(r.id); this.place = r ? r.place : s.place(); }
    s.joueurs.push(this); this.bienvenue(); s.changer();
  }
  bienvenue() { const s = this.salon; s.roles(); this.dire({ k: 'toi', id: this.id, jeton: this.jeton, t: maintenant() }); this.dire(s.resume()); if (s.etat === 'match') this.dire({ k: 'debut', encours: true, ...s.partie() }); }
}

// Un message relayé tel quel ne contient que des nombres finis, des textes courts et peu de niveaux
function propre(v, n = 0) {
  if (v === null || typeof v === 'boolean') return true;
  if (typeof v === 'number') return Number.isFinite(v) && Math.abs(v) < 1e6;
  if (typeof v === 'string') return v.length <= 24;
  if (typeof v !== 'object' || n > 3) return false;
  const l = Object.values(v); return l.length <= 24 && l.every(x => propre(x, n + 1));
}
const RELAIS = new Set(['l', 'c', 'h', 'r', 'b', 'f', 'x']); // lancer, contact, coup reçu, renvoi, retour, fin de vol, explosion

function recevoir(ws, m) {
  const j = ws.joueur, s = j?.salon, t = maintenant();
  if (m.k === 'ping') return ws.send(JSON.stringify({ k: 'pong', c: +m.c || 0, t }));
  if (!s) {
    const refus = r => ws.send(JSON.stringify({ k: 'refus', r }));
    if ((m.k === 'creer' || m.k === 'rejoindre') && m.v !== VERSION) return refus('Ta version du jeu n’est plus à jour : télécharge la dernière.');
    if (m.k === 'creer') { if (salons.size >= SALONS_MAX) return refus('Trop de salons ouverts, réessaie plus tard.'); ws.joueur = new Joueur(ws, m); const n = new Salon(); if (m.cfg) regler(n, m.cfg); return ws.joueur.entrer(n); }
    if (m.k === 'rejoindre') {
      const x = salons.get(String(m.code || '').toUpperCase()); if (!x) return refus('Aucun salon avec ce code.');
      const ancien = m.jeton && x.joueurs.find(q => q.jeton === m.jeton);
      if (ancien) { clearTimeout(ancien.depart); const v = ancien.ws; ancien.ws = ws; ws.joueur = ancien; if (v && v !== ws) { v.joueur = null; v.close(); } ancien.absent = false; ancien.bienvenue(); return x.changer(); }
      if (x.joueurs.length >= PLACES) return refus('Ce salon est complet (6 joueurs).'); ws.joueur = new Joueur(ws, m); return ws.joueur.entrer(x);
    } return;
  }
  const aMoi = id => id === j.id || (j === s.chef && s.robots.some(r => r.id === id));
  switch (m.k) {
    case 'quitter': ws.joueur = null; return s.sortir(j);
    case 'look': if (s.etat === 'match') return; j.look = lireLook(m.look); return s.envoyer(s.resume());
    case 'regler': if (j !== s.hote || s.etat === 'match') return; regler(s, m.cfg); return s.envoyer(s.resume());
    case 'lancer': if (j === s.hote && s.etat !== 'match') s.lancer(); return;
    case 'arreter': if (j === s.hote && s.etat === 'match') { s.etat = 'salon'; s.envoyer(s.resume()); } return;
    case 'absent': if (j.absent === !!m.v) return; j.absent = !!m.v; return s.changer();
  }
  if (s.etat !== 'match') return;
  if (m.k === 'e') { if (Array.isArray(m.l)) for (const e of m.l.slice(0, PLACES)) if (Array.isArray(e) && e.length <= 12 && aMoi(e[0]) && propre(e)) s.etats.set(e[0], e); return; }
  if (m.k === 'm') { if (aMoi(m.q)) s.mort(s.trouver(m.q), s.trouver(m.par)); return; }
  if (m.k === 'p') { // un livre n'est donné qu'une fois
    const i = entier(m.i, s.livres.length, -1); if (i < 0 || s.livres[i] < 0) return; const sort = s.livres[i]; s.livres[i] = -1; s.envoyer({ k: 'p', i, q: j.id, sort });
    return s.plusTard(() => { s.livres[i] = hasard(NB_SORTS); s.envoyer({ k: 'n', i, sort: s.livres[i] }); }, LIVRE_RETOUR);
  }
  if (RELAIS.has(m.k) && propre(m)) { m.de = j.id; s.vider(); s.envoyer(m, j); }
}
function regler(s, c) { if (c && Object.hasOwn(ARENES, c.arene)) s.cfg.arene = c.arene; s.cfg.niveau = entier(c?.niveau, 4, s.cfg.niveau); if (BUTS.includes(c?.but)) s.cfg.but = c.but; }

const wss = new WebSocketServer({ server: serveur, path: '/salons', maxPayload: 8192, perMessageDeflate: false, verifyClient: ({ origin, req }) => { try { return !origin || origin === 'app://jeu' || new URL(origin).host === req.headers.host; } catch { return false; } } });
wss.on('connection', ws => {
  ws.vivant = true; ws.jetons = 200; ws.vu = maintenant(); ws.socket?.setNoDelay?.(true); ws._socket?.setNoDelay(true);
  ws.on('pong', () => { ws.vivant = true; }); ws.on('error', () => {});
  ws.on('message', d => {
    const t = maintenant(); ws.jetons = Math.min(200, ws.jetons + (t - ws.vu) * 100); ws.vu = t; if (--ws.jetons < 0) return; // au plus 100 messages par seconde
    let m; try { m = JSON.parse(d); } catch { return; } if (m && typeof m === 'object') recevoir(ws, m);
  });
  ws.on('close', () => { const j = ws.joueur; if (!j?.salon || j.ws !== ws) return; j.ws = null; j.absent = true; j.depart = setTimeout(() => j.salon?.sortir(j), ATTENTE_RETOUR); j.salon.changer(); }); // coupure : sa place l'attend un peu
});
setInterval(() => { for (const ws of wss.clients) { if (!ws.vivant) { ws.terminate(); continue; } ws.vivant = false; ws.ping(); } }, 15000);

serveur.listen(PORT, () => console.log(`BoomerangFPS en ligne sur le port ${PORT}`));
