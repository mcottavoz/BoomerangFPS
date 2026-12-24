"""Kit de décor modulaire BoomerangFPS : sols, murs, structures et accessoires (GLB statiques).

Conventions (1 unité = 1 m, Y en haut) :
- Grille de 2 m. Sols : 2 x 2 m, dessus en y = 0, épaisseur 0,25 m vers le bas.
- Murs : 2 m de large, 3 m de haut, 0,4 m d'épaisseur, origine au pied, centrés.
- Accessoires : origine au sol, au centre.
"""
import json, os
import numpy as np
from scipy.spatial import ConvexHull
from geo import rot, xf, cone, sweep, fix_winding, cbox, chamfer_profile
from glb import GLB
from build import orient_path, flat_prim

PAL = {
    "Herbe": (126, 190, 104), "Herbe2": (102, 166, 88), "Terre": (152, 108, 78), "Terre2": (124, 88, 64),
    "Sable": (234, 208, 150), "Sable2": (214, 184, 126), "Pierre": (170, 172, 180), "Pierre2": (138, 140, 152),
    "Pierre3": (112, 114, 128), "Bois": (184, 130, 84), "Bois2": (150, 102, 64), "Bois3": (118, 80, 52),
    "Brique": (198, 112, 92), "Joint": (226, 214, 196), "Lave": (246, 112, 46), "Lave2": (255, 184, 64),
    "Basalte": (72, 64, 70), "Basalte2": (96, 86, 92), "Glace": (184, 226, 242), "Glace2": (226, 244, 252),
    "Feuille": (98, 172, 96), "Feuille2": (74, 142, 84), "Sapin": (62, 128, 96), "Tronc": (120, 84, 58),
    "Metal": (112, 120, 134), "Tuile": (192, 84, 72), "Blanc": (242, 238, 230), "Jaune": (244, 200, 72),
    "Eau": (92, 172, 222), "Eau2": (150, 206, 240), "Rose": (236, 140, 160), "Violet": (170, 130, 210),
    "Lumiere": (255, 226, 140), "Champi": (226, 84, 76), "Fleur": (240, 120, 150), "Orange": (246, 150, 70), "Bleuet": (110, 140, 230),
}
CP = chamfer_profile(0.6)
rng = np.random.default_rng(7)


def hull(points, R=None, t=(0, 0, 0)):
    pts = np.asarray(points, float)
    h = ConvexHull(pts)
    tris = fix_winding(pts[h.simplices], pts.mean(0))
    if R is not None:
        tris = (tris.reshape(-1, 3) @ R.T).reshape(-1, 3, 3)
    return tris + np.asarray(t, float)


def cyl(c, r, h, seg=8, mat=None, out=None, phase=0.5):
    """Cylindre vertical facetté (base en c, hauteur h)."""
    ang = (np.arange(seg) + phase) / seg * 2 * np.pi
    pts = [(c[0] + r * np.cos(a), c[1] + y, c[2] + r * np.sin(a)) for a in ang for y in (0, h)]
    out.append((hull(pts), mat))


class Asset:
    def __init__(self, nom, cat, desc):
        self.nom, self.cat, self.desc, self.parts = nom, cat, desc, []

    def box(self, c, h, mat, ch=0.03, **kw):
        self.parts.append((cbox(c, h, ch, **kw), mat))

    def add(self, tris, mat):
        self.parts.append((tris, mat))


KIT = []


def asset(nom, cat, desc):
    def deco(f):
        a = Asset(nom, cat, desc)
        f(a)
        KIT.append(a)
        return f
    return deco


# ═════════════════════════════════════════════ DÉTAILS RÉUTILISABLES
def touffe(a, x, z, h=0.14, mat="Herbe2", n=3, y=-0.005):
    for k in range(n):
        a.add(fix_winding(xf(cone(4, 0.035, h * rng.uniform(0.7, 1.1)), (1, 1, 1),
                             rot(rng.uniform(-18, 18), rng.uniform(0, 90), rng.uniform(-18, 18)),
                             (x + 0.035 * (k - 1), y, z + rng.uniform(-0.02, 0.02))), (x, y + 0.04, z)), mat)


def caillou(a, x, z, r, mat="Pierre2", y=0.0):
    a.add(hull(rng.normal(0, 1, (10, 3)) * [r, r * 0.45, r] + [x, y, z]), mat)


def fleur(a, x, z, h=0.22, coul="Fleur", coeur="Jaune", y=0.0, taille=1.0):
    """Petite fleur à 5 pétales sur une tige."""
    s = taille
    a.box((x, y + h / 2, z), (0.008 * s, h / 2, 0.008 * s), "Herbe2", 0.002)
    a.box((x + 0.03 * s, y + h * 0.45, z), (0.025 * s, 0.006 * s, 0.012 * s), "Feuille", 0.003, R=rot(0, rng.uniform(0, 180), 25))
    for k in range(5):
        an = k * 72 + rng.uniform(0, 10)
        d = np.array([np.cos(np.radians(an)), 0, np.sin(np.radians(an))]) * 0.028 * s
        a.box((x + d[0], y + h, z + d[2]), (0.022 * s, 0.008 * s, 0.014 * s), coul, 0.004 * s, R=rot(0, -an, 0))
    a.box((x, y + h + 0.006 * s, z), (0.016 * s, 0.01 * s, 0.016 * s), coeur, 0.004 * s)


def tulipe(a, x, z, h=0.3, coul="Tuile", y=0.0):
    a.box((x, y + h / 2, z), (0.009, h / 2, 0.009), "Herbe2", 0.002)
    for sgn in (1, -1):
        a.box((x + sgn * 0.025, y + 0.09, z), (0.012, 0.08, 0.006), "Feuille", 0.003, R=rot(0, 0, -sgn * 18))
    a.box((x, y + h + 0.035, z), (0.035, 0.05, 0.035), coul, 0.012, taper=1.25, R=rot(0, 45, 0))


