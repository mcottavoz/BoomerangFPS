"""Effets de combat : bouclier (plaques qui tournent autour du porteur)."""
import os, numpy as np
from commun import *
from noyau import Glb
from geo import rot


def bouclier():
    """Six écus hexagonaux en deux rangées décalées, centrés sur le joueur (pieds en y = 0)."""
    P = []
    for k in range(6):
        a = 60 * k; bas = k % 2; y = .62 if bas else 1.22
        R = rot(0, a, 0) @ rot(-8 if bas else 8, 0, 0)
        c = rot(0, a, 0) @ np.array([0, y, .78])
        P += [(extrude(regulier(6, .25, 30), 0, .045, .2, R, c), "Bou2"), (extrude(regulier(6, .19, 30), .045, .065, .2, R, c), "Bou1"),
              (extrude(etoile(5, .085, .038), .065, .085, .1, R, c), "Or")]
    return P


if __name__ == "__main__":
    os.makedirs("v5/Effets", exist_ok=True)
    g = Glb(PALETTE); r = g.noeud("Bouclier", mesh=g.maillage("Bouclier", bouclier())); g.ecrire("v5/Effets/Bouclier.glb", [r]); print("Bouclier", g.tris)
