"""Six personnages v5 : une matière, 7 expressions animées, 15 animations (toutes gardent TOUS les os), prise de boomerang universelle."""
import json, os
import numpy as np
import build as B
import build2 as B2
from geo import rot, cbox
from commun import extrude, etoile
from noyau import *

BONES, BPOS = B.BONES, B.BPOS
NOMS_OS = [b[0] for b in BONES]
RH, RS = "RightUpperArm", "RightLowerArm"

# ─────────────────────────────── visages : on capture les réglages des yeux de chaque perso
_yeux = {}


def _capture(p, mat="Oeil", y=0.035, x=0.105, h=0.05, w=0.036, sourcils=None, incl=0):
    _yeux[p.nom] = dict(mat=mat, y=y, x=x, h=h, w=w, sourcils=sourcils, incl=incl)


B2.yeux = _capture
EXPR = ["Normal", "Ferme", "Concentre", "Douleur", "KO", "Etonne", "Content"]


def visage(nom, e, brun):
    P = []
    ajout = lambda c, h, R, m: P.append((cbox(B2.H(c) - BPOS["Head"], h, min(h) * .6, R), m))
    m, x, y, h, w = e["mat"], e["x"], e["y"], e["h"], e["w"]
    for s in (1, -1):
        cx = s * x
        barre = lambda dx, dy, L, a, ep=.0095: ajout((cx + s * dx, y + dy, .006), (L, ep, .012), rot(0, 0, s * a), m)
        if nom in ("Normal", "Etonne", "Concentre"):
            k = {"Normal": (1, 1), "Etonne": (1.22, 1.22), "Concentre": (1, .74)}[nom]
            dy = -.008 if nom == "Concentre" else 0
            ajout((cx, y + dy, .004), (w * k[0], h * k[1], .012), rot(0, 0, s * e["incl"]), m)
            g = 1.5 if nom == "Etonne" else 1
            ajout((cx - s * .011, y + dy + .018 * k[1], .016), (.010 * g, .011 * g, .004), rot(0), "Blanc")
            if nom == "Etonne":
                ajout((cx + s * .012, y - .022, .016), (.006, .006, .004), rot(0), "Blanc")
                ajout((cx, y + h * 1.22 + .034, .004), (.034, .008, .008), rot(0, 0, -s * 8), brun)
            elif nom == "Concentre":
                ajout((cx - s * .004, y + h * .74 + .006, .012), (.046, .0115, .010), rot(0, 0, s * 17), brun)
            elif e["sourcils"]:
                ajout((cx + s * .006, y + h + .028, .006), (.034, .008, .008), rot(0, 0, s * e["sourcils"]), brun)
        elif nom == "Ferme":
            barre(0, -.006, .036, 0)
            barre(.034, -.001, .010, 32)
        elif nom == "Content":
            barre(-.018, .004, .026, 42); barre(.018, .004, .026, -42)
        elif nom == "Douleur":
            barre(.004, .015, .034, 30); barre(.004, -.015, .034, -30)
            ajout((cx - s * .006, y + h + .02, .008), (.034, .009, .008), rot(0, 0, -s * 18), brun)
        elif nom == "KO":
            barre(0, 0, .042, 45); barre(0, 0, .042, -45)
    return P


# ─────────────────────────────── poses en quaternions
def vers_quat(p):
    """Pose Euler (build.py) -> dict os -> quaternion ; garde 'hips' et 'boom'."""
    return {k: (v if k in ("hips", "boom") else np.array(B.qe(*v))) for k, v in p.items()}


def P_(bras=None, hips=(0, 0, 0), boom=1, **kw):
    """Pose : angles relatifs au repos + bras={'R': (dir_bras, dir_avant_bras), 'L': ...} dans le repère du torse."""
    q = vers_quat(B.pose(**kw))
    for c, (u, a) in (bras or {}).items():
        S, ax = ("Right", (-1, 0, 0)) if c == "R" else ("Left", (1, 0, 0))
        qu = q_vers(ax, u)
        qa = q_mul(q_inv(qu), q_vers(u, a))
        qa = q_mul(qa, qu)
        q[S + "UpperArm"], q[S + "LowerArm"] = qu, qa
    q["hips"], q["boom"] = list(hips), boom
    return q