def plaque(a, x, z, r, mat, y=0.0, ep=0.006):
    """Tache plate irrégulière posée sur le sol (mousse, neige, herbe plus foncée)."""
    ang = np.sort(rng.uniform(0, 2 * np.pi, 7))
    rr = r * rng.uniform(0.6, 1.0, 7)
    pts = [(x + q * np.cos(t), yy, z + q * np.sin(t)) for t, q in zip(ang, rr) for yy in (y, y + ep)]
    a.add(hull(pts), mat)


def nenuphar(a, x, z, y=0.0, r=0.13, fleurie=True):
    ang = np.linspace(0.35, 2 * np.pi - 0.35, 8)
    pts = [(x, yy, z) for yy in (y, y + 0.008)] + [(x + r * np.cos(t), yy, z + r * np.sin(t)) for t in ang for yy in (y, y + 0.008)]
    a.add(hull(pts), "Feuille")
    if fleurie:
        for k in range(5):
            an = k * 72
            d = np.array([np.cos(np.radians(an)), np.sin(np.radians(an))]) * 0.025
            a.box((x + d[0], y + 0.03, z + d[1]), (0.02, 0.012, 0.01), "Rose", 0.004, R=rot(0, -an, 25))
        a.box((x, y + 0.035, z), (0.012, 0.01, 0.012), "Jaune", 0.004)


# ═════════════════════════════════════════════ SOLS (2 x 2 m, dessus en y = 0)
@asset("Sol_Herbe", "Sols", "Herbe sur terre : touffes, trèfles, petites fleurs et cailloux")
def _(a):
    a.box((0, -0.16, 0), (1, 0.09, 1), "Terre", 0.04)
    a.box((0, -0.04, 0), (1, 0.04, 1), "Herbe", 0.03)
    for _ in range(4):
        plaque(a, *rng.uniform(-0.7, 0.7, 2), rng.uniform(0.15, 0.3), "Herbe2", y=-0.002)
    for _ in range(7):
        touffe(a, *rng.uniform(-0.85, 0.85, 2))
    for _ in range(3):
        fleur(a, *rng.uniform(-0.8, 0.8, 2), h=0.1, coul=rng.choice(["Blanc", "Jaune", "Fleur"]), taille=0.7)
    for _ in range(3):
        caillou(a, *rng.uniform(-0.85, 0.85, 2), rng.uniform(0.03, 0.06))
    for s in (-1, 1):  # bord de terre qui dépasse un peu sous l'herbe
        a.box((s * 0.6, -0.085, 1.0), (0.12, 0.012, 0.01), "Terre2", 0.004)


@asset("Sol_Herbe_Fleurie", "Sols", "Prairie fleurie : herbe dense, marguerites, coquelicots, tulipes")
def _(a):
    a.box((0, -0.16, 0), (1, 0.09, 1), "Terre", 0.04)
    a.box((0, -0.04, 0), (1, 0.04, 1), "Herbe", 0.03)
    for _ in range(5):
        plaque(a, *rng.uniform(-0.7, 0.7, 2), rng.uniform(0.15, 0.3), "Herbe2", y=-0.002)
    for _ in range(10):
        touffe(a, *rng.uniform(-0.88, 0.88, 2), h=0.18)
    for _ in range(9):
        x, z = rng.uniform(-0.85, 0.85, 2)
        k = rng.integers(0, 3)
        if k == 0:
            fleur(a, x, z, h=rng.uniform(0.15, 0.25), coul="Blanc", coeur="Jaune", taille=1.4)
        elif k == 1:
            fleur(a, x, z, h=rng.uniform(0.2, 0.3), coul="Champi", coeur="Basalte", taille=1.5)
        else:
            tulipe(a, x, z, h=rng.uniform(0.22, 0.3), coul=rng.choice(["Fleur", "Jaune", "Violet"]))


@asset("Sol_Chemin", "Sols", "Chemin de terre battue bordé d'herbe, avec pas japonais")
def _(a):
    a.box((0, -0.16, 0), (1, 0.09, 1), "Terre", 0.04)
    for s in (-1, 1):
        a.box((s * 0.78, -0.04, 0), (0.22, 0.04, 1), "Herbe", 0.03)
        for _ in range(3):
            touffe(a, s * rng.uniform(0.62, 0.92), rng.uniform(-0.9, 0.9))
        fleur(a, s * rng.uniform(0.7, 0.9), rng.uniform(-0.8, 0.8), h=0.12, coul="Jaune", taille=0.8)
    a.box((0, -0.05, 0), (0.56, 0.03, 1), "Terre2", 0.02)
    for z in (-0.65, 0.0, 0.65):
        a.box((rng.uniform(-0.1, 0.1), -0.01, z), (rng.uniform(0.17, 0.22), 0.025, rng.uniform(0.13, 0.17)), "Pierre", 0.04, R=rot(0, rng.uniform(-25, 25), 0), taper=0.92)
    for _ in range(5):
        caillou(a, rng.uniform(-0.45, 0.45), rng.uniform(-0.9, 0.9), 0.025, "Pierre2", y=-0.02)


@asset("Sol_Paves", "Sols", "Pavés irréguliers avec mousse dans les joints")
def _(a):
    a.box((0, -0.15, 0), (1, 0.1, 1), "Terre2", 0.02)
    a.box((0, -0.06, 0), (0.99, 0.01, 0.99), "Herbe2", 0.005)
    n = 5
    for j in range(n):
        dec = 0.2 if j % 2 else 0
        x = -1.0 - dec
        while x < 1.0:
            w = rng.uniform(0.3, 0.45)
            x0, x1 = max(x, -1), min(x + w, 1)
            if x1 - x0 > 0.08:
                z0 = -1 + 2 * j / n
                a.box(((x0 + x1) / 2, -0.04 + rng.uniform(-0.012, 0.0), z0 + 1 / n),
                      ((x1 - x0) / 2 - 0.02, 0.04, 1 / n - 0.02), rng.choice(["Pierre", "Pierre2", "Pierre"]), 0.03)
            x += w
    for _ in range(4):
        touffe(a, *rng.uniform(-0.9, 0.9, 2), h=0.07, y=-0.02)


