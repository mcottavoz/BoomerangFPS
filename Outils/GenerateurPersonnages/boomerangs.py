"""Six boomerangs (centrés, à plat, avec un repère 'Prise') et leurs habillages de sorts."""
import os
import numpy as np
import build as B
import build2 as B2
from geo import rot, cbox
from commun import *
from noyau import Glb

T = B2.T
_NUAGE = [np.array([np.cos(np.radians(90 + 120 * k)), np.sin(np.radians(90 + 120 * k))]) for k in range(3)]
_ETOILE = [np.array([np.cos(np.radians(45 + 90 * k)), np.sin(np.radians(45 + 90 * k))]) for k in range(4)]


def _spirale():
    t = np.linspace(0, 1, 26); a = np.radians(30) + t * np.radians(470); r = .27 - t * .2
    return np.column_stack([r * np.cos(a), r * np.sin(a)])[:17]


def _croissant():
    a = np.linspace(np.radians(200), np.radians(340), 11)
    return np.column_stack([.27 * np.cos(a), .27 * np.sin(a) + .17])


# axes de chaque boomerang (plan XZ) + demi-largeur
AXES = {
    "Classico": ([np.array([(-.27, -.07), (0, .13), (.27, -.07)])], .062),
    "Croissant_Lunaire": ([_croissant()], .055),
    "Eclair": ([np.array([(-.28, -.10), (-.15, .07), (-.05, -.03), (.05, .09), (.15, -.01), (.28, .11)]) - [0, .02]], .055),
    "Nuage": ([np.array([d * .03, d * .24]) for d in _NUAGE], .055),
    "Spirale": ([_spirale()], .05),
    "Etoile": ([np.array([d * .03, d * .23]) for d in _ETOILE], .045),
}
RENOMME = {"Bois": "B_Bois", "Saumon": "B_Saumon", "Lune": "B_Lune", "Lavande": "B_Lavande", "Bleu": "B_Bleu", "Jaune": "B_Jaune", "Lilas": "B_Lilas", "Or": "B_Or",
           "Corail": "B_Corail", "Creme": "B_Creme", "Etoile": "B_Etoile", "Turquoise": "B_Turquoise", "Violet": "B_Violet"}


def stations(axe, pas, marge=0.0):
    """Points réguliers le long d'une polyligne : (position, tangente, normale)."""
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(axe, axis=0), axis=1))]
    n = max(2, int(round((d[-1] - 2 * marge) / pas)) + 1)
    out = []
    for s in np.linspace(marge, d[-1] - marge, n):
        i = min(np.searchsorted(d, s, "right") - 1, len(axe) - 2)
        t = (axe[i + 1] - axe[i]) / (d[i + 1] - d[i])
        out.append((axe[i] + t * (s - d[i]), t, np.array([-t[1], t[0]])))
    return out


V = lambda p, y=0.0: np.array([p[0], y, p[1]])


def vers(d3):
    """Rotation amenant +Y sur d3."""
    from noyau import q_vers, q_mat
    return q_mat(q_vers((0, 1, 0), d3))


def lisere(axe, mat, l=.011, h=.006):
    out = []
    pr = [(l, h), (-l, h), (-l, -h), (l, -h)]
    for y in (T + .002, -T - .002):
        B2.bande(out, axe, lambda i, n: mat, prof=pr, y=y)
    return out


def s_feu(axes, w):
    r = np.random.default_rng(1); P = []
    for ax in axes:
        P += lisere(ax, "FeuE2")
        for k, (p, t, n) in enumerate(stations(ax, .062)):
            for s in (1, -1):
                d = V(n * s * .8 - t * .55, .12)
                P.append((cone_(V(p + n * s * (w - .012)), .024, r.uniform(.055, .1), 4, vers(d), (1, 1, .7)), "FeuE" if (k + (s > 0)) % 2 else "FeuE2"))
            P.append((cone_(V(p, T - .004), .02, r.uniform(.04, .07), 4, vers(V(-t * .7, 1))), "FeuE"))
    return P


