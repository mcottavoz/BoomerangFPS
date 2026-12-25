"""Huit livres de sorts : un par spell. Repris du principe des livres de base (fermoir, médaillon, gemmes, coins, marque-page),
redessinés pour le style du jeu, avec un décor propre à chaque sort. Les malus ont une chaîne et un cadenas à la place de la sangle."""
import json, os
import numpy as np
from geo import rot, xf, cbox
from commun import *
from noyau import Glb, q_axe, q_mul, q_eul

L, H, E = 0.31, 0.39, 0.10          # demi-largeur, demi-hauteur, demi-épaisseur
FACE = E + 0.004


# ─────────────────────────────── emblèmes (plan XY, tournés vers +Z, rayon ~0,12)
def e_feu():
    f = np.array([(0, .135), (.035, .075), (.062, .092), (.09, .02), (.078, -.055), (.04, -.105), (-.04, -.105), (-.082, -.05), (-.088, .015), (-.052, .06), (-.03, .035)])
    g = np.array([(.005, .055), (.03, .005), (.045, -.04), (.024, -.085), (-.024, -.085), (-.046, -.045), (-.03, -.01)])
    return [(extrude(f, 0, .026, .08), "FeuE"), (extrude(g, .02, .04, .1), "FeuE2")]


def e_explosif():
    P = [(extrude(regulier(10, .078, 18, (-.012, -.025)), 0, .034, .18), "Noir"), (extrude(regulier(6, .02, 0, (-.04, .008)), .03, .04, .2), "Pierre2"),
         (cbox((.046, .042, .014), (.022, .014, .014), .005, rot(0, 0, -45)), "ExpG")]
    P += [(cbox((.07, .07, .014), (.02, .005, .005), .002, rot(0, 0, 50)), "Papier2"), (cbox((.088, .088, .014), (.012, .005, .005), .002, rot(0, 0, 15)), "Papier2")]
    P.append((extrude(etoile(6, .042, .017, 90, (.105, .092)), .002, .028, .2), "FeuE2"))
    return P


def e_glace():
    P = []
    for k in range(6):
        R = rot(0, 0, 60 * k)
        P.append((cbox(R @ np.array([0, .062, .014]), (.0105, .062, .012), .005, R), "GelE"))
        for s in (1, -1):
            P.append((cbox(R @ np.array([s * .021, .092, .014]), (.007, .026, .010), .003, R @ rot(0, 0, -s * 50)), "GelE"))
    P.append((extrude(regulier(6, .034), 0, .036, .2), "Neige"))
    return P


def mini_boom(R, t, c1, c2, e=.028):
    v = np.array([(-.115, -.04), (0, .055), (.115, -.04), (.098, -.068), (0, .008), (-.098, -.068)])
    P = [(extrude(v, 0, e, .06, R, t), c1)]
    for s in (1, -1):
        P.append((extrude(np.array([(s * .115, -.04), (s * .086, -.016), (s * .068, -.044), (s * .098, -.068)]), .002, e + .004, .06, R, t), c2))
    return P


def e_multi():
    P = []
    for k, (y, e) in enumerate(((-.072, 1.0), (-.005, .86), (.058, .7))):   # trois boomerangs empilés
        v = np.array([(-.112, -.036), (-.1, -.004), (0, .05), (.1, -.004), (.112, -.036), (0, .012)]) * e + [0, y]
        P.append((extrude(v, 0, .028, .05), ("MulE", "MulG", "MulE")[k]))
    return P


def e_tele():
    a = np.linspace(0, np.pi, 7)
    o = np.concatenate([np.column_stack([-.115 * np.cos(a), .068 * np.sin(a)]), np.column_stack([.115 * np.cos(a), -.068 * np.sin(a)])[1:-1]])
    P = [(extrude(o, 0, .022, .05), "Papier"), (extrude(regulier(8, .05), .02, .034, .1), "TelE"), (extrude(regulier(4, .03, 90, ry=.042), .032, .042, .1), "Encre")]
    for x, y, r in ((0, .105, 0), (.07, .088, -28), (-.07, .088, 28)):
        P.append((cbox((x, y, .012), (.008, .02, .01), .004, rot(0, 0, r)), "TelE"))
    return P


