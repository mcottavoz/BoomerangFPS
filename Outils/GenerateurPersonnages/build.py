"""Génère Pixel (renard) et Éclair (boomerang) en GLB : low-poly, rig Humanoid, 7 animations."""
import numpy as np
from geo import rot, xf, sphere, ellipsoid, cone, torus, sweep, fix_winding, profile_sweep
from glb import GLB, FLOAT

# ---------------------------------------------------------------- palette
COL = {
    "Fourrure": (226, 122, 58),
    "Creme": (246, 232, 208),
    "Brun": (74, 46, 36),
    "Foulard": (38, 150, 142),
    "Oeil": (34, 26, 24),
    "Blanc": (255, 255, 255),
    "Truffe": (46, 30, 28),
    "Bleu": (92, 182, 222),
    "BleuFonce": (58, 132, 178),
    "Jaune": (244, 200, 72),
}


def orient_path(tris, path):
    """Oriente les triangles vers l'extérieur du chemin le plus proche."""
    P = np.asarray(path, float)
    c = tris.mean(1)
    # point le plus proche sur la polyligne
    best = None
    for i in range(len(P) - 1):
        a, b = P[i], P[i + 1]
        ab = b - a
        t = np.clip(((c - a) @ ab) / (ab @ ab), 0, 1)
        q = a + t[:, None] * ab
        d = np.linalg.norm(c - q, axis=1)
        if best is None:
            best, bq = d, q
        else:
            m = d < best
            best = np.where(m, d, best); bq = np.where(m[:, None], q, bq)
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    bad = (n * (c - bq)).sum(1) < 0
    tris = tris.copy(); tris[bad] = tris[bad][:, ::-1]
    return tris


# ---------------------------------------------------------------- squelette
# (nom, parent, position monde en pose de liaison — T-pose, face +Z, gauche = +X)
BONES = [
    ("Hips", None, (0, 0.66, 0)),
    ("Spine", "Hips", (0, 0.76, 0)),
    ("Chest", "Spine", (0, 0.88, 0)),
    ("Neck", "Chest", (0, 1.01, 0)),
    ("Head", "Neck", (0, 1.07, 0)),
    ("EarL", "Head", (0.145, 1.425, -0.01)),
    ("EarR", "Head", (-0.145, 1.425, -0.01)),
    ("LeftUpperArm", "Chest", (0.17, 0.95, 0)),
    ("LeftLowerArm", "LeftUpperArm", (0.36, 0.95, 0)),
    ("LeftHand", "LeftLowerArm", (0.52, 0.95, 0)),
    ("RightUpperArm", "Chest", (-0.17, 0.95, 0)),
    ("RightLowerArm", "RightUpperArm", (-0.36, 0.95, 0)),
    ("RightHand", "RightLowerArm", (-0.52, 0.95, 0)),
    ("BoomerangSocket", "RightHand", (-0.565, 0.95, 0.0)),
    ("LeftUpperLeg", "Hips", (0.12, 0.62, 0)),
    ("LeftLowerLeg", "LeftUpperLeg", (0.12, 0.36, 0)),
    ("LeftFoot", "LeftLowerLeg", (0.12, 0.10, 0)),
    ("LeftToes", "LeftFoot", (0.12, 0.035, 0.12)),
    ("RightUpperLeg", "Hips", (-0.12, 0.62, 0)),
    ("RightLowerLeg", "RightUpperLeg", (-0.12, 0.36, 0)),
    ("RightFoot", "RightLowerLeg", (-0.12, 0.10, 0)),
    ("RightToes", "RightFoot", (-0.12, 0.035, 0.12)),
    ("Tail1", "Hips", (0, 0.66, -0.15)),
    ("Tail2", "Tail1", (0, 0.72, -0.32)),
    ("Tail3", "Tail2", (0, 0.84, -0.46)),
]
BI = {b[0]: i for i, b in enumerate(BONES)}
BPOS = {b[0]: np.array(b[2], float) for b in BONES}


