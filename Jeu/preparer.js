// Rassemble dans page/ tout ce qu'il faut pour jouer : rien n'est téléchargé quand le jeu tourne.
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const ici = (...p) => path.join(__dirname, ...p), page = ici('page'), src = ici('..', 'Serveur', 'public');
const SERVEUR = process.env.SERVEUR || 'wss://boomerangfps.onrender.com';
fs.rmSync(page, { recursive: true, force: true }); fs.mkdirSync(page);
for (const f of fs.readdirSync(src)) { const d = fs.readFileSync(path.join(src, f)); f.endsWith('.gz') ? fs.writeFileSync(path.join(page, f.slice(0, -3)), zlib.gunzipSync(d)) : fs.writeFileSync(path.join(page, f), d); }
fs.copyFileSync(ici('node_modules/three/build/three.min.js'), path.join(page, 'three.min.js'));
fs.copyFileSync(ici('node_modules/three/examples/js/loaders/GLTFLoader.js'), path.join(page, 'GLTFLoader.js'));
let css = ''; for (const g of [400, 500, 700]) { const f = `rubik-latin-${g}-normal.woff2`; fs.copyFileSync(ici('node_modules/@fontsource/rubik/files', f), path.join(page, f)); css += `@font-face{font-family:Rubik;font-weight:${g};src:url(${f}) format("woff2")}\n`; }
let h = fs.readFileSync(path.join(page, 'index.html'), 'utf8');
const r = (a, b) => { const n = h.replace(a, b); if (n === h) throw Error('introuvable dans index.html : ' + a); h = n; };
r(/<link href="https:\/\/fonts[^>]*>/, `<style>\n${css}</style>`);
r(/https:\/\/cdn[^"]*three\.min\.js/, 'three.min.js'); r(/https:\/\/cdn[^"]*GLTFLoader\.js/, 'GLTFLoader.js');
r('BoomerangFPS, essai jouable</title>', 'BoomerangFPS</title>');
r('<script src="jeu.js">', `<script>window.SALONS = true; window.JEU = ${JSON.stringify(SERVEUR)}</script>\n<script src="jeu.js">`);
if (/https?:\/\//.test(h)) throw Error('il reste une adresse web dans la page');
fs.writeFileSync(path.join(page, 'index.html'), h); console.log('page prête, serveur :', SERVEUR);
