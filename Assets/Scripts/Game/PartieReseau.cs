using System.Collections;
using System.Linq;
using Mirror;
using UnityEngine;
using BoomerangFPS.Network;
using BoomerangFPS.UI;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Règles d'une partie MULTI dans une arène (chacun pour soi) :
    /// le premier à N éliminations gagne, puis tout le monde retourne au lobby.
    /// Inactif en solo (c'est le GameManager et ses manches contre l'IA qui s'appliquent).
    ///
    /// Objet de scène avec NetworkIdentity : Mirror le crée chez tous les clients.
    /// Affichage provisoire en OnGUI (Phase 3 : vrai HUD, tableau des scores avec Tab).
    /// </summary>
    public class PartieReseau : NetworkBehaviour
    {
        [Header("=== Règles ===")]
        [SerializeField] private int killsPourGagner = 5;
        [SerializeField] private float delaiRetourLobby = 6f;

        [SyncVar] private string gagnant = "";
        [SyncVar] private bool active;

        public static PartieReseau Instance { get; private set; }
        public int KillsPourGagner => killsPourGagner;
        public bool Terminee => !string.IsNullOrEmpty(gagnant);

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public override void OnStartServer()
        {
            active = !NetworkManagerBoomerang.EstSolo;
            gagnant = "";
        }

        [ServerCallback] // Concept Mirror : cette méthode ne s'exécute que sur le serveur
        private void Update()
        {
            if (!active || Terminee) return;

            JoueurReseau meilleur = JoueurReseau.Tous.Where(j => j != null).OrderByDescending(j => j.Kills).FirstOrDefault();
            if (meilleur != null && meilleur.Kills >= killsPourGagner)
            {
                gagnant = meilleur.Pseudo;
                Debug.Log($"🏆 {gagnant} remporte la partie !");
                StartCoroutine(RetourAuLobby());
            }
        }

        private IEnumerator RetourAuLobby()
        {
            yield return new WaitForSeconds(delaiRetourLobby);
            NetworkManagerBoomerang.Instance?.RetourLobby();
        }

        // ─────────────────────────────────────────────────────────
        //  AFFICHAGE (chaque PC)
        // ─────────────────────────────────────────────────────────

        private void OnGUI()
        {
            if (!active) return;
            float e = StyleGUI.Echelle;

            // Scores, en haut à droite
            var joueurs = JoueurReseau.Tous.Where(j => j != null).OrderByDescending(j => j.Kills).ToList();
            float largeur = 320 * e, ligne = 30 * e;
            Rect cadre = new Rect(Screen.width - largeur - 20 * e, 20 * e, largeur, ligne * (joueurs.Count + 1) + 16 * e);
            GUI.Box(cadre, GUIContent.none, StyleGUI.Boite);
            GUI.Label(new Rect(cadre.x + 10 * e, cadre.y + 6 * e, largeur, ligne),
                      $"Premier à {killsPourGagner} éliminations", StyleGUI.Texte);

            for (int i = 0; i < joueurs.Count; i++)
            {
                JoueurReseau j = joueurs[i];
                float y = cadre.y + 8 * e + ligne * (i + 1);
                StyleGUI.Pastille(new Rect(cadre.x + 10 * e, y + 7 * e, 16 * e, 16 * e), j.Couleur);
                string moi = j == JoueurReseau.Local ? " <b>(toi)</b>" : "";
                GUI.Label(new Rect(cadre.x + 34 * e, y, largeur, ligne),
                          $"{j.Pseudo}{moi}   <b>{j.Kills}</b> élim. / {j.Morts} morts", StyleGUI.Texte);
            }

            // Victoire, au centre
            if (Terminee)
            {
                StyleGUI.Ombre(new Rect(0, Screen.height * 0.3f, Screen.width, 80 * e),
                               $"{gagnant} remporte la partie !", StyleGUI.Grand, new Color(1f, 0.85f, 0.2f));
                StyleGUI.Ombre(new Rect(0, Screen.height * 0.3f + 80 * e, Screen.width, 40 * e),
                               "Retour au lobby...", StyleGUI.TexteCentre, Color.white);
            }
        }
    }
}
