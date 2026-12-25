"""Plans des trois arènes à thème, assemblées avec le kit. Un plan = un JSON lu par la page 3D ET par Unity.

Repère glTF (Y en haut). glTFast inverse l'axe X à l'import : Unity lit donc x -> -x et angle -> -angle.
"""
import json, os
import numpy as np

KIT = {m["nom"]: m for m in json.load(open("v5/kit.json"))}
r2 = lambda v: round(float(v), 3)


def tourne(p, ry):
    a = np.radians(ry); x, y, z = p
    return np.array([x * np.cos(a) + z * np.sin(a), y, -x * np.sin(a) + z * np.cos(a)])


class Plan:
    def __init__(self, cle, nom, desc, taille, **amb):
        self.d = dict(cle=cle, nom=nom, description=desc, taille=taille, **amb, pieces=[], collisions=[], apparitions=[], livres=[], pics=[], tremplins=[], balayeurs=[], plateformes=[], portails=[], ecraseurs=[])

    def pose(self, n, x, z, y=0, r=0, e=1, col=True):
        assert n in KIT, n
        e = [e] * 3 if np.isscalar(e) else list(e)
        self.d["pieces"].append(dict(n=n, p=[r2(x), r2(y), r2(z)], r=r2(r), e=[r2(v) for v in e]))
        if col:
            for c in KIT[n]["col"]:
                k = tourne(np.array(c["c"]) * e, r) + [x, y, z]
                self.col(k, np.array(c["t"]) * e, r, c["rx"], c["sol"])
        return self

    def col(self, c, t, r=0, rx=0, sol=False):
        self.d["collisions"].append(dict(c=[r2(v) for v in c], t=[r2(v) for v in t], r=r2(r), rx=r2(rx), sol=bool(sol)))

    def sol(self, demi, defaut, cas=lambda x, z: None, trous=()):
        """Carrelage en dalles de 4 m, remplacées par 4 dalles de 2 m là où 'cas' renvoie un nom."""
        for X in np.arange(-demi + 2, demi, 4):
            for Z in np.arange(-demi + 2, demi, 4):
                sous = [(X + a, Z + b, cas(X + a, Z + b)) for a in (-1, 1) for b in (-1, 1)]
                noms = {n for _, _, n in sous}
                if noms == {None}:
                    self.pose(defaut, X, Z)
                elif len(noms) == 1 and next(iter(noms)).startswith("Grand_"):
                    self.pose(next(iter(noms)), X, Z)
                else:
                    for x, z, n in sous:
                        n = n or defaut.replace("Grand_", "")
                        self.pose(n.replace("Grand_", ""), x, z)
        self.col((0, -.5, 0), (2 * demi, 1, 2 * demi), sol=True)

    def enceinte(self, demi, choix, coin="Coin_Mur", h=9):
        n = demi
        for i in range(n):
            x = -demi + 1 + 2 * i
            for k, (px, pz, r) in enumerate(((x, -demi - .2, 0), (x, demi + .2, 180), (-demi - .2, x, 90), (demi + .2, x, -90))):
                self.pose(choix(i, k), px, pz, r=r, col=False)
        for a in (-1, 1):
            for b in (-1, 1):
                self.pose(coin, a * (demi + .2), b * (demi + .2), col=False)
            self.col((a * (demi + .3), h / 2, 0), (.6, h, 2 * demi + 1.2)); self.col((0, h / 2, a * (demi + .3)), (2 * demi + 1.2, h, .6))

    def spawn(self, x, z, y=0): self.d["apparitions"].append([r2(x), r2(y), r2(z)])
    def livre(self, x, z, y=0): self.d["livres"].append([r2(x), r2(y), r2(z)])
    def tremplin(self, x, z, cx, cz, haut, elan, y=0): self.d["tremplins"].append(dict(p=[x, y, z], cible=[cx, 0, cz], haut=haut, elan=elan))

    def semis(self, rng, noms, n, zone, libre=1.2, e=(.85, 1.15)):
        """Sème du décor sans collision, loin des obstacles."""
        k = 0
        for _ in range(n * 30):
            if k >= n:
                break
            x, z = rng.uniform(zone[0], zone[1]), rng.uniform(zone[2], zone[3])
            if self.occupe(x, z, .35) or any(np.hypot(x - q[0], z - q[2]) < libre for q in self.d["apparitions"] + self.d["livres"] + [t["p"] for t in self.d["tremplins"]]):
                continue
            self.pose(str(rng.choice(noms)), x, z, r=rng.uniform(0, 360), e=rng.uniform(*e)); k += 1

    def occupe(self, x, z, marge, y0=.35, y1=1.7):
        for c in self.d["collisions"]:
            if c["c"][1] + c["t"][1] / 2 < y0 or c["c"][1] - c["t"][1] / 2 > y1:
                continue
            q = tourne(np.array([x, 0, z]) - [c["c"][0], 0, c["c"][2]], -c["r"])
            if abs(q[0]) < c["t"][0] / 2 + marge and abs(q[2]) < c["t"][2] / 2 + marge:
                return True
        return False

    def verifier(self):
        """Contrôle : apparitions et livres au sol accessibles à pied les uns depuis les autres."""
        D = self.d["taille"] / 2; pas = .5; n = int(2 * D / pas)
        G = np.array([[not self.occupe(-D + pas * (i + .5), -D + pas * (j + .5), .42) for j in range(n)] for i in range(n)])
        idx = lambda p: (int((p[0] + D) / pas), int((p[2] + D) / pas))
        vu = np.zeros_like(G); pile = [idx(self.d["apparitions"][0])]
        while pile:
            i, j = pile.pop()
            if 0 <= i < n and 0 <= j < n and G[i, j] and not vu[i, j]:
                vu[i, j] = True; pile += [(i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)]
        pb = [("apparition", p) for p in self.d["apparitions"] if not vu[idx(p)]] + [("livre", p) for p in self.d["livres"] if p[1] < .1 and not vu[idx(p)]] + [("tremplin", t["p"]) for t in self.d["tremplins"] if not vu[idx(t["p"])]]
        return pb, float(vu.sum() / max(1, G.sum()))


