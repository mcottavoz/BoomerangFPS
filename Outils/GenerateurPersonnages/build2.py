"""Six duos BoomerangFPS sur un gabarit cubique commun (même hitbox, même squelette, mêmes animations)."""
import numpy as np
import build as B
from geo import rot, xf, ellipsoid, cone, torus, sweep, fix_winding, profile_sweep, cbox, chamfer_profile
from glb import GLB, FLOAT

orient_path, orient_dir, rigid = B.orient_path, B.orient_dir, B.rigid
w_torso, w_arm, w_leg, w_tail = B.w_torso, B.w_arm, B.w_leg, B.w_tail
BPOS, BONES = B.BPOS, B.BONES
CP = chamfer_profile(0.58)

# Gabarit commun ------------------------------------------------------------
HEAD_C = np.array([0, 1.27, 0.01])
HEAD_H = (0.275, 0.235, 0.25)          # demi-dimensions de la tête
FACE_Z = HEAD_C[2] + HEAD_H[2]         # plan de la face avant
TOP_Y = HEAD_C[1] + HEAD_H[1]
HITBOX = {"rayon": 0.30, "hauteur": 1.52, "centre_y": 0.76}


def H(c):
    """Repère du visage : x latéral, y relatif au centre de la tête, z relatif à la face."""
    return np.array([c[0], HEAD_C[1] + c[1], FACE_Z + c[2]])


class Perso:
    def __init__(self, nom, col):
        self.nom, self.col, self.parts = nom, col, []

    def add(self, tris, mat, wf):
        assert mat in self.col, mat
        self.parts.append((tris, mat, wf))


def corps_commun(p, c):
    """c : dict des matériaux à utiliser pour chaque zone."""
    ty = [0.50, 0.57, 0.68, 0.82, 0.94, 1.01, 1.06]
    tr = [0.17, 0.235, 0.245, 0.24, 0.225, 0.18, 0.11]
    path = [(0, y, 0) for y in ty]
    p.add(orient_path(sweep(path, tr, profile=CP, ref=(1, 0, 0), sy=0.84), path), c["corps"], w_torso)
    if c.get("ventre"):
        p.add(cbox((0, 0.76, 0.182), (0.15, 0.19, 0.045), 0.04), c["ventre"], w_torso)
    p.add(cbox(HEAD_C, HEAD_H, 0.075), c["tete"], rigid("Head"))
    for s in (1, -1):
        ap = [(s * x, 0.95, 0) for x in (0.10, 0.19, 0.28, 0.365, 0.43, 0.50)]
        ar = [0.072, 0.072, 0.068, 0.064, 0.06, 0.057]
        p.add(orient_path(sweep(ap, ar, profile=CP, ref=(0, 1, 0)), ap), c["bras"], w_arm(s))
        p.add(cbox((s * 0.545, 0.95, 0.005), (0.062, 0.066, 0.066), 0.025), c["main"], w_arm(s))
        lp = [(s * 0.12, y, 0) for y in (0.66, 0.54, 0.43, 0.33, 0.25)]
        p.add(orient_path(sweep(lp, [0.098, 0.096, 0.09, 0.086, 0.082], profile=CP, ref=(1, 0, 0)), lp), c["cuisse"], w_leg(s))
        lp2 = [(s * 0.12, y, 0) for y in (0.28, 0.21, 0.13, 0.08)]
        p.add(orient_path(sweep(lp2, [0.086, 0.082, 0.078, 0.06], profile=CP, ref=(1, 0, 0)), lp2), c["mollet"], w_leg(s))
        S = "Left" if s > 0 else "Right"
        p.add(cbox((s * 0.12, 0.055, 0.045), (0.085, 0.055, 0.13), 0.03), c["pied"], rigid(S + "Foot"))


def yeux(p, mat="Oeil", y=0.035, x=0.105, h=0.05, w=0.036, sourcils=None, incl=0):
    for s in (1, -1):
        c = H((s * x, y, 0.004))
        p.add(cbox(c, (w, h, 0.012), 0.012, rot(0, 0, s * incl)), mat, rigid("Head"))
        hc = c + np.array([-s * 0.011, 0.018, 0.012])
        p.add(cbox(hc, (0.01, 0.011, 0.004), 0.003), "Blanc", rigid("Head"))
        if sourcils:
            bc = c + np.array([s * 0.006, h + 0.028, 0.002])
            p.add(cbox(bc, (0.034, 0.008, 0.008), 0.003, rot(0, 0, s * sourcils)), "Brun" if "Brun" in p.col else "Oeil", rigid("Head"))