@asset("Sol_Sable", "Sols", "Sable ridé par le vent, coquillages et herbe sèche")
def _(a):
    a.box((0, -0.125, 0), (1, 0.125, 1), "Sable", 0.05)
    for k in range(6):  # rides
        z = -0.8 + 0.32 * k + rng.uniform(-0.04, 0.04)
        pts = [(x, 0.0, z + 0.05 * np.sin(x * 3 + k)) for x in np.linspace(-0.92, 0.92, 7)]
        for i in range(len(pts) - 1):
            p0, p1 = np.array(pts[i]), np.array(pts[i + 1])
            c = (p0 + p1) / 2
            ln = np.linalg.norm(p1 - p0)
            ang = np.degrees(np.arctan2(p1[2] - p0[2], p1[0] - p0[0]))
            a.box(c, (ln / 2 + 0.01, 0.01, 0.025), "Sable2", 0.008, R=rot(0, -ang, 0))
    for _ in range(3):
        x, z = rng.uniform(-0.8, 0.8, 2)
        a.box((x, 0.012, z), (0.03, 0.012, 0.025), rng.choice(["Blanc", "Rose"]), 0.01, taper=0.4, R=rot(0, rng.uniform(0, 180), 0))
    for _ in range(4):
        caillou(a, *rng.uniform(-0.8, 0.8, 2), rng.uniform(0.03, 0.06), "Sable2")
    for _ in range(2):
        touffe(a, *rng.uniform(-0.8, 0.8, 2), h=0.18, mat="Bois", n=4)


@asset("Sol_Pierre", "Sols", "Dallage de 4 pierres taillées, mousse et éclats")
def _(a):
    a.box((0, -0.15, 0), (1, 0.1, 1), "Pierre3", 0.02)
    a.box((0, -0.06, 0), (0.99, 0.008, 0.99), "Herbe2", 0.004)  # mousse dans les joints
    for sx in (-0.5, 0.5):
        for sz in (-0.5, 0.5):
            dy = rng.uniform(-0.015, 0.0)
            a.box((sx, -0.05 + dy, sz), (0.47, 0.05, 0.47), rng.choice(["Pierre", "Pierre2"]), 0.03)
            # fissure
            a.box((sx + rng.uniform(-0.2, 0.2), 0.001 + dy, sz + rng.uniform(-0.2, 0.2)), (rng.uniform(0.08, 0.16), 0.003, 0.008), "Pierre3", 0.002, R=rot(0, rng.uniform(0, 180), 0))
    for _ in range(3):
        plaque(a, rng.choice([-0.97, 0.97]) * rng.uniform(0.0, 1), rng.choice([-1, 1]) * rng.uniform(0.85, 0.97), 0.08, "Herbe2", y=0.0)
    for _ in range(2):
        caillou(a, *rng.uniform(-0.8, 0.8, 2), 0.035, "Pierre3", y=0.0)


@asset("Sol_Damier", "Sols", "Damier d'arène avec bordure et dalles usées")
def _(a):
    a.box((0, -0.15, 0), (1, 0.1, 1), "Pierre3", 0.02)
    for s in (-1, 1):
        a.box((s * 0.95, -0.045, 0), (0.05, 0.045, 1), "Pierre2", 0.015)
        a.box((0, -0.045, s * 0.95), (0.9, 0.045, 0.05), "Pierre2", 0.015)
    for i in range(4):
        for j in range(4):
            dy = rng.uniform(-0.01, 0.0)
            a.box((-0.675 + 0.45 * i, -0.05 + dy, -0.675 + 0.45 * j), (0.215, 0.05, 0.215), "Blanc" if (i + j) % 2 else "Pierre2", 0.02)
    for _ in range(2):
        a.box((rng.uniform(-0.6, 0.6), 0.001, rng.uniform(-0.6, 0.6)), (0.1, 0.003, 0.007), "Pierre3", 0.002, R=rot(0, rng.uniform(0, 180), 0))
    a.box((0, 0.002, 0), (0.07, 0.004, 0.07), "Jaune", 0.01, R=rot(0, 45, 0))  # marque centrale


@asset("Sol_Bois", "Sols", "Plancher de 5 lattes, nœuds du bois et clous")
def _(a):
    a.box((0, -0.19, 0), (0.98, 0.04, 0.98), "Bois3", 0.01)
    for i in range(5):
        x = -0.8 + 0.4 * i
        coupe = rng.uniform(-0.5, 0.5)
        for z0, z1 in ((-1.0, coupe), (coupe, 1.0)):  # lattes coupées à des longueurs différentes
            dy = rng.uniform(-0.008, 0.0)
            a.box((x, -0.075 + dy, (z0 + z1) / 2), (0.19, 0.075, (z1 - z0) / 2 - 0.006), "Bois" if (i + (z0 > -1)) % 2 else "Bois2", 0.02)
            for z in (z0 + 0.07, z1 - 0.07):
                a.box((x - 0.1, 0.002 + dy, z), (0.012, 0.004, 0.012), "Metal", 0.003)
                a.box((x + 0.1, 0.002 + dy, z), (0.012, 0.004, 0.012), "Metal", 0.003)
        a.box((x + rng.uniform(-0.08, 0.08), 0.001, rng.uniform(-0.7, 0.7)), (0.025, 0.003, 0.04), "Bois3", 0.008)


@asset("Sol_Lave", "Sols", "Lave bouillonnante avec îlots de basalte (zone dangereuse)")
def _(a):
    a.box((0, -0.15, 0), (1, 0.1, 1), "Basalte", 0.03)
    a.box((0, -0.06, 0), (0.96, 0.03, 0.96), "Lave", 0.02)
    for _ in range(8):  # coulées plus claires
        x, z = rng.uniform(-0.8, 0.8, 2)
        a.box((x, -0.028, z), (rng.uniform(0.06, 0.16), 0.006, 0.025), "Lave2", 0.004, R=rot(0, rng.uniform(0, 180), 0))
    for _ in range(5):  # bulles
        x, z = rng.uniform(-0.8, 0.8, 2)
        r = rng.uniform(0.03, 0.06)
        a.add(hull(rng.normal(0, 1, (10, 3)) * [r, r * 0.7, r] + [x, -0.03, z]), "Lave2")
    for _ in range(3):
        x, z = rng.uniform(-0.7, 0.7, 2)
        r = rng.uniform(0.12, 0.22)
        a.add(hull(rng.normal(0, 1, (12, 3)) * [r, 0.05, r] + [x, -0.02, z]), "Basalte2")
    for s in (-1, 1):
        a.box((s * 0.97, -0.03, 0), (0.03, 0.04, 1), "Basalte2", 0.01)
        a.box((0, -0.03, s * 0.97), (0.97, 0.04, 0.03), "Basalte2", 0.01)