def cles(ks):
    def f(u):
        for (t0, a), (t1, b) in zip(ks, ks[1:]):
            if t0 <= u <= t1:
                k = doux((u - t0) / (t1 - t0))
                o = {}
                for n in set(a) | set(b):
                    if n == "boom":
                        o[n] = a.get(n, 1) if k < .5 else b.get(n, 1)
                    elif n == "hips":
                        o[n] = [x + (y - x) * k for x, y in zip(a.get(n, [0] * 3), b.get(n, [0] * 3))]
                    else:
                        i = np.array([0, 0, 0, 1.0])
                        o[n] = q_slerp(a.get(n, i), b.get(n, i), k)
                return o
        return ks[-1][1]
    return f


REPOS = P_()
S2, C2 = B.S2, B.C2


def melee():
    a = P_({"R": ((-.75, .25, -.6), (-.55, .75, -.1)), "L": ((.55, -.6, .55), (-.1, .1, 1))}, (0, -.03, -.02), Chest=(0, -30, 0), Spine=(2, -14, 0), Head=(0, 34, 0), LeftUpperLeg=(-18, 0, 0), RightUpperLeg=(14, 0, 0), LeftLowerLeg=(14, 0, 0))
    b = P_({"R": ((-.35, .05, .95), (.35, -.05, .95)), "L": ((.8, -.55, -.2), (.5, -.4, .5))}, (0, -.05, .06), Chest=(10, 24, 0), Spine=(8, 14, 0), Head=(-10, -22, 0), LeftUpperLeg=(-30, 0, 0), RightUpperLeg=(20, 0, 0), LeftLowerLeg=(26, 0, 0), Tail1=(0, 30, 0))
    c = P_({"R": ((.25, -.2, .95), (.9, -.15, .35)), "L": ((.8, -.6, -.3), (.6, -.6, .3))}, (0, -.05, .06), Chest=(10, 38, 0), Spine=(8, 18, 0), Head=(-10, -36, 0), LeftUpperLeg=(-30, 0, 0), RightUpperLeg=(20, 0, 0), LeftLowerLeg=(26, 0, 0), Tail1=(0, 36, 0))
    return cles([(0, REPOS), (.24, a), (.45, b), (.6, c), (1, REPOS)])


def parade():
    g = P_({"R": ((-.45, .05, .9), (.55, .62, .55)), "L": ((.45, -.05, .9), (-.5, .55, .62))}, (0, -.09, -.02), Spine=(8, 0, 0), Chest=(4, 0, 0), Head=(-4, 0, 0), LeftUpperLeg=(-34, 0, 8), RightUpperLeg=(-10, 0, -10), LeftLowerLeg=(46, 0, 0), RightLowerLeg=(38, 0, 0), LeftFoot=(-12, 0, 0), RightFoot=(-24, 0, 0), EarL=(-14, 0, 0), EarR=(-14, 0, 0))
    h = {**g, "hips": [0, -.1, -.06]}
    return cles([(0, REPOS), (.16, g), (.34, h), (.62, g), (1, REPOS)])


def esquive():
    a = P_({"R": ((-.5, -.35, -.8), (-.3, -.3, -.9)), "L": ((.5, -.35, -.8), (.3, -.3, -.9))}, (0, -.2, .04), Hips=(26, 0, 0), Spine=(20, 0, 0), Chest=(10, 0, 0), Head=(-46, 0, 0), LeftUpperLeg=(-78, 0, 0), RightUpperLeg=(22, 0, 0), LeftLowerLeg=(70, 0, 0), RightLowerLeg=(34, 0, 0), Tail1=(-34, 0, 0), Tail2=(-16, 0, 0), EarL=(-44, 0, 0), EarR=(-44, 0, 0))
    b = {**a, "hips": [0, -.17, .06], "RightUpperLeg": q_eul(-30), "LeftUpperLeg": q_eul(-30)}
    return cles([(0, REPOS), (.22, a), (.6, b), (1, REPOS)])


