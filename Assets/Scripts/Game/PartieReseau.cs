using System.Collections;
using System.Linq;
using Mirror;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Règles d'une partie MULTI dans une arène (chacun pour soi) :
    /// le premier à N éliminations gagne, puis tout le monde retourne au lobby.
    /// Inactif en solo (c'est le GameManager et ses manches contre l'IA qui s'appliquent).
    ///
    /// Objet de scène avec NetworkIdentity : Mirror le crée chez tous les clients.
    /// L'affichage (scores, victoire, MVP) est fait par le HUD, qui lit cet état.
    /// </summary>
    public class PartieReseau : NetworkBehaviour
    {
        [Header("=== Règles ===")]
        [SerializeField] private int killsPourGagner = 5;
        [SerializeField] private float delaiRetourLobby = 8f;

        [SyncVar(hook = nameof(OnGagnantChange))] private string gagnant = "";
        [SyncVar] private bool active;

        public static PartieReseau Instance { get; private set; }
        public int KillsPourGagner => killsPourGagner;
        public bool EstActive => active;
        public bool Terminee => !string.IsNullOrEmpty(gagnant);
        public string Gagnant => gagnant;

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

        // Sur chaque PC : grande annonce de victoire (le HUD l'affiche)
        private void OnGagnantChange(string ancien, string nouveau)
        {
            if (!string.IsNullOrEmpty(nouveau))
                EvenementsJeu.SignalerAnnonce($"{nouveau} remporte la partie !", new Color(1f, 0.85f, 0.2f));
        }
    }
}
