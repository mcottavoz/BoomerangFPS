using UnityEngine;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Liste des personnages jouables et de leur boomerang.
    /// L'index dans ce tableau est ce qui circule sur le réseau (comme la couleur).
    ///
    /// Les modèles sont des .glb importés par glTFast, rangés dans Resources :
    ///   Assets/Resources/Personnages/{Fichier}.glb  (rigué, 7 animations)
    ///   Assets/Resources/Boomerangs/{FichierBoomerang}.glb
    /// Tous les personnages ont le même gabarit (même hitbox) et le même squelette.
    /// </summary>
    public static class CataloguePersonnages
    {
        public readonly struct Fiche
        {
            public readonly string Nom, Court, Fichier, Boomerang, FichierBoomerang;
            public readonly Color Couleur;

            public Fiche(string nom, string court, string fichier, string boomerang, string fichierBoomerang, Color couleur)
            {
                Nom = nom; Court = court; Fichier = fichier;
                Boomerang = boomerang; FichierBoomerang = fichierBoomerang; Couleur = couleur;
            }
        }

        public static readonly Fiche[] Tous =
        {
            new Fiche("Mochi", "Mochi", "Mochi", "Classico", "Classico", new Color32(236, 140, 104, 255)),
            new Fiche("Capitaine Moustache", "Capitaine", "Capitaine_Moustache", "Croissant Lunaire", "Croissant_Lunaire", new Color32(142, 149, 158, 255)),
            new Fiche("Pixel", "Pixel", "Pixel", "Éclair", "Eclair", new Color32(226, 122, 58, 255)),
            new Fiche("Nougat", "Nougat", "Nougat", "Nuage", "Nuage", new Color32(196, 94, 46, 255)),
            new Fiche("Biscotte", "Biscotte", "Biscotte", "Spirale", "Spirale", new Color32(200, 134, 74, 255)),
            new Fiche("Nova", "Nova", "Nova", "Étoile", "Etoile", new Color32(184, 164, 220, 255)),
        };

        /// <summary>Personnage proposé par défaut.</summary>
        public const int ParDefaut = 5; // Nova

        public static int Borner(int index) => Mathf.Clamp(index, 0, Tous.Length - 1);
        public static Fiche Get(int index) => Tous[Borner(index)];

        public static GameObject ChargerModele(int index)
        {
            var f = Get(index);
            var go = Resources.Load<GameObject>("Personnages/" + f.Fichier);
            if (go == null)
                Debug.LogWarning($"⚠️ Modèle introuvable : Resources/Personnages/{f.Fichier}.glb " +
                                 "(le package glTFast est-il installé ?). Le personnage en cubes est gardé.");
            return go;
        }

        public static GameObject ChargerBoomerang(int index)
        {
            var f = Get(index);
            var go = Resources.Load<GameObject>("Boomerangs/" + f.FichierBoomerang);
            if (go == null)
                Debug.LogWarning($"⚠️ Boomerang introuvable : Resources/Boomerangs/{f.FichierBoomerang}.glb");
            return go;
        }
    }
}