def e_bouclier():
    b = np.array([(0, .115), (.05, .098), (.095, .1), (.092, .01), (.062, -.062), (0, -.12), (-.062, -.062), (-.092, .01), (-.095, .1), (-.05, .098)])
    return [(extrude(b, 0, .026, .06), "BouG"), (extrude(b * .74, .02, .034, .06), "BouE"), (extrude(etoile(5, .05, .023, 90, (0, .008)), .032, .046, .1), "Or")]


def e_inversion():
    f = np.array([(-.022, -.1), (-.022, .03), (-.052, .03), (0, .105), (.052, .03), (.022, .03), (.022, -.1)]) * .95
    return [(extrude(f, 0, .028, .06, t=(-.05, .005, 0)), "InvE"), (extrude(-f, 0, .028, .06, t=(.05, -.005, 0)), "Papier")]


def e_lenteur():
    P = [(cbox((0, -.075, .014), (.105, .02, .014), .008), "LenE"), (cbox((.092, -.035, .014), (.02, .042, .013), .008, rot(0, 0, -12)), "LenE")]
    for i, r in enumerate((.074, .052, .031, .013)):
        P.append((extrude(regulier(9, r, 20 * i, (-.02 + .004 * i, .012)), .004 + .011 * i, .022 + .011 * i, .06), ("Cuir", "Bois", "Cuir", "Jaune")[i]))
    for x, r in ((.088, 14), (.112, -14)):
        P += [(cbox((x, .026, .014), (.004, .024, .004), .0015, rot(0, 0, r)), "LenE"), (bille((x - np.sin(np.radians(r)) * .024, .052, .014), .009, 6, 4), "Encre")]
    return P


# ─────────────────────────────── décors propres à chaque sort : (statiques, orbite)
rng = np.random.default_rng(3)


def d_feu():
    S = []
    for x, h, a in ((-.2, .1, 10), (-.09, .16, 4), (.04, .12, -4), (.16, .19, -8), (.26, .1, -14)):
        S += [(cone_((x, H - .01, 0), .055, h, 5, rot(0, 0, a), (1, 1, .9)), "FeuE"), (cone_((x + .004, H - .01, .02), .03, h * .62, 5, rot(0, 0, a)), "FeuE2")]
    for y, h in ((.2, .09), (-.02, .12), (-.22, .08)):
        S.append((cone_((L - .01, y, 0), .045, h, 5, rot(0, 0, -62)), "FeuE"))
    O = [(cbox((r * np.cos(a), y, r * np.sin(a)), (.014,) * 3, .005, rot(30, 45, 0)), "FeuE2") for r, a, y in ((.46, .3, .2), (.44, 2.4, -.1), (.47, 4.4, .32))]
    return S, O


def d_explosif():
    S = [(tube([(.12, H, 0), (.14, H + .07, 0), (.2, H + .11, .01), (.26, H + .1, .02)], [.014, .013, .012, .012], 5), "Papier2"),
         (extrude(etoile(7, .075, .03, 90), -.02, .02, .25, t=(.275, H + .11, .02)), "FeuE2"), (extrude(etoile(7, .048, .022, 70), -.034, .034, .25, t=(.275, H + .11, .02)), "ExpE")]
    for s in (1, -1):   # bâtons de dynamite sous la tranche
        S += [(tube([(L + .025, s * .12 - .085, 0), (L + .025, s * .12 + .085, 0)], [.036, .036], 8), "ExpE" if s > 0 else "Rouge"), (tube([(L + .025, s * .12 - .02, 0), (L + .025, s * .12 + .02, 0)], [.04, .04], 8), "Papier2")]
    for x in (-.17, -.04, .09, .22):
        S.append((bille((x, H + .012, .05), .018, 6, 4), "ExpG"))
    O = [(cbox((r * np.cos(a), y, r * np.sin(a)), (.018, .012, .015), .004, rot(20, a * 57, 30)), "Noir") for r, a, y in ((.45, .8, .1), (.47, 2.9, -.2), (.44, 5, .25))]
    return S, O