def foulard(p, mat, noeud="triangle", mat2=None):
    p.add(fix_winding(xf(torus(0.175, 0.05, 8, 4), (1, 1, 0.85), rot(6, 22.5, 0), (0, 1.0, 0.01)), (0, 1.0, 0.01)), mat, w_torso)
    if noeud == "triangle":
        p.add(fix_winding(xf(cone(4, 0.085, 0.17), (1, 1, 0.3), rot(180 + 14, 45, 0), (0, 0.99, 0.17)), (0, 0.92, 0.18)), mat, w_torso)
    elif noeud == "noeud":  # nœud papillon / gros nœud
        m2 = mat2 or mat
        for s in (1, -1):
            p.add(cbox((s * 0.065, 0.985, 0.2), (0.055, 0.04, 0.02), 0.012, rot(0, 0, s * 12), taper=1.0), m2, w_torso)
        p.add(cbox((0, 0.985, 0.205), (0.022, 0.026, 0.024), 0.008), mat, w_torso)


def oreilles_pointues(p, cext, cint, cbout=None, h=0.24, r=0.085, incl=16, x=0.15):
    for s, bone in ((1, "EarL"), (-1, "EarR")):
        base = np.array([s * x, TOP_Y - 0.03, -0.02])
        R = rot(-6, 0, -s * incl)
        p.add(fix_winding(xf(cone(4, r, h), (1, 1, 0.5), R @ rot(0, 45, 0), base), base + R @ np.array([0, h / 3, 0])), cext, rigid(bone))
        inner = xf(cone(4, r * 0.62, h * 0.68), (1, 1, 0.22), R @ rot(0, 45, 0), base + R @ np.array([0, 0.01, 0.03]))
        p.add(fix_winding(inner, base + R @ np.array([0, h / 4, -0.03])), cint, rigid(bone))
        if cbout:
            tip = xf(cone(4, r * 0.4, h * 0.36), (1, 1, 0.52), R @ rot(0, 45, 0), base + R @ np.array([0, h * 0.64, 0]))
            p.add(fix_winding(tip, base + R @ np.array([0, h * 0.8, 0])), cbout, rigid(bone))


def queue_sweep(p, pts, rad, mats, splits=(), prof=CP, sx=1.0, sy=1.0, ref=(1, 0, 0)):
    """Queue en tronçons de couleurs : splits = indices de changement de matériau."""
    pts = np.asarray(pts, float)
    idx = [0] + list(splits) + [len(pts) - 1]
    for i in range(len(idx) - 1):
        a, b = idx[i], idx[i + 1]
        seg = pts[a:b + 1]; rr = rad[a:b + 1]
        t = sweep(seg, rr, profile=prof, ref=ref, sx=sx, sy=sy, caps=True)
        p.add(orient_path(t, pts), mats[i % len(mats)], w_tail)


def densify(pts, n=4):
    pts = np.asarray(pts, float)
    out = []
    for i in range(len(pts) - 1):
        for k in range(n):
            out.append(pts[i] + (pts[i + 1] - pts[i]) * k / n)
    out.append(pts[-1])
    return np.array(out)