@asset("Sol_Basalte", "Sols", "Orgues de basalte : colonnes hexagonales, veines de lave")
def _(a):
    a.box((0, -0.18, 0), (1, 0.07, 1), "Lave", 0.02)  # lueur dans les joints
    r = 0.2
    for i in range(-3, 4):
        for j in range(-3, 4):
            x = i * r * 1.5
            z = j * r * np.sqrt(3) + (i % 2) * r * np.sqrt(3) / 2
            if abs(x) > 1.0 or abs(z) > 1.0:
                continue
            h = rng.uniform(0.0, 0.035)
            ang = np.arange(6) / 6 * 2 * np.pi
            pts = [(np.clip(x + 0.97 * r * np.cos(t), -1, 1), yy, np.clip(z + 0.97 * r * np.sin(t), -1, 1)) for t in ang for yy in (-0.12, h - 0.03)]
            a.add(hull(pts), rng.choice(["Basalte", "Basalte2", "Basalte"]))


@asset("Sol_Glace", "Sols", "Glace glissante : reflets, fissures, plaques de neige")
def _(a):
    a.box((0, -0.125, 0), (1, 0.125, 1), "Glace", 0.05)
    for _ in range(5):
        x, z = rng.uniform(-0.7, 0.7, 2)
        a.box((x, 0.001, z), (rng.uniform(0.1, 0.25), 0.004, 0.022), "Glace2", 0.002, R=rot(0, rng.uniform(20, 70), 0))
    for _ in range(3):  # fissures
        x, z = rng.uniform(-0.6, 0.6, 2)
        for k in range(3):
            a.box((x + 0.06 * k, 0.001, z + rng.uniform(-0.03, 0.03)), (0.05, 0.002, 0.004), "Eau", 0.001, R=rot(0, rng.uniform(-40, 40), 0))
    for _ in range(3):
        plaque(a, *rng.choice([-1, 1], 2) * rng.uniform(0.55, 0.85, 2), rng.uniform(0.12, 0.22), "Blanc", y=0.0, ep=0.02)


@asset("Sol_Eau", "Sols", "Bassin d'eau avec nénuphars, galets au fond et rebord")
def _(a):
    a.box((0, -0.2, 0), (1, 0.05, 1), "Pierre3", 0.02)
    for _ in range(6):
        caillou(a, *rng.uniform(-0.7, 0.7, 2), rng.uniform(0.03, 0.05), "Pierre2", y=-0.15)
    a.box((0, -0.09, 0), (0.85, 0.02, 0.85), "Eau", 0.01)
    for _ in range(4):
        x, z = rng.uniform(-0.6, 0.6, 2)
        a.box((x, -0.068, z), (0.12, 0.003, 0.02), "Eau2", 0.002, R=rot(0, rng.uniform(0, 180), 0))
    for (x, z) in ((-0.35, 0.3), (0.4, -0.25)):
        nenuphar(a, x, z, y=-0.07)
    for s in (-1, 1):
        a.box((s * 0.925, -0.075, 0), (0.075, 0.075, 1), "Pierre", 0.02)
        a.box((0, -0.075, s * 0.925), (0.85, 0.075, 0.075), "Pierre", 0.02)
    for _ in range(3):
        touffe(a, rng.choice([-0.93, 0.93]), rng.uniform(-0.9, 0.9), h=0.16, y=0.0)


# ═════════════════════════════════════════════ STRUCTURES
@asset("Escalier", "Structures", "Escalier 2 m de large, monte de 1 m sur 2 m")
def _(a):
    for i in range(4):
        h = 0.25 * (i + 1)
        a.box((0, h / 2, -0.75 + 0.5 * i), (1, h / 2, 0.25), "Pierre" if i % 2 else "Pierre2", 0.03)


@asset("Rampe", "Structures", "Plan incliné, monte de 1 m sur 2 m")
def _(a):
    pts = [(x, y, z) for x in (-1, 1) for (y, z) in ((0, -1), (0, 1), (1, 1))]
    a.add(hull(pts), "Pierre2")
    pts2 = [(x, y + 0.04, z) for x in (-0.9, 0.9) for (y, z) in ((0, -0.92), (0.96, 1))]
    pts2 += [(x, y + 0.0, z) for x in (-0.9, 0.9) for (y, z) in ((0, -0.92), (0.96, 1))]
    a.add(hull(pts2), "Bois")


@asset("Plateforme", "Structures", "Bloc 2 x 1 x 2 m à poser ou empiler")
def _(a):
    a.box((0, 0.45, 0), (1, 0.45, 1), "Pierre2", 0.05)
    a.box((0, 0.95, 0), (1.02, 0.05, 1.02), "Pierre", 0.03)


@asset("Plateforme_Bois", "Structures", "Estrade en bois sur pieds, 1 m de haut")
def _(a):
    for sx in (-0.85, 0.85):
        for sz in (-0.85, 0.85):
            a.box((sx, 0.45, sz), (0.08, 0.45, 0.08), "Bois3", 0.02)
    a.box((0, 0.8, 0), (0.95, 0.04, 0.06), "Bois3", 0.01, R=rot(0, 0, 0))
    for i in range(5):
        a.box((-0.8 + 0.4 * i, 0.95, 0), (0.19, 0.05, 1.0), "Bois" if i % 2 else "Bois2", 0.02)


@asset("Pilier", "Structures", "Colonne de pierre 3 m avec base et chapiteau")
def _(a):
    a.box((0, 0.1, 0), (0.4, 0.1, 0.4), "Pierre2", 0.03)
    path = [(0, 0.2, 0), (0, 2.8, 0)]
    a.add(orient_path(sweep(path, [0.27, 0.25], profile=CP, ref=(1, 0, 0)), path), "Pierre")
    a.box((0, 2.9, 0), (0.4, 0.1, 0.4), "Pierre2", 0.03)