def d_glace():
    S = []
    for x, y, h, a, r in ((-.24, H - .02, .16, 22, .04), (-.14, H - .02, .1, 6, .03), (.23, H - .03, .2, -24, .045), (.13, H - .02, .11, -4, .032), (L - .02, .12, .13, -70, .035), (L - .02, -.24, .15, -112, .038)):
        S += [(t, c) for t, c in zip(cristal((x, y, 0), r, h, rot(0, 0, a)), ("GelE", "Neige"))]
    for x, h in ((-.2, .07), (-.12, .12), (-.03, .06), (.07, .1), (.16, .05), (.24, .09)):   # stalactites
        S.append((cone_((x, -H + .01, .03), .026, h, 5, rot(180, 0, 0)), "Glace2"))
    S.append((cbox((-.02, H + .012, 0), (.2, .02, .085), .016), "Neige"))
    O = [(extrude(etoile(6, .03, .012), -.006, .006, .1, rot(0, a * 57, 0), (r * np.cos(a), y, r * np.sin(a))), "GelE") for r, a, y in ((.46, .4, .15), (.45, 2.6, -.15), (.47, 4.6, .3))]
    return S, O


def d_multi():
    O = []
    for k in range(3):
        a = 2 * np.pi * k / 3
        O += [(t * .82 + np.array([.47 * np.cos(a), -.12 + .14 * k, .47 * np.sin(a)]), c) for t, c in mini_boom(rot(68, 90 - np.degrees(a), 0), (0, 0, 0), "MulE", "MulG", .022)]
    S = []
    for x, a, e in ((-.17, 24, .8), (.02, 0, 1.0), (.2, -24, .8)):   # éventail sur la tranche haute
        S += [(t * np.array([e, e, 1]) + np.array([x, H + .05 * e, -.011]), c) for t, c in mini_boom(rot(0, 0, a), (0, 0, 0), "MulE", "MulG", .022)]
    return S, O


def d_tele():
    O = [(anneau(.45, .011, 20, 4, rot(16, 0, 10)), "TelE")]
    for k in range(5):
        a = 2 * np.pi * k / 5
        p = rot(16, 0, 10) @ np.array([.45 * np.cos(a), 0, .45 * np.sin(a)])
        O += [(t, "TelE" if k % 2 else "TelG") for t in cristal(p - [0, .035, 0], .022, .08, rot(0, 0, 0), 4)]
    S = [(cone_((x, H - .005, 0), .035, h, 4), "TelG") for x, h in ((-.2, .06), (0, .1), (.2, .06))]
    return S, O


def d_bouclier():
    S = [(cbox((L + .008, 0, 0), (.022, .3, E + .012), .012), "BouG")]
    for y in (-.22, 0, .22):
        S.append((bille((L + .032, y, 0), .024, 6, 4), "BouE"))
    for x in (-.19, 0, .19):
        S.append((cbox((x, H + .006, 0), (.05, .018, E + .01), .01), "BouG"))
    O = []
    for k in range(3):
        a = 2 * np.pi * k / 3
        O.append((extrude(np.array([(0, .06), (.05, .045), (.045, -.01), (0, -.065), (-.045, -.01), (-.05, .045)]), -.01, .012, .15, rot(0, 90 - np.degrees(a), 0), (.46 * np.cos(a), 0, .46 * np.sin(a))), "BouE"))
    return S, O