# ---------------------------------------------------------------- personnages
def pixel():
    p = Perso("Pixel", {"Fourrure": (226, 122, 58), "Creme": (246, 232, 208), "Brun": (74, 46, 36),
                        "Foulard": (38, 150, 142), "Oeil": (34, 26, 24), "Blanc": (255, 255, 255)})
    corps_commun(p, dict(corps="Fourrure", ventre="Creme", tete="Fourrure", bras="Fourrure", main="Brun",
                         cuisse="Fourrure", mollet="Brun", pied="Brun"))
    p.add(cbox(H((0, -0.115, -0.03)), (0.19, 0.1, 0.06), 0.03), "Creme", rigid("Head"))      # masque bas
    p.add(cbox(H((0, -0.09, 0.06)), (0.085, 0.065, 0.07), 0.025, taper=0.85), "Creme", rigid("Head"))  # museau
    p.add(cbox(H((0, -0.055, 0.135)), (0.032, 0.024, 0.02), 0.01), "Oeil", rigid("Head"))
    for s in (1, -1):
        c = (s * 0.285, HEAD_C[1] - 0.08, 0.06)
        p.add(fix_winding(xf(cone(4, 0.05, 0.1), (1, 1, 0.5), rot(0, 45, -s * 110), c), c), "Creme", rigid("Head"))
    yeux(p, sourcils=12, incl=8)
    oreilles_pointues(p, "Fourrure", "Creme", "Brun")
    foulard(p, "Foulard")
    tp = [(0, 0.65, -0.11), (0, 0.68, -0.23), (0, 0.74, -0.35), (0, 0.83, -0.45), (0, 0.93, -0.51), (0, 1.02, -0.52), (0, 1.08, -0.49)]
    queue_sweep(p, tp, [0.05, 0.12, 0.15, 0.155, 0.135, 0.09, 0.025], ["Fourrure", "Creme"], splits=[4])
    return p


def mochi():
    p = Perso("Mochi", {"Creme": (243, 228, 200), "Blanc2": (252, 247, 238), "Saumon": (236, 140, 104),
                        "Rose": (240, 170, 160), "Oeil": (52, 34, 40), "Blanc": (255, 255, 255)})
    corps_commun(p, dict(corps="Creme", ventre="Blanc2", tete="Creme", bras="Creme", main="Saumon",
                         cuisse="Creme", mollet="Creme", pied="Saumon"))
    p.add(cbox(H((0, -0.10, 0.03)), (0.10, 0.06, 0.04), 0.02), "Blanc2", rigid("Head"))
    p.add(cbox(H((0, -0.065, 0.075)), (0.026, 0.018, 0.012), 0.008), "Rose", rigid("Head"))
    for s in (1, -1):
        p.add(cbox(H((s * 0.19, -0.075, 0.004)), (0.04, 0.022, 0.01), 0.008), "Rose", rigid("Head"))  # joues
    yeux(p, h=0.048, sourcils=None, incl=0)
    for s, bone in ((1, "EarL"), (-1, "EarR")):
        base = np.array([s * 0.12, TOP_Y - 0.02, -0.03])
        R = rot(-8, 0, -s * 8)
        p.add(cbox(base + R @ np.array([0, 0.22, 0]), (0.06, 0.22, 0.035), 0.03, R, taper=0.75), "Creme", rigid(bone))
        p.add(cbox(base + R @ np.array([0, 0.22, 0.03]), (0.032, 0.17, 0.01), 0.008, R, taper=0.7), "Rose", rigid(bone))
    foulard(p, "Saumon")
    p.add(cbox((0, 0.68, -0.25), (0.07, 0.07, 0.07), 0.035), "Blanc2", w_tail)  # pompon
    return p