@asset("Pont", "Structures", "Pont de bois 2 x 4 m avec garde-corps")
def _(a):
    for i in range(10):
        a.box((0, -0.06, -1.8 + 0.4 * i), (1.0, 0.06, 0.18), "Bois" if i % 2 else "Bois2", 0.02)
    for s in (-1, 1):
        a.box((s * 0.9, -0.18, 0), (0.08, 0.06, 2.0), "Bois3", 0.02)
        for z in (-1.9, 0, 1.9):
            a.box((s * 0.95, 0.45, z), (0.05, 0.45, 0.05), "Bois3", 0.015)
        a.box((s * 0.95, 0.9, 0), (0.06, 0.04, 2.0), "Bois2", 0.015)


@asset("Tremplin", "Structures", "Pad de saut jaune à ressort (va avec Kit_Tremplin)")
def _(a):
    cyl((0, 0, 0), 0.7, 0.12, 8, "Metal", a.parts)
    cyl((0, 0.12, 0), 0.5, 0.12, 8, "Pierre3", a.parts)
    cyl((0, 0.24, 0), 0.62, 0.08, 8, "Jaune", a.parts)
    for k in range(3):
        a.box((0, 0.325, -0.25 + 0.25 * k), (0.12, 0.006, 0.05), "Bois3", 0.004, R=rot(0, 0, 0))
    a.add(fix_winding(xf(cone(3, 0.16, 0.2), (1, 1, 1), rot(90, 0, 0), (0, 0.33, 0.12)), (0, 0.33, 0.2)), "Blanc")


# ═════════════════════════════════════════════ MURS (2 m de large, 3 m de haut)
def appareil(a, largeur=2.0, hauteur=3.0, ep=0.4, rangs=6, mats=("Pierre", "Pierre2"), y0=0.0, x0=None, fond="Pierre3", par_rang=3):
    """Pierres appareillées (rangs décalés) sur un rectangle, avec un fond plein derrière les joints."""
    x0 = -largeur / 2 if x0 is None else x0
    x1 = x0 + largeur
    if fond:
        a.box(((x0 + x1) / 2, y0 + hauteur / 2, 0), (largeur / 2 - 0.01, hauteur / 2 - 0.005, ep / 2 - 0.04), fond, 0.01)
    hh = hauteur / rangs
    pas = 2.0 / par_rang
    for r in range(rangs):
        y = y0 + hh * (r + 0.5)
        dec = pas / 2 if r % 2 else 0
        bords = [x0]
        x = -1.0 - dec + pas
        while x < x1 - 0.05:
            if x > x0 + 0.05:
                bords.append(x)
            x += pas
        bords.append(x1)
        for i in range(len(bords) - 1):
            u0, u1 = bords[i], bords[i + 1]
            a.box(((u0 + u1) / 2, y, 0), ((u1 - u0) / 2 - 0.012, hh / 2 - 0.012, ep / 2), mats[(r + i) % len(mats)], 0.03)


@asset("Mur_Pierre", "Murs", "Mur de pierres appareillées 2 x 3 m")
def _(a):
    appareil(a)


@asset("Mur_Brique", "Murs", "Mur de briques 2 x 3 m")
def _(a):
    appareil(a, rangs=12, mats=("Brique",), ep=0.38, fond="Joint", par_rang=4)
    a.box((0, 3.0, 0), (1.0, 0.06, 0.22), "Pierre", 0.02)


@asset("Mur_Palissade", "Murs", "Palissade de rondins pointus 2 x 3 m")
def _(a):
    for i in range(7):
        x = -0.86 + i * 0.287
        h = 2.6 + rng.uniform(-0.1, 0.1)
        path = [(x, 0, 0), (x, h, 0)]
        a.add(orient_path(sweep(path, [0.14, 0.14], seg=6, ref=(1, 0, 0)), path), "Bois" if i % 2 else "Bois2")
        a.add(fix_winding(xf(cone(6, 0.14, 0.32), t=(x, h, 0)), (x, h + 0.1, 0)), "Bois2" if i % 2 else "Bois")
    for y in (0.7, 1.9):
        a.box((0, y, 0.16), (1.0, 0.07, 0.04), "Bois3", 0.015)


@asset("Mur_Porte", "Murs", "Mur de pierre avec passage de 1,2 x 2,2 m")
def _(a):
    appareil(a, largeur=0.4, x0=-1.0, rangs=6)
    appareil(a, largeur=0.4, x0=0.6, rangs=6)
    appareil(a, largeur=1.2, x0=-0.6, y0=2.25, hauteur=0.75, rangs=1, par_rang=2)
    a.box((0, 2.2, 0), (0.66, 0.07, 0.22), "Bois3", 0.02)


@asset("Mur_Fenetre", "Murs", "Mur de pierre avec ouverture de tir")
def _(a):
    appareil(a, hauteur=1.0, rangs=2)
    appareil(a, largeur=0.5, x0=-1.0, y0=1.0, hauteur=1.0, rangs=2)
    appareil(a, largeur=0.5, x0=0.5, y0=1.0, hauteur=1.0, rangs=2)
    appareil(a, y0=2.0, hauteur=1.0, rangs=2)
    a.box((0, 0.97, 0), (0.62, 0.06, 0.24), "Pierre", 0.02)
    a.box((0, 2.08, 0), (0.62, 0.06, 0.22), "Bois3", 0.02)


@asset("Muret", "Murs", "Muret de couverture 2 x 1 m (cache à hauteur de hanche)")
def _(a):
    appareil(a, hauteur=0.9, rangs=2)
    a.box((0, 0.95, 0), (1.02, 0.06, 0.24), "Pierre", 0.02)


@asset("Barriere", "Murs", "Barrière en bois 2 m, 1 m de haut")
def _(a):
    for x in (-0.95, 0, 0.95):
        a.box((x, 0.5, 0), (0.06, 0.5, 0.06), "Bois3", 0.015)
        a.add(fix_winding(xf(cone(4, 0.085, 0.1), (1, 1, 1), rot(0, 45, 0), (x, 1.0, 0)), (x, 1.03, 0)), "Bois3")
    for y in (0.35, 0.75):
        a.box((0, y, 0.07), (1.0, 0.05, 0.025), "Bois", 0.01)