def rattrape():
    a = P_({"R": ((-.35, .55, .8), (-.05, .7, .72))}, (0, .02, 0), boom=0, Chest=(-4, -10, 0), Head=(-12, 8, 0))
    b = P_({"R": ((-.6, .1, .35), (-.2, .75, -.1))}, (0, -.03, -.05), Chest=(-8, -18, 0), Spine=(-4, -6, 0), Head=(-2, 18, 0), LeftUpperLeg=(-14, 0, 0), RightUpperLeg=(10, 0, 0), EarL=(16, 0, 0), EarR=(16, 0, 0))
    r = {**REPOS, "boom": 0}
    return cles([(0, r), (.25, a), (.42, b), (1, REPOS)])


def chute(u):
    s, c = S2(u), C2(u)
    p = P_({"R": ((-.75, .62, .2 * s), (-.55, .85, .3 * c)), "L": ((.75, .62, -.2 * s), (.55, .85, -.3 * c))}, (0, .012 * s, 0), Spine=(6, 0, 3 * s), Head=(16, 0, -4 * s),
           LeftUpperLeg=(-34 + 18 * s, 0, 6), RightUpperLeg=(-34 - 18 * s, 0, -6), LeftLowerLeg=(46 - 14 * s, 0, 0), RightLowerLeg=(46 + 14 * s, 0, 0), Tail1=(52, 8 * s, 0), Tail2=(20, 0, 0), EarL=(-6, 0, 12 + 5 * c), EarR=(-6, 0, -12 - 5 * c))
    return p


def etourdi(u):
    s, c = S2(u), C2(u)
    return P_({"R": ((-.3, -.92, .12 + .1 * s), (-.12, -.95, .3)), "L": ((.3, -.92, .12 - .1 * s), (.12, -.95, .3))}, (.03 * s, -.05, .015 * c), Hips=(0, 0, 4 * s), Spine=(12 + 3 * c, 0, 6 * s), Head=(10 + 9 * c, 0, 13 * s),
              LeftUpperLeg=(-16, 0, 4 - 3 * s), RightUpperLeg=(-16, 0, -4 - 3 * s), LeftLowerLeg=(30, 0, 0), RightLowerLeg=(30, 0, 0), LeftFoot=(-14, 0, 0), RightFoot=(-14, 0, 0), EarL=(18, 0, -16), EarR=(18, 0, 16), Tail1=(-20, 10 * s, 0))


def victoire(u):       # poing levé, petits sauts
    j = abs(S2(u)); s = S2(u)
    return P_({"R": ((-.72, .62 + .2 * j, .15), (-.35, 1, .1)), "L": ((.7, -.45, .3), (-.25, -.35 + .5 * j, .85))}, (0, -.03 + .16 * j, 0), Chest=(-6, 0, 0), Head=(-12, 0, 6 * s), LeftUpperLeg=(-30 * j, 0, 6), RightUpperLeg=(-12 * j, 0, -6), LeftLowerLeg=(56 * j, 0, 0), RightLowerLeg=(40 * j, 0, 0), Tail1=(14, 22 * S2(u * 2), 0), EarL=(-12 * j, 0, 0), EarR=(-12 * j, 0, 0))


