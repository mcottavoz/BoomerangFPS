using Mirror;
using UnityEngine;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Petites questions qu'on se pose partout dans le code réseau.
    /// Elles gèrent aussi le cas "hors réseau" (aucun host lancé, ex : un prefab testé seul
    /// dans une scène sans NetworkManager) : on se comporte alors comme en solo classique.
    /// </summary>
    public static class Reseau
    {
        /// <summary>Un serveur ou un client Mirror tourne-t-il ?</summary>
        public static bool EnLigne => NetworkServer.active || NetworkClient.active;

        /// <summary>
        /// Horloge commune à tous les PC (en secondes). Concept Mirror : NetworkTime.time est l'heure
        /// du serveur, estimée par chaque client. Un piège qui calcule sa position à partir de cette
        /// heure est donc au même endroit chez tout le monde, sans aucun message réseau.
        /// En solo (et hors réseau) : temps normal du jeu, qui s'arrête quand on met en pause.
        /// </summary>
        public static double Temps =>
            EnLigne && !NetworkManagerBoomerang.EstSolo ? NetworkTime.time : Time.timeAsDouble;

        /// <summary>
        /// Ce programme a-t-il le droit de décider pour cet objet (dégâts, IA, ramassage...) ?
        /// Vrai sur le serveur, et hors réseau. Faux sur un simple client.
        /// </summary>
        public static bool AAutorite(NetworkBehaviour comportement)
        {
            if (!EnLigne) return true;
            // Sans NetworkIdentity (prefab pas encore configuré), isServer/netId planteraient :
            // un tel objet n'existe que localement, c'est donc ce PC qui décide s'il est serveur.
            if (comportement == null || comportement.netIdentity == null) return NetworkServer.active;
            return NetworkServer.active && (comportement.isServer || comportement.netId == 0);
        }

        /// <summary>Même question, pour un script qui n'est pas un NetworkBehaviour.</summary>
        public static bool AAutorite() => !EnLigne || NetworkServer.active;

        /// <summary>
        /// Peut-on créer des objets de jeu (livres, ennemis...) maintenant ?
        /// Oui sur le serveur, ou dans une scène sans aucun NetworkManager.
        /// Non sur un client, ni dans une scène réseau où personne n'est encore host.
        /// </summary>
        public static bool PeutFaireApparaitre => NetworkServer.active || (!EnLigne && NetworkManager.singleton == null);

        /// <summary>
        /// Ce joueur est-il contrôlé par ce PC ? Vrai pour le joueur local, et hors réseau.
        /// </summary>
        public static bool EstControleIci(NetworkBehaviour comportement)
        {
            if (!EnLigne) return true;
            if (comportement == null) return false;
            // Sans NetworkIdentity, l'objet n'existe que sur ce PC : il est donc contrôlé ici
            if (comportement.netIdentity == null) return true;
            return comportement.isLocalPlayer;
        }

        /// <summary>
        /// Fait apparaître un objet chez tout le monde (serveur uniquement).
        /// Hors réseau, l'objet est simplement créé localement.
        /// Le prefab doit avoir un NetworkIdentity et être dans "Spawn Prefabs" du NetworkManager.
        /// </summary>
        public static GameObject Apparaitre(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            GameObject go = Object.Instantiate(prefab, position, rotation);
            if (NetworkServer.active && go.TryGetComponent(out NetworkIdentity _))
                NetworkServer.Spawn(go);
            return go;
        }

        /// <summary>Variante pour un objet déjà configuré (ex : SyncVars remplies avant l'envoi).</summary>
        public static void Publier(GameObject go)
        {
            if (NetworkServer.active && go.TryGetComponent(out NetworkIdentity id) && id.netId == 0)
                NetworkServer.Spawn(go);
        }

        /// <summary>Détruit un objet chez tout le monde (ou localement hors réseau).</summary>
        public static void Detruire(GameObject go)
        {
            if (go == null) return;
            if (NetworkServer.active && go.TryGetComponent(out NetworkIdentity id) && id.netId != 0)
                NetworkServer.Destroy(go);
            else
                Object.Destroy(go);
        }
    }
}
