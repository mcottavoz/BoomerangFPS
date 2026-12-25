using UnityEngine;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Paramètres du joueur, sauvegardés entre deux lancements (PlayerPrefs).
    /// Un seul endroit pour lire/écrire : le menu, la caméra et le réseau passent tous par ici.
    /// </summary>
    public static class ParametresJeu
    {
        // Clés PlayerPrefs ("Volume" et "Sensibilite" existaient déjà : on garde les mêmes noms)
        private const string CleVolume = "Volume";
        private const string CleSensibilite = "Sensibilite";
        private const string CleFov = "FOV";
        private const string CleQualite = "Qualite";
        private const string ClePleinEcran = "PleinEcran";
        private const string ClePseudo = "Pseudo";
        private const string CleCouleur = "Couleur";
        private const string CleAdresse = "DerniereAdresse";
        private const string ClePersonnage = "Personnage";
        private const string CleBoomerang = "Boomerang";
        private const string CleVariante = "Variante";
        private const string CleTenue = "Tenue";
        private const string CleMusique = "VolumeMusique";
        private const string CleSecousses = "Secousses";
        private const string CleImages = "ImagesMax";

        public const int LongueurMaxPseudo = 16;

        /// <summary>Couleurs proposées aux joueurs (le numéro circule sur le réseau).</summary>
        public static readonly Color[] Palette =
        {
            new Color(0.90f, 0.25f, 0.25f), // rouge
            new Color(0.25f, 0.55f, 0.95f), // bleu
            new Color(0.30f, 0.80f, 0.35f), // vert
            new Color(0.98f, 0.80f, 0.20f), // jaune
            new Color(0.70f, 0.35f, 0.90f), // violet
            new Color(1.00f, 0.55f, 0.15f), // orange
        };

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(CleVolume, 1f);
            set { PlayerPrefs.SetFloat(CleVolume, Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); }
        }

        /// <summary>Volume de la musique seule (le volume général s'applique par-dessus).</summary>
        public static float VolumeMusique
        {
            get => PlayerPrefs.GetFloat(CleMusique, 0.6f);
            set => PlayerPrefs.SetFloat(CleMusique, Mathf.Clamp01(value));
        }

        public static float Sensibilite
        {
            get => PlayerPrefs.GetFloat(CleSensibilite, 0.15f);
            set => PlayerPrefs.SetFloat(CleSensibilite, Mathf.Clamp(value, 0.01f, 1f));
        }

        public static float Fov
        {
            get => PlayerPrefs.GetFloat(CleFov, 75f);
            set
            {
                PlayerPrefs.SetFloat(CleFov, Mathf.Clamp(value, 60f, 110f));
                // En jeu (menu Échap) : appliqué tout de suite à la caméra du joueur
                if (Network.JoueurReseau.Local != null) Network.JoueurReseau.Local.AppliquerFov();
            }
        }

        public static int Qualite
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(CleQualite, QualitySettings.GetQualityLevel()), 0, QualitySettings.names.Length - 1);
            set { PlayerPrefs.SetInt(CleQualite, value); QualitySettings.SetQualityLevel(value, true); }
        }

        public static bool PleinEcran
        {
            get => PlayerPrefs.GetInt(ClePleinEcran, 1) == 1;
            set { PlayerPrefs.SetInt(ClePleinEcran, value ? 1 : 0); Screen.fullScreen = value; }
        }

        /// <summary>Secousses de la caméra (à couper si elles gênent).</summary>
        public static bool Secousses
        {
            get => PlayerPrefs.GetInt(CleSecousses, 1) == 1;
            set => PlayerPrefs.SetInt(CleSecousses, value ? 1 : 0);
        }

        /// <summary>Limites d'images par seconde proposées (0 = sans limite).</summary>
        public static readonly int[] LimitesImages = { 60, 90, 120, 144, 240, 0 };

        /// <summary>
        /// Limite d'images par seconde. Sans limite, la carte graphique tourne à fond pour rien : chaleur,
        /// ventilateurs, et à-coups quand elle doit ralentir. Une cadence régulière est plus agréable.
        /// </summary>
        public static int ImagesMax
        {
            get => PlayerPrefs.GetInt(CleImages, 144);
            set { PlayerPrefs.SetInt(CleImages, value); AppliquerImagesMax(); }
        }

        private static void AppliquerImagesMax() => Application.targetFrameRate = ImagesMax > 0 ? ImagesMax : -1;

        public static string Pseudo
        {
            get
            {
                string p = PlayerPrefs.GetString(ClePseudo, "");
                if (string.IsNullOrWhiteSpace(p))
                {
                    p = NettoyerPseudo(Network.SteamBoomerang.MonNom ?? "Joueur" + Random.Range(100, 1000));
                    PlayerPrefs.SetString(ClePseudo, p);
                }
                return p;
            }
            set => PlayerPrefs.SetString(ClePseudo, NettoyerPseudo(value));
        }

        public static int Couleur
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(CleCouleur, 0), 0, Palette.Length - 1);
            set => PlayerPrefs.SetInt(CleCouleur, Mathf.Clamp(value, 0, Palette.Length - 1));
        }

        /// <summary>Personnage choisi (index dans CataloguePersonnages). Nova par défaut.</summary>
        public static int Personnage
        {
            get => CataloguePersonnages.Borner(PlayerPrefs.GetInt(ClePersonnage, CataloguePersonnages.ParDefaut));
            set => PlayerPrefs.SetInt(ClePersonnage, CataloguePersonnages.Borner(value));
        }

        /// <summary>Look complet. Le boomerang est celui du personnage tant qu'on n'en a pas choisi un autre.</summary>
        public static Look Look
        {
            get
            {
                int perso = Personnage;
                return Look.DepuisCode(new Look
                {
                    personnage = perso,
                    boomerang = CataloguePersonnages.Borner(PlayerPrefs.GetInt(CleBoomerang, perso)),
                    variante = Mathf.Clamp(PlayerPrefs.GetInt(CleVariante, 0), 0, CataloguePersonnages.NombreVariantes - 1),
                    tenue = Mathf.Clamp(PlayerPrefs.GetInt(CleTenue, 0), 0, CataloguePersonnages.Tenues.Length - 1),
                }.Code);
            }
            set
            {
                value = Look.DepuisCode(value.Code);
                PlayerPrefs.SetInt(ClePersonnage, value.personnage);
                PlayerPrefs.SetInt(CleBoomerang, value.boomerang);
                PlayerPrefs.SetInt(CleVariante, value.variante);
                PlayerPrefs.SetInt(CleTenue, value.tenue);
            }
        }

        public static string DerniereAdresse
        {
            get => PlayerPrefs.GetString(CleAdresse, "localhost");
            set => PlayerPrefs.SetString(CleAdresse, string.IsNullOrWhiteSpace(value) ? "localhost" : value.Trim());
        }

        public static void Sauvegarder() => PlayerPrefs.Save();

        /// <summary>Pseudo sans espaces superflus, ni trop long. Utilisé aussi par le serveur (on ne fait pas confiance au client).</summary>
        public static string NettoyerPseudo(string p)
        {
            p = string.IsNullOrWhiteSpace(p) ? "Joueur" : p.Trim();
            return p.Length > LongueurMaxPseudo ? p.Substring(0, LongueurMaxPseudo) : p;
        }

        /// <summary>Applique les réglages au lancement du jeu (avant la première scène).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AppliquerAuDemarrage()
        {
            AudioListener.volume = Volume;
            QualitySettings.SetQualityLevel(Qualite, true);
            AppliquerImagesMax();
#if !UNITY_EDITOR
            Screen.fullScreen = PleinEcran; // dans l'éditeur, on ne touche pas à la fenêtre Game
#endif
        }
    }
}