# Une danse par personnage (boucles de 2 temps)
def d_mochi(u):        # petits bonds, oreilles qui battent
    j = abs(S2(u * 2)); s = S2(u)
    return P_({"R": ((-.55, -.1 + .5 * j, .6), (-.25, .8, .5)), "L": ((.55, -.1 + .5 * j, .6), (.25, .8, .5))}, (.05 * s, -.05 + .17 * j, 0), Hips=(0, 16 * s, 0), Head=(-4, -10 * s, 8 * s), LeftUpperLeg=(-24 * (1 - j), 0, 0), RightUpperLeg=(-24 * (1 - j), 0, 0), LeftLowerLeg=(44 * (1 - j), 0, 0), RightLowerLeg=(44 * (1 - j), 0, 0),
              EarL=(30 * j - 10, 0, -8 - 16 * j), EarR=(30 * j - 10, 0, 8 + 16 * j))


def d_capitaine(u):    # matelot : bras croisés, coups de talon
    s = S2(u * 2); g, d = max(0, s), max(0, -s)
    return P_({"R": ((-.55, -.35, .75), (.85, .05, .5)), "L": ((.55, -.25, .78), (-.85, .2, .45))}, (0, -.1 + .05 * abs(C2(u * 2)), 0), Hips=(0, 10 * S2(u), 0), Head=(-6, -8 * S2(u), 5 * s), LeftUpperLeg=(-62 * g - 14, 0, 6), RightUpperLeg=(-62 * d - 14, 0, -6), LeftLowerLeg=(20 + 14 * d, 0, 0), RightLowerLeg=(20 + 14 * g, 0, 0), LeftFoot=(-22 * g, 0, 0), RightFoot=(-22 * d, 0, 0), Tail1=(0, 26 * s, 0))


def d_pixel(u):        # disco : bras qui pointe haut puis bas
    s = S2(u); k = .5 + .5 * np.tanh(4 * s) / np.tanh(4)
    h, b = np.array([-.55, .85, .15]), np.array([.55, -.65, .6])
    v = h * k + b * (1 - k) + np.array([0, 0, .55 * (1 - abs(2 * k - 1))])
    return P_({"R": (v, v + [0, .05, 0]), "L": ((.62, -.62, -.15), (.1, -.5, .6))}, (.06 * s, -.03 - .03 * abs(S2(u * 2)), 0), Hips=(0, 0, -7 * s), Spine=(0, 14 * (1 - 2 * k), 5 * s), Head=(-10 * k, 12 * (1 - 2 * k), 0), LeftUpperLeg=(-10, 0, 9), RightUpperLeg=(-10 - 14 * abs(s), 0, -11), RightLowerLeg=(30 * abs(s), 0, 0), Tail1=(10, 24 * s, 0), Tail2=(0, 18 * s, 0))


def d_nougat(u):       # vague des bras
    w = lambda k: S2(u - k)
    return P_({"R": ((-.9, .45 * w(.0), .15), (-.85, .7 * w(.14), .2)), "L": ((.9, .45 * w(.42), .15), (.85, .7 * w(.56), .2))}, (.05 * w(.2), -.04 + .02 * C2(u * 2), 0), Spine=(0, 0, 8 * w(.2)), Chest=(0, 0, 6 * w(.25)), Head=(0, 0, -12 * w(.25)), LeftUpperLeg=(-12, 0, 8), RightUpperLeg=(-12, 0, -8), LeftLowerLeg=(22, 0, 0), RightLowerLeg=(22, 0, 0), Tail1=(14, 26 * w(.1), 0), Tail2=(0, 22 * w(.25), 0), Tail3=(0, 18 * w(.4), 0))


def d_biscotte(u):     # robot : poses par à-coups
    t = u * 4; i = int(t) % 4; k = min(1, (t % 1) * 5); k = doux(k)
    po = [((-.95, .1, .1), (-.2, 1, .2), (.95, .1, .1), (.2, -1, .2), 16), ((-.3, -.3, .9), (-.1, .9, .4), (.95, .1, .1), (.2, 1, .2), -16), ((-.95, .1, .1), (-.2, -1, .2), (.95, .1, .1), (.2, 1, .2), 16), ((-.95, .1, .1), (-.2, 1, .2), (.3, -.3, .9), (.1, .9, .4), -16)]
    A, Z = po[i - 1], po[i]
    m = lambda j: np.array(A[j]) * (1 - k) + np.array(Z[j]) * k + np.array([0, 0, 1e-3])
    a = A[4] * (1 - k) + Z[4] * k
    return P_({"R": (m(0), m(1)), "L": (m(2), m(3))}, (0, -.03 * (1 - abs(2 * k - 1)), 0), Hips=(0, a, 0), Head=(0, -1.6 * a, .5 * a), LeftUpperLeg=(-10, 0, 7), RightUpperLeg=(-10, 0, -7), LeftLowerLeg=(18, 0, 0), RightLowerLeg=(18, 0, 0), EarL=(0, 0, -.7 * a), EarR=(0, 0, -.7 * a))


