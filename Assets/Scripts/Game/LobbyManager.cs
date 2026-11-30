using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Mirror;
using UnityEngine;
using BoomerangFPS.Network;
using BoomerangFPS.UI;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Lobby en hub 3D : les joueurs se baladent avec leur personnage en attendant.
    /// Se tenir dans la zone d'une arène = être prêt et voter pour elle.
    /// Quand TOUS les joueurs sont dans une zone : compte à rebours, puis l'arène
    /// la plus votée est chargée pour tout le monde (égalité : tirage au sort).
    ///
    /// Le serveur décide ; les clients affichent (positions synchronisées + SyncVar du compte à rebours).
    /// Objet de scène avec NetworkIdentity. Affichage provisoire en OnGUI (Phase 3 : vrai HUD).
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

        private void Start()
        {
            zones = FindObjectsByType<ZoneCarte>(FindObjectsSortMode.None);
            adresseLocale = AdresseIPLocale();
        }

        private ZoneCarte ZoneDe(JoueurReseau j) =>
            j == null ? null : zones.FirstOrDefault(z => z != null && z.Contient(j.transform.position));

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
                Debug.Log($"🚀 Départ pour {choix.nomAffiche} ({joueurs.Count} joueur(s))");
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

        // ─────────────────────────────────────────────────────────
        //  AFFICHAGE (chaque PC)
        // ─────────────────────────────────────────────────────────

        // Échap : petit menu pour quitter le lobby (sur chaque PC)
        // (Le menu Échap du lobby est le composant MenuEchapSimple, posé à côté.)

        private void OnGUI()
        {
            if (zones == null) return;
            float e = StyleGUI.Echelle;
            var joueurs = JoueurReseau.Tous.Where(j => j != null).ToList();

            // ─── Liste des joueurs (haut gauche) ───
            float largeur = 420 * e, ligne = 32 * e;
            Rect cadre = new Rect(20 * e, 20 * e, largeur, ligne * (joueurs.Count + 2) + 10 * e);
            GUI.Box(cadre, GUIContent.none, StyleGUI.Boite);
            GUI.Label(new Rect(cadre.x + 12 * e, cadre.y + 6 * e, largeur, ligne),
                      $"LOBBY  —  {joueurs.Count}/{NetworkManager.singleton.maxConnections} joueurs", StyleGUI.Titre);

            for (int i = 0; i < joueurs.Count; i++)
            {
                JoueurReseau j = joueurs[i];
                ZoneCarte z = ZoneDe(j);
                float y = cadre.y + 10 * e + ligne * (i + 1);
                StyleGUI.Pastille(new Rect(cadre.x + 12 * e, y + 8 * e, 16 * e, 16 * e), j.Couleur);
                string etat = z != null && z.Carte != null
                    ? $"<color=#7CFC7C>prêt — {z.Carte.nomAffiche}</color>"
                    : "<color=#BBBBBB>en attente</color>";
                string moi = j == JoueurReseau.Local ? " <b>(toi)</b>" : "";
                GUI.Label(new Rect(cadre.x + 36 * e, y, largeur, ligne), $"{j.Pseudo}{moi}  —  {etat}", StyleGUI.Texte);
            }

            // Adresse à donner aux amis (host uniquement)
            if (NetworkServer.active && NetworkServer.listen)
                GUI.Label(new Rect(cadre.x + 12 * e, cadre.yMax - ligne - 4 * e, largeur, ligne),
                          $"Ton adresse pour tes amis : <b>{adresseLocale}</b>", StyleGUI.Texte);

            // ─── Consigne ou compte à rebours (bas centre) ───
            Rect bas = new Rect(0, Screen.height - 140 * e, Screen.width, 60 * e);
            if (finCompteRebours > 0)
            {
                int secondes = Mathf.Max(0, Mathf.CeilToInt((float)(finCompteRebours - NetworkTime.time)));
                StyleGUI.Ombre(bas, $"Départ pour {carteChoisie} dans {secondes}...", StyleGUI.Grand, new Color(1f, 0.85f, 0.2f));
            }
            else
            {
                StyleGUI.Ombre(bas, "Place-toi dans la zone d'une arène pour voter et être prêt",
                               StyleGUI.TexteCentre, Color.white);
                StyleGUI.Ombre(new Rect(0, bas.yMax, Screen.width, 30 * e),
                               "La partie démarre quand tout le monde est dans une zone  •  Échap : menu",
                               StyleGUI.TexteCentre, new Color(1f, 1f, 1f, 0.7f));
            }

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