def capitaine():
    p = Perso("Capitaine Moustache", {"Gris": (142, 149, 158), "GrisClair": (186, 191, 198), "Creme": (240, 233, 212),
                                      "Rose": (232, 160, 160), "Moustache": (66, 44, 36), "Marine": (40, 50, 72),
                                      "Or": (226, 184, 82), "Oeil": (30, 34, 44), "Blanc": (255, 255, 255)})
    corps_commun(p, dict(corps="Gris", ventre="Creme", tete="Gris", bras="Gris", main="GrisClair",
                         cuisse="Gris", mollet="Gris", pied="GrisClair"))
    p.add(cbox(H((0, -0.11, 0.01)), (0.16, 0.08, 0.04), 0.03), "Creme", rigid("Head"))
    p.add(cbox(H((0, -0.055, 0.062)), (0.026, 0.018, 0.012), 0.008), "Rose", rigid("Head"))
    for s in (1, -1):  # moustache en guidon
        p.add(cbox(H((s * 0.055, -0.085, 0.06)), (0.055, 0.018, 0.014), 0.008, rot(0, 0, s * 10)), "Moustache", rigid("Head"))
        p.add(cbox(H((s * 0.11, -0.068, 0.058)), (0.022, 0.02, 0.013), 0.007, rot(0, 0, s * 45)), "Moustache", rigid("Head"))
        for k, a in enumerate((8, -6)):  # vibrisses
            p.add(cbox(H((s * 0.24, -0.08 - 0.03 * k, 0.03)), (0.11, 0.004, 0.004), 0.001, rot(0, s * 10, s * a)), "Moustache", rigid("Head"))
    yeux(p, mat="Oeil", sourcils=-10, incl=6, h=0.044)
    oreilles_pointues(p, "Gris", "Rose", None, h=0.17, r=0.095, incl=12, x=0.16)
    foulard(p, "Marine", noeud="noeud", mat2="Marine")
    p.add(cbox((0, 0.985, 0.23), (0.014, 0.014, 0.01), 0.004), "Or", w_torso)
    tp = [(0, 0.64, -0.11), (0, 0.66, -0.26), (0, 0.75, -0.38), (0, 0.90, -0.45), (0, 1.02, -0.51), (0, 1.08, -0.59), (0, 1.05, -0.66)]
    queue_sweep(p, tp, [0.045, 0.05, 0.05, 0.05, 0.05, 0.05, 0.035], ["Gris", "Creme"], splits=[5])
    return p


def nougat():
    p = Perso("Nougat", {"Roux": (196, 94, 46), "Blanc2": (246, 238, 224), "Brun": (58, 36, 32), "Menthe": (150, 214, 178),
                         "Oeil": (30, 22, 20), "Blanc": (255, 255, 255)})
    corps_commun(p, dict(corps="Roux", ventre=None, tete="Roux", bras="Brun", main="Brun",
                         cuisse="Brun", mollet="Brun", pied="Brun"))
    p.add(cbox((0, 0.74, 0.186), (0.15, 0.17, 0.04), 0.035), "Brun", w_torso)  # ventre sombre du panda roux
    p.add(cbox(H((0, -0.10, 0.03)), (0.11, 0.07, 0.04), 0.025), "Blanc2", rigid("Head"))
    p.add(cbox(H((0, -0.07, 0.075)), (0.03, 0.022, 0.012), 0.008), "Oeil", rigid("Head"))
    for s in (1, -1):
        p.add(cbox(H((s * 0.11, 0.105, 0.004)), (0.05, 0.025, 0.01), 0.01), "Blanc2", rigid("Head"))  # taches au-dessus des yeux
        p.add(cbox(H((s * 0.215, -0.07, 0.0)), (0.05, 0.05, 0.012), 0.012), "Blanc2", rigid("Head"))  # joues
        p.add(cbox(H((s * 0.13, -0.05, 0.002)), (0.03, 0.05, 0.008), 0.01, rot(0, 0, -s * 25)), "Brun", rigid("Head"))  # larmes
    yeux(p, h=0.042, incl=0, y=0.03)
    oreilles_pointues(p, "Roux", "Blanc2", None, h=0.15, r=0.1, incl=22, x=0.17)
    foulard(p, "Menthe", noeud="noeud")
    tp = densify([(0, 0.64, -0.12), (0, 0.66, -0.26), (0, 0.72, -0.40), (0, 0.82, -0.50), (0, 0.94, -0.55)], 2)
    rr = np.interp(np.linspace(0, 1, len(tp)), [0, 0.25, 0.7, 1], [0.07, 0.13, 0.13, 0.05])
    queue_sweep(p, tp, rr, ["Roux", "Brun"], splits=list(range(1, len(tp) - 1)))
    return p


