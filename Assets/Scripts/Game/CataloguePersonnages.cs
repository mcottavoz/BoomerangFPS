using UnityEngine;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Look complet d'un joueur : personnage, boomerang, variante de couleur et tenue.
    /// Purement visuel (tous les personnages ont la même hitbox et tous les boomerangs volent pareil).
    /// Tient dans un seul entier, qui circule sur le réseau.
    /// </summary>
    public struct Look
    {
        public int personnage, boomerang, variante, tenue;

        public int Code => personnage | (boomerang << 4) | (variante << 8) | (tenue << 12);

        /// <summary>Reconstruit un look à partir du code reçu, en corrigeant les valeurs impossibles.</summary>
        public static Look DepuisCode(int code) => new Look
        {
            personnage = Mathf.Clamp(code & 15, 0, CataloguePersonnages.Tous.Length - 1),
            boomerang = Mathf.Clamp((code >> 4) & 15, 0, CataloguePersonnages.Tous.Length - 1),
            variante = Mathf.Clamp((code >> 8) & 15, 0, CataloguePersonnages.NombreVariantes - 1),
            tenue = Mathf.Clamp((code >> 12) & 15, 0, CataloguePersonnages.Tenues.Length - 1),
        };

        public static Look ParDefaut => new Look { personnage = CataloguePersonnages.ParDefaut, boomerang = CataloguePersonnages.ParDefaut };
    }

    /// <summary>
    /// Personnages, boomerangs, variantes de couleur et tenues. Les numéros circulent sur le réseau :
    /// ajouter une entrée à la FIN d'une liste, ne pas changer l'ordre.
    ///
    /// Fichiers (dans Assets/Resources, importés par glTFast) :
    ///   Personnages/{Fichier}   Boomerangs/{FichierBoomerang}   Boomerangs/{FichierBoomerang}_Sorts
    ///   BrasFPS/{Fichier}       Tenues/{Fichier}                Palettes/{Fichier}_1 et _2
    /// </summary>
    public static class CataloguePersonnages
    {
        public readonly struct Fiche
        {
            public readonly string Nom, Court, Fichier, Boomerang, FichierBoomerang;
            public readonly Color Couleur;
            public readonly string[] Variantes;

            public Fiche(string nom, string court, string fichier, string boomerang, string fichierBoomerang, Color couleur, params string[] variantes)
            {
                Nom = nom; Court = court; Fichier = fichier;
                Boomerang = boomerang; FichierBoomerang = fichierBoomerang; Couleur = couleur; Variantes = variantes;
            }
        }

        public readonly struct FicheTenue
        {
            public readonly string Nom, Fichier, Os; // Os : "Head" ou "Chest"
            public FicheTenue(string nom, string fichier, string os = "Head") { Nom = nom; Fichier = fichier; Os = os; }
        }

        public static readonly Fiche[] Tous =
        {
            new Fiche("Mochi", "Mochi", "Mochi", "Classico", "Classico", new Color32(236, 140, 104, 255), "Chocolat", "Minuit"),
            new Fiche("Capitaine Moustache", "Capitaine", "Capitaine_Moustache", "Croissant Lunaire", "Croissant_Lunaire", new Color32(142, 149, 158, 255), "Corsaire", "Caramel"),
            new Fiche("Pixel", "Pixel", "Pixel", "Éclair", "Eclair", new Color32(226, 122, 58, 255), "Arctique", "Néon"),
            new Fiche("Nougat", "Nougat", "Nougat", "Nuage", "Nuage", new Color32(196, 94, 46, 255), "Sakura", "Fumé"),
            new Fiche("Biscotte", "Biscotte", "Biscotte", "Spirale", "Spirale", new Color32(200, 134, 74, 255), "Vanille", "Cacao"),
            new Fiche("Nova", "Nova", "Nova", "Étoile", "Etoile", new Color32(184, 164, 220, 255), "Corail", "Abysse"),
        };

        public static readonly FicheTenue[] Tenues =
        {
            new FicheTenue("Aucune", null),
            new FicheTenue("Casquette", "Casquette"),
            new FicheTenue("Couronne", "Couronne"),
            new FicheTenue("Haut-de-forme", "HautDeForme"),
            new FicheTenue("Chapeau de paille", "ChapeauPaille"),
            new FicheTenue("Lunettes de soleil", "Lunettes"),
            new FicheTenue("Bandeau ninja", "Bandeau"),
            new FicheTenue("Casque viking", "Viking"),
            new FicheTenue("Bonnet à pompon", "Bonnet"),
            new FicheTenue("Casque audio", "CasqueAudio"),
            new FicheTenue("Cape", "Cape", "Chest"),
        };

        /// <summary>Couleurs d'origine + 2 variantes.</summary>
        public const int NombreVariantes = 3;

        /// <summary>Personnage proposé par défaut.</summary>
        public const int ParDefaut = 5; // Nova

        public static int Borner(int index) => Mathf.Clamp(index, 0, Tous.Length - 1);
        public static Fiche Get(int index) => Tous[Borner(index)];

        public static string NomVariante(int personnage, int variante) =>
            variante <= 0 ? "Origine" : Get(personnage).Variantes[Mathf.Clamp(variante - 1, 0, NombreVariantes - 2)];

        // ─── Chargement (null + avertissement si le fichier manque) ───

        public static GameObject ChargerModele(int i) => Charger("Personnages/" + Get(i).Fichier);
        public static GameObject ChargerBras(int i) => Charger("BrasFPS/" + Get(i).Fichier);
        public static GameObject ChargerBoomerang(int i) => Charger("Boomerangs/" + Get(i).FichierBoomerang);
        public static GameObject ChargerSorts(int i) => Charger("Boomerangs/" + Get(i).FichierBoomerang + "_Sorts");

        public static GameObject ChargerTenue(int i) =>
            i <= 0 || i >= Tenues.Length ? null : Charger("Tenues/" + Tenues[i].Fichier);

        public static Texture2D ChargerPalette(int personnage, int variante) =>
            variante <= 0 ? null : Resources.Load<Texture2D>($"Palettes/{Get(personnage).Fichier}_{variante}");

        // Modèles déjà chargés : Resources.Load refait une recherche par nom à chaque appel (chaque lancer, chaque livre)
        private static readonly System.Collections.Generic.Dictionary<string, GameObject> modeles = new System.Collections.Generic.Dictionary<string, GameObject>();

        /// <summary>
        /// Charge à l'avance les boomerangs de tout le monde, un par image : pas d'à-coup au premier lancer de chacun.
        /// </summary>
        public static System.Collections.IEnumerator Precharger()
        {
            foreach (Fiche f in Tous)
                foreach (string chemin in new[] { "Boomerangs/" + f.FichierBoomerang, "Boomerangs/" + f.FichierBoomerang + "_Sorts" })
                {
                    if (modeles.TryGetValue(chemin, out GameObject deja) && deja != null) continue;
                    ResourceRequest r = Resources.LoadAsync<GameObject>(chemin);
                    yield return r;
                    if (r.asset is GameObject go) modeles[chemin] = go;
                }
        }

        private static GameObject Charger(string chemin)
        {
            if (modeles.TryGetValue(chemin, out GameObject go) && go != null) return go;
            go = Resources.Load<GameObject>(chemin);
            modeles[chemin] = go;
            if (go == null) Debug.LogWarning($"⚠️ Modèle introuvable : Resources/{chemin}.glb (le package glTFast est-il installé ?)");
            return go;
        }
    }
}