def chain(s, bones, splits, h):
    """Poids lissés le long d'un axe scalaire s (croissant) : bones[i] entre splits[i-1] et splits[i]."""
    n = len(s)
    J = np.zeros((n, 4), int); W = np.zeros((n, 4))
    for v in range(n):
        x = s[v]
        k = int(np.searchsorted(splits, x))
        J[v, 0] = BI[bones[k]]; W[v, 0] = 1
        for i, sp in enumerate(splits):
            if abs(x - sp) < h[i]:
                t = (x - (sp - h[i])) / (2 * h[i])
                t = t * t * (3 - 2 * t)
                J[v, :2] = [BI[bones[i]], BI[bones[i + 1]]]
                W[v, :2] = [1 - t, t]
    return J, W


def rigid(bone):
    return lambda p: (np.tile([BI[bone], 0, 0, 0], (len(p), 1)), np.tile([1.0, 0, 0, 0], (len(p), 1)))


def w_torso(p):
    return chain(p[:, 1], ["Hips", "Spine", "Chest", "Neck", "Head"], [0.72, 0.85, 0.99, 1.06], [0.05, 0.05, 0.04, 0.012])


def w_arm(side):
    S = "Left" if side > 0 else "Right"
    return lambda p: chain(side * p[:, 0], [S + "UpperArm", S + "LowerArm", S + "Hand"], [0.365, 0.495], [0.05, 0.03])


def w_leg(side):
    S = "Left" if side > 0 else "Right"
    return lambda p: chain(-p[:, 1], [S + "UpperLeg", S + "LowerLeg", S + "Foot"], [-0.37, -0.13], [0.06, 0.03])


def w_tail(p):
    return chain(-p[:, 2], ["Tail1", "Tail2", "Tail3"], [0.31, 0.45], [0.05, 0.05])


# ---------------------------------------------------------------- modélisation du renard
parts = []  # (tris, matériau, fonction de poids)


def add(tris, mat, wf):
    parts.append((tris, mat, wf))


# Corps : forme de poire trapue, un peu plus large que profond
ty = [0.50, 0.56, 0.66, 0.78, 0.89, 0.97, 1.03, 1.075]
tr = [0.06, 0.20, 0.245, 0.248, 0.228, 0.18, 0.12, 0.055]
path = [(0, y, 0) for y in ty]
add(orient_path(sweep(path, tr, seg=10, ref=(1, 0, 0), sy=0.86, phase=0.5), path), "Fourrure", w_torso)
add(fix_winding(ellipsoid((0, 0.775, 0.105), (0.165, 0.205, 0.125), 9, 6), (0, 0.775, 0.105)), "Creme", w_torso)

# Tête (modélisée autour d'un centre de référence, puis agrandie de 12 %)
HC0 = np.array([0, 1.42, 0.0]); HC = np.array([0, 1.27, 0.0]); HS = 1.12
def H(t):
    return (t - HC0) * HS + HC
def hp(p):
    return (np.asarray(p, float) - HC0) * HS + HC
add(fix_winding(H(ellipsoid(HC0, (0.25, 0.215, 0.215), 10, 7)), HC), "Fourrure", rigid("Head"))
c0 = (0, 1.355, 0.085)
add(fix_winding(H(ellipsoid(c0, (0.175, 0.105, 0.15), 9, 6)), hp(c0)), "Creme", rigid("Head"))
mz = (0, 1.36, 0.19)
add(fix_winding(H(ellipsoid(mz, (0.085, 0.07, 0.11), 8, 5, rot(-8, 0, 0))), hp(mz)), "Creme", rigid("Head"))
nz = (0, 1.385, 0.292)
add(fix_winding(H(ellipsoid(nz, (0.034, 0.026, 0.026), 6, 4)), hp(nz)), "Truffe", rigid("Head"))
for s in (1, -1):
    c = (s * 0.225, 1.355, 0.04)
    add(fix_winding(H(xf(cone(5, 0.05, 0.095), (1, 1, 0.55), rot(0, 0, -s * 110), c)), hp(c)), "Creme", rigid("Head"))