def d_inversion():
    S = []
    for s in (1, -1):   # cornes recourbées
        S.append((tube([(s * .15, H - .02, 0), (s * .2, H + .08, 0), (s * .27, H + .13, 0), (s * .3, H + .2, 0)], [.038, .032, .022, .004], 6), "Corne"))
    for y in (-.24, -.08, .08, .24):
        S.append((cone_((L - .005, y, 0), .028, .06, 4, rot(0, 0, -90)), "InvG"))
    O = [(extrude(np.array([(-.02, -.03), (.03, 0), (-.02, .03)]) * 1.3, -.008, .008, .1, rot(0, 180 - np.degrees(a), 0), (.46 * np.cos(a), y, .46 * np.sin(a))), "InvE") for a, y in ((.2, .15), (2.3, -.15), (4.4, .05))]
    return S, O


def d_lenteur():
    S = [(cbox((-.06, H + .008, .01), (.2, .02, .085), .016), "Feuille2"), (cbox((-.2, H - .05, FACE), (.05, .05, .012), .01, rot(0, 0, 10)), "Feuille2")]
    for x, h, r in ((-.22, .1, .05), (-.13, .065, .036)):
        S += [(tube([(x, H, .02), (x, H + h, .02)], [.016, .013], 6), "Papier"), (cone_((x, H + h - .012, .02), r, r * .95, 8), "Tuile" if h > .08 else "LenG")]
    # escargot posé sur la tranche
    S += [(cbox((.13, H + .02, 0), (.09, .02, .03), .012), "LenE"), (cbox((.21, H + .055, 0), (.02, .035, .02), .01, rot(0, 0, -14)), "LenE")]
    for i, r in enumerate((.065, .045, .025)):
        S += [(extrude(regulier(9, r, 20 * i, (.115, H + .085)), -.028 - .008 * i, .028 + .008 * i, .06), ("Cuir", "Bois", "Cuir")[i])]
    for dz in (.012, -.012):
        S += [(tube([(.215, H + .085, dz), (.228, H + .125, dz * 1.6)], [.004, .004], 4), "LenE"), (bille((.228, H + .13, dz * 1.6), .009, 5, 4), "Encre")]
    for x, h in ((-.22, .09), (-.05, .13), (.03, .07), (.2, .1)):   # coulures
        S.append((cbox((x, -H + .03 - h / 2, FACE - .01), (.022, h / 2 + .02, .014), .012), "LenE"))
    return S, []


SORTS = [  # nom de fichier, nom affiché, préfixe de couleur, malus, emblème, décor, breloque
    ("Feu", "Boomerang Enflammé", "Feu", False, e_feu, d_feu),
    ("Explosif", "Boomerang Explosif", "Exp", False, e_explosif, d_explosif),
    ("Glace", "Boomerang de Glace", "Gel", False, e_glace, d_glace),
    ("Multi", "Multi-Boomerang", "Mul", False, e_multi, d_multi),
    ("Telekinesie", "Télékinésie", "Tel", False, e_tele, d_tele),
    ("Bouclier", "Bouclier", "Bou", False, e_bouclier, d_bouclier),
    ("Inversion", "Inversion", "Inv", True, e_inversion, d_inversion),
    ("Lenteur", "Malédiction Lenteur", "Len", True, e_lenteur, d_lenteur),
]


def plat(c, malus, avant):
    """Un plat de couverture. z local : 0 = face intérieure, vers +Z si avant."""
    s = 1 if avant else -1
    z = lambda v: s * v
    P = [(cbox((0, 0, z(.012)), (L, H, .018), .012), c + "2"), (cbox((.018, 0, z(.026)), (L - .062, H - .045, .008), .006), c + "1")]
    for y in (1, -1):   # coins protégés
        P += [(cbox((L - .045, y * (H - .045), z(.014)), (.055, .055, .026), .014), c + "G"),
              (extrude(regulier(6, .021, 30), 0, .014, .25, rot(0, 0 if avant else 180, 0), (L - .045, y * (H - .045), z(.038))), c + "E"),
              (cbox((-L + .05, y * (H - .05), z(.03)), (.03, .03, .009), .008), c + "G")]
    # médaillon
    R = rot(0, 0 if avant else 180, 0)
    P += [(extrude(regulier(10, .178, 18), 0, .018, .05, R, (.018, 0, z(.03))), c + "G"), (extrude(regulier(10, .15, 18), .012, .024, .04, R, (.018, 0, z(.03))), c + "2")]
    return P


