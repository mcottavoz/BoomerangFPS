"""Palette commune au décor, aux boomerangs, aux livres et aux accessoires + formes utiles."""
import numpy as np
from geo import rot, xf, cone, sweep, fix_winding, cbox, torus, ellipsoid
from build import orient_path
from noyau import Palette

PIERRE, BOIS, METAL, GLACE = (0, .9, 0), (0, .85, 0), (0, .35, .7), (0, .25, 0)
COULEURS = {
    # décor
    "Herbe": (126, 190, 104), "Herbe2": (102, 166, 88), "Terre": (152, 108, 78), "Terre2": (124, 88, 64),
    "Sable": (234, 208, 150), "Sable2": (214, 184, 126), "Pierre": (170, 172, 180), "Pierre2": (138, 140, 152),
    "Pierre3": (112, 114, 128), "Bois": (184, 130, 84), "Bois2": (150, 102, 64), "Bois3": (118, 80, 52),
    "Brique": (198, 112, 92), "Joint": (226, 214, 196), "Lave": (246, 112, 46, .9, .6, 0), "Lave2": (255, 184, 64, 1, .6, 0),
    "Basalte": (72, 64, 70), "Basalte2": (96, 86, 92), "Glace": (184, 226, 242, .05, .18, 0), "Glace2": (226, 244, 252, .1, .2, 0),
    "Feuille": (98, 172, 96), "Feuille2": (74, 142, 84), "Sapin": (62, 128, 96), "Tronc": (120, 84, 58),
    "Metal": (112, 120, 134, 0, .4, .3), "Tuile": (192, 84, 72), "Blanc": (242, 238, 230), "Jaune": (244, 200, 72),
    "Eau": (92, 172, 222, .05, .12, 0), "Eau2": (150, 206, 240, .1, .15, 0), "Rose": (236, 140, 160), "Violet": (170, 130, 210),
    "Lumiere": (255, 226, 140, 1, .5, 0), "Champi": (226, 84, 76), "Fleur": (240, 120, 150), "Orange": (246, 150, 70),
    "Bleuet": (110, 140, 230), "Neige": (244, 248, 252), "SapinNeige": (150, 196, 190), "Cristal": (150, 214, 246, .55, .2, 0),
    "CristalRose": (240, 150, 200, .55, .2, 0), "Toile1": (222, 96, 84), "Toile2": (70, 140, 160), "Toile3": (240, 190, 90),
    "Paille": (236, 200, 110), "Cerisier": (246, 178, 200), "Cerisier2": (236, 150, 180), "Or": (232, 184, 76, 0, .35, .3),
    "Noir": (40, 38, 46), "Papier": (246, 236, 212), "Papier2": (226, 210, 178), "Cuir": (120, 76, 52), "Cuir2": (92, 58, 42),
    # boomerangs
    "B_Bois": (204, 162, 102), "B_Saumon": (232, 128, 98), "B_Lune": (236, 222, 150), "B_Lavande": (170, 150, 206),
    "B_Bleu": (92, 182, 222), "B_Jaune": (244, 200, 72), "B_Lilas": (206, 178, 226), "B_Or": (222, 180, 84),
    "B_Corail": (238, 116, 100), "B_Creme": (250, 236, 214), "B_Etoile": (242, 200, 76), "B_Turquoise": (130, 206, 200), "B_Violet": (150, 110, 180),
    # sorts : (couverture, couverture sombre, éclat lumineux, garniture)
    "Feu1": (206, 78, 44), "Feu2": (148, 48, 34), "FeuE": (255, 150, 48, 1, .5, 0), "FeuE2": (255, 214, 96, 1, .5, 0), "FeuG": (238, 178, 72, 0, .35, .3),
    "Exp1": (74, 70, 84), "Exp2": (48, 45, 56), "ExpE": (255, 92, 58, 1, .5, 0), "ExpG": (214, 92, 62, 0, .4, .3),
    "Gel1": (96, 164, 214), "Gel2": (62, 118, 172), "GelE": (190, 238, 255, .8, .2, 0), "GelG": (228, 240, 248, 0, .3, .2),
    "Mul1": (46, 160, 158), "Mul2": (30, 112, 116), "MulE": (120, 246, 232, .9, .4, 0), "MulG": (244, 214, 120, 0, .35, .3),
    "Tel1": (122, 82, 182), "Tel2": (84, 54, 134), "TelE": (214, 150, 255, 1, .4, 0), "TelG": (222, 200, 244, 0, .3, .3),
    "Bou1": (62, 104, 190), "Bou2": (42, 70, 138), "BouE": (128, 196, 255, .9, .4, 0), "BouG": (206, 214, 226, 0, .3, .35),
    "Inv1": (172, 46, 92), "Inv2": (112, 28, 66), "InvE": (255, 96, 158, 1, .4, 0), "InvG": (86, 80, 94, 0, .4, .3),
    "Len1": (104, 128, 62), "Len2": (70, 90, 44), "LenE": (190, 232, 96, .8, .4, 0), "LenG": (108, 96, 84, 0, .6, .4),
    # accessoires
    "Rouge": (212, 70, 66), "Bleu": (68, 112, 190), "Creme": (246, 232, 208), "Encre": (38, 40, 58), "Verre": (46, 52, 76, 0, .15, .2), "Corne": (232, 218, 190),
}
PALETTE = Palette(COULEURS)