for s in (1, -1):
    c = np.array([s * 0.092, 1.455, 0.192])
    R = rot(-8, s * 24, s * 12)
    add(fix_winding(H(ellipsoid(c, (0.036, 0.042, 0.018), 8, 5, R)), hp(c)), "Oeil", rigid("Head"))
    hc = c + R @ np.array([-s * 0.010, 0.014, 0.016])
    add(fix_winding(H(ellipsoid(hc, (0.010, 0.010, 0.006), 6, 4)), hp(hc)), "Blanc", rigid("Head"))
    bc = c + np.array([s * 0.008, 0.062, 0.004])
    add(fix_winding(H(ellipsoid(bc, (0.034, 0.008, 0.010), 6, 3, rot(-10, s * 24, s * 12))), hp(bc)), "Brun", rigid("Head"))

# Oreilles : pyramides aplaties, intérieur crème, pointes brunes
for s, bone in ((1, "EarL"), (-1, "EarR")):
    base = BPOS[bone]
    R = rot(-6, 0, -s * 16)
    k_ = 1.1
    o = xf(cone(6, 0.09 * k_, 0.25 * k_), (1, 1, 0.42), R, base)
    add(fix_winding(o, base + R @ np.array([0, 0.08, 0])), "Fourrure", rigid(bone))
    inner = xf(cone(5, 0.055 * k_, 0.17 * k_), (1, 1, 0.25), R, base + R @ np.array([0, 0.005, 0.03]))
    add(fix_winding(inner, base + R @ np.array([0, 0.05, -0.02])), "Creme", rigid(bone))
    tip = xf(cone(6, 0.036 * k_, 0.09 * k_), (1, 1, 0.47), R, base + R @ np.array([0, 0.165 * k_, 0]))
    add(fix_winding(tip, base + R @ np.array([0, 0.21, 0])), "Brun", rigid(bone))

# Foulard + nœud triangulaire
add(fix_winding(xf(torus(0.14, 0.046, 12, 5), (1, 1, 0.9), rot(10, 0, 0), (0, 1.035, 0.01)), (0, 1.035, 0.01)), "Foulard", w_torso)
add(fix_winding(xf(cone(3, 0.08, 0.17), (1, 1, 0.35), rot(180 + 14, 0, 0), (0, 1.02, 0.155)), (0, 0.95, 0.16)), "Foulard", w_torso)

# Bras (tube continu, poids lissés au coude) + mains brunes
for s in (1, -1):
    ap = [(s * x, 0.95, 0) for x in (0.10, 0.19, 0.28, 0.365, 0.43, 0.505)]
    ar = [0.074, 0.074, 0.068, 0.064, 0.06, 0.056]
    add(orient_path(sweep(ap, ar, seg=7, ref=(0, 1, 0), phase=0.5), ap), "Fourrure", w_arm(s))
    hc = (s * 0.55, 0.95, 0.005)
    add(fix_winding(ellipsoid(hc, (0.068, 0.07, 0.072), 7, 5), hc), "Brun", w_arm(s))

# Jambes : cuisse rousse, chaussette brune, pied allongé
for s in (1, -1):
    lp = [(s * 0.12, y, 0) for y in (0.66, 0.54, 0.43, 0.33, 0.25)]
    add(orient_path(sweep(lp, [0.10, 0.098, 0.09, 0.084, 0.08], seg=8, ref=(1, 0, 0)), lp), "Fourrure", w_leg(s))
    lp2 = [(s * 0.12, y, 0) for y in (0.28, 0.21, 0.12, 0.08)]
    add(orient_path(sweep(lp2, [0.086, 0.08, 0.076, 0.058], seg=8, ref=(1, 0, 0)), lp2), "Brun", w_leg(s))
    fc = np.array([s * 0.12, 0.058, 0.05])
    S = "Left" if s > 0 else "Right"
    add(fix_winding(ellipsoid(fc, (0.085, 0.06, 0.135), 8, 5), fc), "Brun", rigid(S + "Foot"))

# Queue touffue : roux puis bout crème
tp = np.array([(0, 0.65, -0.11), (0, 0.68, -0.23), (0, 0.74, -0.35), (0, 0.83, -0.45),
               (0, 0.93, -0.51), (0, 1.02, -0.52), (0, 1.08, -0.49)])