@asset("Coin_Mur", "Murs", "Poteau d'angle 0,4 x 3,2 m pour joindre deux murs")
def _(a):
    a.box((0, 1.5, 0), (0.24, 1.5, 0.24), "Pierre2", 0.03)
    a.box((0, 3.05, 0), (0.28, 0.08, 0.28), "Pierre", 0.03)


# ═════════════════════════════════════════════ ACCESSOIRES
@asset("Caisse", "Accessoires", "Caisse en bois 1 m (couverture, empilable)")
def _(a):
    a.box((0, 0.5, 0), (0.46, 0.46, 0.46), "Bois", 0.02)
    for sx in (-1, 1):
        for sz in (-1, 1):
            a.box((sx * 0.46, 0.5, sz * 0.46), (0.05, 0.5, 0.05), "Bois3", 0.012)
    for y in (0.04, 0.96):
        for s in (-1, 1):
            a.box((0, y, s * 0.46), (0.5, 0.04, 0.05), "Bois3", 0.012)
            a.box((s * 0.46, y, 0), (0.05, 0.04, 0.5), "Bois3", 0.012)
    for s in (-1, 1):
        a.box((0, 0.5, s * 0.47), (0.04, 0.42, 0.012), "Bois2", 0.006, R=rot(0, 0, 45))


@asset("Caisse_Petite", "Accessoires", "Petite caisse 0,6 m")
def _(a):
    a.box((0, 0.3, 0), (0.3, 0.3, 0.3), "Bois2", 0.02)
    for y in (0.08, 0.52):
        a.box((0, y, 0), (0.31, 0.03, 0.31), "Bois3", 0.01)


@asset("Tonneau", "Accessoires", "Tonneau cerclé")
def _(a):
    path = [(0, 0, 0), (0, 0.2, 0), (0, 0.45, 0), (0, 0.7, 0), (0, 0.9, 0)]
    a.add(orient_path(sweep(path, [0.3, 0.35, 0.37, 0.35, 0.3], seg=10, ref=(1, 0, 0)), path), "Bois")
    for y in (0.16, 0.74):
        p = [(0, y - 0.035, 0), (0, y + 0.035, 0)]
        a.add(orient_path(sweep(p, [0.365, 0.365], seg=10, ref=(1, 0, 0)), p), "Metal")


def rocher(a, r, mat, mat2, t=(0, 0, 0), aplati=0.7):
    pts = rng.normal(0, 1, (16, 3))
    pts /= np.linalg.norm(pts, axis=1)[:, None]
    pts *= rng.uniform(0.8, 1.1, (16, 1)) * [r, r * aplati, r]
    pts[:, 1] = np.maximum(pts[:, 1], -0.15 * r)
    a.add(hull(pts + [t[0], 0.15 * r + t[1], t[2]]), mat)
    if mat2:
        q = rng.normal(0, 1, (8, 3)) * [r * 0.45, r * 0.2, r * 0.45]
        a.add(hull(q + [t[0] + r * 0.2, r * aplati * 0.9 + t[1], t[2] - r * 0.1]), mat2)


@asset("Rocher_Grand", "Accessoires", "Gros rocher moussu ~2 m")
def _(a):
    rocher(a, 1.0, "Pierre2", "Herbe2")


@asset("Rocher_Moyen", "Accessoires", "Rocher ~1 m")
def _(a):
    rocher(a, 0.55, "Pierre", None)


@asset("Rochers_Petits", "Accessoires", "Groupe de 3 petits cailloux")
def _(a):
    for t, r in (((0, 0, 0), 0.25), ((0.4, 0, 0.15), 0.16), ((-0.25, 0, 0.35), 0.12)):
        rocher(a, r, "Pierre2", None, t)


@asset("Rocher_Volcan", "Accessoires", "Rocher de basalte veiné de lave")
def _(a):
    rocher(a, 0.7, "Basalte", None, aplati=0.9)
    for _ in range(3):
        a.box((rng.uniform(-0.3, 0.3), rng.uniform(0.3, 0.7), 0.62), (0.15, 0.015, 0.02), "Lave", 0.006, R=rot(0, 0, rng.uniform(-50, 50)))


@asset("Arbre_Rond", "Accessoires", "Arbre feuillu en blocs, ~4 m")
def _(a):
    path = [(0, 0, 0), (0, 1.0, 0), (0.1, 2.0, 0)]
    a.add(orient_path(sweep(path, [0.22, 0.18, 0.15], profile=CP, ref=(1, 0, 0)), path), "Tronc")
    for c, h, m in (((0.1, 2.6, 0), (0.9, 0.7, 0.9), "Feuille"), ((0.5, 3.2, 0.2), (0.55, 0.5, 0.55), "Feuille2"),
                    ((-0.35, 3.3, -0.25), (0.6, 0.55, 0.6), "Feuille"), ((0.0, 3.75, 0.0), (0.45, 0.4, 0.45), "Feuille2")):
        a.box(c, h, m, 0.12, R=rot(0, rng.uniform(0, 40), 0))


@asset("Arbre_Sapin", "Accessoires", "Sapin en étages, ~4,5 m")
def _(a):
    a.box((0, 0.5, 0), (0.17, 0.5, 0.17), "Tronc", 0.03)
    for i, (y, r) in enumerate(((0.9, 1.1), (1.8, 0.85), (2.6, 0.62), (3.3, 0.4))):
        a.add(fix_winding(xf(cone(6, r, 1.25), (1, 1, 1), rot(0, 15 * i, 0), (0, y, 0)), (0, y + 0.4, 0)), "Sapin")


@asset("Buisson", "Accessoires", "Buisson en blocs avec fleurs")
def _(a):
    for c, h in (((0, 0.35, 0), (0.5, 0.35, 0.45)), ((0.35, 0.3, 0.2), (0.3, 0.3, 0.3)), ((-0.3, 0.28, -0.1), (0.32, 0.28, 0.3))):
        a.box(c, h, "Feuille2", 0.08, R=rot(0, rng.uniform(0, 45), 0))
    for _ in range(4):
        a.box((rng.uniform(-0.4, 0.4), rng.uniform(0.45, 0.7), rng.uniform(0.25, 0.45)), (0.04, 0.04, 0.04), "Fleur", 0.01)


