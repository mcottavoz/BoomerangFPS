using UnityEngine;
using BoomerangFPS.Network;
using BoomerangFPS.Player;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Singleton qui gère la boucle de jeu complète :
    /// - Compteur de kills
    /// - Système de manches
    /// - Conditions de victoire
    /// - Pause
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("=== Configuration ===")]
        [Tooltip("Nombre de kills pour gagner une manche")]
        [SerializeField] private int killsPourGagner = 5;

        [Tooltip("Nombre de manches pour gagner la partie")]
        [SerializeField] private int manchesPourGagner = 3;

        [Tooltip("Délai avant de passer à la manche suivante")]
        [SerializeField] private float delaiEntreManche = 3f;

        [Header("=== UI ===")]
        [SerializeField] private GameObject canvasVictoire;
        [SerializeField] private GameObject canvasPause;
        [SerializeField] private GameObject canvasHUD;

        // === État interne ===
        private int killsJoueur = 0;
        private int mancheJoueur = 0;
        private int mancheEnnemi = 0;
        private int mancheActuelle = 1;
        private bool partieEnCours = true;
        private bool enPause = false;

        // === Événements ===
        public System.Action<int, int> surKill;        // kills actuels, kills max
        public System.Action<int, int, int> surManche; // manche actuelle, score joueur, score ennemi
        public System.Action<bool> surVictoire;        // true = joueur gagne

        public int KillsJoueur => killsJoueur;
        public int KillsPourGagner => killsPourGagner;
        public int MancheActuelle => mancheActuelle;
        public bool EnPause => enPause;

        /// <summary>
        /// Les manches contre l'IA ne s'appliquent qu'en solo. En multi (partie lancée depuis le lobby),
        /// c'est PartieReseau qui gère la victoire, et un joueur mort réapparaît.
        /// </summary>
        public bool GereLesManches => !Reseau.EnLigne || NetworkManagerBoomerang.EstSolo;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Récupère les scores sauvegardés
            mancheJoueur = PlayerPrefs.GetInt("MancheJoueur", 0);
            mancheEnnemi = PlayerPrefs.GetInt("MancheEnnemi", 0);
            mancheActuelle = PlayerPrefs.GetInt("MancheActuelle", 1);

            // Cache les écrans au départ
            if (canvasVictoire != null) canvasVictoire.SetActive(false);
            if (canvasPause != null) canvasPause.SetActive(false);
        }

        private void Update()
        {
            // Pause avec Échap
            if (Input.GetKeyDown(KeyCode.Escape) && partieEnCours)
            {
                TogglePause();
            }
        }

        // ─────────────────────────────────────────────────────────
        //  KILLS
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Appelé quand le joueur tue un ennemi.
        /// </summary>
        public void EnregistrerKillJoueur()
        {
            if (!partieEnCours) return;
            if (!Reseau.AAutorite() || !GereLesManches) return; // manches : serveur, et solo uniquement

            killsJoueur++;
            Journal.Log($"🎯 Kill ! {killsJoueur}/{killsPourGagner}");

            surKill?.Invoke(killsJoueur, killsPourGagner);

            if (killsJoueur >= killsPourGagner)
            {
                GagnerManche(true);
            }
        }

        /// <summary>
        /// Appelé quand le joueur meurt.
        /// </summary>
        public void EnregistrerMortJoueur()
        {
            if (!partieEnCours) return;
            if (!Reseau.AAutorite() || !GereLesManches) return; // manches : serveur, et solo uniquement
            GagnerManche(false);
        }

        // ─────────────────────────────────────────────────────────
        //  MANCHES
        // ─────────────────────────────────────────────────────────

        private void GagnerManche(bool joueurGagne)
        {
            if (joueurGagne)
            {
                mancheJoueur++;
                Journal.Log($"🏆 Joueur gagne la manche ! ({mancheJoueur}/{manchesPourGagner})");
            }
            else
            {
                mancheEnnemi++;
                Journal.Log($"💀 Ennemi gagne la manche ! ({mancheEnnemi}/{manchesPourGagner})");
            }

            surManche?.Invoke(mancheActuelle, mancheJoueur, mancheEnnemi);

            // Vérifie si quelqu'un a gagné la partie
            if (mancheJoueur >= manchesPourGagner)
            {
                TerminerPartie(true);
            }
            else if (mancheEnnemi >= manchesPourGagner)
            {
                TerminerPartie(false);
            }
            else
            {
                // Lance la manche suivante
                mancheActuelle++;
                killsJoueur = 0;

                // Sauvegarde les scores
                PlayerPrefs.SetInt("MancheJoueur", mancheJoueur);
                PlayerPrefs.SetInt("MancheEnnemi", mancheEnnemi);
                PlayerPrefs.SetInt("MancheActuelle", mancheActuelle);
                PlayerPrefs.Save();

                Invoke(nameof(RechargerManche), delaiEntreManche);
            }
        }

        private void RechargerManche()
        {
            ChargementScene.RechargerSceneActuelle();
        }

        // ─────────────────────────────────────────────────────────
        //  FIN DE PARTIE
        // ─────────────────────────────────────────────────────────

        private void TerminerPartie(bool joueurGagne)
        {
            partieEnCours = false;

            Journal.Log(joueurGagne
                ? "🏆 VICTOIRE !"
                : "💀 DÉFAITE !");

            surVictoire?.Invoke(joueurGagne);

            // Libère le curseur
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Affiche l'écran de victoire/défaite
            if (canvasVictoire != null)
                canvasVictoire.SetActive(true);

            // Cache le HUD
            if (canvasHUD != null)
                canvasHUD.SetActive(false);
        }

        // ─────────────────────────────────────────────────────────
        //  PAUSE
        // ─────────────────────────────────────────────────────────

        public void TogglePause()
        {
            enPause = !enPause;
            // En multi, on ne fige pas le temps : les autres joueurs continuent de jouer
            if (GereLesManches) Time.timeScale = enPause ? 0f : 1f;

            Cursor.lockState = enPause
                ? CursorLockMode.None
                : CursorLockMode.Locked;
            Cursor.visible = enPause;

            if (canvasPause != null)
                canvasPause.SetActive(enPause);

            // Désactive les scripts de contrôle pendant la pause
            // Le joueur contrôlé sur ce PC (avec 6 joueurs, FindWithTag renverrait n'importe lequel)
            GameObject player = JoueurReseau.Local != null ? JoueurReseau.Local.gameObject : GameObject.FindWithTag("Player");
            if (player != null)
            {
                var look     = player.GetComponent<PlayerLook>();
                var move     = player.GetComponent<PlayerMovement>();
                var launcher = player.GetComponent<BoomerangLauncher>();

                if (look     != null) look.enabled     = !enPause;
                if (move     != null) move.enabled     = !enPause;
                if (launcher != null) launcher.enabled = !enPause;
            }

            Journal.Log(enPause ? "⏸️ Pause" : "▶️ Reprise");
        }

        public void Quitter()
        {
            Time.timeScale = 1f;

            // Reset les scores sauvegardés
            PlayerPrefs.DeleteKey("MancheJoueur");
            PlayerPrefs.DeleteKey("MancheEnnemi");
            PlayerPrefs.DeleteKey("MancheActuelle");
            PlayerPrefs.Save();

            ChargementScene.Charger("MenuPrincipal");
        }

        public void Recommencer()
        {
            Time.timeScale = 1f;

            // Reset les scores sauvegardés
            PlayerPrefs.DeleteKey("MancheJoueur");
            PlayerPrefs.DeleteKey("MancheEnnemi");
            PlayerPrefs.DeleteKey("MancheActuelle");
            PlayerPrefs.Save();

            ChargementScene.RechargerSceneActuelle();
        }
    }
}