def d_nova(u):         # nage : brasse ondulante
    s, c = S2(u), C2(u)
    o = .5 - .5 * c
    r = np.array([-.25 - .75 * o, .55 - .65 * o, .85 - .75 * o])
    l = r * [-1, 1, 1]
    return P_({"R": (r, r + [.05, .25 * (1 - o), .1]), "L": (l, l + [-.05, .25 * (1 - o), .1])}, (0, .03 * s, 0), Hips=(6 * s, 0, 0), Spine=(8 * S2(u - .12), 0, 0), Chest=(6 * S2(u - .2), 0, 0), Head=(-14 - 8 * s, 0, 0), LeftUpperLeg=(-14 + 16 * s, 0, 5), RightUpperLeg=(-14 - 16 * s, 0, -5), LeftLowerLeg=(24 - 10 * s, 0, 0), RightLowerLeg=(24 + 10 * s, 0, 0), Tail1=(16 * s, 14 * S2(u * 2), 0), Tail2=(18 * S2(u - .15), 0, 0), Tail3=(20 * S2(u - .3), 0, 0), EarL=(0, 0, 14 * s), EarR=(0, 0, -14 * s))


DANSES = {"Mochi": (d_mochi, 1.2), "Capitaine Moustache": (d_capitaine, 1.6), "Pixel": (d_pixel, 1.4), "Nougat": (d_nougat, 1.8), "Biscotte": (d_biscotte, 2.0), "Nova": (d_nova, 2.2)}


def euler(f):
    return lambda u: vers_quat(f(u))


def clips(nom):
    C = {n: (d, b, euler(f)) for n, d, b, f in B.CLIPS}
    dn, dd = DANSES[nom]
    cl = lambda *k: list(k)
    return [  # nom, durée, boucle, fonction, expressions [(début 0..1, nom)]
        ("Idle", *C["Idle"], cl((0, "Normal"), (.30, "Ferme"), (.35, "Normal"), (.78, "Ferme"), (.82, "Normal"))),
        ("Course", *C["Course"], cl((0, "Concentre"))),
        ("Saut", *C["Saut"], cl((0, "Concentre"), (.3, "Etonne"), (.74, "Normal"))),
        ("Chute", .6, True, chute, cl((0, "Etonne"))),
        ("Lancer", *C["Lancer"], cl((0, "Concentre"), (.62, "Normal"))),
        ("Rattrape", .4, False, rattrape(), cl((0, "Concentre"), (.42, "Content"), (.95, "Normal"))),
        ("Melee", .42, False, melee(), cl((0, "Concentre"), (.92, "Normal"))),
        ("Parade", .5, False, parade(), cl((0, "Concentre"), (.92, "Normal"))),
        ("Esquive", .45, False, esquive(), cl((0, "Concentre"), (.92, "Normal"))),
        ("Touche", *C["Touche"], cl((0, "Douleur"), (.9, "Normal"))),
        ("Etourdi", 1.4, True, etourdi, cl((0, "KO"))),
        ("Mort", *C["Mort"], cl((0, "Douleur"), (.45, "KO"))),
        ("Victoire", 1.2, True, victoire, cl((0, "Content"))),
        ("Danse", dd, True, dn, cl((0, "Content"), (.45, "Normal"), (.55, "Content"))),
    ]


