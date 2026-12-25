"""Bras à la première personne (un par perso, animés) et tenues (chapeaux, lunettes, cape...)."""
import os, json
import numpy as np
import build as B
import build2 as B2
from geo import rot, cbox, chamfer_profile
from commun import *
from noyau import *

CP = chamfer_profile(.58)
# matériaux du bras de chaque perso : (manche, patte, coussinets, bracelet)
BRAS = {"Mochi": ("Creme", "Saumon", "Rose", "Saumon"), "Capitaine Moustache": ("Gris", "GrisClair", "Rose", "Marine"), "Pixel": ("Fourrure", "Brun", "Creme", "Foulard"),
        "Nougat": ("Brun", "Brun", "Blanc2", "Menthe"), "Biscotte": ("Caramel", "Rose", "Creme", "Bandana"), "Nova": ("Lavande", "Lavande", "Pale", "Jaune")}


def bras(p, chemin):
    """Repère caméra : +Z devant, -X à droite de l'écran. La racine se pose sur la caméra du joueur."""
    m, pa, co, br = BRAS[p.nom]
    base = p.nom.replace(" ", "_")
    g = Glb(Palette(p.col), base)
    r = g.noeud("Bras_" + base)
    # L'avant-bras part du coude (hors champ, en bas à droite) vers le poignet ; axe local = +Y
    coude, poignet = np.array([-.40, -.50, .18]), np.array([-.255, -.255, .56])
    q0 = q_vers((0, 1, 0), poignet - coude); L = np.linalg.norm(poignet - coude)
    A = [(tube([(0, -.06, 0), (0, L * .5, 0), (0, L * .93, 0)], [.088, .078, .064], profile=CP, ref=(1, 0, 0)), m), (tube([(0, L * .80, 0), (0, L * .93, 0)], [.076, .074], profile=CP, ref=(1, 0, 0)), br)]
    if p.nom == "Nova":
        A += [(cbox((0, L * k, -.085), (.012, .045, .03), .008), "Branchie") for k in (.25, .5)]
    if p.nom == "Nougat":
        A += [(tube([(0, L * k, 0), (0, L * k + .05, 0)], [.086 - .012 * i] * 2, profile=CP, ref=(1, 0, 0)), "Roux") for i, k in enumerate((.12, .36))]
    av = g.noeud("AvantBras", parent=r, translation=coude, rotation=q0, mesh=g.maillage("AvantBras", A))
    # poing : paume + doigts repliés autour de la prise (axe local Y = avant)
    M = [(cbox((0, .045, 0), (.062, .062, .052), .022), pa)]
    for k in range(3):
        x = (k - 1) * .038
        M += [(cbox((x, .098, .022), (.017, .024, .034), .010), pa), (cbox((x, .092, .058), (.0165, .019, .017), .008), pa)]
    M += [(cbox((.062, .055, .035), (.018, .036, .024), .011, rot(0, 0, 18)), pa), (cbox((0, .04, -.052), (.030, .026, .008), .007), co)]
    M += [(cbox((x, .083, -.044), (.011, .012, .009), .005), co) for x in (-.034, 0, .034)]
    main = g.noeud("Main", parent=av, translation=(0, L * .93, 0), mesh=g.maillage("Main", M))
    # prise : le boomerang part vers l'avant et l'intérieur de l'écran, à plat légèrement incliné
    Rb = q_mat(q0)
    ex = np.array([.62, .30, .72]); ex /= np.linalg.norm(ex)
    ey = np.array([-.30, .93, -.12]); ey -= ex * (ex @ ey); ey /= np.linalg.norm(ey)
    prise = g.noeud("BoomerangEnMain", parent=main, translation=(0, .085, .045), rotation=B.matq(Rb.T @ np.column_stack([ex, ey, np.cross(ex, ey)])))

    def pose(dp=(0, 0, 0), avb=(0, 0, 0), ma=(0, 0, 0), b=1):
        return dict(p=np.array(dp, float), a=q_mul(q_eul(*avb), q0), m=q_eul(*ma), b=b)
    R = pose()

    def cl(ks):
        def f(u):
            for (t0, a), (t1, c) in zip(ks, ks[1:]):
                if t0 <= u <= t1:
                    k = doux((u - t0) / (t1 - t0))
                    return dict(p=a["p"] + (c["p"] - a["p"]) * k, a=q_slerp(a["a"], c["a"], k), m=q_slerp(a["m"], c["m"], k), b=a["b"] if k < .5 else c["b"])
            return ks[-1][1]
        return f
    S, C = B.S2, B.C2
    arme = pose((.09, .07, -.03), (-9, 6, 4), (-30, -10, 0))
    vide = pose((.01, -.10, -.06), (-6, 0, 0), (16, 0, 0), 0)
    CL = [
        ("Idle", 2.4, True, lambda u: pose((0, .006 * S(u), .003 * C(u)), (1.2 * S(u + .1), 0, 0), (0, 0, 1.5 * S(u)))),
        ("Course", .62, True, lambda u: pose((.014 * S(u), -.012 + .012 * C(u * 2), 0), (3 * S(u * 2), 3 * S(u), 0), (0, 0, 5 * S(u)))),
        ("Charge", 1.0, False, cl([(0, R), (.3, pose((.04, .04, -.06), (-10, -7, 3), (-24, -14, 0))), (1, pose((.02, .06, -.10), (-13, -7, 5), (-34, -14, 0)))])),
        ("Lancer", .42, False, cl([(0, arme), (.28, pose((.10, .10, .22), (30, 26, 0), (26, 0, 0))), (.34, pose((.14, .07, .24), (38, 32, 0), (34, 0, 0), 0)), (.62, pose((.17, -.10, .10), (40, 34, 0), (20, 0, 0), 0)), (1, vide)])),
        ("Vide", 2.0, True, lambda u: {**vide, "p": vide["p"] + np.array([0, .005 * S(u), 0])}),
        ("Rattrape", .36, False, cl([(0, vide), (.3, pose((.05, .09, .10), (12, 4, 0), (-14, 0, 0), 0)), (.36, pose((.05, .09, .08), (10, 4, 0), (-14, 0, 0))), (.6, pose((-.02, .02, -.12), (-18, -8, 0), (-16, 0, 0))), (1, R)])),
        ("Melee", .34, False, cl([(0, R), (.22, pose((-.16, .10, -.06), (-14, -46, 14), (0, -20, 30))), (.52, pose((.26, .02, .20), (22, 52, -20), (0, 24, -36))), (.66, pose((.30, -.03, .16), (20, 58, -24), (0, 24, -40))), (1, R)])),
        ("Parade", .5, False, cl([(0, R), (.18, pose((.10, .10, .04), (-10, 14, 26), (0, 62, 34))), (.6, pose((.10, .09, .02), (-11, 14, 26), (0, 62, 34))), (1, R)])),
    ]
    for nom, d, bo, f in CL:
        n = int(round(d * 30)) + 1; t = np.linspace(0, d, n)
        F = [f((i / (n - 1)) % 1.0 if bo else i / (n - 1)) for i in range(n)]
        if bo:
            F[-1] = F[0]
        te = [0] + [i for i in range(1, n) if F[i]["b"] != F[i - 1]["b"]]
        g.animation(nom, [(av, "translation", t, [coude + x["p"] for x in F], "LINEAR"), (av, "rotation", t, [x["a"] for x in F], "LINEAR"), (main, "rotation", t, [x["m"] for x in F], "LINEAR"),
                          (prise, "scale", [t[i] for i in te] + [d + 1e-3], [(F[i]["b"],) * 3 for i in te] + [(F[-1]["b"],) * 3], "STEP")])
    g.ecrire(chemin, [r])
    return g.tris