def s_glace(axes, w):
    r = np.random.default_rng(2); P = []
    for ax in axes:
        S = stations(ax, .085, .015)
        for k, (p, t, n) in enumerate(S):
            P.append((cbox(V(p, T + .008), (.042, .012, w * .72), .01, rot(0, -np.degrees(np.arctan2(t[1], t[0])), 0)), "Neige"))
            for s in (1, -1):
                d = V(n * s + t * r.uniform(-.5, .5), r.uniform(.1, .5))
                P += [(x, c) for x, c in zip(cristal(V(p + n * s * (w - .016)), .015, r.uniform(.055, .1), vers(d), 5), ("GelE", "Glace2"))]
            P.append((cone_(V(p, -T + .003), .014, .05, 4, rot(180, 0, 0)), "Glace2"))
    return P


def s_explosif(axes, w):
    P = []
    for ax in axes:
        S = stations(ax, .15, .06)
        for p, t, n in S:
            for q in (-.024, .024):
                a, b = p + n * q - t * .052, p + n * q + t * .052
                P += [(tube([V(a, T + .02), V(b, T + .02)], [.021, .021], 7, ref=(0, 1, 0)), "Rouge")]
            P.append((cbox(V(p, T + .018), (.012, .03, w + .008), .005, rot(0, -np.degrees(np.arctan2(t[1], t[0])), 0)), "Noir"))
            m = V(p + t * .052, T + .022)
            e = m + V(t * .03, .035)
            P += [(tube([m, m + V(t * .02, .01), e], [.005, .005, .004], 4, ref=(0, 1, .1)), "Papier2"), (extrude(etoile(6, .03, .013), -.006, .006, .2, rot(-90, 0, 0), e), "FeuE2")]
    return P


def s_multi(axes, w):
    P = []
    pr = B2.profil(w * .62, .006, .003)
    for y, e in ((.055, .86), (-.055, .86), (.1, .7), (-.1, .7)):
        for ax in axes:
            B2.bande(P, ax * e, lambda i, n: "MulE" if abs(y) < .08 else "MulG", prof=pr, y=y)
    return P


def s_chaos(axes, w):
    r = np.random.default_rng(5); P = []
    for ax in axes:
        for k, (p, t, n) in enumerate(stations(ax, .07)):
            d = V(n * r.choice([-1, 1]) + t * r.uniform(-1, 1), r.uniform(-.9, .9))
            P.append((cone_(V(p + n * np.sign(d @ V(n)) * w * .6), .022, r.uniform(.08, .15), 4, vers(d)), "InvE" if k % 2 else "InvG"))
            P.append((cbox(V(p, T * (1 if k % 2 else -1)), (.02, .012, .02), .004, rot(r.uniform(0, 90), r.uniform(0, 90), 0)), "InvE"))
    return P


SORTS = [("Feu", s_feu), ("Glace", s_glace), ("Explosif", s_explosif), ("Multi", s_multi), ("Chaos", s_chaos)]


def exporter(nom, bf, dossier):
    parts, prise, _ = bf()
    pts = np.concatenate([t.reshape(-1, 3) for t, _ in parts])
    c = (pts.min(0) + pts.max(0)) / 2 * [1, 0, 1]
    g = Glb(PALETTE)
    r = g.noeud(nom)
    g.noeud(nom + "_Modele", parent=r, translation=-c, mesh=g.maillage(nom, [(t, RENOMME[m]) for t, m in parts]))
    gp = np.array([prise[0], 0, prise[1]]); a = c - gp; a /= np.linalg.norm(a)
    b = np.array([0, 1.0, 0])
    g.noeud("Prise", parent=r, translation=gp + .035 * a - c, rotation=B.matq(np.column_stack([a, b, np.cross(a, b)])))
    g.ecrire(f"{dossier}/{nom}.glb", [r])
    n1 = g.tris
    g = Glb(PALETTE); r = g.noeud(nom + "_Sorts"); axes, w = AXES[nom]
    for s, f in SORTS:
        g.noeud(s, parent=r, translation=-c, mesh=g.maillage(f"{nom}_{s}", f(axes, w)))
    g.ecrire(f"{dossier}/{nom}_Sorts.glb", [r])
    return n1, g.tris


if __name__ == "__main__":
    os.makedirs("v5/Boomerangs", exist_ok=True)
    for _, _, bn, bf in B2.DUOS:
        print(bn, exporter(bn, bf, "v5/Boomerangs"))