trad = [0.05, 0.12, 0.155, 0.16, 0.14, 0.09, 0.02]
k = 4
add(orient_path(sweep(tp[:k + 1], trad[:k + 1], seg=8, ref=(1, 0, 0), caps=False), tp), "Fourrure", w_tail)
add(orient_path(sweep(tp[k:], [trad[k] * 1.03] + trad[k + 1:], seg=8, ref=(1, 0, 0)), tp), "Creme", w_tail)


# ---------------------------------------------------------------- boomerang Éclair
def orient_dir(tris, d):
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    bad = (n @ np.asarray(d, float)) < 0
    tris = tris.copy(); tris[bad] = tris[bad][:, ::-1]
    return tris


def eclair_parts():
    w, t, c = 0.055, 0.017, 0.011
    prof = [(w, t - c), (w - c, t), (-w + c, t), (-w, t - c), (-w, -t + c), (-w + c, -t), (w - c, -t), (w, -t + c)]
    pts = np.array([(-0.28, -0.10), (-0.15, 0.07), (-0.05, -0.03), (0.05, 0.09), (0.15, -0.01), (0.28, 0.11)]) - [0, 0.02]
    P3 = np.array([[p[0], 0, p[1]] for p in pts])
    out = []
    def put(pp, pr, y, colfn):
        Q = np.array([[p[0], y, p[1]] for p in pp])
        segs, caps = profile_sweep(pp, pr, y=y)
        for i, sg in enumerate(segs):
            out.append((orient_path(sg, Q), colfn(i, len(segs))))
        out.append((orient_dir(caps[0], Q[0] - Q[1]), colfn(0, len(segs))))
        out.append((orient_dir(caps[1], Q[-1] - Q[-2]), colfn(len(segs) - 1, len(segs))))
    put(pts, prof, 0.0, lambda i, n: "Jaune" if i in (0, n - 1) else "Bleu")
    sp = [(0.007, 0.004), (-0.007, 0.004), (-0.007, -0.004), (0.007, -0.004)]
    for v in (t - 0.001, -t + 0.001):
        put(pts[1:-1], sp, v, lambda i, n: "Jaune")
    return out


# ---------------------------------------------------------------- quaternions et animations
def qaxis(ax, deg):
    a = np.radians(deg) / 2
    v = np.zeros(3); v["xyz".index(ax)] = np.sin(a)
    return np.array([v[0], v[1], v[2], np.cos(a)])


def qmul(a, b):
    x1, y1, z1, w1 = a; x2, y2, z2, w2 = b
    return np.array([w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
                     w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2,
                     w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2,
                     w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2])


def qe(x=0, y=0, z=0):
    return qmul(qaxis("x", x), qmul(qaxis("y", y), qaxis("z", z)))


S2 = lambda x: np.sin(2 * np.pi * x)
C2 = lambda x: np.cos(2 * np.pi * x)

# Pose de repos (bras le long du corps, coudes légèrement pliés)
REST = {"LeftUpperArm": (0, 0, -72), "RightUpperArm": (0, 0, 72),
        "LeftLowerArm": (0, -12, 0), "RightLowerArm": (0, 12, 0),
        "LeftHand": (0, 0, -6), "RightHand": (0, 0, 6), "Tail1": (18, 0, 0), "Tail2": (8, 0, 0)}


def pose(**kw):
    p = {k: list(v) for k, v in REST.items()}
    for k, v in kw.items():
        if k in ("hips", "boom"):
            p[k] = v
            continue
        base = p.get(k, [0, 0, 0])
        p[k] = [base[i] + v[i] for i in range(3)]
    return p


def smooth(t):
    return t * t * (3 - 2 * t)


def keyed(keys):
    """keys : liste (temps 0..1, pose). Interpolation douce entre poses."""
    def f(u):
        for i in range(len(keys) - 1):
            t0, p0 = keys[i]; t1, p1 = keys[i + 1]
            if t0 <= u <= t1:
                a = smooth((u - t0) / (t1 - t0)) if t1 > t0 else 1
                out = {}
                for k in set(p0) | set(p1):
                    if k == "boom":
                        out[k] = p0.get(k, 1) if a < 0.5 else p1.get(k, 1)
                        continue
                    d = [0, 0, 0] if k != "hips" else [0, 0, 0]
                    v0 = p0.get(k, d); v1 = p1.get(k, d)
                    out[k] = [v0[j] + (v1[j] - v0[j]) * a for j in range(3)]
                return out
        return keys[-1][1]
    return f