def biscotte():
    p = Perso("Biscotte", {"Caramel": (200, 134, 74), "Creme": (246, 228, 196), "Rose": (232, 150, 140),
                           "Bandana": (72, 106, 166), "Oeil": (30, 22, 20), "Blanc": (255, 255, 255)})
    corps_commun(p, dict(corps="Caramel", ventre="Creme", tete="Caramel", bras="Caramel", main="Rose",
                         cuisse="Caramel", mollet="Caramel", pied="Rose"))
    p.add(cbox(H((0, -0.115, 0.015)), (0.19, 0.085, 0.04), 0.035), "Creme", rigid("Head"))  # bajoues
    p.add(cbox(H((0, -0.06, 0.065)), (0.026, 0.02, 0.012), 0.008), "Rose", rigid("Head"))
    p.add(cbox(H((0, -0.115, 0.058)), (0.024, 0.028, 0.008), 0.004), "Blanc", rigid("Head"))  # dents
    for s in (1, -1):
        p.add(cbox(H((s * 0.2, -0.06, 0.06)), (0.035, 0.02, 0.006), 0.006), "Rose", rigid("Head"))
        bone = "EarL" if s > 0 else "EarR"
        c = np.array([s * 0.19, TOP_Y + 0.03, -0.03])
        p.add(cbox(c, (0.07, 0.065, 0.03), 0.03, rot(0, 0, -s * 15)), "Caramel", rigid(bone))
        p.add(cbox(c + [0, 0, 0.028], (0.04, 0.04, 0.008), 0.012, rot(0, 0, -s * 15)), "Rose", rigid(bone))
    yeux(p, h=0.046, w=0.04, incl=0, y=0.03)
    foulard(p, "Bandana")
    p.add(cbox((0, 0.64, -0.215), (0.04, 0.035, 0.04), 0.018), "Caramel", w_tail)
    return p


def nova():
    p = Perso("Nova", {"Lavande": (184, 164, 220), "Pale": (236, 230, 246), "Branchie": (236, 132, 162),
                       "Jaune": (242, 200, 76), "Oeil": (30, 24, 40), "Blanc": (255, 255, 255), "Rose": (240, 160, 180)})
    corps_commun(p, dict(corps="Lavande", ventre="Pale", tete="Lavande", bras="Lavande", main="Lavande",
                         cuisse="Lavande", mollet="Lavande", pied="Pale"))
    p.add(cbox(H((0, -0.115, 0.01)), (0.08, 0.008, 0.01), 0.003), "Oeil", rigid("Head"))  # sourire
    for s in (1, -1):
        p.add(cbox(H((s * 0.075, -0.105, 0.012)), (0.012, 0.012, 0.008), 0.003), "Oeil", rigid("Head"))
        p.add(cbox(H((s * 0.2, -0.085, 0.004)), (0.04, 0.02, 0.008), 0.007), "Rose", rigid("Head"))
    yeux(p, h=0.04, w=0.04, x=0.13, y=0.01, incl=0)
    for s, bone in ((1, "EarL"), (-1, "EarR")):  # branchies : 3 tiges par côté
        for k, (dy, a) in enumerate(((0.16, 35), (0.05, 5), (-0.06, -25))):
            base = np.array([s * (HEAD_H[0] + 0.0), HEAD_C[1] + dy, -0.02])
            R = rot(0, 0, -s * (90 - a))
            p.add(cbox(base + R @ np.array([0, 0.09, 0]), (0.022, 0.095, 0.022), 0.008, R), "Branchie", rigid("Head" if k else bone))
            for j in (0.06, 0.13):
                for t in (1, -1):
                    q = base + R @ np.array([t * 0.03, j, 0])
                    p.add(cbox(q, (0.02, 0.012, 0.016), 0.005, R @ rot(0, 0, t * 35)), "Branchie", rigid("Head" if k else bone))
    foulard(p, "Jaune", noeud="noeud")
    tp = [(0, 0.62, -0.12), (0, 0.6, -0.28), (0, 0.6, -0.44), (0, 0.63, -0.58)]
    p.add(orient_path(sweep(tp, [0.11, 0.1, 0.075, 0.02], profile=CP, ref=(1, 0, 0), sx=0.45, sy=1.4), tp), "Lavande", w_tail)
    fp = [(0, 0.72, -0.18), (0, 0.73, -0.36), (0, 0.70, -0.56)]
    p.add(orient_path(sweep(fp, [0.05, 0.05, 0.02], profile=CP, ref=(1, 0, 0), sx=0.25, sy=1.0), fp), "Branchie", w_tail)
    return p


# ---------------------------------------------------------------- boomerangs
W, T, C = 0.055, 0.017, 0.011
PROF = [(W, T - C), (W - C, T), (-W + C, T), (-W, T - C), (-W, -T + C), (-W + C, -T), (W - C, -T), (W, -T + C)]


