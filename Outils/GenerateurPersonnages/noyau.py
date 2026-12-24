"""Socle commun : palette en texture (une seule matière par modèle) et export GLB.

Chaque couleur est une case d'une petite texture. Tous les triangles d'un modèle partagent donc UNE matière,
et changer de palette suffit pour créer une variante de couleur.
"""
import io
import json
import struct
import numpy as np
from PIL import Image

CASE, COTE = 8, 16   # cases de 8 px, 16 x 16 cases


class Palette:
    """nom -> (rgb, emission 0..1, rugosité, métal)."""
    def __init__(self, couleurs):
        self.noms = list(couleurs)
        self.c = {k: (tuple(v) + (0.0, 0.85, 0.0))[:6] if len(v) == 3 else tuple(v) for k, v in couleurs.items()}
        assert len(self.noms) <= COTE * COTE

    def uv(self, nom):
        i = self.noms.index(nom)
        return ((i % COTE + 0.5) / COTE, (i // COTE + 0.5) / COTE)

    def _image(self, f):
        im = np.zeros((COTE, COTE, 3), np.uint8)
        for i, n in enumerate(self.noms):
            im[i // COTE, i % COTE] = f(self.c[n])
        im = np.repeat(np.repeat(im, CASE, 0), CASE, 1)
        b = io.BytesIO()
        Image.fromarray(im).save(b, "PNG")
        return b.getvalue()

    def base(self):
        return self._image(lambda c: [int(v * (1 - .22 * c[3])) for v in c[:3]])   # les couleurs lumineuses sont foncées : l'émission s'y ajoute

    def emission(self):
        return self._image(lambda c: [int(v * c[3] * .7) for v in c[:3]])

    def rugosite(self):  # glTF : vert = rugosité, bleu = métal
        return self._image(lambda c: [0, int(c[4] * 255), int(c[5] * 255)])

    def lumineuse(self):
        return any(c[3] > 0 for c in self.c.values())


class Glb:
    def __init__(self, palette, nom_matiere="Palette"):
        self.p = palette
        self.bin = bytearray()
        self.g = {"asset": {"version": "2.0", "generator": "BoomerangFPS"}, "scene": 0, "scenes": [{"nodes": []}],
                  "nodes": [], "meshes": [], "materials": [], "textures": [], "images": [],
                  "samplers": [{"magFilter": 9728, "minFilter": 9728, "wrapS": 33071, "wrapT": 33071}],
                  "accessors": [], "bufferViews": [], "animations": [], "skins": []}
        t = lambda n, d: self._texture(n, d)
        m = {"name": nom_matiere, "pbrMetallicRoughness": {
            "baseColorTexture": {"index": t(nom_matiere + "_Couleur", palette.base())},
            "metallicRoughnessTexture": {"index": t(nom_matiere + "_Rugosite", palette.rugosite())},
            "metallicFactor": 1.0, "roughnessFactor": 1.0}}
        if palette.lumineuse():
            m["emissiveTexture"] = {"index": t(nom_matiere + "_Lumiere", palette.emission())}
            m["emissiveFactor"] = [1, 1, 1]
        self.g["materials"].append(m)

    def _vue(self, data, cible=None):
        while len(self.bin) % 4:
            self.bin += b"\0"
        v = {"buffer": 0, "byteOffset": len(self.bin), "byteLength": len(data)}
        if cible:
            v["target"] = cible
        self.bin += data
        self.g["bufferViews"].append(v)
        return len(self.g["bufferViews"]) - 1

    def _texture(self, nom, png):
        self.g["images"].append({"name": nom, "mimeType": "image/png", "bufferView": self._vue(png)})
        self.g["textures"].append({"name": nom, "sampler": 0, "source": len(self.g["images"]) - 1})
        return len(self.g["textures"]) - 1

    def acc(self, a, typ, cible=None, bornes=False):
        a = np.ascontiguousarray(a)
        ct = {"float32": 5126, "uint16": 5123, "uint32": 5125, "uint8": 5121}[a.dtype.name]
        d = {"bufferView": self._vue(a.tobytes(), cible), "componentType": ct, "count": len(a), "type": typ}
        if bornes:
            r = a.reshape(len(a), -1)
            d["min"], d["max"] = r.min(0).astype(float).tolist(), r.max(0).astype(float).tolist()
        self.g["accessors"].append(d)
        return len(self.g["accessors"]) - 1

    def noeud(self, nom, enfants=(), parent=None, **kw):
        n = {"name": nom, **{k: ([float(x) for x in v] if k in ("translation", "rotation", "scale") else v) for k, v in kw.items()}}
        if enfants:
            n["children"] = list(enfants)
        self.g["nodes"].append(n)
        i = len(self.g["nodes"]) - 1
        if parent is not None:
            self.g["nodes"][parent].setdefault("children", []).append(i)
        return i

    def maillage(self, nom, pieces):
        """pieces : (triangles, couleur) ou (triangles, couleur, fonction_de_poids). Sommets fusionnés, une seule matière."""
        P, N, U, J, W = [], [], [], [], []
        for it in pieces:
            tris, col = it[0], it[1]
            n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
            ln = np.linalg.norm(n, axis=1)
            tris, n = tris[ln > 1e-12], n[ln > 1e-12] / ln[ln > 1e-12][:, None]
            p = tris.reshape(-1, 3)
            P.append(p); N.append(np.repeat(n, 3, 0)); U.append(np.tile(self.p.uv(col), (len(p), 1)))
            if len(it) > 2:
                j, w = it[2](p)
                J.append(j); W.append(w)
        P, N, U = np.concatenate(P), np.concatenate(N), np.concatenate(U)
        cols = [np.round(P, 5), np.round(N, 3), U]
        if J:
            J, W = np.concatenate(J), np.concatenate(W)
            cols += [J, np.round(W, 4)]
        _, prem, inv = np.unique(np.hstack(cols), axis=0, return_index=True, return_inverse=True)
        inv = inv.reshape(-1)
        at = {"POSITION": self.acc(P[prem].astype(np.float32), "VEC3", 34962, True),
              "NORMAL": self.acc(N[prem].astype(np.float32), "VEC3", 34962),
              "TEXCOORD_0": self.acc(U[prem].astype(np.float32), "VEC2", 34962)}
        if len(J):
            at["JOINTS_0"] = self.acc(J[prem].astype(np.uint16), "VEC4", 34962)
            at["WEIGHTS_0"] = self.acc(W[prem].astype(np.float32), "VEC4", 34962)
        idx = inv.astype(np.uint16 if len(prem) < 65535 else np.uint32)
        self.g["meshes"].append({"name": nom, "primitives": [{"attributes": at, "indices": self.acc(idx, "SCALAR", 34963), "material": 0}]})
        self.tris = getattr(self, "tris", 0) + len(inv) // 3
        return len(self.g["meshes"]) - 1

    def animation(self, nom, canaux):
        """canaux : (noeud, 'rotation'|'translation'|'scale', temps, valeurs, 'LINEAR'|'STEP')."""
        s, c, cache = [], [], {}
        for n, chemin, t, v, mode in canaux:
            cle = tuple(np.round(t, 4))
            if cle not in cache:
                cache[cle] = self.acc(np.array(t, np.float32), "SCALAR", bornes=True)
            s.append({"input": cache[cle], "output": self.acc(np.array(v, np.float32), "VEC4" if chemin == "rotation" else "VEC3"), "interpolation": mode})
            c.append({"sampler": len(s) - 1, "target": {"node": n, "path": chemin}})
        self.g["animations"].append({"name": nom, "samplers": s, "channels": c})

    def ecrire(self, chemin, racines):
        self.g["scenes"][0]["nodes"] = racines
        while len(self.bin) % 4:
            self.bin += b"\0"
        g = {k: v for k, v in self.g.items() if v != []}
        g["buffers"] = [{"byteLength": len(self.bin)}]
        js = json.dumps(g, separators=(",", ":"), ensure_ascii=False).encode()
        js += b" " * (-len(js) % 4)
        with open(chemin, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(self.bin)))
            f.write(struct.pack("<II", len(js), 0x4E4F534A) + js)
            f.write(struct.pack("<II", len(self.bin), 0x004E4942) + bytes(self.bin))


# ─────────────────────────────── quaternions
def q_axe(axe, deg):
    a = np.radians(deg) / 2
    v = np.asarray(axe, float); v = v / np.linalg.norm(v) * np.sin(a)
    return np.array([*v, np.cos(a)])


def q_mul(a, b):
    v = a[3] * b[:3] + b[3] * a[:3] + np.cross(a[:3], b[:3])
    return np.array([*v, a[3] * b[3] - a[:3] @ b[:3]])


def q_inv(a):
    return np.array([-a[0], -a[1], -a[2], a[3]])


def q_eul(x=0, y=0, z=0):
    return q_mul(q_axe((1, 0, 0), x), q_mul(q_axe((0, 1, 0), y), q_axe((0, 0, 1), z)))


def q_vers(a, b):
    """Plus courte rotation du vecteur a vers le vecteur b."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    w = 1 + a @ b
    if w < 1e-6:
        o = np.cross(a, (0, 1, 0) if abs(a[1]) < 0.9 else (1, 0, 0))
        return np.array([*(o / np.linalg.norm(o)), 0.0])
    q = np.array([*np.cross(a, b), w])
    return q / np.linalg.norm(q)


def q_slerp(a, b, t):
    d = a @ b
    if d < 0:
        b, d = -b, -d
    if d > 0.9995:
        q = a + (b - a) * t
    else:
        th = np.arccos(d)
        q = (np.sin((1 - t) * th) * a + np.sin(t * th) * b) / np.sin(th)
    return q / np.linalg.norm(q)


def q_mat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def doux(t):
    return t * t * (3 - 2 * t)
