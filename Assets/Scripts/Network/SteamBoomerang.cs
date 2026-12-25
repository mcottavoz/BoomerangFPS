// Steamworks.NET n'existe que pour les PC (Windows, Linux, Mac). Ailleurs, toutes les fonctions répondent "pas de Steam".
#if UNITY_STANDALONE && !DISABLESTEAMWORKS
#define STEAM
#endif

using System.Collections.Generic;
using Mirror;
using UnityEngine;
#if STEAM
using Steamworks;
using Mirror.FizzySteam;
#endif

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Jouer en ligne par Steam : pas d'adresse IP à donner, pas de box à configurer.
    ///
    /// Deux choses différentes portent presque le même nom :
    ///  - le "lobby Steam" : un salon chez Steam, qui sert à inviter ses amis et retient qui est l'hôte ;
    ///  - la connexion du jeu : Mirror, avec le transport FizzySteamworks à la place de KCP (l'adresse est l'identifiant Steam de l'hôte).
    ///
    /// Créé tout seul au lancement. Si Steam n'est pas ouvert, Pret reste faux et le jeu par adresse IP marche comme avant.
    /// L'identifiant de jeu 480 (« Spacewar ») est celui que Valve prête pour les essais : à remplacer par le tien
    /// dans steam_appid.txt une fois le jeu créé sur Steamworks.
    /// </summary>
    public class SteamBoomerang : MonoBehaviour
    {
        public struct Ami
        {
            public string nom;
            public ulong lobby;
        }

        /// <summary>Steam est-il ouvert et utilisable ?</summary>
        public static bool Pret { get; private set; }

        /// <summary>Suis-je dans un salon Steam (hôte ou invité) ?</summary>
        public static bool DansUnLobby { get; private set; }

        private static SteamBoomerang instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques() { instance = null; Pret = DansUnLobby = false; SurEchec = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Creer()
        {
            if (instance != null) return;
            var go = new GameObject("Steam (auto)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SteamBoomerang>();
        }

#if STEAM
        private const string CleHote = "hote";
        private const string CleJeu = "jeu";
        private const string NomJeu = "BoomerangFPS"; // l'identifiant 480 est partagé par beaucoup de prototypes : on vérifie que c'est bien notre jeu

        private CSteamID lobby;
        private Callback<GameLobbyJoinRequested_t> surInvitation;
        private CallResult<LobbyCreated_t> surCreation;
        private CallResult<LobbyEnter_t> surEntree;
        private Transport transportIP;

        private void Awake()
        {
            try
            {
                ESteamAPIInitResult r = SteamAPI.InitEx(out string erreur);
                Pret = r == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
                if (!Pret) Journal.Log($"Steam indisponible ({erreur}). Le jeu par adresse IP marche quand même.");
            }
            catch (System.Exception e) // bibliothèque absente ou incompatible : le jeu doit démarrer quand même
            {
                Debug.LogWarning($"Steam indisponible : {e.Message}");
            }
            if (!Pret) return;

            surInvitation = Callback<GameLobbyJoinRequested_t>.Create(i => RejoindreLobby(i.m_steamIDLobby));
            surCreation = CallResult<LobbyCreated_t>.Create(SurCreation);
            surEntree = CallResult<LobbyEnter_t>.Create(SurEntree);
        }

        private void Start()
        {
            // Invitation acceptée alors que le jeu était fermé : Steam le lance avec "+connect_lobby <numéro>"
            if (!Pret) return;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong id)) RejoindreLobby(new CSteamID(id));
        }

        private void Update()
        {
            if (Pret) SteamAPI.RunCallbacks(); // Steam ne livre ses réponses que pendant cet appel
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            QuitterLobby();
            if (Pret) SteamAPI.Shutdown();
            Pret = false;
        }

        // ─────────────────────────────────────────────────────────
        //  HÉBERGER
        // ─────────────────────────────────────────────────────────

        private void Heberger_()
        {
            int places = NetworkManager.singleton != null ? NetworkManager.singleton.maxConnections : 6;
            surCreation.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, places));
        }

        private void SurCreation(LobbyCreated_t reponse, bool echec)
        {
            NetworkManagerBoomerang nm = NetworkManagerBoomerang.Instance;
            if (echec || reponse.m_eResult != EResult.k_EResultOK || nm == null || Reseau.EnLigne)
            {
                Echec("Steam n'a pas pu créer la partie. Vérifie ta connexion et réessaie.");
                return;
            }
            lobby = new CSteamID(reponse.m_ulSteamIDLobby);
            DansUnLobby = true;
            SteamMatchmaking.SetLobbyData(lobby, CleJeu, NomJeu);
            SteamMatchmaking.SetLobbyData(lobby, CleHote, SteamUser.GetSteamID().m_SteamID.ToString());
            nm.Heberger(parSteam: true);
        }

        // ─────────────────────────────────────────────────────────
        //  REJOINDRE
        // ─────────────────────────────────────────────────────────

        private void RejoindreLobby(CSteamID id)
        {
            // Déjà en partie : on la quitte d'abord (invitation acceptée pendant un match)
            if (Reseau.EnLigne) NetworkManagerBoomerang.Instance?.QuitterPartie();
            surEntree.Set(SteamMatchmaking.JoinLobby(id));
        }

        private void SurEntree(LobbyEnter_t reponse, bool echec)
        {
            if (echec || reponse.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Echec("Impossible de rejoindre : la partie est pleine ou terminée.");
                return;
            }
            lobby = new CSteamID(reponse.m_ulSteamIDLobby);
            DansUnLobby = true;

            string hote = SteamMatchmaking.GetLobbyData(lobby, CleHote);
            if (SteamMatchmaking.GetLobbyData(lobby, CleJeu) != NomJeu || string.IsNullOrEmpty(hote) || NetworkManagerBoomerang.Instance == null)
            {
                Echec("Ce salon Steam n'est pas une partie de BoomerangFPS.");
                return;
            }
            NetworkManagerBoomerang.Instance.Rejoindre(hote, parSteam: true);
        }

        private static void Echec(string message)
        {
            Debug.LogWarning("[Steam] " + message);
            QuitterLobby();
            SurEchec?.Invoke(message);
        }

        // ─────────────────────────────────────────────────────────
        //  API
        // ─────────────────────────────────────────────────────────

        public static void Heberger() { if (Pret) instance.Heberger_(); }
        public static void Rejoindre(ulong idLobby) { if (Pret) instance.RejoindreLobby(new CSteamID(idLobby)); }

        /// <summary>Ouvre la fenêtre d'invitation de Steam (par-dessus le jeu ; ne marche pas dans l'éditeur Unity).</summary>
        public static void Inviter() { if (Pret && DansUnLobby) SteamFriends.ActivateGameOverlayInviteDialog(instance.lobby); }

        /// <summary>Amis qui ont une partie ouverte en ce moment.</summary>
        public static List<Ami> AmisEnPartie()
        {
            var amis = new List<Ami>();
            if (!Pret) return amis;
            int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            AppId_t moi = SteamUtils.GetAppID();
            for (int i = 0; i < n; i++)
            {
                CSteamID ami = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (SteamFriends.GetFriendGamePlayed(ami, out FriendGameInfo_t jeu) && jeu.m_gameID.AppID() == moi && jeu.m_steamIDLobby.IsValid())
                    amis.Add(new Ami { nom = SteamFriends.GetFriendPersonaName(ami), lobby = jeu.m_steamIDLobby.m_SteamID });
            }
            return amis;
        }

        /// <summary>Mon nom sur Steam (null sans Steam).</summary>
        public static string MonNom => Pret ? SteamFriends.GetPersonaName() : null;

        public static void QuitterLobby()
        {
            if (Pret && DansUnLobby) SteamMatchmaking.LeaveLobby(instance.lobby);
            DansUnLobby = false;
        }

        /// <summary>
        /// Choisit par où passe le réseau : Steam ou adresse IP. À appeler avant de démarrer Mirror.
        /// Le transport Steam est ajouté au premier besoin : rien à configurer dans le prefab du NetworkManager.
        /// </summary>
        public static void ChoisirTransport(NetworkManager nm, bool parSteam)
        {
            if (instance == null) return;
            if (instance.transportIP == null && !(nm.transport is FizzySteamworks)) instance.transportIP = nm.transport;

            Transport voulu = instance.transportIP;
            if (parSteam && Pret)
            {
                var steam = nm.GetComponent<FizzySteamworks>();
                voulu = steam != null ? steam : nm.gameObject.AddComponent<FizzySteamworks>();
            }
            if (voulu == null) return;
            nm.transport = voulu;
            Transport.active = voulu;
        }
#else
        public static void Heberger() { }
        public static void Rejoindre(ulong idLobby) { }
        public static void Inviter() { }
        public static List<Ami> AmisEnPartie() => new List<Ami>();
        public static string MonNom => null;
        public static void QuitterLobby() { }
        public static void ChoisirTransport(NetworkManager nm, bool parSteam) { }
#endif

        /// <summary>Un message d'erreur à montrer au joueur (menu principal).</summary>
        public static event System.Action<string> SurEchec;
    }
}