def profil(w, t=T, c=C):
    return [(w, t - c), (w - c, t), (-w + c, t), (-w, t - c), (-w, -t + c), (-w + c, -t), (w - c, -t), (w, -t + c)]


def bande(out, pts, colfn, prof=PROF, y=0.0, ws=None):
    Q = np.array([[p[0], y, p[1]] for p in pts])
    segs, caps = profile_sweep(pts, prof, y=y, wscale=ws)
    n = len(segs)
    for i, sg in enumerate(segs):
        out.append((orient_path(sg, Q), colfn(i, n)))
    out.append((orient_dir(caps[0], Q[0] - Q[1]), colfn(0, n)))
    out.append((orient_dir(caps[1], Q[-1] - Q[-2]), colfn(n - 1, n)))


def disque(out, c2, r, mat, h=T * 1.15, seg=8):
    path = [(c2[0], -h, c2[1]), (c2[0], h, c2[1])]
    t = sweep(path, [r, r], seg=seg, ref=(1, 0, 0), phase=0.5, caps=False)
    out.append((orient_path(t, path), mat))
    ang = (np.arange(seg) + 0.5) / seg * 2 * np.pi
    for yy, d in ((h, 1), (-h, -1)):
        ring = np.column_stack([c2[0] + r * np.cos(ang), np.full(seg, yy), c2[1] + r * np.sin(ang)])
        ctr = np.array([c2[0], yy, c2[1]])
        cap = np.array([[ctr, ring[j], ring[(j + 1) % seg]] for j in range(seg)])
        out.append((orient_dir(cap, (0, d, 0)), mat))


def liseres(out, pts, mat, w=0.007):
    sp = [(w, 0.004), (-w, 0.004), (-w, -0.004), (w, -0.004)]
    for v in (T - 0.001, -T + 0.001):
        bande(out, pts, lambda i, n: mat, prof=sp, y=v)


def b_eclair():
    out = []
    pts = np.array([(-0.28, -0.10), (-0.15, 0.07), (-0.05, -0.03), (0.05, 0.09), (0.15, -0.01), (0.28, 0.11)]) - [0, 0.02]
    bande(out, pts, lambda i, n: "Jaune" if i in (0, n - 1) else "Bleu")
    liseres(out, pts[1:-1], "Jaune")
    return out, pts[0], {"Bleu": (92, 182, 222), "Jaune": (244, 200, 72)}


def b_classico():
    out = []
    pts = densify([(-0.27, -0.07), (0, 0.13), (0.27, -0.07)], 6)
    band = lambda i, n: "Saumon" if i in (1, n - 2) else "Bois"
    bande(out, pts, band, prof=profil(0.062))
    return out, pts[0], {"Bois": (204, 162, 102), "Saumon": (232, 128, 98)}


def b_croissant():
    out = []
    a = np.linspace(np.radians(200), np.radians(340), 11)
    pts = np.column_stack([0.27 * np.cos(a), 0.27 * np.sin(a) + 0.17])
    ws = np.interp(np.linspace(0, 1, len(pts)), [0, 0.5, 1], [0.75, 1.15, 0.75])
    bande(out, pts, lambda i, n: "Lavande" if i in (0, n - 1) else "Lune", ws=ws)
    for k in (3, 7):
        disque(out, pts[k] + [0, 0.0], 0.016, "Lavande", h=T * 1.08, seg=6)
    return out, pts[0], {"Lune": (236, 222, 150), "Lavande": (170, 150, 206)}


def b_nuage():
    out = []
    for k in range(3):
        a = np.radians(90 + 120 * k)
        d = np.array([np.cos(a), np.sin(a)])
        pts = np.array([d * 0.0, d * 0.13, d * 0.21])
        bande(out, pts, lambda i, n: "Lilas", prof=profil(0.05))
        disque(out, d * 0.22, 0.062, "Lilas", seg=8)
        for j in (0.08, 0.17):
            disque(out, d * j, 0.018, "Or", h=T * 1.25, seg=6)
    disque(out, (0, 0), 0.06, "Lilas", seg=8)
    d0 = np.array([np.cos(np.radians(210)), np.sin(np.radians(210))]) * 0.24
    return out, d0, {"Lilas": (206, 178, 226), "Or": (222, 180, 84)}


