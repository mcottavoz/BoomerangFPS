using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Point unique pour changer de scène, en tenant compte du réseau :
    /// - vers le menu        : on quitte la partie (Mirror charge le menu tout seul) ;
    /// - autre scène, serveur : ServerChangeScene emmène TOUS les joueurs ;
    /// - autre scène, client  : interdit (seul le serveur décide) ;
    /// - hors réseau          : chargement classique.
    /// </summary>
    public static class ChargementScene
    {
        public static void Charger(string scene)
        {
            var nm = NetworkManagerBoomerang.Instance;

            if (nm != null && Reseau.EnLigne)
            {
                if (nm.EstSceneMenu(scene))
                {
                    nm.QuitterPartie(); // Mirror revient à la scène hors ligne = le menu
                    return;
                }

                if (NetworkServer.active)
                {
                    nm.ServerChangeScene(scene);
                    return;
                }

                Debug.LogWarning($"Seul le serveur peut changer de scène (demandé : {scene}).");
                return;
            }

            // Reste connecté à un NetworkManager non configuré (pas d'offlineScene) : on coupe d'abord
            if (NetworkManager.singleton != null && Reseau.EnLigne)
                NetworkManager.singleton.StopHost();

            SceneManager.LoadScene(scene);
        }

        public static void RechargerSceneActuelle()
        {
            Charger(SceneManager.GetActiveScene().path);
        }
    }
}