def tail_wag(p, u, amp=12, freq=1, up=0):
    for i, b in enumerate(("Tail1", "Tail2", "Tail3")):
        v = p.get(b, [0, 0, 0])
        p[b] = [v[0] + up * (1 - 0.3 * i), v[1] + amp * (1 + 0.35 * i) * S2(freq * u - 0.09 * i), v[2]]
    return p


def idle(u):
    p = pose(Chest=(2 * S2(u), 0, 0), Spine=(1.5 * S2(u), 0, 0),
             Head=(-1.5 * S2(u), 5 * S2(u * 0.5 + 0.1), 2 * S2(u)),
             LeftUpperArm=(3 * S2(u), 0, 2.5 * S2(u)), RightUpperArm=(3 * S2(u), 0, -2.5 * S2(u)),
             EarL=(0, 0, -14 * np.exp(-((u - 0.62) / 0.035) ** 2)),
             hips=[0, 0.006 * S2(u * 2), 0])
    return tail_wag(p, u, 10)


def course(u):
    ph = u
    sL, sR = S2(ph), S2(ph + 0.5)
    bend = lambda x: 18 + 55 * max(0.0, -C2(x))
    p = pose(Hips=(0, 8 * sL, 0), Spine=(9, -6 * sL, 0), Chest=(4, -6 * sL, 0), Head=(-8, 4 * sL, 0),
             LeftUpperLeg=(-38 * sL, 0, 0), RightUpperLeg=(-38 * sR, 0, 0),
             LeftLowerLeg=(bend(ph), 0, 0), RightLowerLeg=(bend(ph + 0.5), 0, 0),
             LeftFoot=(-10 * sL, 0, 0), RightFoot=(-10 * sR, 0, 0),
             LeftUpperArm=(34 * sL, 0, 10), RightUpperArm=(34 * sR, 0, -10),
             LeftLowerArm=(0, -45, 0), RightLowerArm=(0, 45, 0),
             EarL=(-12, 0, 0), EarR=(-12, 0, 0),
             hips=[0, -0.035 + 0.045 * abs(S2(ph)), 0])
    return tail_wag(p, u, 9, 2, up=22)


def saut_keys():
    base = pose()
    crouch = pose(LeftUpperLeg=(-45, 0, 0), RightUpperLeg=(-45, 0, 0), LeftLowerLeg=(75, 0, 0), RightLowerLeg=(75, 0, 0),
                  LeftFoot=(-30, 0, 0), RightFoot=(-30, 0, 0), Spine=(14, 0, 0), Head=(-10, 0, 0),
                  LeftUpperArm=(30, 0, 0), RightUpperArm=(30, 0, 0), hips=[0, -0.14, 0.02], Tail1=(-10, 0, 0))
    push = pose(LeftFoot=(25, 0, 0), RightFoot=(25, 0, 0), Spine=(-4, 0, 0), Head=(-8, 0, 0),
                LeftUpperArm=(-50, 0, 40), RightUpperArm=(-50, 0, -40), hips=[0, 0.22, 0], EarL=(-15, 0, 0), EarR=(-15, 0, 0))
    air = pose(LeftUpperLeg=(-55, 0, 0), RightUpperLeg=(-30, 0, 0), LeftLowerLeg=(80, 0, 0), RightLowerLeg=(60, 0, 0),
               Spine=(6, 0, 0), LeftUpperArm=(-20, 0, 45), RightUpperArm=(-20, 0, -45),
               LeftLowerArm=(0, -30, 0), RightLowerArm=(0, 30, 0), hips=[0, 0.42, 0], Tail1=(30, 0, 0), EarL=(-25, 0, 0), EarR=(-25, 0, 0))
    land = pose(LeftUpperLeg=(-40, 0, 0), RightUpperLeg=(-40, 0, 0), LeftLowerLeg=(70, 0, 0), RightLowerLeg=(70, 0, 0),
                LeftFoot=(-30, 0, 0), RightFoot=(-30, 0, 0), Spine=(16, 0, 0), Head=(-8, 0, 0),
                LeftUpperArm=(10, 0, 25), RightUpperArm=(10, 0, -25), hips=[0, -0.12, 0.02])
    return [(0, base), (0.18, crouch), (0.30, push), (0.52, air), (0.74, land), (1.0, base)]


