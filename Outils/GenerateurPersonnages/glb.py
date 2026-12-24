"""Écriture minimale de fichiers GLB (glTF 2.0 binaire) avec skin et animations."""
import json, struct
import numpy as np

FLOAT, USHORT, UINT = 5126, 5123, 5125


class GLB:
    def __init__(self):
        self.bin = bytearray()
        self.g = {"asset": {"version": "2.0", "generator": "BoomerangFPS gen"},
                  "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [],
                  "materials": [], "accessors": [], "bufferViews": [], "buffers": []}
        self.mat_index = {}

    def _view(self, data: bytes, target=None):
        while len(self.bin) % 4:
            self.bin += b"\0"
        v = {"buffer": 0, "byteOffset": len(self.bin), "byteLength": len(data)}
        if target:
            v["target"] = target
        self.bin += data
        self.g["bufferViews"].append(v)
        return len(self.g["bufferViews"]) - 1

    def accessor(self, arr, ctype, typ, target=None, minmax=False):
        arr = np.ascontiguousarray(arr)
        view = self._view(arr.tobytes(), target)
        n = arr.shape[0]
        a = {"bufferView": view, "componentType": ctype, "count": n, "type": typ}
        if minmax:
            a2 = arr.reshape(n, -1)
            a["min"] = a2.min(0).astype(float).tolist()
            a["max"] = a2.max(0).astype(float).tolist()
        self.g["accessors"].append(a)
        return len(self.g["accessors"]) - 1

    def material(self, name, rgb, rough=0.85, metal=0.0):
        if name in self.mat_index:
            return self.mat_index[name]
        r, gg, b = [((c / 255.0) ** 2.2) for c in rgb]  # sRGB -> linéaire
        self.g["materials"].append({"name": name, "pbrMetallicRoughness": {
            "baseColorFactor": [r, gg, b, 1.0], "metallicFactor": metal, "roughnessFactor": rough}})
        self.mat_index[name] = len(self.g["materials"]) - 1
        return self.mat_index[name]

    def node(self, **kw):
        self.g["nodes"].append(kw)
        return len(self.g["nodes"]) - 1

    def mesh(self, name, prims):
        """prims: liste de dict(pos, nrm, mat, joints?, weights?)"""
        out = []
        for p in prims:
            attr = {"POSITION": self.accessor(p["pos"].astype(np.float32), FLOAT, "VEC3", 34962, True),
                    "NORMAL": self.accessor(p["nrm"].astype(np.float32), FLOAT, "VEC3", 34962)}
            if "joints" in p:
                attr["JOINTS_0"] = self.accessor(p["joints"].astype(np.uint16), USHORT, "VEC4", 34962)
                attr["WEIGHTS_0"] = self.accessor(p["weights"].astype(np.float32), FLOAT, "VEC4", 34962)
            out.append({"attributes": attr, "material": p["mat"]})
        self.g["meshes"].append({"name": name, "primitives": out})
        return len(self.g["meshes"]) - 1

    def save(self, path):
        while len(self.bin) % 4:
            self.bin += b"\0"
        self.g["buffers"] = [{"byteLength": len(self.bin)}]
        for k in [k for k, v in self.g.items() if v == []]:
            del self.g[k]
        js = json.dumps(self.g, separators=(",", ":")).encode()
        while len(js) % 4:
            js += b" "
        total = 12 + 8 + len(js) + 8 + len(self.bin)
        with open(path, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, total))
            f.write(struct.pack("<II", len(js), 0x4E4F534A)); f.write(js)
            f.write(struct.pack("<II", len(self.bin), 0x004E4942)); f.write(self.bin)