# ─────────────────────────────── tenues, dans le repère de l'os Head (ou Chest)
HB = B.BPOS["Head"]; TOP = B2.TOP_Y - HB[1]; CY = B2.HEAD_C[1] - HB[1]; FZ = B2.FACE_Z
Z0 = .01


def cyl(y0, y1, r0, r1, m, seg=10, x=0, z=Z0, R=None, s=(1, 1)):
    t = tube([(x, y0, z), (x, y1, z)], [r0, r1], seg, ref=(1, 0, 0), phase=.5, sx=s[0], sy=s[1])
    if R is not None:
        c = np.array([x, y0, z]); t = ((t.reshape(-1, 3) - c) @ R.T + c).reshape(-1, 3, 3)
    return (t, m)


def casquette():
    return [cyl(TOP - .035, TOP + .035, .285, .25, "Rouge", 10), cyl(TOP + .035, TOP + .085, .25, .15, "Rouge", 10), (bille((0, TOP + .088, Z0), .024, 6, 4), "Creme"),
            (cbox((0, TOP - .015, FZ + .075), (.17, .012, .11), .01, rot(9, 0, 0)), "Bleu"), (extrude(regulier(8, .055, 22), 0, .014, .15, rot(-12, 0, 0), (0, TOP + .02, FZ + .012)), "Creme"),
            (extrude(etoile(5, .034, .015), .012, .02, .1, rot(-12, 0, 0), (0, TOP + .021, FZ + .014)), "Bleu")]