# ─────────────────────────────── variantes de couleur
VARIANTES = {
    "Mochi": [("Chocolat", {"Creme": (132, 92, 72), "Blanc2": (226, 200, 170), "Saumon": (110, 186, 168), "Rose": (232, 168, 150)}), ("Minuit", {"Creme": (74, 78, 112), "Blanc2": (190, 196, 224), "Saumon": (246, 200, 92), "Rose": (170, 150, 210)})],
    "Capitaine Moustache": [("Corsaire", {"Gris": (62, 60, 72), "GrisClair": (232, 228, 220), "Marine": (196, 58, 58), "Moustache": (236, 232, 224)}), ("Caramel", {"Gris": (212, 150, 92), "GrisClair": (246, 226, 196), "Marine": (44, 116, 124), "Moustache": (112, 68, 44)})],
    "Pixel": [("Arctique", {"Fourrure": (226, 234, 242), "Creme": (252, 252, 252), "Brun": (120, 142, 170), "Foulard": (222, 92, 88)}), ("Néon", {"Fourrure": (62, 58, 96), "Creme": (160, 236, 226), "Brun": (36, 34, 58), "Foulard": (246, 92, 160)})],
    "Nougat": [("Sakura", {"Roux": (238, 160, 176), "Blanc2": (255, 246, 242), "Brun": (128, 78, 96), "Menthe": (124, 168, 108)}), ("Fumé", {"Roux": (108, 112, 128), "Blanc2": (238, 238, 240), "Brun": (48, 48, 60), "Menthe": (246, 176, 74)})],
    "Biscotte": [("Vanille", {"Caramel": (246, 232, 204), "Creme": (255, 250, 240), "Rose": (240, 166, 160), "Bandana": (214, 86, 82)}), ("Cacao", {"Caramel": (112, 76, 60), "Creme": (222, 192, 162), "Rose": (214, 134, 124), "Bandana": (240, 196, 84)})],
    "Nova": [("Corail", {"Lavande": (250, 180, 170), "Pale": (255, 238, 230), "Branchie": (226, 72, 92), "Jaune": (84, 170, 190)}), ("Abysse", {"Lavande": (52, 78, 118), "Pale": (150, 214, 226), "Branchie": (92, 232, 210), "Jaune": (250, 130, 90)})],
}


def nettoyer(n):
    return n.replace(" ", "_")