def lancer_keys():
    base = pose()
    wind = pose(Chest=(-6, -32, 0), Spine=(-4, -12, 0), Head=(4, 30, 0),
                RightUpperArm=(-40, 0, -152), RightLowerArm=(0, -55, 0), RightHand=(0, 0, -15),
                LeftUpperArm=(-50, 0, 25), LeftLowerArm=(0, -20, 0),
                LeftUpperLeg=(-15, 0, 0), RightUpperLeg=(12, 0, 0), LeftLowerLeg=(15, 0, 0),
                hips=[0, -0.03, -0.02], EarL=(-10, 0, 0), EarR=(-10, 0, 0))
    rel = pose(Chest=(10, 26, 0), Spine=(10, 12, 0), Head=(-10, -18, 0),
               RightUpperArm=(-110, 0, 13), RightLowerArm=(0, 4, 0), RightHand=(0, 0, 10),
               LeftUpperArm=(25, 0, 10), LeftLowerArm=(0, -40, 0),
               LeftUpperLeg=(-25, 0, 0), RightUpperLeg=(18, 0, 0), LeftLowerLeg=(20, 0, 0), RightLowerLeg=(10, 0, 0),
               hips=[0, -0.05, 0.04])
    follow = pose(Chest=(16, 34, 0), Spine=(12, 14, 0), Head=(-12, -26, 0),
                  RightUpperArm=(-65, 0, 28), RightLowerArm=(0, 15, 0),
                  LeftUpperArm=(30, 0, 5), LeftLowerArm=(0, -40, 0),
                  LeftUpperLeg=(-25, 0, 0), RightUpperLeg=(18, 0, 0), LeftLowerLeg=(20, 0, 0), RightLowerLeg=(12, 0, 0),
                  hips=[0, -0.06, 0.05])
    wind["boom"] = 1; rel["boom"] = 1
    follow["boom"] = 0
    catch = pose(RightUpperArm=(-100, 0, 3), RightLowerArm=(0, 35, 0), Chest=(0, -6, 0))
    catch["boom"] = 0
    catch2 = pose(RightUpperArm=(-95, 0, 3), RightLowerArm=(0, 45, 0), Chest=(0, -6, 0))
    catch2["boom"] = 1
    base2 = pose(); base2["boom"] = 1
    b0 = pose(); b0["boom"] = 1
    return [(0, b0), (0.28, wind), (0.42, rel), (0.58, follow), (0.80, catch), (0.84, catch2), (1.0, base2)]


def touche_keys():
    base = pose()
    hit = pose(Spine=(-14, 8, 0), Chest=(-12, 6, 0), Head=(-22, -10, 6),
               LeftUpperArm=(-30, 0, 35), RightUpperArm=(-30, 0, -35), LeftLowerArm=(0, -35, 0), RightLowerArm=(0, 35, 0),
               LeftUpperLeg=(8, 0, 0), RightUpperLeg=(-12, 0, 0), RightLowerLeg=(18, 0, 0),
               EarL=(25, 0, -20), EarR=(25, 0, 20), hips=[0, -0.03, -0.07])
    return [(0, base), (0.18, hit), (0.45, pose(Spine=(4, 0, 0), hips=[0, -0.01, -0.03])), (1.0, base)]


