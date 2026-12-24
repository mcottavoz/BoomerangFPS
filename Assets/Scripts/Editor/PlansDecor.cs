using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Arènes décorées : chaque plan (Assets/Data/Plans/*.json) liste les pièces du kit de décor, les boîtes
    /// de collision, les points d'apparition, les livres et les pièges. Phase4Arenes en fait des scènes.
    ///
    /// Les plans sont écrits dans le repère des fichiers glTF. glTFast inverse l'axe X à l'import :
    /// on inverse donc X (et le sens des rotations autour de Y) en les lisant, voir Point() et Angle().
    /// </summary>
    public static class PlansDecor
    {
        private const string Dossier = "Assets/Data/Plans";
        private const string DossierKit = "Assets/Art/KitDecor";
        private const string DossierLoin = "Assets/Art/KitDecorLoin"; // versions allégées, créées par lod.py
        private const string CheminMatiere = KitArene.DossierMateriaux + "/Kit_Decor.mat";
        private static readonly string[] Fichiers = { "Jardin", "Temple", "Marche" };

        // Format des fichiers (les noms des champs sont ceux du JSON)
        [Serializable] public class Piece { public string n; public float[] p; public float r; public float[] e; }
        [Serializable] public class Boite { public float[] c, t; public float r, rx; public bool sol; }
        [Serializable] public class Point3 { public float[] p; }
        [Serializable] public class Pic { public float[] p; public float decalage; }
        [Serializable] public class Saut { public float[] p, cible; public float haut, elan; }
        [Serializable] public class Paire { public float[] a, b; public float ra, rb; }

        [Serializable]
        public class Plan
        {
            public string cle, nom, description;
            public float taille, intensite;
            public float[] couleur, soleil, direction, ciel, horizon, terre, brouillard;
            public Piece[] pieces;
            public Boite[] collisions;
            public Point3[] apparitions, livres;
            public Pic[] pics;
            public Saut[] tremplins;
            public Paire[] portails;
        }

        public static List<Plan> Charger()
        {
            var plans = new List<Plan>();
            foreach (string nom in Fichiers)
            {
                var texte = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Dossier}/{nom}.json");
                if (texte == null) { Debug.LogWarning($"[PlansDecor] Plan introuvable : {Dossier}/{nom}.json"); continue; }
                plans.Add(JsonUtility.FromJson<Plan>(texte.text));
            }
            return plans;
        }

        public static Color Couleur(float[] c) => new Color(c[0], c[1], c[2]);
        private static Vector3 Point(float[] p) => new Vector3(-p[0], p[1], p[2]);
        private static Vector3 Taille(float[] t) => new Vector3(t[0], t[1], t[2]);
        private static float Angle(float degres) => -degres;

        public static KitArene.Theme Theme(Plan p) => new KitArene.Theme
        {
            nom = p.cle,
            sol = Couleur(p.terre), mur = Couleur(p.horizon), deco = Couleur(p.couleur), accent = Couleur(p.couleur),
            lumiere = Couleur(p.soleil), intensite = p.intensite, directionSoleil = Taille(p.direction),
            ciel = Couleur(p.ciel), horizon = Couleur(p.horizon), terre = Couleur(p.terre), brouillard = Couleur(p.brouillard),
        };

        public static void Construire(Plan plan, KitArene.Constructeur c)
        {
            var modeles = new Dictionary<string, GameObject>();
            var lointains = new Dictionary<string, GameObject>(); // seulement les pièces qui gagnent à être allégées
            Material matiere = null;
            foreach (Piece piece in plan.pieces)
            {
                if (!modeles.TryGetValue(piece.n, out GameObject modele))
                {
                    modele = AssetDatabase.LoadAssetAtPath<GameObject>($"{DossierKit}/{piece.n}.glb");
                    modeles[piece.n] = modele;
                    lointains[piece.n] = AssetDatabase.LoadAssetAtPath<GameObject>($"{DossierLoin}/{System.IO.Path.GetFileName(piece.n)}.glb");
                    if (modele == null) Debug.LogWarning($"[PlansDecor] Pièce introuvable : {piece.n}");
                }
                if (modele == null) continue;
                if (matiere == null) matiere = MatiereCommune(modele);
                c.Decor(modele, lointains[piece.n], Point(piece.p), Angle(piece.r), Taille(piece.e), matiere);
            }

            foreach (Boite b in plan.collisions)
                c.Collision(Point(b.c), Taille(b.t), Quaternion.Euler(b.rx, Angle(b.r), 0f), b.sol);

            foreach (Point3 a in plan.apparitions) c.Apparition(Point(a.p), Vector3.zero);
            foreach (Point3 l in plan.livres) c.PointLivre(Point(l.p));
            foreach (Pic p in plan.pics) c.PiegePics(Point(p.p), p.decalage);
            foreach (Saut t in plan.tremplins) c.Tremplin(Point(t.p), Point(t.cible), t.haut, t.elan);
            foreach (Paire p in plan.portails) c.Portails(Point(p.a), Angle(p.ra), Point(p.b), Angle(p.rb));
        }

        /// <summary>
        /// Toutes les pièces du kit utilisent la même palette : on leur donne le même matériau.
        /// Unity peut alors les dessiner par groupes (SRP Batcher et GPU Resident Drawer) au lieu d'une par une.
        /// </summary>
        private static Material MatiereCommune(GameObject modele)
        {
            Outils.CreerDossier(KitArene.DossierMateriaux);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CheminMatiere);
            if (mat != null) return mat;
            mat = new Material(modele.GetComponentInChildren<Renderer>().sharedMaterial) { name = "Kit_Decor" };
            AssetDatabase.CreateAsset(mat, CheminMatiere);
            return mat;
        }
    }
}
