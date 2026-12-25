// node test.js : lance le serveur, vérifie les règles des salons, les messages tordus et la charge.
const { spawn } = require('child_process'), WebSocket = require('ws'), assert = require('assert');
const PORT = 8199, dodo = ms => new Promise(r => setTimeout(r, ms));
const s = spawn('node', [__dirname + '/serveur.js'], { env: { ...process.env, PORT, PAGE: '1', ATTENTE_RETOUR: '700' }, stdio: ['ignore', 'pipe', 'inherit'] });
function client(origin) { const ws = new WebSocket(`ws://127.0.0.1:${PORT}/salons`, origin ? { origin } : {}), c = { ws, recus: [], n: 0, octets: 0, dire: m => ws.send(typeof m === 'string' ? m : JSON.stringify(m)), dernier: k => c.recus.findLast(m => m.k === k) }; ws.on('message', d => { c.n++; c.octets += d.length; const m = JSON.parse(d); if (m.k !== 'e') c.recus.push(m); else c.e = m; }); ws.on('error', e => { c.erreur = e; }); return new Promise(r => { ws.on('open', () => r(c)); ws.on('error', () => r(c)); }); }
async function salon(n) { const a = await client(); a.dire({ v: 1, k: 'creer', pseudo: 'A', cfg: { arene: 'Jardin', niveau: 2, but: 5 } }); await dodo(60); const code = a.dernier('salon').code, l = [a]; for (let i = 1; i < n; i++) { const c = await client(); c.dire({ v: 1, k: 'rejoindre', code, pseudo: 'A' }); l.push(c); } await dodo(80); return l; }
(async () => {
  await new Promise(r => s.stdout.once('data', r));
  const page = await fetch(`http://127.0.0.1:${PORT}/`).then(r => r.text()); assert(page.includes('window.SALONS = true')); assert.equal((await fetch(`http://127.0.0.1:${PORT}/../serveur.js`)).status, 404); assert((await fetch(`http://127.0.0.1:${PORT}/plans.json`).then(r => r.json())).length === 3);
  assert((await client('https://ailleurs.example')).erreur, 'un autre site ne peut pas se brancher');

  const vieux = await client('app://jeu'); assert(!vieux.erreur); vieux.dire({ k: 'creer' }); await dodo(40); assert(/à jour/.test(vieux.dernier('refus').r));
  const l = await salon(6), [a, b] = l, sept = await client(); sept.dire({ v: 1, k: 'rejoindre', code: a.dernier('salon').code }); await dodo(50); assert(/complet/.test(sept.dernier('refus').r));
  assert.deepEqual(a.dernier('salon').joueurs.map(j => j.nom), ['A', 'A 2', 'A 3', 'A 4', 'A 5', 'A 6']);
  b.dire({ k: 'lancer' }); await dodo(40); assert(!a.dernier('debut'), 'seul l’hôte lance'); a.dire({ k: 'lancer' }); await dodo(60); assert.equal(b.dernier('debut').entites.length, 6); assert.equal(new Set(Object.values(b.dernier('debut').places)).size, 6);
  // Messages tordus : ignorés, et le serveur tient
  for (const m of ['', '{', 'null', '[]', '1', '{"k":"__proto__"}', { k: 'e', l: 'x' }, { k: 'e', l: [null, 1, {}, ['j1', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]] }, { k: 'm', q: 'j1', par: 'j2' }, { k: 'l', p: [1e99, 0, 0] }, { k: 'c', x: 'y'.repeat(500) }, { k: 'p', i: -1 }, { k: 'p', i: 99 }, { k: 'regler', cfg: { arene: '__proto__' } }, { k: 'look', look: 5 }]) b.dire(m);
  b.dire({ k: 'x', a: [[[[[[1]]]]]] }); await dodo(80); assert.equal(a.recus.filter(m => 'lcx'.includes(m.k)).length, 0); assert(!a.dernier('m'), 'on ne tue pas à la place d’un autre'); assert(!a.e?.l.some(e => e[0] === 'j1'), 'on ne bouge pas un autre');
  // Un livre, un seul gagnant
  a.dire({ k: 'p', i: 0 }); b.dire({ k: 'p', i: 0 }); await dodo(60); assert.equal(a.recus.filter(m => m.k === 'p').length, 1);
  // Score, fin, relance
  for (let i = 0; i < 5; i++) { b.dire({ k: 'm', q: 'j2', par: 'j1' }); b.dire({ k: 'm', q: 'j2', par: 'j1' }); await dodo(1050); } assert.deepEqual(b.dernier('fin').scores.j1, [5, 0]); assert.equal(b.dernier('fin').g, 'j1'); a.dire({ k: 'lancer' }); await dodo(60); assert.deepEqual(b.dernier('debut').scores.j1, [0, 0]);
  // Coupure puis retour, et départ : un robot prend la place
  const t = b.dernier('toi'), code = a.dernier('salon').code; b.ws.terminate(); await dodo(100); assert(a.dernier('salon').joueurs[1].absent); const b2 = await client(); b2.dire({ v: 1, k: 'rejoindre', code, jeton: t.jeton }); await dodo(100); assert.equal(b2.dernier('toi').id, t.id); assert(!a.dernier('salon').joueurs[1].absent);
  a.ws.terminate(); await dodo(100); assert.equal(b2.dernier('salon').chef, t.id); await dodo(900); assert.equal(b2.dernier('salon').hote, t.id); assert.equal(b2.dernier('peuple').entites.filter(e => !e.humain).length, 1);
  console.log('règles : ok'); for (const c of [...l, b2, sept]) c.ws.terminate(); await dodo(900);

  // Charge : 8 salons de 6 pendant 5 s, 20 positions par seconde et par joueur
  const g = []; for (let i = 0; i < 8; i++) { const x = await salon(6); x[0].dire({ k: 'lancer' }); g.push(x); } await dodo(100); const tous = g.flat(), cpu = () => { const f = require('fs').readFileSync(`/proc/${s.pid}/stat`, 'utf8').split(' '); return (+f[13] + +f[14]) / 100; }; tous.forEach(c => { c.n = c.octets = 0; }); const c0 = cpu(), d = []; let tours = 0;
  const m = setInterval(() => { tours++; for (const x of g) x.forEach((c, i) => c.dire({ k: 'e', l: [['j' + (i + 1), tours, 1.23, 4.56, 7.89, 1.2, 1, 3, 100, 0, 0]] })); }, 50); const p = setInterval(() => { const t0 = performance.now(), c = tous[0], h = r => { if (JSON.parse(r).k === 'pong') { d.push(performance.now() - t0); c.ws.off('message', h); } }; c.ws.on('message', h); c.dire({ k: 'ping', c: 1 }); }, 200);
  await dodo(5000); clearInterval(m); clearInterval(p); const u = (cpu() - c0) / 5; console.log(`charge : 48 joueurs, ${(u * 100).toFixed(0)} % d'un cœur, ${(tous[0].n / 5).toFixed(0)} messages/s et ${(tous[0].octets / 5 / 1024).toFixed(1)} Ko/s par joueur, ping max ${Math.max(...d).toFixed(1)} ms`);
  tous.forEach(c => c.ws.terminate()); s.kill(); process.exit(0);
})().catch(e => { console.error(e); s.kill(); process.exit(1); });
