// Fenêtre du jeu. Tous les fichiers sont dans le programme ; Internet ne sert qu'à jouer en ligne.
const { app, BrowserWindow, Menu, protocol, session, shell } = require('electron'), path = require('path'), fs = require('fs');
const PAGE = path.join(__dirname, 'page'), TYPES = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.json': 'application/json', '.woff2': 'font/woff2' };
const essai = process.argv.find(a => a.startsWith('--essai='))?.slice(8); // contrôle automatique, voir essai()

protocol.registerSchemesAsPrivileged([{ scheme: 'app', privileges: { standard: true, secure: true, supportFetchAPI: true, stream: true } }]);
if (essai) { app.commandLine.appendSwitch('enable-unsafe-swiftshader'); app.commandLine.appendSwitch('ignore-gpu-blocklist'); for (const s of ['disable-renderer-backgrounding', 'disable-background-timer-throttling', 'disable-backgrounding-occluded-windows']) app.commandLine.appendSwitch(s); }
else if (!app.requestSingleInstanceLock()) app.quit();
app.commandLine.appendSwitch('force_high_performance_gpu'); // PC portables : la vraie carte graphique
app.commandLine.appendSwitch('autoplay-policy', 'no-user-gesture-required');

async function servir(q) {
  const f = path.normalize(path.join(PAGE, decodeURIComponent(new URL(q.url).pathname).replace(/^\/$/, '/index.html')));
  if (!f.startsWith(PAGE + path.sep)) return new Response('', { status: 403 });
  try { return new Response(await fs.promises.readFile(f), { headers: { 'Content-Type': TYPES[path.extname(f)] || 'application/octet-stream' } }); } catch { return new Response('', { status: 404 }); }
}
function fenetre(partition, options = {}) {
  const s = partition ? session.fromPartition(partition) : session.defaultSession; if (!s.protocol.isProtocolHandled('app')) s.protocol.handle('app', servir);
  s.setPermissionRequestHandler((_, p, ok) => ok(['pointerLock', 'fullscreen', 'clipboard-sanitized-write'].includes(p)));
  const w = new BrowserWindow({ width: 1280, height: 720, minWidth: 640, minHeight: 480, fullscreen: !essai, backgroundColor: '#1b1530', title: 'BoomerangFPS', autoHideMenuBar: true, ...options, webPreferences: { session: s, contextIsolation: true, sandbox: true, nodeIntegration: false, backgroundThrottling: !essai } });
  w.webContents.on('will-navigate', e => e.preventDefault()); w.webContents.setWindowOpenHandler(({ url }) => { if (url.startsWith('https://')) shell.openExternal(url); return { action: 'deny' }; });
  w.webContents.on('before-input-event', (e, i) => { if (i.type === 'keyDown' && (i.key === 'F11' || (i.alt && i.key === 'Enter'))) { w.setFullScreen(!w.isFullScreen()); e.preventDefault(); } });
  w.loadURL('app://jeu/'); return w;
}
app.whenReady().then(() => { Menu.setApplicationMenu(process.platform === 'darwin' ? Menu.buildFromTemplate([{ role: 'appMenu' }, { role: 'editMenu' }, { label: 'Présentation', submenu: [{ role: 'togglefullscreen', label: 'Plein écran' }] }]) : null); /* sur Mac, Cmd+Q et Cmd+V passent par le menu */ if (essai) return verifier(essai); const w = fenetre(); app.on('second-instance', () => { if (w.isMinimized()) w.restore(); w.focus(); }); });
app.on('window-all-closed', () => app.quit());