@asset("Champignon", "Accessoires", "Gros champignon décoratif ~1,2 m")
def _(a):
    path = [(0, 0, 0), (0, 0.8, 0)]
    a.add(orient_path(sweep(path, [0.16, 0.13], seg=8, ref=(1, 0, 0)), path), "Blanc")
    a.add(fix_winding(xf(cone(8, 0.55, 0.5), (1, 1, 1), None, (0, 0.75, 0)), (0, 0.9, 0)), "Champi")
    for k in range(5):
        an = k * 2 * np.pi / 5
        a.box((0.3 * np.cos(an), 0.93, 0.3 * np.sin(an)), (0.06, 0.03, 0.06), "Blanc", 0.015, R=rot(0, 0, 0))


@asset("Lanterne", "Accessoires", "Lampadaire en bois avec lanterne")
def _(a):
    a.box((0, 0.1, 0), (0.25, 0.1, 0.25), "Pierre2", 0.03)
    a.box((0, 1.2, 0), (0.07, 1.1, 0.07), "Bois3", 0.02)
    a.box((0.25, 2.25, 0), (0.3, 0.04, 0.04), "Bois3", 0.01)
    a.box((0.45, 1.95, 0), (0.11, 0.15, 0.11), "Lumiere", 0.02)
    a.add(fix_winding(xf(cone(4, 0.17, 0.12), (1, 1, 1), rot(0, 45, 0), (0.45, 2.1, 0)), (0.45, 2.14, 0)), "Metal")


@asset("Panneau", "Accessoires", "Panneau indicateur en bois")
def _(a):
    a.box((0, 0.7, 0), (0.06, 0.7, 0.06), "Bois3", 0.015)
    a.box((0.15, 1.2, 0.07), (0.45, 0.15, 0.03), "Bois", 0.02, R=rot(0, 0, -5))
    a.add(fix_winding(xf(cone(3, 0.16, 0.16), (1, 1, 0.2), rot(0, 0, -90), (0.6, 1.17, 0.07)), (0.66, 1.17, 0.07)), "Bois")


@asset("Pot_Fleurs", "Accessoires", "Jardinière carrée fleurie")
def _(a):
    a.box((0, 0.25, 0), (0.35, 0.25, 0.35), "Tuile", 0.03, taper=1.15)
    a.box((0, 0.5, 0), (0.33, 0.03, 0.33), "Terre2", 0.01)
    for _ in range(6):
        x, z = rng.uniform(-0.25, 0.25, 2)
        a.box((x, 0.6, z), (0.012, 0.1, 0.012), "Herbe2", 0.003)
        a.box((x, 0.72, z), (0.05, 0.03, 0.05), rng.choice(["Fleur", "Jaune", "Violet"]), 0.012, R=rot(0, 45, 0))


@asset("Cristal", "Accessoires", "Amas de cristaux lumineux")
def _(a):
    rocher(a, 0.4, "Basalte", None)
    for (x, z, h, ax, az, r, m) in ((0, 0, 0.9, 0, 0, 0.17, "Violet"), (0.28, 0.12, 0.6, 10, -28, 0.12, "Rose"),
                                    (-0.26, 0.16, 0.55, -8, 26, 0.12, "Violet"), (0.06, -0.26, 0.45, -24, 6, 0.1, "Rose")):
        R = rot(ax, 0, az)
        base = np.array([x, 0.05, z])
        path = [base, base + R @ np.array([0, h, 0])]
        a.add(orient_path(sweep(path, [r, r], seg=6, ref=(1, 0, 0)), path), m)
        tip = xf(cone(6, r, r * 1.6), (1, 1, 1), R, path[1])
        a.add(fix_winding(tip, path[1] + R @ np.array([0, r * 0.5, 0])), m)


@asset("Tas_Foin", "Accessoires", "Botte de foin (couverture molle)")
def _(a):
    a.box((0, 0.35, 0), (0.6, 0.35, 0.4), "Jaune", 0.06)
    for x in (-0.3, 0.3):
        a.box((x, 0.35, 0), (0.03, 0.36, 0.41), "Bois2", 0.01)


@asset("Drapeau", "Accessoires", "Mât avec fanion d'équipe")
def _(a):
    a.box((0, 0.1, 0), (0.2, 0.1, 0.2), "Pierre2", 0.02)
    a.box((0, 1.6, 0), (0.04, 1.5, 0.04), "Metal", 0.01)
    a.add(fix_winding(xf(cone(3, 0.35, 0.8), (1, 1, 0.08), rot(0, 0, -90), (0.04, 2.7, 0)), (0.4, 2.7, 0)), "Tuile")


# ═════════════════════════════════════════════ FLEURS ET VÉGÉTATION
@asset("Fleurs_Marguerites", "Fleurs", "Touffe de marguerites (~0,3 m)")
def _(a):
    for _ in range(5):
        touffe(a, *rng.uniform(-0.2, 0.2, 2), h=0.12)
    for _ in range(7):
        fleur(a, *rng.uniform(-0.22, 0.22, 2), h=rng.uniform(0.18, 0.3), coul="Blanc", coeur="Jaune")


@asset("Fleurs_Tulipes", "Fleurs", "Bouquet de tulipes multicolores (~0,35 m)")
def _(a):
    for _ in range(3):
        touffe(a, *rng.uniform(-0.15, 0.15, 2), h=0.1)
    for _ in range(7):
        tulipe(a, *rng.uniform(-0.2, 0.2, 2), h=rng.uniform(0.22, 0.32), coul=rng.choice(["Tuile", "Jaune", "Fleur", "Violet"]))


@asset("Fleurs_Coquelicots", "Fleurs", "Coquelicots rouges dans les herbes hautes")
def _(a):
    for _ in range(6):
        touffe(a, *rng.uniform(-0.25, 0.25, 2), h=0.22)
    for _ in range(6):
        fleur(a, *rng.uniform(-0.25, 0.25, 2), h=rng.uniform(0.25, 0.4), coul="Champi", coeur="Basalte", taille=1.2)


