"""Versions allégées du décor, affichées de loin : on retire les petits morceaux (brins d'herbe, clous, cailloux...).
Les biseaux des briques, planches et pierres deviennent des arêtes vives. Les grosses formes ne bougent pas : le passage de l'une à l'autre se voit à peine."""
import json, struct, os, sys
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

T = {5126: ("f4", 4), 5123: ("u2", 2), 5125: ("u4", 4), 5121: ("u1", 1)}; N = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def lire(f):
    b = open(f, "rb").read(); n = struct.unpack("<I", b[12:16])[0]
    return json.loads(b[20:20 + n]), b[20 + n + 8:]


def tableau(j, b, i):
    a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; t, s = T[a["componentType"]]; k = N[a["type"]]
    o = v.get("byteOffset", 0) + a.get("byteOffset", 0); assert v.get("byteStride", s * k) == s * k
    return np.frombuffer(b, "<" + t, a["count"] * k, o).reshape(-1, k)


def morceaux(P, tri):
    """Numéro de morceau de chaque triangle (triangles reliés par des sommets au même endroit), et taille de chaque morceau."""
    _, s = np.unique(np.round(P, 4), axis=0, return_inverse=True); s = s.reshape(-1); q = s[tri]
    n = s.max() + 1
    g = coo_matrix((np.ones(2 * len(q)), (np.r_[q[:, 0], q[:, 1]], np.r_[q[:, 1], q[:, 2]])), (n, n))
    _, c = connected_components(g, False); ct = c[q[:, 0]]
    taille = np.zeros(c.max() + 1); S = P[tri]
    for k in range(c.max() + 1):
        m = S[ct == k].reshape(-1, 3)
        if len(m): taille[k] = np.linalg.norm(m.max(0) - m.min(0))
    return ct, taille


def pave(P, U, t):
    """Pavé aux arêtes biseautées (44 triangles : briques, planches, pierres) → pavé simple (12). None si ce n'en est pas un."""
    if len(t) != 44 or np.ptp(U[t].reshape(-1, 2), axis=0).max() > 1e-4: return None
    q = P[t]; n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); a = np.linalg.norm(n, axis=1); n = n / np.maximum(a, 1e-12)[:, None]
    o = np.argsort(-a); x = n[o[0]]; y = next((n[k] for k in o if abs(n[k] @ x) < .02), None)
    if y is None: return None
    y = y - x * (y @ x); y /= np.linalg.norm(y); R = np.array([x, y, np.cross(x, y)])
    v = q.reshape(-1, 3) @ R.T; lo, hi = v.min(0), v.max(0)
    vol = abs(np.einsum("ij,ij->i", q[:, 0], np.cross(q[:, 1], q[:, 2])).sum()) / 6
    if vol < .8 * np.prod(hi - lo): return None
    if (hi - lo).min() > .35: return None  # gros volume (feuillage...) : son biseau se voit même de loin
    return cube(lo, hi, R)


def cube(lo, hi, R=np.eye(3)):
    C = np.array([[[lo, hi][(k >> a) & 1][a] for a in range(3)] for k in range(8)]) @ R; F = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]; m = C.mean(0); T_ = []
    for f in F:
        for tr in ((f[0], f[1], f[2]), (f[0], f[2], f[3])):
            w = C[list(tr)]; k = np.cross(w[1] - w[0], w[2] - w[0])
            T_.append(w if k @ (w.mean(0) - m) > 0 else w[::-1])
    return np.array(T_)


