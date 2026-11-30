using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using BoomerangFPS.Game;
using BoomerangFPS.Network;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Menu principal. Les boutons de la scène (Jouer, Options, Quitter) appellent ce script.
    /// Les panneaux "Jouer" et "Options" sont construits par code (ConstructeurUI) :
    /// rien à placer dans l'éditeur.
    ///
    /// Jouer → pseudo, couleur, puis Solo contre l'IA / Héberger / Rejoindre (adresse IP).
    /// </summary>
    public class MenuManager : MonoBehaviour
    {
        [Header("=== Ancien panneau Options (remplacé, gardé caché) ===")]
        [SerializeField] private GameObject panneauOptions;

        [Header("=== Anciens sliders (plus utilisés) ===")]
        [SerializeField] private Slider sliderVolume;
        [SerializeField] private Slider sliderSensibilite;

        private RectTransform panneauJouer;
        private RectTransform panneauReglages;
        private Text texteStatut;
        private InputField champPseudo;
        private InputField champAdresse;
        private Text texteCouleur;

        private void Start()
        {
            // Assure que le curseur est visible dans le menu
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Assure que le temps tourne normalement
            Time.timeScale = 1f;

            // Reset les scores de manches (mode solo)
            PlayerPrefs.DeleteKey("MancheJoueur");
            PlayerPrefs.DeleteKey("MancheEnnemi");
            PlayerPrefs.DeleteKey("MancheActuelle");

            if (panneauOptions != null)
                panneauOptions.SetActive(false);

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("MenuManager : aucun Canvas dans la scène.");
                return;
            }

            ConstruirePanneauJouer(canvas.transform);
            ConstruirePanneauReglages(canvas.transform);
            panneauJouer.gameObject.SetActive(false);
            panneauReglages.gameObject.SetActive(false);

            // Revenu au menu après une déconnexion : on explique pourquoi
            if (!string.IsNullOrEmpty(NetworkManagerBoomerang.DernierMessage))
            {
                Jouer();
                texteStatut.text = $"<color=#FF8080>{NetworkManagerBoomerang.DernierMessage}</color>";
                NetworkManagerBoomerang.DernierMessage = "";
            }
        }

        // ─────────────────────────────────────────────────────────
        //  BOUTONS DE LA SCÈNE (noms inchangés : ils sont branchés dans l'Inspector)
        // ─────────────────────────────────────────────────────────

        /// <summary>Ouvre le panneau "Jouer".</summary>
        public void Jouer()
        {
            if (panneauReglages != null) panneauReglages.gameObject.SetActive(false);
            if (panneauJouer != null) panneauJouer.gameObject.SetActive(true);
        }

        /// <summary>Ouvre le panneau des options.</summary>
        public void AfficherOptions()
        {
            if (panneauJouer != null) panneauJouer.gameObject.SetActive(false);
            if (panneauReglages != null) panneauReglages.gameObject.SetActive(true);
        }

        /// <summary>Ferme les panneaux (bouton Retour).</summary>
        public void CacherOptions()
        {
            ParametresJeu.Sauvegarder();
            if (panneauOptions != null) panneauOptions.SetActive(false);
            if (panneauReglages != null) panneauReglages.gameObject.SetActive(false);
            if (panneauJouer != null) panneauJouer.gameObject.SetActive(false);
        }

        /// <summary>Ferme le jeu.</summary>
        public void Quitter()
        {
            ParametresJeu.Sauvegarder();
            Debug.Log("👋 Au revoir !");

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ─────────────────────────────────────────────────────────
        //  PANNEAU JOUER
        // ─────────────────────────────────────────────────────────

        private void ConstruirePanneauJouer(Transform canvas)
        {
            panneauJouer = ConstructeurUI.Panneau(canvas, "PanneauJouer", new Vector2(620, 640));
            ConstructeurUI.Texte(panneauJouer, "JOUER", 36, FontStyle.Bold, TextAnchor.MiddleCenter, 50);

            // Pseudo
            ConstructeurUI.Texte(panneauJouer, "Ton pseudo", 20, FontStyle.Normal, TextAnchor.MiddleLeft, 26);
            champPseudo = ConstructeurUI.Champ(panneauJouer, ParametresJeu.Pseudo, "Pseudo", ParametresJeu.LongueurMaxPseudo);
            champPseudo.onEndEdit.AddListener(p => { ParametresJeu.Pseudo = p; champPseudo.text = ParametresJeu.Pseudo; });

            // Couleur
            texteCouleur = ConstructeurUI.Texte(panneauJouer, "", 20, FontStyle.Normal, TextAnchor.MiddleLeft, 26);
            RectTransform couleurs = ConstructeurUI.Ligne(panneauJouer, 40);
            for (int i = 0; i < ParametresJeu.Palette.Length; i++)
            {
                int index = i;
                ConstructeurUI.Pastille(couleurs, ParametresJeu.Palette[i], () => ChoisirCouleur(index));
            }
            ChoisirCouleur(ParametresJeu.Couleur);

            // Modes
            ConstructeurUI.Bouton(panneauJouer, "Solo contre l'IA", LancerSolo);
            ConstructeurUI.Bouton(panneauJouer, "Héberger une partie", Heberger);

            RectTransform ligneRejoindre = ConstructeurUI.Ligne(panneauJouer, 52);
            champAdresse = ConstructeurUI.Champ(ligneRejoindre, ParametresJeu.DerniereAdresse, "Adresse IP de l'hôte");
            ConstructeurUI.Bouton(ligneRejoindre, "Rejoindre", Rejoindre);

            texteStatut = ConstructeurUI.Texte(panneauJouer, "", 20, FontStyle.Italic, TextAnchor.MiddleCenter, 50);
            ConstructeurUI.Bouton(panneauJouer, "Retour", CacherOptions, principal: false, hauteur: 44);
        }

        private void ChoisirCouleur(int index)
        {
            ParametresJeu.Couleur = index;
            Color c = ParametresJeu.Palette[ParametresJeu.Couleur];
            texteCouleur.text = $"Ta couleur : <color=#{StyleGUI.Hex(c)}>■■■</color>";
        }

        private bool PreparerLancement()
        {
            ParametresJeu.Pseudo = champPseudo.text;
            ParametresJeu.Sauvegarder();

            if (NetworkManagerBoomerang.Instance == null)
            {
                texteStatut.text = "<color=#FF8080>NetworkManager absent : lance l'outil BoomerangFPS → Phase 2.</color>";
                return false;
            }
            return true;
        }

        private void LancerSolo()
        {
            if (!PreparerLancement()) return;
            texteStatut.text = "Chargement de l'arène...";
            NetworkManagerBoomerang.Instance.LancerSolo();
        }

        private void Heberger()
        {
            if (!PreparerLancement()) return;
            texteStatut.text = "Création de la partie...";
            NetworkManagerBoomerang.Instance.Heberger();
        }

        private void Rejoindre()
        {
            if (!PreparerLancement()) return;
            ParametresJeu.DerniereAdresse = champAdresse.text;
            ParametresJeu.Sauvegarder();
            texteStatut.text = $"Connexion à {ParametresJeu.DerniereAdresse}...";
            NetworkManagerBoomerang.Instance.Rejoindre(ParametresJeu.DerniereAdresse);
        }

        // ─────────────────────────────────────────────────────────
        //  PANNEAU OPTIONS
        // ─────────────────────────────────────────────────────────

        private void ConstruirePanneauReglages(Transform canvas)
        {
            panneauReglages = ConstructeurUI.Panneau(canvas, "PanneauReglages", new Vector2(620, 520));
            ConstructeurUI.Texte(panneauReglages, "OPTIONS", 36, FontStyle.Bold, TextAnchor.MiddleCenter, 50);

            ConstructeurUI.Curseur(panneauReglages, "Volume", 0f, 1f, ParametresJeu.Volume,
                                   v => ParametresJeu.Volume = v, v => $"{Mathf.RoundToInt(v * 100)} %");
            ConstructeurUI.Curseur(panneauReglages, "Sensibilité souris", 0.02f, 0.6f, ParametresJeu.Sensibilite,
                                   v => ParametresJeu.Sensibilite = v);
            ConstructeurUI.Curseur(panneauReglages, "Champ de vision", 60f, 110f, ParametresJeu.Fov,
                                   v => ParametresJeu.Fov = v, v => $"{Mathf.RoundToInt(v)}°");
            ConstructeurUI.Liste(panneauReglages, "Qualité graphique", QualitySettings.names.ToList(),
                                 ParametresJeu.Qualite, v => ParametresJeu.Qualite = v);
            ConstructeurUI.Case(panneauReglages, "  Plein écran", ParametresJeu.PleinEcran, v => ParametresJeu.PleinEcran = v);

            ConstructeurUI.Texte(panneauReglages, "<i>Les touches se changeront ici plus tard (Phase 6).</i>", 18,
                                 FontStyle.Normal, TextAnchor.MiddleCenter, 28);
            ConstructeurUI.Bouton(panneauReglages, "Retour", CacherOptions, principal: false, hauteur: 44);
        }
    }
}