def mort_keys():
    base = pose()
    hit = pose(Spine=(-16, 0, 0), Head=(-20, 0, 0), LeftUpperArm=(-40, 0, 40), RightUpperArm=(-40, 0, -40),
               EarL=(25, 0, 0), EarR=(25, 0, 0), hips=[0, -0.02, -0.06])
    knees = pose(Hips=(-20, 0, 0), Spine=(-10, 0, 0), Head=(-15, 0, 10),
                 LeftUpperLeg=(-60, 0, 0), RightUpperLeg=(-50, 0, 0), LeftLowerLeg=(95, 0, 0), RightLowerLeg=(90, 0, 0),
                 LeftUpperArm=(-20, 0, 40), RightUpperArm=(-20, 0, -40), EarL=(30, 0, 0), EarR=(30, 0, 0),
                 hips=[0, -0.40, -0.10])
    flat = pose(Hips=(-88, 0, 0), Spine=(-4, 0, 0), Head=(10, 18, 0),
                LeftUpperLeg=(-12, 0, 6), RightUpperLeg=(-22, 0, -8), LeftLowerLeg=(20, 0, 0), RightLowerLeg=(35, 0, 0),
                LeftUpperArm=(0, 0, 55), RightUpperArm=(-10, 0, -60), LeftLowerArm=(0, -20, 0),
                EarL=(40, 0, 0), EarR=(40, 0, 0), Tail1=(-10, 30, 0), hips=[0, -0.60, -0.30])
    return [(0, base), (0.15, hit), (0.45, knees), (0.72, flat), (1.0, flat)]


def victoire(u):
    j = abs(S2(u))
    p = pose(RightUpperArm=(-10 + 6 * S2(u * 2), 0, -150), RightLowerArm=(0, 10, 0),
             LeftUpperArm=(0, 0, 90 + 50 * j), LeftLowerArm=(0, -60 * j, 0),
             Head=(-12, 10 * S2(u), 0), Chest=(-6, 0, 0),
             LeftUpperLeg=(-25 * j, 0, 0), RightUpperLeg=(-25 * j, 0, 0),
             LeftLowerLeg=(45 * j, 0, 0), RightLowerLeg=(45 * j, 0, 0),
             EarL=(-15 * j, 0, 0), EarR=(-15 * j, 0, 0),
             hips=[0, 0.10 * j, 0])
    return tail_wag(p, u, 16, 2, up=15)


CLIPS = [
    ("Idle", 2.4, True, idle),
    ("Course", 0.62, True, course),
    ("Saut", 1.0, False, keyed(saut_keys())),
    ("Lancer", 0.9, False, keyed(lancer_keys())),
    ("Touche", 0.5, False, keyed(touche_keys())),
    ("Mort", 1.5, False, keyed(mort_keys())),
    ("Victoire", 1.2, True, victoire),
]


# Prise en main : en pose de repos (bras le long du corps), l'extrémité jaune est dans le poing
# et le boomerang part vers l'avant.
def qmat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def matq(M):
    t = np.trace(M)
    if t > 0:
        s = 0.5 / np.sqrt(t + 1); return np.array([(M[2, 1] - M[1, 2]) * s, (M[0, 2] - M[2, 0]) * s, (M[1, 0] - M[0, 1]) * s, 0.25 / s])
    i = int(np.argmax(np.diag(M))); j, k = (i + 1) % 3, (i + 2) % 3
    s = 2 * np.sqrt(1 + M[i, i] - M[j, j] - M[k, k]); q = np.zeros(4)
    q[i] = 0.25 * s; q[3] = (M[k, j] - M[j, k]) / s; q[j] = (M[j, i] + M[i, j]) / s; q[k] = (M[k, i] + M[i, k]) / s
    return q


Rh = qmat(qe(*REST["RightUpperArm"])) @ qmat(qe(*REST["RightLowerArm"])) @ qmat(qe(*REST["RightHand"]))
ex = np.array([0, 0.50, 0.87]); ex /= np.linalg.norm(ex)
ey = np.array([-1.0, 0, 0]); ez = np.cross(ex, ey)
Rn = Rh.T @ np.column_stack([ex, ey, ez])
GRIP = matq(Rn)
GRIP_T = (-(Rn @ np.array([-0.255, 0, -0.11]))).tolist()


# ---------------------------------------------------------------- export
def flat_prim(g, tris, mat, wf=None):
    pos = tris.reshape(-1, 3)
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1)[:, None], 1e-12)
    nrm = np.repeat(n, 3, axis=0)
    p = {"pos": pos, "nrm": nrm, "mat": g.material(mat, COL[mat])}
    if wf:
        J, W = wf(pos)
        p["joints"], p["weights"] = J, W
    return p