def couronne():
    P = [cyl(TOP - .01, TOP + .055, .2, .205, "Or", 10)]
    for k in range(5):
        a = 2 * np.pi * (k + .25) / 5; d = np.array([np.cos(a), 0, np.sin(a)])
        P += [(cone_(d * .175 + [0, TOP + .05, Z0], .058, .12, 4, rot(0, 45 - np.degrees(a), 0), (.55, 1, 1)), "Or"), (bille(d * .178 + [0, TOP + .175, Z0], .02, 6, 4), ("CristalRose", "Cristal")[k % 2]), (bille(d * .2 + [0, TOP + .022, Z0], .018, 6, 4), ("Cristal", "CristalRose")[k % 2])]
    P.append((cyl(TOP + .0, TOP + .03, .17, .15, "Rouge", 10)))
    return P


def haut_de_forme():
    R = rot(0, 0, -9)
    return [cyl(TOP - .012, TOP + .012, .25, .25, "Encre", 12, R=R), cyl(TOP + .01, TOP + .27, .15, .172, "Encre", 12, R=R), cyl(TOP + .015, TOP + .07, .158, .16, "Rouge", 12, R=R), (cbox(R @ np.array([.155, .05, .02]) + [0, TOP, Z0], (.01, .028, .02), .006, R), "Or")]


def paille():
    return [cyl(TOP - .015, TOP + .01, .40, .385, "Paille", 14), cyl(TOP + .005, TOP + .12, .21, .165, "Paille", 12), cyl(TOP + .01, TOP + .05, .218, .205, "Toile1", 12)] + [(x, c) for x, c in
           [(extrude(etoile(6, .042, .02), 0, .014, .1, rot(-8, 0, 0), (.09, TOP + .035, Z0 + .195)), "Blanc"), (bille((.09, TOP + .037, Z0 + .212), .013, 5, 4), "Jaune")]]


def lunettes():
    P = [(cbox((0, CY + .045, FZ + .028), (.04, .009, .01), .004), "Encre")]
    for s in (1, -1):
        P += [(extrude(np.array([(-.082, .05), (.082, .05), (.078, -.02), (.05, -.058), (-.05, -.058), (-.078, -.02)]), 0, .018, .06, None, (s * .108, CY + .035, FZ + .018)), "Encre"),
              (extrude(np.array([(-.066, .037), (.066, .037), (.062, -.016), (.04, -.045), (-.04, -.045), (-.062, -.016)]), .012, .022, .04, None, (s * .108, CY + .035, FZ + .018)), "Verre"),
              (cbox((s * .108 - .02, CY + .045, FZ + .041), (.006, .026, .002), .001, rot(0, 0, -28)), "Glace2"),
              (cbox((s * .288, CY + .06, .14), (.008, .013, .15), .005), "Encre")]
    return P


def bandeau():
    P = [(cbox((0, CY + .135, Z0), (.288, .036, .263), .02), "Rouge"), (extrude(np.array([(-.075, .026), (.075, .026), (.075, -.026), (-.075, -.026)]), 0, .014, .12, None, (0, CY + .135, FZ + .012)), "Metal"), (extrude(etoile(4, .02, .009, 0), .012, .019, .1, None, (0, CY + .135, FZ + .013)), "Encre")]
    P.append((bille((0, CY + .13, -.265), (.04, .036, .03), 6, 4), "Rouge"))
    for s, a in ((1, 24), (-1, 8)):
        P.append((cbox((s * .035, CY + .045, -.30), (.028, .095, .008), .006, rot(18, 0, s * a)), "Rouge"))
    return P