// BoomerangFPS.exe --essai=<dossier> : deux joueurs créent un salon sur le vrai serveur, jouent, et le résultat est écrit dans le dossier.
async function verifier(dossier) {
  fs.mkdirSync(dossier, { recursive: true }); const R = { version: app.getVersion(), etapes: [], erreurs: [] }, dodo = ms => new Promise(r => setTimeout(r, ms));
  const finir = code => { fs.writeFileSync(path.join(dossier, 'resultat.json'), JSON.stringify(R, null, 2)); app.exit(code); }; const limite = setTimeout(() => { R.erreurs.push('trop long'); finir(1); }, 240000);
  try {
    const [A, B] = ['a', 'b'].map((n, i) => { const w = fenetre(n, { width: 640, height: 400, x: i * 640, y: 0 }); w.webContents.on('console-message', e => { if (e.level === 'error') R.erreurs.push(n + ' : ' + e.message); }); return w; });
    const js = (w, c) => w.webContents.executeJavaScript(c, true), attendre = async (w, c, s, quoi) => { const t = Date.now(); while (!await js(w, c).catch(() => false)) { if (Date.now() - t > s * 1000) throw Error('attente : ' + quoi); await dodo(200); } R.etapes.push(`${quoi} (${((Date.now() - t) / 1000).toFixed(1)} s)`); };
    const photo = async (w, n) => fs.writeFileSync(path.join(dossier, n + '.png'), (await w.webContents.capturePage()).toPNG());
    for (const w of [A, B]) await attendre(w, 'window.__dbg?.e.pret', 90, 'arène chargée');
    await js(A, `document.querySelector('#ou button:nth-child(2)').click();document.querySelector('#pseudo').value='Maxime';document.querySelector('#creer').click();0`); await attendre(A, '__dbg.net?.id && __dbg.net.code', 100, 'salon créé'); await dodo(500); await photo(A, '1-salon');
    const code = await js(A, '__dbg.net.code'); await js(B, `document.querySelector('#ou button:nth-child(2)').click();document.querySelector('#pseudo').value='Enzo';document.querySelector('#saisie').value='${code}';document.querySelector('#rejoindre button').click();0`); await attendre(B, '__dbg.net?.id', 30, 'salon rejoint');
    await dodo(500); await js(A, `document.querySelector('#go').click();0`); for (const w of [A, B]) await attendre(w, '__dbg.net && !__dbg.net.charge && __dbg.e.joue', 60, 'partie lancée'); await dodo(4000);
    const lire = `(()=>{const D=__dbg,c=D.e.cibles.find(c=>c.humain);return {toi:D.net.id,scores:D.classement().map(q=>D.nomDe(q)+' '+D.fiche(q).ko),ping_ms:Math.round(D.net.rtt*1000),joueurs:D.e.cibles.length+1,autre:c.nom,visible:c.g.visible,retard_s:+c.age.toFixed(3),pos:D.P.pos.toArray().map(x=>+x.toFixed(1)),vu:c.g.position.toArray().map(x=>+x.toFixed(1)),carte:(()=>{const g=document.createElement('canvas').getContext('webgl'),e=g.getExtension('WEBGL_debug_renderer_info');return e?g.getParameter(e.UNMASKED_RENDERER_WEBGL):''})()}})()`;
    // Sans carte graphique, le jeu tourne au ralenti : on attend en temps de jeu, pas en temps réel
    const jeu = async (w, s) => { const t = await js(w, '__dbg.e.temps'); for (let i = 0; i < 150 && await js(w, '__dbg.e.temps') < t + s; i++) await dodo(100); };
    // A tire sur B : on les place face à face, et on recommence si un robot passe au milieu
    for (let k = 1; k <= 6; k++) {
      await js(B, `(()=>{const D=__dbg,P=D.P;P.mort=0;P.pos.set(0,.05,-9);P.yaw=Math.PI;P.pv=100;D.protege=-9;0})()`); await js(A, `(()=>{const D=__dbg,P=D.P;P.mort=0;P.pos.set(0,.05,-16);P.yaw=Math.PI;P.pitch=0;P.pv=100;0})()`); await dodo(1200); if (k === 1) await photo(A, '2-face-a-face');
      await js(A, '__dbg.debut();0'); await jeu(A, .7); await js(A, '__dbg.relache();0'); await jeu(A, 1.2); await dodo(700); R.pv_de_B = await js(B, '__dbg.P.mort ? 0 : Math.round(__dbg.P.pv)'); if (R.pv_de_B < 100) { R.etapes.push(`tir reçu à l'essai ${k}`); break; }
    }
    R.A = await js(A, lire); R.B = await js(B, lire); await photo(A, '3-A'); await photo(B, '3-B');
    if (!(R.pv_de_B < 100) || !R.A.visible || !R.B.visible) throw Error('le tir n’est pas arrivé'); R.ok = true;
  } catch (e) { R.erreurs.push(String(e)); }
  clearTimeout(limite); finir(R.ok ? 0 : 1);
}