def _trianguler(p):
    """Découpage d'un polygone simple (concave accepté) en triangles, par oreilles."""
    p = np.asarray(p, float)
    aire = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
    if aire < 0:
        p = p[::-1]
    idx, out = list(range(len(p))), []
    cr = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    garde = 0
    while len(idx) > 3 and garde < 2000:
        for k in range(len(idx)):
            garde += 1
            a, b, c = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            if cr(p[a], p[b], p[c]) <= 1e-12:
                continue
            if any(min(cr(p[a], p[b], p[q]), cr(p[b], p[c], p[q]), cr(p[c], p[a], p[q])) > 1e-10 for q in idx if q not in (a, b, c)):
                continue
            out.append((a, b, c)); idx.pop(k)
            break
        else:
            break
    assert len(idx) == 3, "polygone mal formé"
    out.append(tuple(idx))
    return p, out


def extrude(poly, z0, z1, biseau=0.0, R=None, t=(0, 0, 0)):
    """Prisme d'axe Z à partir d'un contour XY. biseau : retrait de la face avant."""
    p, tri = _trianguler(poly)
    c = p.mean(0)
    q = c + (p - c) * (1 - biseau)
    f = lambda pts, z: np.column_stack([pts, np.full(len(pts), z)])
    A, B = f(p, z0), f(q, z1)
    T = [[B[a], B[b], B[d]] for a, b, d in tri] + [[A[d], A[b], A[a]] for a, b, d in tri]
    n = len(p)
    for i in range(n):
        j = (i + 1) % n
        T += [[A[i], A[j], B[j]], [A[i], B[j], B[i]]]
    T = np.array(T)
    if R is not None:
        T = (T.reshape(-1, 3) @ R.T).reshape(-1, 3, 3)
    return T + np.asarray(t, float)


def regulier(n, r, dep=0.0, c=(0, 0), ry=None):
    a = np.radians(dep) + np.arange(n) * 2 * np.pi / n
    return np.column_stack([c[0] + r * np.cos(a), c[1] + (ry or r) * np.sin(a)])


def etoile(n, r1, r2, dep=90, c=(0, 0)):
    a = np.radians(dep) + np.arange(2 * n) * np.pi / n
    r = np.where(np.arange(2 * n) % 2 == 0, r1, r2)
    return np.column_stack([c[0] + r * np.cos(a), c[1] + r * np.sin(a)])


def anneau(R, r, seg=10, cotes=4, Rm=None, t=(0, 0, 0), s=(1, 1, 1)):
    """Tore à facettes orienté vers l'extérieur (axe Y)."""
    a = np.linspace(0, 2 * np.pi, seg + 1)[:-1]
    T = xf(torus(R, r, seg, cotes))
    c = T.mean(1); h = np.hypot(c[:, 0], c[:, 2])[:, None]
    ctr = np.column_stack([c[:, 0], np.zeros(len(c)), c[:, 2]]) / np.maximum(h, 1e-9) * R
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    bad = (n * (c - ctr)).sum(1) < 0
    T[bad] = T[bad][:, ::-1]
    return xf(T, s, Rm, t)


def cone_(base, r, h, seg=5, R=None, s=(1, 1, 1)):
    base = np.asarray(base, float); R = np.eye(3) if R is None else R
    return fix_winding(xf(cone(seg, r, h), s, R, base), base + R @ np.array([0, h * .3, 0]))


def bille(c, r, seg=7, an=5, R=None):
    r = (r, r, r) if np.isscalar(r) else r
    return fix_winding(ellipsoid(c, r, seg, an, R), np.asarray(c, float))


def tube(path, rad, seg=6, **k):
    return orient_path(sweep(path, rad, seg=seg, **k), path)


def cristal(base, r, h, R=None, seg=6):
    base = np.asarray(base, float); R = np.eye(3) if R is None else R
    ref = R @ np.array([1.0, 0, 0])
    haut = base + R @ np.array([0, h * .68, 0])
    return [tube([base, haut], [r * .8, r], seg, ref=ref), cone_(haut, r, h * .32, seg, R)]