def viking():
    P = [cyl(TOP - .06, TOP + .03, .30, .255, "Metal", 10), cyl(TOP + .03, TOP + .10, .255, .12, "Metal", 10), cyl(TOP - .062, TOP - .015, .308, .302, "Or", 10), (cbox((0, TOP + .03, Z0), (.02, .085, .262), .012), "Or"), (cbox((0, TOP - .10, FZ + .035), (.016, .065, .012), .008), "Or")]
    for s in (1, -1):
        P += [(tube([(s * .27, TOP + .0, Z0), (s * .37, TOP + .03, Z0), (s * .43, TOP + .12, Z0), (s * .42, TOP + .23, Z0)], [.052, .045, .032, .004], 7), "Corne"), (bille((s * .27, TOP + .0, Z0), (.03, .06, .06), 7, 5), "Or")]
    return P


def bonnet():
    P = [cyl(TOP - .055, TOP + .01, .305, .30, "Creme", 12), cyl(TOP + .005, TOP + .075, .285, .24, "Toile2", 12), cyl(TOP + .075, TOP + .135, .24, .12, "Toile2", 12), (bille((0, TOP + .165, Z0), .062, 8, 5), "Creme")]
    for k in range(10):
        a = 2 * np.pi * k / 10
        P.append((cbox((.279 * np.cos(a), TOP + .038, Z0 + .279 * np.sin(a)), (.012, .018, .018), .006, rot(0, -np.degrees(a), 0)), "Toile3"))
    return P


def casque_audio():
    P = []
    arc = [(.315 * np.cos(a), CY + .0 + .30 * np.sin(a), Z0) for a in np.linspace(0, np.pi, 9)]
    P.append((tube(arc, [.022] * 9, 6, ref=(0, 0, 1)), "Encre"))
    for s in (1, -1):
        P += [(tube([(s * .275, CY, Z0), (s * .345, CY, Z0)], [.085, .075], 10, ref=(0, 1, 0)), "Toile1"), (tube([(s * .345, CY, Z0), (s * .358, CY, Z0)], [.045, .04], 8, ref=(0, 1, 0)), "Lumiere")]
    P.append((tube([(.31, CY - .04, .06), (.30, CY - .14, .2), (.16, CY - .16, .33)], [.01] * 3, 5, ref=(0, 1, 0)), "Encre")); P.append((bille((.15, CY - .16, .335), .022, 6, 4), "Encre"))
    return P


def cape():
    P = []
    yh, yb = .105, -.40
    X = np.linspace(-1, 1, 7)
    f = lambda x, k: np.array([x * (.17 + .13 * k), yh + (yb - yh) * k, -.25 - .13 * k - .03 * np.cos(x * np.pi * 3) * k + .05 * abs(x) * (1 - k)])
    for m, dz in (("Rouge", 0), ("Toile3", .012)):
        T = []
        for i in range(6):
            for k in range(4):
                a, b, c, d = f(X[i], k / 4), f(X[i + 1], k / 4), f(X[i + 1], (k + 1) / 4), f(X[i], (k + 1) / 4)
                q = [[a, b, c], [a, c, d]]
                T += q if dz == 0 else [t[::-1] for t in q]
        T = np.array(T) + [0, 0, dz]
        n = np.cross(T[0][1] - T[0][0], T[0][2] - T[0][0])
        if (n[2] < 0) != (dz == 0):
            T = T[:, ::-1]
        P.append((T, m))
    P.append((anneau(.185, .03, 8, 4, rot(6, 22.5, 0), (0, .125, .0), (1, 1, .9)), "Or"))
    return P


TENUES = [("Casquette", "Casquette", "Head", casquette), ("Couronne", "Couronne", "Head", couronne), ("HautDeForme", "Haut-de-forme", "Head", haut_de_forme), ("ChapeauPaille", "Chapeau de paille", "Head", paille),
          ("Lunettes", "Lunettes de soleil", "Head", lunettes), ("Bandeau", "Bandeau ninja", "Head", bandeau), ("Viking", "Casque viking", "Head", viking), ("Bonnet", "Bonnet à pompon", "Head", bonnet),
          ("CasqueAudio", "Casque audio", "Head", casque_audio), ("Cape", "Cape", "Chest", cape)]

if __name__ == "__main__":
    for d in ("BrasFPS", "Tenues"):
        os.makedirs("v5/" + d, exist_ok=True)
    for pn, pf, _, _ in B2.DUOS:
        print(pn, bras(pf(), f"v5/BrasFPS/{pn}.glb"), end="  ")
    for f, n, os_, fn in TENUES:
        g = Glb(PALETTE); r = g.noeud("Tenue_" + f, mesh=g.maillage(f, fn())); g.ecrire(f"v5/Tenues/{f}.glb", [r]); print(f, g.tris, end="  ")
