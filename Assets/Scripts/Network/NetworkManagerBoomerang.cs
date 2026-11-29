using Mirror;
using UnityEngine;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// NetworkManager du jeu.
    /// En solo, il démarre tout seul un "host" (serveur + client dans le même programme) :
    /// le solo passe ainsi par exactement le même code que le multijoueur.
    ///
    /// Concept Mirror : le NetworkManager crée le joueur (le "Player Prefab") quand un client
    /// se connecte, et le place sur un NetworkStartPosition de la scène.
    /// </summary>
    public class NetworkManagerBoomerang : NetworkManager
    {
        [Header("=== BoomerangFPS ===")]
        [Tooltip("Démarre automatiquement un host au lancement de la scène (mode solo).")]
        [SerializeField] private bool demarrerHoteAuLancement = true;

        [Tooltip("Solo : le host n'ouvre aucun port réseau (pas d'alerte du pare-feu Windows, personne ne peut se connecter).")]
        [SerializeField] private bool soloSansReseau = true;

        public override void Start()
        {
            base.Start();

            if (!demarrerHoteAuLancement) return;
            if (NetworkServer.active || NetworkClient.active) return;

            // Doit être réglé juste avant StartHost : Mirror le remet à true à chaque arrêt du serveur.
            NetworkServer.listen = !soloSansReseau;
            StartHost();
        }

        /// <summary>
        /// Ce NetworkManager vit dans la scène (dontDestroyOnLoad décoché) : quand la scène est
        /// déchargée, on arrête proprement le host. La scène suivante en relancera un.
        /// </summary>
        public override void OnDestroy()
        {
            if (singleton == this && (NetworkServer.active || NetworkClient.active))
                StopHost();

            base.OnDestroy();
        }
    }
}