def jardin():
    P = Plan("Jardin", "Le Jardin", "Un jardin en fleurs : fontaine centrale, haies en labyrinthe, cerisiers et étang.", 36, couleur=[.95, .6, .75],
             soleil=[1, .96, .88], intensite=1.3, direction=[52, -40, 0], ciel=[.62, .8, .95], horizon=[.8, .85, .78], terre=[.35, .42, .28], brouillard=[.8, .9, .95])
    rng = np.random.default_rng(11)

    def cas(x, z):
        if max(abs(x), abs(z)) < 4: return "Grand_Sol_Paves"
        if abs(x) < 1.9 or abs(z) < 1.9: return "Sol_Chemin"
        if -14 < x < -8 and 8 < z < 14: return "Sol_Eau"
        if 8 < x < 14 and -14 < z < -8: return "Sol_Herbe_Fleurie"
        return None
    P.sol(18, "Grand_Sol_Herbe", cas)
    for q in P.d["pieces"]:      # les chemins suivent la direction des allées
        if q["n"] == "Sol_Chemin" and abs(q["p"][0]) > abs(q["p"][2]): q["r"] = 90.0
    P.enceinte(18, lambda i, k: "Mur_Pierre" if i % 3 else "Mur_Fenetre")
    P.pose("Fontaine", 0, 0)
    # arches à l'entrée de chaque allée
    for x, z, r in ((0, -8, 0), (0, 8, 0), (-8, 0, 90), (8, 0, 90)): P.pose("Arche_Fleurie", x, z, r=r)
    # haies : quatre coudes autour de la place, puis des écrans
    for sx in (-1, 1):
        for sz in (-1, 1):
            for x, z, r in ((5, 3.4, 90), (3.4, 5, 0), (5, 9.5, 90), (9.5, 5, 0), (7.4, 11.5, 0)):
                P.pose("Haie", sx * x, sz * z, r=r)
    # NE : belvédère de pierre à deux niveaux
    for x, z in ((11, 11), (13, 11), (11, 13), (13, 13)): P.pose("Plateforme", x, z)
    for x, z in ((13, 13),): P.pose("Plateforme", x, z, y=1)
    P.pose("Escalier", 11, 9, r=0); P.pose("Escalier", 9, 13, r=90); P.pose("Escalier", 13, 11, y=1, r=0)
    P.pose("Barriere", 14.0, 11, y=1, r=90); P.pose("Barriere", 11, 14.0, y=1)
    P.livre(13, 13, 2)
    # SO : terrasse de bois atteinte par tremplin
    for x in (-13, -11):
        for z in (-13, -11): P.pose("Plateforme_Bois", x, z, y=0)
        for z in (-13,): P.pose("Plateforme_Bois", x, z, y=1)
    P.pose("Escalier", -11, -9, r=180)
    P.tremplin(-7.5, -13.5, -12, -13, 11, 5.5); P.livre(-12, -13, 2)
    # NO : étang et pont
    P.pose("Pont", -11, 10, y=.32); P.pose("Pont", -11, 12.6, y=.32, col=False)
    P.col((-11, .18, 7.75), (2, .24, 1.2), rx=-14, sol=True); P.col((-11, .18, 14.95), (2, .24, 1.2), rx=14, sol=True)
    P.pose("Nenuphars", -13, 9.5, y=-.07); P.pose("Nenuphars", -9.2, 12.5, y=-.07); P.livre(-11, 11.3, .4)
    # SE : champ de fleurs, bancs
    P.pose("Fleurs_Tulipes", 10, -10); P.livre(11, -11)
    for x, z, r in ((8.2, -13.8, 0), (13.9, -8.2, -90), (-3.2, 12.5, 90), (3.2, -12.5, -90)): P.pose("Banc", x, z, r=r)
    for x, z in ((15, -15), (6.9, -7.5), (-15.2, 6.8), (-6.8, 14.8), (6.6, 15), (-15.5, -4.5), (15.3, 4.8)): P.pose("Cerisier", x, z, r=rng.uniform(0, 360), e=rng.uniform(.85, 1.05))
    for x, z, n in ((-6.5, -7, "Rocher_Moyen"), (14.5, -4.6, "Rocher_Grand"), (-14.5, 15.6, "Rocher_Grand"), (4, 14.4, "Caisse"), (-4.2, -15, "Caisse"), (-16, -8.6, "Tas_Foin")): P.pose(n, x, z, r=rng.uniform(0, 90))
    for x, z in ((-3, -3), (3, 3), (3, -3), (-3, 3)): P.pose("Pot_Fleurs", x, z)
    for x, z in ((2.3, 6.8), (-2.3, -6.8), (6.8, -2.3), (-6.8, 2.3)): P.pose("Lanterne", x, z, r=rng.uniform(0, 360))
    for x, z in ((0, -16), (0, 16), (16.2, 0), (-16.2, 0), (15.7, -11.5), (-16, 2.8)): P.spawn(x, z)
    P.livre(5.2, 0); P.livre(-5.2, 0)
    for i in range(9):
        for x, z, r in ((-16 + 4 * i, -17.7, 0), (-16 + 4 * i, 17.7, 180), (-17.7, -16 + 4 * i, 90), (17.7, -16 + 4 * i, -90)):
            if (i + (r == 0)) % 2 and not P.occupe(x, z, .1): P.pose("Bordure_Fleurie", x, z, r=r)
    P.semis(rng, ["Fleurs_Marguerites", "Fleurs_Tulipes", "Fleurs_Coquelicots", "Fleurs_Bleuets", "Herbes_Hautes", "Tournesol"], 32, (-17, 17, -17, 17), .8)
    P.semis(rng, ["Champignon", "Rochers_Petits", "Buisson"], 12, (-17, 17, -17, 17), 1.6)
    return P


