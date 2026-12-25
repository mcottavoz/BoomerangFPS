"""Effets sonores et musiques, entièrement synthétisés (aucun échantillon externe : libres de droits)."""
import os, json, subprocess
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.io import wavfile

F = 44100
rng = np.random.default_rng(42)
T = lambda d: np.arange(int(d * F)) / F
midi = lambda n: 440 * 2 ** ((n - 69) / 12)


def phase(f, n):
    return 2 * np.pi * np.cumsum(np.broadcast_to(f, (n,)) / F)


def osc(f, d, forme="sin", h=8):
    n = int(d * F); p = phase(f, n)
    if forme == "sin": return np.sin(p)
    if forme == "tri": return sum((-1) ** k * np.sin((2 * k + 1) * p) / (2 * k + 1) ** 2 for k in range(5)) * .81
    if forme == "car": return sum(np.sin((2 * k + 1) * p) / (2 * k + 1) for k in range(h)) * 1.0
    if forme == "scie": return sum(np.sin(k * p) / k for k in range(1, h + 1)) * .6


def env(d, a=.003, r=None, k=5.0):
    """Attaque linéaire puis décroissance exponentielle."""
    t = T(d); e = np.minimum(t / max(a, 1e-4), 1) * np.exp(-k * np.maximum(t - a, 0) / d)
    f = min(int((r or .012) * F), len(e) // 2)
    e[-f:] *= np.linspace(1, 0, f)
    return e


def bruit(d): return rng.uniform(-1, 1, int(d * F))


def filtre(x, bas=None, haut=None, o=2):
    if bas: x = sosfilt(butter(o, bas, "high", fs=F, output="sos"), x)
    if haut: x = sosfilt(butter(o, min(haut, F * .45), "low", fs=F, output="sos"), x)
    return x


def balaye(x, f0, f1, q=.35, n=48):
    """Passe-bande dont le centre glisse de f0 à f1."""
    L = len(x); out = np.zeros(L); pas = L // n + 1; w = 2 * pas
    fen = np.hanning(w)
    for i in range(n + 1):
        a = (i - 1) * pas; s, e = max(a, 0), min(a + w, L)
        if e <= s: continue
        c = f0 * (f1 / f0) ** (i / n)
        seg = x[max(s - 400, 0):e]
        y = filtre(seg, c * (1 - q), c * (1 + q))[-(e - s):]
        out[s:e] += y * fen[s - a:e - a]
    return out


def mixe(*pistes):
    n = max(int(t * F) + len(x) for t, x in pistes); o = np.zeros(n)
    for t, x in pistes:
        i = int(t * F); o[i:i + len(x)] += x
    return o


def espace(x, d=.35, g=.18, haut=5200):
    ri = filtre(rng.normal(0, 1, int(d * F)) * np.exp(-6 * T(d) / d), 200, haut); ri /= np.sqrt((ri ** 2).sum())
    y = np.concatenate([x, np.zeros(int(d * F))]); w = fftconvolve(x, ri)[:len(y)]; y[:len(w)] += g * w; return y


def note(f, d, forme="tri", a=.004, k=5, h=8): return osc(f, d, forme, h) * env(d, a, k=k)


S = {}


def son(nom, categorie, desc, gain=.8, boucle=False):
    def deco(f):
        x = np.asarray(f(), float); x = x - x.mean()
        S[nom] = (x / np.abs(x).max() * gain, categorie, desc, boucle); return f
    return deco


def boucler(x, f=.08):
    """Fondu enchaîné fin -> début, pour une boucle sans clic."""
    n = int(f * F); w = np.sin(np.linspace(0, np.pi / 2, n))
    y = x[:-n].copy(); y[:n] = x[:n] * w + x[-n:] * np.cos(np.linspace(0, np.pi / 2, n)); return y


# ─────────────────────────────── boomerang
@son("Lancer", "Boomerang", "Fouet du bras et départ", .8)
def _():
    d = .32; return mixe((0, balaye(bruit(d), 500, 3200) * np.sin(np.pi * T(d) / d) ** 2 * 2.2), (.10, note(np.linspace(520, 210, int(.16 * F)), .16, "tri", k=6) * .35), (.09, filtre(bruit(.05), 1500) * env(.05) * .5))


@son("Vol", "Boomerang", "Sifflement en vol, boucle calée sur 2 tours", .55, True)
def _():
    d = 1.0; t = T(d + .08); r = 4   # 4 passages de pale par seconde
    m = (.5 + .5 * np.cos(2 * np.pi * r * t)) ** 3
    b = balaye(bruit(d + .08), 900, 900, .5) * (.25 + m) + balaye(bruit(d + .08), 2300, 2300, .3) * m * .7
    return boucler(b + .10 * np.sin(phase(330 + 60 * m, len(t))) * (.3 + m))


@son("Rattraper", "Boomerang", "Claquement dans la paume, note claire", .8)
def _(): return mixe((0, filtre(bruit(.06), 300, 3500) * env(.06, .001, k=7)), (0, note(np.linspace(240, 130, int(.09 * F)), .09, "sin", k=5) * .9), (.03, note(midi(76), .22, k=6) * .35), (.08, note(midi(83), .28, k=6) * .35))


@son("RattraperParfait", "Boomerang", "Rattrapage parfait : arpège brillant", .75)
def _(): return espace(mixe((0, filtre(bruit(.05), 500, 5000) * env(.05, .001, k=7) * .8), *[(.03 + .05 * i, note(midi(n), .34, "tri", k=6) * .5) for i, n in enumerate((76, 80, 83, 88))]), .4, .25)


@son("Charge", "Boomerang", "Tension qui monte pendant la charge (1 s)", .5)
def _():
    d = 1.0; f = 140 * 2 ** (1.3 * T(d) / d); t = T(d)
    return (osc(f, d, "scie", 6) * .5 + osc(f * 1.5, d, "tri") * .3) * (.15 + .85 * t / d) * (1 + .25 * np.sin(phase(8 + 14 * t, len(t)))) * np.minimum((d - t) / .02, 1) + balaye(bruit(d), 400, 3000) * (t / d) ** 2 * .5


@son("Rebond", "Boomerang", "Bois contre pierre", .75)
def _(): return mixe((0, note(620, .09, "sin", k=7)), (0, note(1130, .06, "sin", k=7) * .6), (0, filtre(bruit(.03), 1200, 6000) * env(.03, .001)), (0, note(210, .12, "tri", k=6) * .6))


@son("Impact", "Boomerang", "Un joueur est touché", .85)
def _(): return mixe((0, note(np.linspace(230, 62, int(.2 * F)), .2, "sin", .001, k=4.5) * 1.1), (0, filtre(bruit(.09), 250, 2600) * env(.09, .001, k=6) * 1.1), (.005, note(np.linspace(900, 420, int(.07 * F)), .07, "car", k=5, h=4) * .25))


@son("Elimination", "Boomerang", "Coup décisif", .9)
def _(): return espace(mixe((0, note(np.linspace(300, 45, int(.42 * F)), .42, "sin", .001, k=4) * 1.2), (0, filtre(bruit(.25), 150, 3500) * env(.25, .001, k=7)), (.06, note(midi(64), .5, "tri", k=5) * .4), (.06, note(midi(71), .5, "tri", k=5) * .4), (.16, note(midi(76), .6, "tri", k=5) * .5)), .5, .25)


@son("Melee", "Boomerang", "Coup dans le vide", .7)
def _(): return balaye(bruit(.2), 700, 2600, .45) * np.sin(np.pi * T(.2) / .2) ** 1.5


@son("Parade", "Boomerang", "Le boomerang est renvoyé", .8)
def _(): return espace(mixe(*[(0, note(f, .5, "sin", .001, k=6 + i) * g) for i, (f, g) in enumerate(((1480, .7), (2210, .5), (3170, .35), (4430, .2)))], (0, filtre(bruit(.03), 2000) * env(.03, .001))), .4, .3)


# ─────────────────────────────── sorts
@son("Feu", "Sorts", "Crépitement, boucle", .5, True)
def _():
    d = 2.08; b = filtre(bruit(d), 120, 900) * .5 * (1 + .3 * filtre(bruit(d), None, 6) * 40 / 10)
    for _ in range(46):
        i = rng.integers(0, len(b) - 2000); n = rng.integers(150, 900); b[i:i + n] += filtre(bruit(n / F + .001)[:n], 1200, 7000) * np.exp(-6 * np.arange(n) / n) * rng.uniform(.4, 1.6)
    return boucler(b)


@son("Explosion", "Sorts", "Explosion cartoon", .95)
def _():
    d = .9; return espace(mixe((0, filtre(bruit(d), 40, 1400) * env(d, .002, k=6) * 1.6), (0, filtre(bruit(.12), 800, 8000) * env(.12, .001, k=6)), (0, note(np.linspace(150, 34, int(.6 * F)), .6, "sin", .001, k=4) * 1.3), *[(.18 + .07 * i, filtre(bruit(.05), 500, 3000) * env(.05) * (.35 - .05 * i)) for i in range(5)]), .6, .3)


@son("Gel", "Sorts", "La glace saisit la cible", .75)
def _(): return espace(mixe(*[(.022 * i, note(rng.uniform(2200, 5200), rng.uniform(.12, .3), "sin", .001, k=7) * .4) for i in range(14)], (0, balaye(bruit(.4), 5200, 2200, .3) * env(.4, .02, k=4) * .8)), .5, .35)


@son("BrisGlace", "Sorts", "La glace éclate", .75)
def _(): return espace(mixe((0, filtre(bruit(.08), 1800) * env(.08, .001, k=6)), *[(rng.uniform(0, .26), note(rng.uniform(2600, 7200), rng.uniform(.05, .16), "sin", .001, k=7) * rng.uniform(.2, .5)) for _ in range(22)]), .3, .25)


@son("Division", "Sorts", "Le boomerang se divise en trois", .75)
def _(): return mixe(*[(.055 * i, mixe((0, balaye(bruit(.14), 900 * 1.25 ** i, 2600 * 1.2 ** i) * env(.14, .01, k=4) * 1.4), (0, note(midi(72 + 5 * i), .16, k=6) * .5))) for i in range(3)])


@son("Telekinesie", "Sorts", "Rappel du boomerang", .65)
def _():
    d = .55; t = T(d); f = 300 + 700 * (t / d) ** 2; return espace((np.sin(phase(f, len(t)) + 2.4 * np.sin(phase(f * 1.41, len(t)))) * .6 + osc(f * 2, d) * .2) * np.sin(np.pi * t / d) ** 1.2, .4, .35)


@son("BouclierOn", "Sorts", "Le bouclier apparaît", .7)
def _(): return espace(mixe(*[(.045 * i, note(midi(n), .6, "tri", .02, k=4) * .45) for i, n in enumerate((60, 67, 72, 76))], (0, balaye(bruit(.4), 600, 2600) * np.sin(np.pi * T(.4) / .4) * .5)), .5, .3)


@son("BouclierCasse", "Sorts", "Le bouclier absorbe un coup", .8)
def _(): return espace(mixe((0, note(np.linspace(880, 330, int(.25 * F)), .25, "car", .001, k=5, h=5) * .4), (0, filtre(bruit(.12), 900, 7000) * env(.12, .001, k=6)), *[(.03 + .02 * i, note(rng.uniform(1500, 4200), .15, "sin", .001, k=7) * .3) for i in range(9)]), .35, .25)


@son("Malus", "Sorts", "Livre maudit : descente grinçante", .7)
def _(): return espace(mixe(*[(.10 * i, note(midi(n) * np.linspace(1, .94, int(.24 * F)), .24, "car", .005, k=4, h=5) * .35) for i, n in enumerate((67, 63, 60, 54))]), .4, .25)


# ─────────────────────────────── livres et arène
@son("LivreApparait", "Livres et arène", "Un livre se matérialise", .6)
def _(): return espace(mixe(*[(.05 * i, note(midi(n), .3, "sin", .01, k=5) * .4) for i, n in enumerate((79, 84, 88, 91))], (0, balaye(bruit(.35), 1500, 5000, .25) * np.sin(np.pi * T(.35) / .35) * .4)), .5, .35)


@son("LivreRamasse", "Livres et arène", "Pages qui claquent, puis magie", .8)
def _(): return espace(mixe(*[(.035 * i, filtre(bruit(.04), 900, 6000) * env(.04, .004, k=5) * .7) for i in range(4)], *[(.12 + .055 * i, note(midi(n), .36, "tri", k=6) * .5) for i, n in enumerate((72, 76, 79, 84))]), .45, .28)


@son("Tremplin", "Livres et arène", "Ressort", .8)
def _():
    d = .42; t = T(d); f = 170 + 420 * (t / d) ** .6 + 55 * np.sin(2 * np.pi * 26 * t) * np.exp(-6 * t); return mixe((0, osc(f, d, "tri") * env(d, .002, k=3.5)), (0, filtre(bruit(.03), 300, 2000) * env(.03, .001)))


@son("Portail", "Livres et arène", "Téléportation", .7)
def _():
    d = .6; t = T(d); return espace(sum(osc(k * (220 + 500 * np.sin(np.pi * t / d) ** 2), d) / k for k in (1, 1.5, 2.02)) * np.sin(np.pi * t / d) * .4 + balaye(bruit(d), 500, 4200) * np.sin(np.pi * t / d) ** 2 * .9, .4, .3)


@son("Pics", "Livres et arène", "Les pics sortent", .75)
def _(): return mixe((0, balaye(bruit(.09), 1800, 5200, .4) * env(.09, .01, k=3) * 1.6), (.02, note(2700, .2, "sin", .001, k=7) * .3), (.02, note(3900, .16, "sin", .001, k=7) * .2), (0, note(150, .08, "sin", k=5) * .6))


@son("Ecraseur", "Livres et arène", "Le mur frappe", .9)
def _(): return espace(mixe((0, note(np.linspace(120, 38, int(.35 * F)), .35, "sin", .001, k=4) * 1.3), (0, filtre(bruit(.3), 60, 900) * env(.3, .001, k=6) * 1.4), (.0, filtre(bruit(.05), 900, 4000) * env(.05, .001) * .6)), .4, .25)


# ─────────────────────────────── joueur
@son("Saut", "Joueur", "Saut", .55)
def _(): return osc(np.linspace(260, 560, int(.16 * F)), .16, "tri") * env(.16, .004, k=3.5) + balaye(bruit(.16), 500, 1500) * .3


@son("Atterrissage", "Joueur", "Atterrissage", .6)
def _(): return mixe((0, note(np.linspace(150, 70, int(.1 * F)), .1, "sin", .001, k=5)), (0, filtre(bruit(.09), 150, 1300) * env(.09, .001, k=6) * .9))


for i_ in range(3):
    son(f"Pas{i_ + 1}", "Joueur", "Bruit de pas", .4)(lambda i=i_: mixe((0, filtre(bruit(.07), 180, 1500 + 350 * i) * env(.07, .002, k=7)), (0, note(120 + 14 * i, .05, "sin", k=5) * .5)))


@son("Esquive", "Joueur", "Dash", .65)
def _(): return balaye(bruit(.28), 2600, 600, .5) * env(.28, .02, k=3)


@son("Degats", "Joueur", "Tu es touché", .75)
def _(): return mixe((0, note(np.linspace(420, 180, int(.18 * F)), .18, "car", .001, k=4, h=4) * .45), (0, filtre(bruit(.1), 200, 1800) * env(.1, .001, k=6)), (0, note(90, .16, "sin", k=4) * .8))


@son("Mort", "Joueur", "Élimination du joueur local", .8)
def _(): return espace(mixe(*[(.13 * i, note(midi(n) * np.linspace(1, .97, int(.3 * F)), .3, "tri", k=4) * .5) for i, n in enumerate((67, 64, 60, 55))], (0, filtre(bruit(.2), 150, 1500) * env(.2, .001, k=6))), .4, .25)


@son("Reapparition", "Joueur", "Retour en jeu", .65)
def _(): return espace(mixe(*[(.06 * i, note(midi(n), .32, "tri", .008, k=5) * .45) for i, n in enumerate((60, 64, 67, 72))]), .4, .3)


# ─────────────────────────────── interface et partie
@son("UISurvol", "Interface", "Survol d'un bouton", .3)
def _(): return note(midi(84), .05, "sin", .002, k=6)


@son("UIClic", "Interface", "Clic", .5)
def _(): return mixe((0, note(midi(76), .07, k=6)), (.03, note(midi(83), .09, k=6) * .8))


@son("Decompte", "Interface", "3… 2… 1…", .6)
def _(): return note(midi(69), .16, "tri", k=4)


@son("DebutManche", "Interface", "C'est parti !", .8)
def _(): return espace(mixe(*[(0, note(midi(n), .55, "scie", .005, k=4) * .3) for n in (69, 73, 76, 81)], (0, note(midi(45), .5, "tri", k=4) * .5)), .4, .25)


@son("Victoire", "Interface", "Fanfare de victoire", .8)
def _():
    m = [(0, 72, .15), (.15, 72, .15), (.3, 72, .15), (.45, 76, .32), (.75, 74, .16), (.9, 76, .16), (1.05, 79, .9)]
    return espace(mixe(*[(t, sum(note(midi(n + k), d + .12, "scie", .006, k=3) * g for k, g in ((0, .4), (-5, .2), (-12, .22)))) for t, n, d in m], (1.05, note(midi(48), .9, "tri", k=3) * .5)), .6, .28)


@son("Defaite", "Interface", "Fin de partie perdue", .7)
def _(): return espace(mixe(*[(.28 * i, sum(note(midi(n + k), .5, "tri", .01, k=3.5) * .35 for k in (0, -4))) for i, n in enumerate((67, 65, 63, 59))]), .5, .28)


# ═══════════════════════════════ MUSIQUES (boucles exactes : la réverbération de la fin est reportée au début)
def batterie(p, bpm, mesures, grosse, caisse, char, g=1.0):
    n = 60 / bpm / 4; P = []
    k = note(np.linspace(140, 44, int(.2 * F)), .2, "sin", .001, k=5) * .95
    c = mixe((0, filtre(bruit(.15), 900, 7000) * env(.15, .001, k=7) * .55), (0, note(190, .09, "tri", k=6) * .35))
    for m in range(mesures):
        for i in range(16):
            t = (m * 16 + i) * n
            if grosse[i] == "x": P.append((t, k * g))
            if caisse[i] == "x": P.append((t, c * g))
            if char[i] != ".":
                P.append((t, filtre(bruit(.04), 7000) * env(.04, .001, k=6) * (.20 if char[i] == "x" else .10) * g))
    return P


def musique(nom, desc, bpm, accords, motif, basse, lead=None, drums=None, forme="tri", gain=.62, nappe=.05, k=5):
    n = 60 / bpm / 4; M = len(accords); P = []
    for m, ac in enumerate(accords):
        t0 = m * 16 * n
        for i, x in enumerate(motif):
            if x != ".":
                q = int(x); f = midi(ac[q % len(ac)] + 12 * (q // len(ac)))
                P.append((t0 + i * n, note(f, .34, forme, .003, k=k) * .20))
        for i, x in enumerate(basse):
            if x != ".":
                P.append((t0 + i * n, filtre(note(midi(ac[0] - 24 + int(x)), n * 3.2, "scie", .004, k=3), None, 700) * .5))
        if nappe:
            d = 16 * n; e = np.minimum(1, np.minimum(T(d) / .3, (d - T(d)) / .3))
            P.append((t0, filtre(sum(osc(midi(q) * (1 + .002 * s), d, "scie", 5) for q in ac[:3] for s in (-1, 1)), None, 1400) * e * nappe))
    if lead:
        for pas, note_, dur in lead:
            f = midi(note_); d = dur * n
            v = f * (1 + .004 * np.sin(2 * np.pi * 5.5 * T(d + .1)) * np.minimum(T(d + .1) / .25, 1))
            P.append((pas * n, osc(v, d + .1, "car", 5) * env(d + .1, .008, k=2.2) * .13))
    if drums: P += batterie(None, bpm, M, *drums)
    L = int(round(M * 16 * n * F)); x = espace(mixe(*P), .7, .16)
    y = x[:L].copy(); q = x[L:2 * L]; y[:len(q)] += q
    S[nom] = (np.tanh(y / np.abs(y).max() * 1.35) / np.tanh(1.35) * gain, "Musiques", desc, True)


A = lambda s: [int(v) for v in s.split()]
# menu : malicieux, en fa majeur
_ac = [A("65 69 72 76"), A("62 65 69 72"), A("58 62 65 69"), A("60 64 67 70")] * 2
musique("MusiqueMenu", "Menu et lobby : légère et malicieuse", 104, _ac, "0.2.1.3.2.4.1.2.", "0..0..7.0...7.5.",
        [(0, 77, 3), (4, 76, 2), (6, 72, 4), (12, 74, 3), (16, 77, 3), (20, 74, 6), (28, 72, 3), (32, 70, 3), (36, 74, 3), (40, 77, 6), (48, 79, 3), (52, 76, 3), (56, 72, 6),
         (64, 77, 2), (66, 79, 2), (68, 81, 4), (74, 77, 4), (80, 79, 3), (84, 77, 3), (88, 74, 6), (96, 74, 2), (98, 77, 2), (100, 82, 4), (106, 81, 4), (112, 79, 4), (118, 76, 4), (124, 72, 4)],
        ("x.....x.x.......", "....x.......x..x", "x.o.x.o.x.o.x.oo", .55), nappe=.035)
# combat : nerveux, en la mineur
_ac = [A("57 60 64 69"), A("57 60 64 69"), A("53 57 60 65"), A("55 59 62 67"), A("57 60 64 69"), A("60 64 67 72"), A("53 57 60 65"), A("52 56 59 64")]
_ld = [(0, 76, 3), (3, 74, 3), (6, 72, 2), (8, 69, 6), (16, 76, 3), (19, 77, 3), (22, 79, 2), (24, 76, 6), (32, 77, 3), (35, 76, 3), (38, 72, 2), (40, 69, 6), (48, 74, 3), (51, 71, 3), (54, 74, 2), (56, 79, 6),
       (64, 81, 4), (70, 79, 2), (72, 76, 6), (80, 79, 4), (86, 76, 2), (88, 72, 6), (96, 77, 3), (99, 76, 3), (102, 74, 2), (104, 72, 6), (112, 71, 4), (118, 74, 2), (120, 76, 7)]
_dr = ("x...x..xx...x.x.", "....x.......x...", "x.xxx.xxx.xxx.xx", .8)
musique("MusiqueCombat", "En partie : nerveuse", 138, _ac, "01232123012321.3", "0.0.00.00.0.007.", _ld, _dr, forme="tri", nappe=.03, k=6)
# tension : même thème, plus vite, un ton plus haut
musique("MusiqueTension", "Dernière élimination : même thème, plus vite et plus haut", 158, [[q + 2 for q in a] for a in _ac], "0123212301232123", "0000007000000077", [(p, q + 2, d) for p, q, d in _ld], ("x.x.x.xxx.x.x.xx", "....x..x....x.xx", "xxxxxxxxxxxxxxxx", .85), nappe=.035, k=6)


if __name__ == "__main__":
    for d in ("v5/Sons", "v5/mp3"): os.makedirs(d, exist_ok=True)
    M = []
    for n, (x, c, desc, b) in S.items():
        w = f"/tmp/{n}.wav"; wavfile.write(w, F, (np.clip(x, -1, 1) * 32767).astype(np.int16))
        if c == "Musiques":
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", w, "-c:a", "libvorbis", "-q:a", "5", f"v5/Sons/{n}.ogg"], check=True)
        else:
            os.replace(w, f"v5/Sons/{n}.wav"); w = f"v5/Sons/{n}.wav"
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", w, "-b:a", "96k", f"v5/mp3/{n}.mp3"], check=True)
        M.append({"nom": n, "cat": c, "desc": desc, "boucle": b, "duree": round(len(x) / F, 2)})
        assert np.isfinite(x).all() and np.abs(x).max() > .1, n
    json.dump(M, open("v5/sons.json", "w"), ensure_ascii=False)
    print(len(M), "sons ;", [(m["nom"], m["duree"]) for m in M if m["cat"] == "Musiques"])