def b_spirale():
    out = []
    t = np.linspace(0, 1, 26)
    a = np.radians(30) + t * np.radians(470)
    r = 0.27 - t * 0.2
    pts = np.column_stack([r * np.cos(a), r * np.sin(a)])
    ws = np.interp(t, [0, 0.8, 1], [1.05, 0.8, 0.6])
    bande(out, pts, lambda i, n: "Corail", ws=ws)
    sp = [(0.012, 0.004), (-0.012, 0.004), (-0.012, -0.004), (0.012, -0.004)]
    for v in (T - 0.001, -T + 0.001):
        bande(out, pts[1:-3], lambda i, n: "Creme", prof=sp, y=v)
    return out, pts[0], {"Corail": (238, 116, 100), "Creme": (250, 236, 214)}


def b_etoile():
    out = []
    for k in range(4):
        a = np.radians(45 + 90 * k)
        d = np.array([np.cos(a), np.sin(a)])
        pts = np.array([d * 0.0, d * 0.1, d * 0.2])
        bande(out, pts, lambda i, n: "Etoile", prof=profil(0.055), ws=[1.25, 0.8, 0.45])
        disque(out, d * 0.215, 0.045, "Turquoise", seg=8)
    disque(out, (0, 0), 0.04, "Violet", h=T * 1.25, seg=8)
    d0 = np.array([np.cos(np.radians(225)), np.sin(np.radians(225))]) * 0.22
    return out, d0, {"Etoile": (242, 200, 76), "Turquoise": (130, 206, 200), "Violet": (150, 110, 180)}


DUOS = [
    ("Mochi", mochi, "Classico", b_classico),
    ("Capitaine_Moustache", capitaine, "Croissant_Lunaire", b_croissant),
    ("Pixel", pixel, "Eclair", b_eclair),
    ("Nougat", nougat, "Nuage", b_nuage),
    ("Biscotte", biscotte, "Spirale", b_spirale),
    ("Nova", nova, "Etoile", b_etoile),
]


# ---------------------------------------------------------------- export
def mesh_from(g, name, items, colors, skinned):
    by = {}
    for tris, mat, wf in items:
        by.setdefault(mat, []).append((tris, wf))
    prims = []
    for mat, L in by.items():
        ps = [B.flat_prim(g, tris, mat, wf) if skinned else B.flat_prim(g, tris, mat) for tris, wf in L]
        prim = {"pos": np.concatenate([p["pos"] for p in ps]), "nrm": np.concatenate([p["nrm"] for p in ps]),
                "mat": g.material(mat, colors[mat])}
        if skinned:
            prim["joints"] = np.concatenate([p["joints"] for p in ps]); prim["weights"] = np.concatenate([p["weights"] for p in ps])
        prims.append(prim)
    return g.mesh(name, prims), sum(len(p["pos"]) for p in prims) // 3


def boom_mesh(g, nom, bfun):
    parts, grip, cols = bfun()
    B.COL.update(cols)
    mid, n = mesh_from(g, nom, [(t, m, None) for t, m in parts], cols, False)
    allp = np.concatenate([t.reshape(-1, 3) for t, _ in parts])
    centre = (allp.min(0) + allp.max(0)) / 2
    return mid, n, np.array([grip[0], 0, grip[1]]), centre


def grip_transform(gp, centre):
    a = centre - gp; a[1] = 0; a /= np.linalg.norm(a)
    b = np.array([0, 1.0, 0]); c = np.cross(a, b)
    ex = np.array([0, 0.50, 0.87]); ex /= np.linalg.norm(ex)
    ey = np.array([-1.0, 0, 0]); ez = np.cross(ex, ey)
    Rn = B.Rh.T @ np.column_stack([ex, ey, ez]) @ np.column_stack([a, b, c]).T
    return B.matq(Rn), (-(Rn @ (gp + 0.035 * a))).tolist()