def temple():
    P = Plan("Temple", "Le Temple gelé", "Un sanctuaire sous la glace : podium central, lacs gelés, cristaux et braseros.", 36, couleur=[.55, .8, 1],
             soleil=[.86, .93, 1], intensite=1.1, direction=[38, 35, 0], ciel=[.5, .66, .86], horizon=[.62, .74, .86], terre=[.42, .5, .6], brouillard=[.72, .83, .93])
    rng = np.random.default_rng(5)

    def cas(x, z):
        if max(abs(x), abs(z)) < 6: return "Grand_Sol_Paves"
        if (6 < abs(x) < 14 and 6 < abs(z) < 14 and x * z > 0): return "Grand_Sol_Glace"
        if min(abs(x), abs(z)) < 1.9: return "Sol_Temple"
        return None
    P.sol(18, "Grand_Sol_Neige", cas)
    P.enceinte(18, lambda i, k: "Mur_Temple", coin="Pilier_Temple")
    # podium 10 x 10, haut de 1 m, quatre escaliers
    for i in range(5):
        for j in range(5):
            P.pose("Plateforme", -4 + 2 * i, -4 + 2 * j, col=False)
            if (i + j) % 2 == 0: P.pose("Sol_Temple", -4 + 2 * i, -4 + 2 * j, y=1.03)
    P.col((0, .5, 0), (10.04, 1.06, 10.04), sol=True)
    for x, z, r in ((0, -6, 0), (0, 6, 180), (-6, 0, 90), (6, 0, -90)): P.pose("Escalier", x, z, r=r)
    P.pose("Statue_Boomerang", 0, 0, y=1.03, r=30)
    for a in (-1, 1):
        for b in (-1, 1):
            P.pose("Pilier_Temple", a * 4.3, b * 4.3, y=1.0); P.pose("Brasero", a * 4.2, b * 1.9, y=1.03); P.livre(a * 3, b * -2.9, 1.05) if a == b else None
            # portiques de glace aux coins des lacs
    for a in (1, -1):
        P.pose("Cristaux_Glace", a * 10, a * 10, r=40 * a, e=1.25); P.pose("Cristaux_Glace", a * 13.2, a * 7, r=100); P.pose("Cristaux_Glace", a * 7.2, a * 13, r=10, e=.8)
        P.livre(a * 12.4, a * 12.4)
        # coins opposés : fortins de glace en hauteur
        for x, z in ((11, 11), (13, 11), (11, 13), (13, 13)): P.pose("Plateforme", a * x, -a * z, y=0); P.pose("Plateforme", a * x, -a * z, y=1)
        P.tremplin(a * 7.4, -a * 7.4, a * 12, -a * 12, 12, 6.2)
        P.pose("Escalier", a * 13, -a * 7, r=0 if a < 0 else 180); P.pose("Plateforme", a * 13, -a * 9)
        P.pose("Escalier", a * 13, -a * 9, y=1, r=0 if a < 0 else 180)
        P.pose("Mur_Glace", a * 14.3, -a * 12, y=2, r=90, e=(1, .6, 1)); P.livre(a * 12, -a * 12, 2)
        for x, z, r in ((8, 3.4, 0), (3.4, 8.6, 90), (15.2, 4.2, 0), (4.2, 15, 90)): P.pose("Mur_Glace", a * x, a * z, r=r); P.pose("Mur_Glace", a * x, -a * z, r=r)
    P.d["pics"] = [dict(p=[a * 8.8, 0, b], decalage=d) for a, b, d in ((1, 0, 0), (-1, 0, 2.1))] + [dict(p=[0, 0, a * 8.8], decalage=d) for a, d in ((1, 1.05), (-1, 3.15))]
    for x, z in ((16, 16), (-16, -16), (16.3, 11), (-16.3, -11), (10.8, 16.3), (-10.8, -16.3), (16.2, -16.2), (-16.2, 16.2), (5.8, -16.4), (-5.8, 16.4)): P.pose("Sapin_Neige", x, z, r=rng.uniform(0, 360), e=rng.uniform(.75, 1))
    for x, z in ((2.4, 12), (-2.4, -12), (12, -2.4), (-12, 2.4)): P.pose("Brasero", x, z)
    for x, z in ((0, -15.5), (0, 15.5), (15.7, 0), (-15.7, 0), (9.5, 16), (-9.5, -16)): P.spawn(x, z)
    P.semis(rng, ["Rochers_Petits"], 14, (-17, 17, -17, 17), 1.5)
    return P