def alleger(src, dst, seuil):
    j, b = lire(src); prims = [p for m in j["meshes"] for p in m["primitives"]]; assert len(prims) == 1
    p = prims[0]; A = {k: tableau(j, b, i) for k, i in p["attributes"].items()}; P = A["POSITION"]
    tri = tableau(j, b, p["indices"]).reshape(-1, 3).astype(int) if "indices" in p else np.arange(len(P)).reshape(-1, 3)
    ct, taille = morceaux(P, tri); garde = taille[ct] >= seuil
    if garde.sum() == 0: garde[:] = True
    # Sommets à plat : 3 par triangle, avec la normale de la face (ombrage à facettes)
    U = A["TEXCOORD_0"].astype("f4"); Q, V = [], []
    for k in np.unique(ct[garde]):
        t = tri[ct == k]; b_ = pave(P, U, t)
        if b_ is None: Q.append(P[t]); V.append(U[t])
        else: Q.append(b_); V.append(np.repeat(U[t[0, 0]][None, None], len(b_), 0).repeat(3, 1))
    # Petits morceaux serrés les uns contre les autres (pétales d'une fleur) : un seul cube de la même couleur
    petits = [k for k in np.unique(ct[~garde]) if taille[k] > .012]
    if len(petits) > 3:
        C = np.array([P[tri[ct == k]].reshape(-1, 3).mean(0) for k in petits]); D = np.linalg.norm(C[:, None] - C[None], axis=2) < .055
        _, g = connected_components(coo_matrix(D), False)
        for h in range(g.max() + 1):
            m = [petits[i] for i in np.where(g == h)[0]]
            if len(m) < 4: continue
            t = tri[np.isin(ct, m)]; w = P[t].reshape(-1, 3); lo, hi = w.min(0), w.max(0); f = (hi - lo) * .12
            if (hi - lo).max() > .3: continue
            uv, nb = np.unique(U[t[:, 0]], axis=0, return_counts=True)
            Q.append(cube(lo + f, hi - f)); V.append(np.repeat(uv[nb.argmax()][None, None], 12, 0).repeat(3, 1))
    Q = np.concatenate(Q).astype("f4"); V = np.concatenate(V).astype("f4")
    if dst is None: return len(tri), len(Q)
    n = np.cross(Q[:, 1] - Q[:, 0], Q[:, 2] - Q[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
    B = {"POSITION": Q.reshape(-1, 3), "NORMAL": np.repeat(n, 3, 0).astype("f4"), "TEXCOORD_0": V.reshape(-1, 2)}
    vues, bin_, acc = [], b"", []
    def ajoute(d, cible=None):
        nonlocal bin_
        bin_ += b"\0" * (-len(bin_) % 4); v = {"buffer": 0, "byteOffset": len(bin_), "byteLength": len(d)}
        if cible: v["target"] = cible
        vues.append(v); bin_ += d; return len(vues) - 1
    att = {}
    for k, y in B.items():
        a = {"bufferView": ajoute(y.tobytes(), 34962), "componentType": 5126, "count": len(y), "type": {2: "VEC2", 3: "VEC3"}[y.shape[1]]}
        if k == "POSITION": a["min"], a["max"] = y.min(0).tolist(), y.max(0).tolist()
        acc.append(a); att[k] = len(acc) - 1
    p.pop("indices", None)
    p["attributes"] = att
    for im in j.get("images", []):
        v = j["bufferViews"][im["bufferView"]]; o = v.get("byteOffset", 0); im["bufferView"] = ajoute(b[o:o + v["byteLength"]])
    j["accessors"], j["bufferViews"] = acc, vues; bin_ += b"\0" * (-len(bin_) % 4); j["buffers"] = [{"byteLength": len(bin_)}]
    t_ = json.dumps(j, separators=(",", ":")).encode(); t_ += b" " * (-len(t_) % 4)
    open(dst, "wb").write(struct.pack("<4sII", b"glTF", 2, 28 + len(t_) + len(bin_)) + struct.pack("<I4s", len(t_), b"JSON") + t_ + struct.pack("<I4s", len(bin_), b"BIN\0") + bin_)
    return len(tri), len(Q)


if __name__ == "__main__":
    seuil = lambda k: .1 if k['cat'] == 'Fleurs' or 'Fleuri' in k['nom'] else .2   # plus petit que ça (en m), on ne le voit plus de loin
    os.makedirs("v5/KitLoin", exist_ok=True); av = ap = n = 0; faits = {}
    for f in sorted(os.listdir("v5/KitLoin")): os.remove("v5/KitLoin/" + f)
    for k in json.load(open("v5/kit.json")):
        x, y = alleger(f"v5/Kit/{k['nom']}.glb", None, seuil(k))
        if y < x * .75 and x > 150 and y >= 12: alleger(f"v5/Kit/{k['nom']}.glb", f"v5/KitLoin/{k['nom']}.glb", seuil(k)); faits[k["nom"]] = (x, y)
    for a in ("Jardin", "Temple", "Marche"):
        d = json.load(open(f"v5/Plans/{a}.json")); T0 = {k["nom"]: k["tris"] for k in json.load(open("v5/kit.json"))}
        t0 = sum(T0[p["n"]] for p in d["pieces"]); t1 = sum(faits.get(p["n"], (0, T0[p["n"]]))[1] for p in d["pieces"]); print(a, t0, "→", t1, f"si tout est loin ({1 - t1 / t0:.0%} de moins)")
    print(len(faits), "pièces allégées", faits)
