"""Primitives low-poly (triangles non indexés, ombrage plat)."""
import numpy as np


def rot(rx=0, ry=0, rz=0):
    """Matrice de rotation (degrés) : Z puis Y puis X, dans le repère parent."""
    a, b, c = np.radians([rx, ry, rz])
    X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return X @ Y @ Z


def xf(tris, scale=(1, 1, 1), R=None, t=(0, 0, 0)):
    v = tris.reshape(-1, 3) * np.asarray(scale, float)
    if R is not None:
        v = v @ R.T
    return (v + np.asarray(t, float)).reshape(-1, 3, 3)


def sphere(seg=8, rings=6, phase=0.0):
    """Sphère unité UV à facettes."""
    tris = []
    th = np.linspace(0, np.pi, rings + 1)
    for i in range(rings):
        for j in range(seg):
            p0 = (j + phase * (i % 2)) / seg * 2 * np.pi
            p1 = (j + 1 + phase * (i % 2)) / seg * 2 * np.pi
            def P(t, p):
                return np.array([np.sin(t) * np.cos(p), np.cos(t), np.sin(t) * np.sin(p)])
            a, b, c, d = P(th[i], p0), P(th[i], p1), P(th[i + 1], p1), P(th[i + 1], p0)
            if i > 0:
                tris.append([a, b, c])
            if i < rings - 1:
                tris.append([a, c, d])
    return np.array(tris)


def ellipsoid(c, r, seg=8, rings=6, R=None):
    return xf(sphere(seg, rings), r, R, c)


def cone(seg=6, r=1.0, h=1.0):
    """Cône base en y=0, pointe en y=h."""
    tris = []
    for j in range(seg):
        a0, a1 = 2 * np.pi * j / seg, 2 * np.pi * (j + 1) / seg
        p0 = np.array([r * np.cos(a0), 0, r * np.sin(a0)])
        p1 = np.array([r * np.cos(a1), 0, r * np.sin(a1)])
        tris.append([p0, np.array([0, h, 0]), p1])
        tris.append([p0, p1, np.zeros(3)])
    return np.array(tris)


def torus(R=1.0, r=0.3, seg=10, sides=5):
    tris = []
    for i in range(seg):
        for j in range(sides):
            def P(a, b):
                a, b = 2 * np.pi * a / seg, 2 * np.pi * b / sides
                return np.array([(R + r * np.cos(b)) * np.cos(a), r * np.sin(b), (R + r * np.cos(b)) * np.sin(a)])
            a, b, c, d = P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)
            tris += [[a, c, b], [a, d, c]]
    return np.array(tris)


def sweep(path, radii, seg=8, ref=(1, 0, 0), sx=1.0, sy=1.0, caps=True, phase=0.0, profile=None):
    """Tube à section elliptique le long d'un chemin (transport parallèle du repère)."""
    P = np.asarray(path, float)
    n = len(P)
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None]
    N = np.asarray(ref, float)
    N = N - T[0] * N.dot(T[0]); N /= np.linalg.norm(N)
    rings = []
    for i in range(n):
        if i > 0:
            N = N - T[i] * N.dot(T[i]); N /= np.linalg.norm(N)
        B = np.cross(T[i], N)
        if profile is None:
            ang = (np.arange(seg) + phase) / seg * 2 * np.pi
            cu, cv = np.cos(ang), np.sin(ang)
        else:
            cu, cv = np.array(profile)[:, 0], np.array(profile)[:, 1]
        ring = P[i] + radii[i] * (cu[:, None] * N * sx + cv[:, None] * B * sy)
        rings.append(ring)
    tris = []
    seg = len(rings[0])
    for i in range(n - 1):
        A, Bq = rings[i], rings[i + 1]
        for j in range(seg):
            k = (j + 1) % seg
            tris += [[A[j], Bq[j], Bq[k]], [A[j], Bq[k], A[k]]]
    if caps:
        for i, flip in ((0, True), (n - 1, False)):
            c = P[i]
            for j in range(seg):
                k = (j + 1) % seg
                tri = [c, rings[i][j], rings[i][k]]
                tris.append(tri[::-1] if not flip else tri)
    return np.array(tris)


def fix_winding(tris, center):
    """Oriente les triangles vers l'extérieur par rapport à un centre (formes convexes)."""
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    out = tris.mean(1) - np.asarray(center)
    bad = (n * out).sum(1) < 0
    tris = tris.copy()
    tris[bad] = tris[bad][:, ::-1]
    return tris


def outward(tris):
    """Oriente chaque triangle à l'opposé du barycentre global."""
    return fix_winding(tris, tris.reshape(-1, 3).mean(0))


def profile_sweep(pts2, profile, y=0.0, wscale=None):
    """Extrude un profil (u=largeur, v=épaisseur) le long d'une polyligne dans le plan XZ,
    jointures en onglet. Renvoie la liste des triangles par segment + les deux bouchons."""
    pts = np.array([[p[0], y, p[1]] for p in pts2], float)
    n = len(pts)
    segN = []
    for i in range(n - 1):
        d = pts[i + 1] - pts[i]; d /= np.linalg.norm(d)
        segN.append(np.array([-d[2], 0, d[0]]))
    up = np.array([0, 1.0, 0])
    rings = []
    for i in range(n):
        if i == 0:
            Nm, s = segN[0], 1.0
        elif i == n - 1:
            Nm, s = segN[-1], 1.0
        else:
            Nm = segN[i - 1] + segN[i]; Nm /= np.linalg.norm(Nm)
            s = 1.0 / max(0.35, Nm.dot(segN[i]))
        ws = 1.0 if wscale is None else wscale[i]
        rings.append(np.array([pts[i] + Nm * u * s * ws + up * v for u, v in profile]))
    m = len(profile)
    seg_tris = []
    for i in range(n - 1):
        A, B = rings[i], rings[i + 1]
        t = []
        for j in range(m):
            k = (j + 1) % m
            t += [[A[j], A[k], B[k]], [A[j], B[k], B[j]]]
        seg_tris.append(np.array(t))
    caps = []
    for i in (0, n - 1):
        c = rings[i].mean(0)
        caps.append(np.array([[c, rings[i][j], rings[i][(j + 1) % m]] for j in range(m)]))
    return seg_tris, caps


def cbox(c, h, ch=0.04, R=None, taper=1.0, taper_z=None):
    """Boîte chanfreinée (enveloppe convexe), facettes nettes. taper réduit le haut (x, z)."""
    from scipy.spatial import ConvexHull
    hx, hy, hz = h
    pts = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                for p in ((hx, hy - ch, hz - ch), (hx - ch, hy, hz - ch), (hx - ch, hy - ch, hz)):
                    q = np.array([sx * p[0], sy * p[1], sz * p[2]])
                    if sy > 0:
                        q[0] *= taper; q[2] *= (taper if taper_z is None else taper_z)
                    pts.append(q)
    pts = np.unique(np.round(np.array(pts), 7), axis=0)
    hull = ConvexHull(pts)
    tris = pts[hull.simplices]
    tris = fix_winding(tris, pts.mean(0))
    if R is not None:
        tris = (tris.reshape(-1, 3) @ R.T).reshape(-1, 3, 3)
    return tris + np.asarray(c, float)


def chamfer_profile(c=0.55):
    return [(1, c), (c, 1), (-c, 1), (-1, c), (-1, -c), (-c, -1), (c, -1), (1, -c)]