def marche():
    P = Plan("Marche", "Le Marché", "Une place de village : ruelles, étals colorés, et des toits à conquérir.", 40, couleur=[.98, .75, .4],
             soleil=[1, .9, .74], intensite=1.3, direction=[44, -60, 0], ciel=[.68, .78, .92], horizon=[.92, .8, .66], terre=[.45, .38, .3], brouillard=[.95, .87, .76])
    rng = np.random.default_rng(23)
    P.sol(20, "Grand_Sol_Paves", lambda x, z: "Grand_Sol_Herbe" if (abs(x) > 16 and abs(z) > 16) else ("Sol_Damier" if max(abs(x), abs(z)) < 2 else None))
    P.enceinte(20, lambda i, k: "Mur_Brique")

    def maison(x, z, r=0, haut=1):
        """Maison 4 x 4 m : quatre façades, un toit praticable."""
        for k in range(4):
            d = tourne((0, 0, 1.82), r + 90 * k)
            P.pose("Maison_Facade", x + d[0], z + d[2], r=r + 90 * k, col=False)
        P.col((x, 1.6, z), (4, 3.2, 4), r)
        P.pose("Toit_Tuiles", x, z, y=3.16, r=r, e=(1, 1.25, 2.05), col=False)
        pente = np.degrees(np.arctan2(1.2, 2.15)); L = np.hypot(1.2, 2.15) + .1
        for s in (1, -1):
            d = tourne((0, 0, s * 1.08), r)
            P.col((x + d[0], 3.16 + .62, z + d[2]), (4.3, .2, L), r, s * pente, True)
    M = [(-10, -10, 0), (10, 10, 0), (-10, 9, 90), (10, -9, 90), (0, 14.5, 0), (0, -14.5, 0)]
    for m in M: maison(*m)
    P.pose("Puits", 0, 0)
    # étals autour de la place
    for x, z, r, n in ((-5, -3.2, 60, "Etal_Fruits"), (5, 3.2, -120, "Etal_Potions"), (4.8, -4.4, -40, "Etal_Legumes"), (-4.8, 4.6, 140, "Etal_Fruits"), (-14.5, 0, 90, "Etal_Potions"), (14.5, 0, -90, "Etal_Legumes"), (8.2, 17, 180, "Etal_Legumes"), (-8.2, -17, 0, "Etal_Fruits")):
        P.pose(n, x, z, r=r)
    # accès aux toits : caisses en escalier et tremplins
    for a in (1, -1):
        for k, (dx, h) in enumerate(((3.4, 1), (2.6, 2))):
            for y in range(h): P.pose("Caisse", a * (10 + dx) if k == 0 else a * (10 + dx + .0), a * (10 + (1.4 if k == 0 else 0.2)), y=y, r=5 * k)
        P.tremplin(a * 5.6, -a * 9, a * 10, -a * 9, 14.5, 4.6)
        P.tremplin(a * 4.6, a * 14.5, 0, a * 14.5, 14.5, 4.4)
        P.livre(a * 10, a * 10, 4.4); P.livre(0, a * 14.5, 4.4)
        P.pose("Charrette", a * 9, -a * 3.6, r=70 * a + 20); P.pose("Charrette", -a * 13.4, a * 16.6, r=80)
        P.pose("Sacs", a * 6.9, a * 6.6, r=20); P.pose("Sacs", -a * 13.2, a * 5, r=80)
        for x, z, n in ((3.2, 9.4, "Tonneau"), (3.9, 9.0, "Tonneau"), (-13.4, -8.4, "Tonneau"), (16.6, 5.6, "Caisse"), (17.7, 5.4, "Caisse"), (13.4, -13, "Caisse"), (7, -14.6, "Tas_Foin"), (-7.4, 1.6, "Caisse_Petite")):
            P.pose(n, a * x, a * z, r=rng.uniform(0, 90))
        for x, z in ((3.1, 3.3), (-13.4, -3.6), (7.4, 13)): P.pose("Lanterne", a * x, a * z, r=rng.uniform(0, 360))
        P.pose("Muret", a * 14.2, a * 14.6, r=90); P.pose("Muret", a * 2, -a * 8.6); P.pose("Muret", -a * 7, a * 13.4, r=90)
        for x, z in ((18.4, 18.2), (18.3, -18.2)): P.pose("Arbre_Rond", a * x, a * z, r=rng.uniform(0, 360), e=.95)
        P.pose("Drapeau", a * 2.4, a * 2.6)
        P.pose("Enseigne", a * 10, a * 7.7, y=2.5, r=180 if a > 0 else 0); P.pose("Enseigne", a * 7.7, -a * 9.9, y=2.5, r=-90 if a > 0 else 90)
        P.pose("Fanions", a * 5, a * 11.6, y=3.5, r=30, e=(.95, 1, 1)); P.pose("Fanions", a * 10, a * .4, y=3.6, r=90, e=(1.25, 1.2, 1)); P.pose("Fanions", -a * 5, a * 11.6, y=3.5, r=-30, e=(.95, 1, 1))
    P.d["portails"] = [dict(a=[-18.6, 0, 0], ra=90, b=[18.6, 0, 0], rb=-90)]
    P.livre(-2.8, 0); P.livre(2.8, 0)
    for x, z in ((17, -13), (-17, 13), (17, 10), (-17, -10), (4.6, -18.4), (-4.6, 18.4)): P.spawn(x, z)
    P.semis(rng, ["Pot_Fleurs", "Fleurs_Marguerites", "Fleurs_Bleuets", "Panneau"], 16, (-18, 18, -18, 18), 1.6)
    return P


if __name__ == "__main__":
    os.makedirs("v5/Plans", exist_ok=True)
    for f in (jardin, temple, marche):
        P = f(); pb, acc = P.verifier()
        d = P.d; tri = sum(KIT[q["n"]]["tris"] for q in d["pieces"])
        print(f"{d['nom']}: {len(d['pieces'])} pièces, {len(d['collisions'])} collisions, {tri // 1000}k triangles, {len(d['apparitions'])} apparitions, {len(d['livres'])} livres ; accessible {acc:.0%} ; problèmes : {pb}")
        for q in d["pieces"]:  # léger recouvrement : sinon un filet de ciel apparaît entre deux pièces
            if q["n"].startswith("Mur"): q["e"][0] = round(q["e"][0] * 1.005, 4)
            elif q["n"].startswith("Grand_Sol"): q["e"][0] = q["e"][2] = round(q["e"][0] * 1.002, 4)
        json.dump(d, open(f"v5/Plans/{d['cle']}.json", "w"), ensure_ascii=False)
