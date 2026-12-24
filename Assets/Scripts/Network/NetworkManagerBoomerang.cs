using System.Collections.Generic;
using System.IO;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using BoomerangFPS.Game;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// NetworkManager du jeu, PERSISTANT : il vit du menu jusqu'à la fin (DontDestroyOnLoad).
    ///
    /// Le parcours :
    ///   Menu (scène "hors ligne")
    ///     → Solo     : host sans réseau, directement dans l'arène
    ///     → Héberger : host ouvert aux autres, dans le Lobby
    ///     → Rejoindre: client, Mirror charge la scène où se trouve le host
    ///   Lobby → arène → Lobby ... : NetworkManager.ServerChangeScene emmène tout le monde.
    ///   Quitter / host parti : Mirror revient tout seul à la scène hors ligne (le menu).
    ///
    /// Concept Mirror : offlineScene = scène quand on n'est pas connecté ; onlineScene = scène
    /// chargée au démarrage du host. On règle onlineScene juste avant de démarrer.
    ///
    /// Filet de sécurité pour développer : si on lance Play directement dans une arène,
    /// le NetworkManager se crée tout seul (Resources/NetworkManagerBoomerang) et lance un solo.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class NetworkManagerBoomerang : NetworkManager
    {
        private const string CheminRessource = "NetworkManagerBoomerang";

        [Header("=== BoomerangFPS : scènes ===")]
        [Tooltip("Scène du lobby (salle d'attente)")]
        [Scene] public string sceneLobby;

        [Tooltip("Arène du mode Solo contre l'IA")]
        [Scene] public string sceneSolo;

        [Tooltip("Arènes proposées au vote dans le lobby")]
        public List<MapData> cartes = new List<MapData>();

        [Header("=== Effets ===")]
        [Tooltip("Effets visuels (particules) que le serveur peut faire jouer chez tous les clients.")]
        [SerializeField] private List<GameObject> prefabsEffets = new List<GameObject>();

        /// <summary>Partie solo en cours (règles du GameManager solo : manches contre l'IA).</summary>
        public static bool EstSolo { get; private set; }

        /// <summary>Dernier message à afficher dans le menu (échec de connexion, host parti...).</summary>
        public static string DernierMessage { get; set; } = "";

        public static NetworkManagerBoomerang Instance => singleton as NetworkManagerBoomerang;

        public override void Awake()
        {
            base.Awake();
            EffetsReseau.DefinirCatalogue(prefabsEffets);
        }

        // ─────────────────────────────────────────────────────────
        //  API DU MENU
        // ─────────────────────────────────────────────────────────

        /// <summary>Solo contre l'IA : host sans port ouvert, chargé directement dans l'arène.</summary>
        public void LancerSolo(string scene = null)
        {
            if (Reseau.EnLigne) return;
            EstSolo = true;
            NetworkServer.listen = false;
            SteamBoomerang.ChoisirTransport(this, false);
            onlineScene = scene ?? sceneSolo;
            StartHost();
        }

        /// <summary>Crée une partie que les autres peuvent rejoindre, et va au lobby.</summary>
        /// <param name="parSteam">Vrai : appelé par SteamBoomerang, une fois le salon Steam créé.</param>
        public void Heberger(bool parSteam = false)
        {
            if (Reseau.EnLigne) return;
            SteamBoomerang.ChoisirTransport(this, parSteam);
            EstSolo = false;
            NetworkServer.listen = true;
            onlineScene = sceneLobby;
            StartHost();
        }

        /// <summary>Rejoint une partie (adresse IP, ou "localhost" sur le même PC).</summary>
        /// <param name="parSteam">Vrai : l'adresse est l'identifiant Steam de l'hôte.</param>
        public void Rejoindre(string adresse, bool parSteam = false)
        {
            if (Reseau.EnLigne) return;
            SteamBoomerang.ChoisirTransport(this, parSteam);
            EstSolo = false;
            DernierMessage = "";
            networkAddress = string.IsNullOrWhiteSpace(adresse) ? "localhost" : adresse.Trim();
            onlineScene = ""; // un client suit la scène du serveur
            StartClient();
        }

        /// <summary>Quitte la partie (host ou client) : retour au menu.</summary>
        public void QuitterPartie()
        {
            if (NetworkServer.active && NetworkClient.isConnected) StopHost();
            else if (NetworkClient.active) StopClient();
            else if (NetworkServer.active) StopServer();
        }

        /// <summary>Serveur : emmène tout le monde au lobby (fin de partie en multi).</summary>
        public void RetourLobby()
        {
            if (!NetworkServer.active) return;
            if (EstSolo || string.IsNullOrEmpty(sceneLobby)) { ChargementScene.RechargerSceneActuelle(); return; }
            ServerChangeScene(sceneLobby);
        }

        /// <summary>La scène donnée est-elle le menu (scène hors ligne) ?</summary>
        public bool EstSceneMenu(string scene) =>
            !string.IsNullOrEmpty(offlineScene) && NomDeScene(scene) == NomDeScene(offlineScene);

        public static string NomDeScene(string cheminOuNom) =>
            string.IsNullOrEmpty(cheminOuNom) ? "" : Path.GetFileNameWithoutExtension(cheminOuNom);

        // ─────────────────────────────────────────────────────────
        //  CALLBACKS MIRROR
        // ─────────────────────────────────────────────────────────

        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.ReplaceHandler<MessageEffet>(EffetsReseau.SurMessage);
            NetworkClient.ReplaceHandler<MessageElimination>(MessagesJeu.SurElimination);
            NetworkClient.ReplaceHandler<Combat.MessageZone>(Combat.ZonesAuSol.SurMessage);
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            // Un client (pas le host) qui perd la connexion : on explique pourquoi au menu
            if (!NetworkServer.active)
                DernierMessage = "Déconnecté : impossible de joindre l'hôte, ou il a quitté la partie.";
        }

        public override void OnStopHost()
        {
            base.OnStopHost();
            SteamBoomerang.QuitterLobby();
            EstSolo = false;
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (!NetworkServer.active)
            {
                EstSolo = false;
                SteamBoomerang.QuitterLobby();
            }
        }

        public override void OnDestroy()
        {
            // Ne s'arrête que si c'est vraiment LE NetworkManager actif (pas un doublon détruit)
            if (singleton == this && (NetworkServer.active || NetworkClient.active))
                StopHost();
            base.OnDestroy();
        }

        // ─────────────────────────────────────────────────────────
        //  FILET DE SÉCURITÉ : Play directement dans une arène
        // ─────────────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AssurerReseauAuDemarrage()
        {
            if (singleton != null) return; // une scène (le menu) en contient déjà un

            var prefab = Resources.Load<GameObject>(CheminRessource);
            if (prefab == null) return; // projet pas encore configuré (outil Phase 2)

            var nm = Instantiate(prefab).GetComponent<NetworkManagerBoomerang>();
            if (nm == null) return;
            nm.name = CheminRessource;

            string sceneActuelle = SceneManager.GetActiveScene().path;
            if (nm.EstSceneMenu(sceneActuelle)) return;

            if (NomDeScene(sceneActuelle) == NomDeScene(nm.sceneLobby))
            {
                Journal.Log("🧪 Lancement direct du Lobby : host ouvert aux autres joueurs.");
                nm.Heberger();
            }
            else
            {
                Journal.Log("🧪 Lancement direct d'une arène : partie solo.");
                nm.LancerSolo(sceneActuelle);
            }
        }

#if UNITY_EDITOR
        /// <summary>Utilisé par les outils d'éditeur.</summary>
        public void ConfigurerPrefabsEffets(List<GameObject> effets) => prefabsEffets = effets;
#endif
    }
}