def exporter(p, chemin):
    col = {k: v for k, v in p.col.items()}
    brun = "Brun" if "Brun" in col else ("Moustache" if "Moustache" in col else "Oeil")
    col["EtoileKO"] = (255, 218, 96, .8, .5, 0)
    pal = Palette(col)
    base = nettoyer(p.nom)
    g = Glb(pal, base)
    racine = g.noeud(base)
    no = {}
    for n, par, _ in BONES:
        no[n] = g.noeud(n, parent=no[par] if par else racine, translation=BPOS[n] - (BPOS[par] if par else 0))
    g.noeud(base + "_Corps", parent=racine, skin=0, mesh=g.maillage(base + "_Corps", p.parts))
    ib = []
    for n in NOMS_OS:
        m = np.eye(4); m[:3, 3] = -BPOS[n]; ib.append(m.T.reshape(-1))
    g.g["skins"] = [{"name": "Armature", "joints": [no[n] for n in NOMS_OS], "inverseBindMatrices": g.acc(np.array(ib, np.float32), "MAT4"), "skeleton": no["Hips"]}]
    expr = {}
    for e in EXPR:
        expr[e] = g.noeud("Visage_" + e, parent=no["Head"], mesh=g.maillage("Visage_" + e, visage(e, _yeux[p.nom], brun)), scale=(1, 1, 1) if e == "Normal" else (0, 0, 0))
    et = []
    for k in range(4):
        a = np.pi / 2 * k
        et.append((extrude(etoile(5, .062, .027), -.012, .012, .15, rot(0, 90 - np.degrees(a), 0), (.36 * np.cos(a), .03 * (-1) ** k, .36 * np.sin(a))), "EtoileKO"))
    stars = g.noeud("Etoiles", parent=no["Head"], translation=(0, .47, 0), scale=(0, 0, 0), mesh=g.maillage("Etoiles", et))
    R = B.Rh.T @ np.column_stack([EX, EY, np.cross(EX, EY)])
    main = g.noeud("BoomerangEnMain", parent=no["BoomerangSocket"], rotation=B.matq(R))
    infos = []
    for nom, dur, boucle, f, ex in clips(p.nom):
        n = int(round(dur * 30)) + 1
        t = np.linspace(0, dur, n)
        F = [f((i / (n - 1)) % 1.0 if boucle else i / (n - 1)) for i in range(n)]
        if boucle:
            F[-1] = F[0]
        I = np.array([0, 0, 0, 1.0]); can = []
        for b in NOMS_OS:
            q = [np.array(fr.get(b, I), float) for fr in F]
            for i in range(1, n):
                if q[i] @ q[i - 1] < 0:
                    q[i] = -q[i]
            fixe = np.allclose(q, q[0], atol=1e-6)   # os immobile : 2 clés suffisent, mais il est TOUJOURS présent
            can.append((no[b], "rotation", [0, dur] if fixe else t, q[:1] * 2 if fixe else q, "LINEAR"))
        can.append((no["Hips"], "translation", t, [BPOS["Hips"] + np.array(fr.get("hips", [0, 0, 0])) for fr in F], "LINEAR"))
        bm = [fr.get("boom", 1) for fr in F]
        te = [0] + [i for i in range(1, n) if bm[i] != bm[i - 1]]
        can.append((main, "scale", [t[i] for i in te] + [dur + 1e-3], [(bm[i],) * 3 for i in te] + [(bm[-1],) * 3], "STEP"))
        for e in EXPR:
            can.append((expr[e], "scale", [a * dur for a, _ in ex] + [dur + 1e-3], [(float(x == e),) * 3 for _, x in ex] + [(float(ex[-1][1] == e),) * 3], "STEP"))
        ko = [(0, 0)] if nom not in ("Etourdi", "Mort") else ([(0, 1)] if nom == "Etourdi" else [(0, 0), (.72 * dur, 1)])
        can.append((stars, "scale", [a for a, _ in ko] + [dur + 1e-3], [(v,) * 3 for _, v in ko] + [(ko[-1][1],) * 3], "STEP"))
        can.append((stars, "rotation", np.linspace(0, dur, 9), [q_axe((0, 1, 0), 45 * i) for i in range(9)], "LINEAR"))
        g.animation(nom, can)
        infos.append({"nom": nom, "duree": dur, "boucle": boucle})
    g.ecrire(chemin, [racine])
    os.makedirs("v5/Palettes", exist_ok=True)
    for k, (vn, ch) in enumerate(VARIANTES[p.nom]):
        assert not set(ch) - set(col), (p.nom, set(ch) - set(col))
        open(f"v5/Palettes/{base}_{k + 1}.png", "wb").write(Palette({**col, **{a: tuple(b) for a, b in ch.items()}}).base())
    return g.tris, infos


EX = np.array([0, 0.50, 0.87]); EX /= np.linalg.norm(EX)
EY = np.array([-1.0, 0, 0])

if __name__ == "__main__":
    os.makedirs("v5/Personnages", exist_ok=True)
    M = {}
    for pn, pf, _, _ in B2.DUOS:
        p = pf()
        tr, inf = exporter(p, f"v5/Personnages/{pn}.glb")
        M[pn] = {"tris": tr, "clips": inf, "variantes": [v[0] for v in VARIANTES[p.nom]]}
        print(pn, tr, os.path.getsize(f"v5/Personnages/{pn}.glb") // 1024, "Ko")
    json.dump(M, open("v5/persos.json", "w"), ensure_ascii=False)