def merge(plist):
    """Regroupe les parties par matériau."""
    by = {}
    for tris, mat, wf in plist:
        by.setdefault(mat, []).append((tris, wf))
    return by


def boom_mesh(g):
    prims = {}
    for tris, mat in eclair_parts():
        prims.setdefault(mat, []).append(tris)
    out = []
    for mat, L in prims.items():
        out.append(flat_prim(g, np.concatenate(L), mat))
    return g.mesh("Eclair", out)


def build_character(path):
    g = GLB()
    # matériaux
    prims = []
    for mat, L in merge(parts).items():
        pos, nrm, J, W = [], [], [], []
        for tris, wf in L:
            p = flat_prim(g, tris, mat, wf)
            pos.append(p["pos"]); nrm.append(p["nrm"]); J.append(p["joints"]); W.append(p["weights"])
        prims.append({"pos": np.concatenate(pos), "nrm": np.concatenate(nrm), "mat": g.material(mat, COL[mat]),
                      "joints": np.concatenate(J), "weights": np.concatenate(W)})
    mesh = g.mesh("Pixel_Corps", prims)

    # nœuds des os
    node_of = {}
    for name, parent, wp in BONES:
        local = BPOS[name] - (BPOS[parent] if parent else 0)
        node_of[name] = g.node(name=name, translation=[float(x) for x in local])
    for name, parent, _ in BONES:
        if parent:
            g.g["nodes"][node_of[parent]].setdefault("children", []).append(node_of[name])
    # boomerang tenu en main (nœud enfant du socket, activable depuis Unity)
    bm = boom_mesh(g)
    grip = qe(0, 0, 0)
    boom_node = g.node(name="BoomerangEnMain", mesh=bm, rotation=GRIP.tolist(), translation=GRIP_T, scale=[1, 1, 1])
    g.g["nodes"][node_of["BoomerangSocket"]].setdefault("children", []).append(boom_node)

    ibm = []
    for name, _, _ in BONES:
        m = np.eye(4); m[:3, 3] = -BPOS[name]
        ibm.append(m.T.reshape(-1))  # colonne-major
    ibm_acc = g.accessor(np.array(ibm, np.float32), FLOAT, "MAT4")
    g.g["skins"] = [{"name": "Armature", "joints": [node_of[b[0]] for b in BONES],
                     "inverseBindMatrices": ibm_acc, "skeleton": node_of["Hips"]}]
    body = g.node(name="Pixel_Corps", mesh=mesh, skin=0)
    root = g.node(name="Pixel", children=[node_of["Hips"], body])
    g.g["scenes"][0]["nodes"] = [root]

    # animations
    anims = []
    for cname, dur, loop, f in CLIPS:
        fps = 30
        n = int(round(dur * fps)) + 1
        times = np.linspace(0, dur, n).astype(np.float32)
        tacc = g.accessor(times, FLOAT, "SCALAR", minmax=True)
        frames = [f(i / (n - 1) if not loop else (i / (n - 1)) % 1.0) for i in range(n)]
        if loop:
            frames[-1] = frames[0]
        samplers, channels = [], []
        for bname, _, _ in BONES:
            qs = []
            for fr in frames:
                e = fr.get(bname, [0, 0, 0])
                qs.append(qe(*e))
            qs = np.array(qs)
            for i in range(1, len(qs)):  # continuité
                if np.dot(qs[i], qs[i - 1]) < 0:
                    qs[i] = -qs[i]
            if np.allclose(qs, [0, 0, 0, 1], atol=1e-6):
                continue
            oacc = g.accessor(qs.astype(np.float32), FLOAT, "VEC4")
            samplers.append({"input": tacc, "output": oacc, "interpolation": "LINEAR"})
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
    ntri = sum(len(p["pos"]) for p in prims) // 3
    return ntri


def build_boomerang(path):
    g = GLB()
    m = boom_mesh(g)
    n = g.node(name="Eclair", mesh=m)
    g.g["scenes"][0]["nodes"] = [n]
    g.save(path)


if __name__ == "__main__":
    import os
    os.makedirs("out", exist_ok=True)
    print("triangles Pixel :", build_character("out/Pixel.glb"))
    build_boomerang("out/Eclair.glb")
    print("ok")
