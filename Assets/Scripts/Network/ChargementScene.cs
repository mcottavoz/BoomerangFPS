using Mirror;
using UnityEngine.SceneManagement;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Point unique pour changer de scène.
    /// Arrête d'abord proprement le host Mirror, pour que les objets réseau (le joueur)
    /// soient détruits par Mirror et pas arrachés par le déchargement de la scène.
    ///
    /// En Phase 2, ce sera remplacé par NetworkManager.ServerChangeScene() pour que
    /// tous les clients changent de scène ensemble.
    /// </summary>
    public static class ChargementScene
    {
        public static void Charger(string nomScene)
        {
            if (NetworkManager.singleton != null && (NetworkServer.active || NetworkClient.active))
                NetworkManager.singleton.StopHost();

            SceneManager.LoadScene(nomScene);
        }

        public static void RechargerSceneActuelle()
        {
            Charger(SceneManager.GetActiveScene().name);
        }
    }
}