@asset("Fleurs_Bleuets", "Fleurs", "Petites fleurs bleues et violettes en coussin")
def _(a):
    for c, h in (((0, 0.06, 0), (0.22, 0.06, 0.2)), ((0.15, 0.05, 0.12), (0.12, 0.05, 0.12))):
        a.box(c, h, "Feuille2", 0.04, R=rot(0, rng.uniform(0, 45), 0))
    for _ in range(10):
        x, z = rng.uniform(-0.22, 0.25, 2)
        a.box((x, 0.12 + rng.uniform(0, 0.03), z), (0.025, 0.012, 0.025), rng.choice(["Bleuet", "Violet"]), 0.008, R=rot(0, 45, 0))


@asset("Tournesol", "Fleurs", "Grand tournesol (~1,4 m)")
def _(a):
    a.box((0, 0.65, 0), (0.025, 0.65, 0.025), "Herbe2", 0.008)
    for y, sgn in ((0.4, 1), (0.75, -1)):
        a.box((sgn * 0.1, y, 0), (0.1, 0.012, 0.05), "Feuille", 0.008, R=rot(0, 0, sgn * 20))
    c = np.array([0, 1.32, 0.02])
    R = rot(-25, 0, 0)
    for k in range(10):
        an = k * 36
        Rk = R @ rot(0, 0, an)
        a.box(c + Rk @ np.array([0.13, 0, 0]), (0.07, 0.03, 0.012), "Jaune", 0.008, R=Rk)
    a.box(c + R @ np.array([0, 0, 0.012]), (0.08, 0.08, 0.02), "Tronc", 0.02, R=R @ rot(0, 0, 22.5))


@asset("Herbes_Hautes", "Fleurs", "Herbes hautes et roseaux (~0,7 m)")
def _(a):
    for _ in range(9):
        x, z = rng.uniform(-0.25, 0.25, 2)
        h = rng.uniform(0.35, 0.7)
        a.add(fix_winding(xf(cone(4, 0.03, h), (1, 1, 1), rot(rng.uniform(-14, 14), rng.uniform(0, 90), rng.uniform(-14, 14)), (x, 0, z)), (x, h * 0.3, z)), rng.choice(["Herbe", "Herbe2"]))
    for _ in range(3):
        x, z = rng.uniform(-0.2, 0.2, 2)
        h = rng.uniform(0.6, 0.85)
        a.box((x, h / 2, z), (0.008, h / 2, 0.008), "Herbe2", 0.002)
        a.box((x, h + 0.05, z), (0.02, 0.06, 0.02), "Tronc", 0.008)


@asset("Parterre_Fleurs", "Fleurs", "Parterre 2 x 1 m bordé de pierres, plein de fleurs")
def _(a):
    for s in (-1, 1):
        a.box((s * 0.97, 0.06, 0), (0.05, 0.06, 0.5), "Pierre", 0.02)
        a.box((0, 0.06, s * 0.47), (0.92, 0.06, 0.05), "Pierre", 0.02)
    a.box((0, 0.05, 0), (0.92, 0.05, 0.42), "Terre2", 0.01)
    for _ in range(8):
        touffe(a, rng.uniform(-0.85, 0.85), rng.uniform(-0.35, 0.35), h=0.12, y=0.1)
    for i, x in enumerate(np.linspace(-0.8, 0.8, 9)):
        z = rng.uniform(-0.3, 0.3)
        if i % 3 == 0:
            tulipe(a, x, z, h=0.25, coul=rng.choice(["Tuile", "Jaune", "Violet"]), y=0.1)
        else:
            fleur(a, x, z, h=rng.uniform(0.15, 0.25), coul=rng.choice(["Fleur", "Blanc", "Orange", "Bleuet"]), y=0.1)


@asset("Nenuphars", "Fleurs", "Trois nénuphars dont deux fleuris (à poser sur Sol_Eau)")
def _(a):
    for (x, z, f) in ((0, 0, True), (0.3, 0.12, False), (-0.15, 0.3, True)):
        nenuphar(a, x, z, y=0.0, r=rng.uniform(0.11, 0.15), fleurie=f)


@asset("Bordure_Fleurie", "Fleurs", "Bande de fleurs 2 m pour longer un mur ou un chemin")
def _(a):
    a.box((0, 0.03, 0), (1.0, 0.03, 0.15), "Feuille2", 0.02)
    for x in np.linspace(-0.9, 0.9, 12):
        z = rng.uniform(-0.08, 0.08)
        touffe(a, x, z, h=0.12, y=0.04)
        if rng.random() < 0.7:
            fleur(a, x + 0.04, z, h=rng.uniform(0.15, 0.25), coul=rng.choice(["Fleur", "Blanc", "Jaune", "Bleuet", "Orange"]), y=0.04)


# ═════════════════════════════════════════════ export
def export(a, path):
    g = GLB()
    by = {}
    for tris, mat in a.parts:
        by.setdefault(mat, []).append(tris)
    prims = []
    for mat, L in by.items():
        prims.append(flat_prim(g, np.concatenate(L), mat))
    m = g.mesh(a.nom, prims)
    g.g["scenes"][0]["nodes"] = [g.node(name=a.nom, mesh=m)]
    g.save(path)
    allp = np.concatenate([t.reshape(-1, 3) for t, _ in a.parts])
    return sum(len(p["pos"]) for p in prims) // 3, allp.min(0), allp.max(0)


if __name__ == "__main__":
    import build
    build.COL.update(PAL)
    os.makedirs("kit", exist_ok=True)
    meta = []
    for a in KIT:
        n, lo, hi = export(a, f"kit/{a.nom}.glb")
        meta.append({"nom": a.nom, "cat": a.cat, "desc": a.desc, "tris": n,
                     "taille": [round(float(v), 2) for v in (hi - lo)]})
        print(f"{a.cat:12s} {a.nom:18s} {n:5d} tris  {np.round(hi - lo, 2)}")
    json.dump(meta, open("kit/kit.json", "w"), ensure_ascii=False, indent=1)
    print(len(KIT), "assets")
