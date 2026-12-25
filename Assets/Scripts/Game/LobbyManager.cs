using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Mirror;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Lobby en hub 3D : les joueurs se baladent avec leur personnage en attendant.
    /// Se tenir dans la zone d'une arène = être prêt et voter pour elle.
    /// Quand TOUS les joueurs sont dans une zone : compte à rebours, puis l'arène
    /// la plus votée est chargée pour tout le monde (égalité : tirage au sort).
    ///
    /// Le serveur décide ; les clients affichent (positions synchronisées + SyncVar du compte à rebours).
    /// Objet de scène avec NetworkIdentity. L'affichage est fait par le HUD (HUDLobby).
    /// </summary>
    public class LobbyManager : NetworkBehaviour
    {
        [SerializeField] private float dureeCompteRebours = 5f;

        // Heure réseau (NetworkTime.time) de fin du compte à rebours ; 0 = pas de compte à rebours
        [SyncVar] private double finCompteRebours;
        [SyncVar] private string carteChoisie = "";

        private ZoneCarte[] zones;
        private bool lancementEnCours;
        private string adresseLocale;

        public static LobbyManager Instance { get; private set; }

        // ─── Lu par le HUD (HUDLobby) ───
        public bool EnCompteRebours => finCompteRebours > 0;
        public int SecondesRestantes => Mathf.Max(0, Mathf.CeilToInt((float)(finCompteRebours - NetworkTime.time)));
        public string CarteChoisie => carteChoisie;
        public string AdresseLocale => adresseLocale;
        /// <summary>L'arène pour laquelle ce joueur vote (null = pas dans une zone).</summary>
        public MapData VoteDe(JoueurReseau j) => ZoneDe(j)?.Carte;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Start()
        {
            zones = FindObjectsByType<ZoneCarte>(FindObjectsSortMode.None);
            adresseLocale = AdresseIPLocale();
        }

        private ZoneCarte ZoneDe(JoueurReseau j) =>
            j == null || zones == null ? null : zones.FirstOrDefault(z => z != null && z.Contient(j.transform.position));

        // ─────────────────────────────────────────────────────────
        //  SERVEUR
        // ─────────────────────────────────────────────────────────

        [ServerCallback]
        private void Update()
        {
            if (lancementEnCours || zones == null || zones.Length == 0) return;

            List<JoueurReseau> joueurs = JoueurReseau.Tous.Where(j => j != null).ToList();
            bool tousPrets = joueurs.Count > 0 && joueurs.All(j => ZoneDe(j) != null);

            if (!tousPrets)
            {
                finCompteRebours = 0;
                carteChoisie = "";
                return;
            }

            // Arène en tête des votes (recalculée en continu : on peut encore changer d'avis)
            List<MapData> enTete = ArenesEnTete(joueurs);
            carteChoisie = enTete.Count == 1 ? enTete[0].nomAffiche
                         : enTete.Count > 1 ? "égalité (tirage au sort)" : "";

            if (finCompteRebours <= 0)
                finCompteRebours = NetworkTime.time + dureeCompteRebours;

            if (NetworkTime.time >= finCompteRebours && enTete.Count > 0)
            {
                MapData choix = enTete[Random.Range(0, enTete.Count)];
                lancementEnCours = true;
                Journal.Log($"🚀 Départ pour {choix.nomAffiche} ({joueurs.Count} joueur(s))");
                NetworkManager.singleton.ServerChangeScene(choix.scene);
            }
        }

        /// <summary>Arène(s) ayant le plus de votes (plusieurs en cas d'égalité).</summary>
        private List<MapData> ArenesEnTete(List<JoueurReseau> joueurs)
        {
            var votes = joueurs.Select(ZoneDe).Where(z => z != null && z.Carte != null)
                               .GroupBy(z => z.Carte).Select(g => (carte: g.Key, nb: g.Count())).ToList();
            if (votes.Count == 0) return new List<MapData>();

            int max = votes.Max(v => v.nb);
            return votes.Where(v => v.nb == max).Select(v => v.carte).OrderBy(c => c.nomAffiche).ToList();
        }

        private static string AdresseIPLocale()
        {
            try
            {
                foreach (IPAddress ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
            }
            catch (SocketException) { }
            return "localhost";
        }
    }
}