def export_perso(p, bnom, bfun, path):
    g = GLB()
    for k, v in p.col.items():
        B.COL[k] = v
    mesh, ntri = mesh_from(g, p.nom.replace(" ", "_") + "_Corps", p.parts, p.col, True)
    node_of = {}
    for name, parent, _ in BONES:
        local = BPOS[name] - (BPOS[parent] if parent else 0)
        node_of[name] = g.node(name=name, translation=[float(x) for x in local])
    for name, parent, _ in BONES:
        if parent:
            g.g["nodes"][node_of[parent]].setdefault("children", []).append(node_of[name])
    bm, bn, gp, centre = boom_mesh(g, bnom, bfun)
    q, t = grip_transform(gp, centre)
    boom_node = g.node(name="BoomerangEnMain", mesh=bm, rotation=q.tolist(), translation=t)
    g.g["nodes"][node_of["BoomerangSocket"]]["children"] = [boom_node]
    ibm = []
    for name, _, _ in BONES:
        m = np.eye(4); m[:3, 3] = -BPOS[name]
        ibm.append(m.T.reshape(-1))
    g.g["skins"] = [{"name": "Armature", "joints": [node_of[b[0]] for b in BONES],
                     "inverseBindMatrices": g.accessor(np.array(ibm, np.float32), FLOAT, "MAT4"), "skeleton": node_of["Hips"]}]
    body = g.node(name=p.nom.replace(" ", "_") + "_Corps", mesh=mesh, skin=0)
    root = g.node(name=p.nom.replace(" ", "_"), children=[node_of["Hips"], body],
                  extras={"hitbox_capsule": HITBOX, "boomerang": bnom})
    g.g["scenes"][0]["nodes"] = [root]
    anims = []
    for cname, dur, loop, f in B.CLIPS:
        n = int(round(dur * 30)) + 1
        tacc = g.accessor(np.linspace(0, dur, n).astype(np.float32), FLOAT, "SCALAR", minmax=True)
        frames = [f((i / (n - 1)) % 1.0 if loop else i / (n - 1)) for i in range(n)]
        if loop:
            frames[-1] = frames[0]
        samplers, channels = [], []
        for bname, _, _ in BONES:
            qs = np.array([B.qe(*fr.get(bname, [0, 0, 0])) for fr in frames])
            for i in range(1, len(qs)):
                if np.dot(qs[i], qs[i - 1]) < 0:
                    qs[i] = -qs[i]
            if np.allclose(qs, [0, 0, 0, 1], atol=1e-6):
                continue
            samplers.append({"input": tacc, "output": g.accessor(qs.astype(np.float32), FLOAT, "VEC4"), "interpolation": "LINEAR"})
            channels.append({"sampler": len(samplers) - 1, "target": {"node": node_of[bname], "path": "rotation"}})
        hp = np.array([BPOS["Hips"] + np.array(fr.get("hips", [0, 0, 0])) for fr in frames], np.float32)
        samplers.append({"input": tacc, "output": g.accessor(hp, FLOAT, "VEC3"), "interpolation": "LINEAR"})
        channels.append({"sampler": len(samplers) - 1, "target": {"node": node_of["Hips"], "path": "translation"}})
        if cname == "Lancer":
            sc = np.array([[fr.get("boom", 1)] * 3 for fr in frames], np.float32)
            samplers.append({"input": tacc, "output": g.accessor(sc, FLOAT, "VEC3"), "interpolation": "STEP"})
            channels.append({"sampler": len(samplers) - 1, "target": {"node": boom_node, "path": "scale"}})
        anims.append({"name": cname, "samplers": samplers, "channels": channels})
    g.g["animations"] = anims
    g.save(path)
    return ntri


def export_boom(bnom, bfun, path):
    g = GLB()
    m, n, _, centre = boom_mesh(g, bnom, bfun)
    g.g["scenes"][0]["nodes"] = [g.node(name=bnom, mesh=m, translation=(-centre * [1, 0, 1]).tolist())]
    g.save(path)
    return n


if __name__ == "__main__":
    import os, json
    os.makedirs("out2", exist_ok=True)
    stats = []
    for pn, pf, bn, bf in DUOS:
        p = pf()
        nt = export_perso(p, bn, bf, f"out2/{pn}.glb")
        nb = export_boom(bn, bf, f"out2/{bn}.glb")
        stats.append((pn, nt, bn, nb))
        print(pn, nt, bn, nb)
    json.dump(stats, open("out2/stats.json", "w"))