def fermoir(c, malus):
    """Sangle à boucle (bonus) ou chaîne à cadenas (malus), sur la tranche."""
    P = []
    if not malus:
        for y in (.235, -.235):
            P += [(cbox((.0, y, 0), (L + .014, .026, E + .042), .01), "Cuir"), (cbox((L + .016, y, 0), (.012, .036, .038), .01), c + "G")]
        return P
    for y, inc in ((.235, 0), (-.235, 0)):
        for k in range(9):
            x = -L + .03 + k * (2 * L - .0) / 8.6
            for s in (1, -1):
                P.append((cbox((x, y, s * (E + .044)), (.038, .017 if k % 2 else .007, .007 if k % 2 else .015), .005), "InvG"))
        P.append((cbox((L + .012, y, 0), (.01, .014, E + .03), .005), "InvG"))
    P += [(cbox((L + .035, 0, 0), (.026, .062, .056), .016), c + "G"), (cbox((L + .063, -.008, 0), (.004, .018, .009), .002), "Noir")]
    for z in (.03, -.03):
        P.append((cbox((L + .032, .085, z), (.009, .035, .009), .003), "BouG"))
    P.append((cbox((L + .032, .116, 0), (.009, .009, .038), .003), "BouG"))
    return P


def construire(nom, c, malus, emb, deco, chemin):
    g = Glb(PALETTE)
    racine = g.noeud("Livre_" + nom)
    S, O = deco()
    corps = [(cbox((.012, 0, 0), (L - .035, H - .03, E - .012), .01), "Papier")]
    for y in np.linspace(-H + .07, H - .07, 9):   # pages visibles sur la tranche
        corps.append((cbox((L - .022, 0, (y / H) * (E - .02)), (.004, H - .036, .003), .001), "Papier2"))
    dos = [(tube([(-L + .005, -H, 0), (-L + .005, H, 0)], [E + .02, E + .02], 8, ref=(1, 0, 0), sx=.72, phase=.5), c + "2")]
    for y in (-.26, -.09, .09, .26):
        dos.append((tube([(-L + .003, y - .02, 0), (-L + .003, y + .02, 0)], [E + .034, E + .034], 8, ref=(1, 0, 0), sx=.72, phase=.5), c + "G"))
    arr = [(t + [0, 0, -E], m) for t, m in plat(c, malus, False)]
    arr += [(t * [-1, 1, -1] + [.018, 0, -E - .052], m) for t, m in emb()]
    g.noeud("Corps", parent=racine, mesh=g.maillage(nom + "_Corps", corps + dos + arr + S))
    # couverture avant, articulée sur le dos
    piv = np.array([-L, 0, E])
    av = [(t + [0, 0, E] - piv, m) for t, m in plat(c, malus, True)] + [(t + [.018, 0, E + .052] - piv, m) for t, m in emb()]
    couv = g.noeud("Couverture", parent=racine, translation=piv, mesh=g.maillage(nom + "_Couverture", av))
    ferm = g.noeud("Fermoir", parent=racine, mesh=g.maillage(nom + "_Fermoir", fermoir(c, malus)))
    page_m = g.maillage("Page", [(cbox((L - .03, 0, 0), (L - .035, H - .036, .0025), .001), "Papier")])
    pages = [g.noeud(f"Page{k}", parent=racine, translation=(-L + .02, 0, E - .008 - .008 * k), mesh=page_m) for k in range(3)]
    eclat = g.noeud("Eclat", parent=racine, translation=(.02, 0, E + .03), scale=(0, 0, 0),
                    mesh=g.maillage(nom + "_Eclat", [(t * 1.5, m) for t, m in emb()] + [(extrude(etoile(10, .3, .2), -.012, -.004, .02), c + "1")]))
    # marque-page
    mp = [(cbox((0, -.06, 0), (.024, .07, .004), .003), c + "E"), (cbox((0, -.135, 0), (.034, .014, .01), .006), c + "G")]
    mp += [(t * .34 + np.array([0, -.185, -.004]), m) for t, m in emb()]
    marque = g.noeud("MarquePage", parent=racine, translation=(.12, -H + .02, .0), mesh=g.maillage(nom + "_MarquePage", mp))
    orb = g.noeud("Orbite", parent=racine, mesh=g.maillage(nom + "_Orbite", O)) if O else None

    ouvre, plein = [0, .16, .5, .8, 1.1], (1, 1, 1)
    # Flotte : boucle de 4 s
    t = np.linspace(0, 4, 17)
    can = [(marque, "rotation", t, [q_eul(6 * np.sin(np.pi * x), 0, 14 * np.sin(np.pi * x + .6)) for x in t], "LINEAR"),
           (couv, "rotation", [0, 4], [q_eul()] * 2, "LINEAR"), (eclat, "scale", [0, 4], [(0, 0, 0)] * 2, "STEP"), (ferm, "scale", [0, 4], [plein] * 2, "STEP"), (ferm, "translation", [0, 4], [(0, 0, 0)] * 2, "STEP")]
    can += [(p, "rotation", [0, 4], [q_eul()] * 2, "LINEAR") for p in pages]
    if orb is not None:
        can.append((orb, "rotation", t, [q_axe((0, 1, 0), 90 * x) for x in t], "LINEAR"))
    g.animation("Flotte", can)
    # Ouvre : le fermoir saute, la couverture s'ouvre, les pages défilent, l'emblème jaillit
    t = np.linspace(0, 1.1, 34)
    ease = lambda x, a, b: float(np.clip((x - a) / (b - a), 0, 1)) ** 2 * (3 - 2 * float(np.clip((x - a) / (b - a), 0, 1)))
    can = [(couv, "rotation", t, [q_axe((0, 1, 0), -158 * ease(x, .12, .5) + 8 * np.sin(ease(x, .5, .75) * np.pi)) for x in t], "LINEAR"),
           (ferm, "scale", t, [(1 - ease(x, .02, .2),) * 3 for x in t], "LINEAR"), (ferm, "translation", t, [(.25 * ease(x, 0, .2), 0, 0) for x in t], "LINEAR"),
           (eclat, "scale", t, [(1.0 * ease(x, .3, .6) * (1 + .12 * np.sin(x * 14)),) * 3 for x in t], "LINEAR"),
           (marque, "rotation", t, [q_eul(0, 0, 30 * np.sin(6 * x) * (1 - x / 1.1)) for x in t], "LINEAR")]
    can += [(p, "rotation", t, [q_axe((0, 1, 0), -(150 - 10 * k) * ease(x, .24 + .09 * k, .58 + .09 * k)) for x in t], "LINEAR") for k, p in enumerate(pages)]
    if orb is not None:
        can.append((orb, "rotation", t, [q_axe((0, 1, 0), 330 * ease(x, 0, 1.1)) for x in t], "LINEAR"))
    g.animation("Ouvre", can)
    g.ecrire(chemin, [racine])
    return g.tris


def embleme(nom, emb, chemin):
    g = Glb(PALETTE)
    n = g.noeud("Embleme_" + nom, mesh=g.maillage(nom, emb()))
    g.ecrire(chemin, [n])


if __name__ == "__main__":
    os.makedirs("v5/Livres", exist_ok=True); os.makedirs("v5/Emblemes", exist_ok=True)
    for f, n, c, m, e, d in SORTS:
        print(f, construire(f, c, m, e, d, f"v5/Livres/{f}.glb"), os.path.getsize(f"v5/Livres/{f}.glb") // 1024, "Ko")
        embleme(f, e, f"v5/Emblemes/{f}.glb")
