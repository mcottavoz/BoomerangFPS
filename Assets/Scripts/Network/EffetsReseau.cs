using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Message réseau "joue l'effet n°X à cette position" (explosion, rebond, ramassage...).
    /// Concept Mirror : un NetworkMessage est une petite structure que Mirror sait envoyer
    /// tout seul. Ici le serveur l'envoie à tous les clients, qui créent l'effet chez eux.
    /// </summary>
    public struct MessageEffet : NetworkMessage
    {
        public int index;
        public Vector3 position;
        public Quaternion rotation;
    }

    /// <summary>
    /// Effets visuels (particules) visibles par tous les joueurs.
    /// Les effets sont de simples objets locaux, pas des objets réseau : seul l'ordre de les
    /// créer circule. Le catalogue (liste "Prefabs Effets" du NetworkManagerBoomerang)
    /// doit être identique partout : c'est le même build, donc c'est le cas.
    /// </summary>
    public static class EffetsReseau
    {
        private static readonly List<GameObject> catalogue = new List<GameObject>();
        private static readonly HashSet<GameObject> dejaSignales = new HashSet<GameObject>();

        public static void DefinirCatalogue(IEnumerable<GameObject> prefabs)
        {
            catalogue.Clear();
            if (prefabs == null) return;
            foreach (GameObject p in prefabs)
                if (p != null && !catalogue.Contains(p)) catalogue.Add(p);
        }

        public static int Index(GameObject prefab) => prefab == null ? -1 : catalogue.IndexOf(prefab);

        public static GameObject ParIndex(int index) =>
            index >= 0 && index < catalogue.Count ? catalogue[index] : null;

        /// <summary>
        /// Joue un effet chez tout le monde. À appeler sur le serveur (ou hors réseau).
        /// </summary>
        public static void Jouer(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return;

            int index = Index(prefab);
            if (NetworkServer.active && index >= 0)
            {
                // Envoyé aussi au client du host : il le créera comme les autres
                NetworkServer.SendToAll(new MessageEffet { index = index, position = position, rotation = rotation });
                return;
            }

            if (NetworkServer.active && dejaSignales.Add(prefab))
                Debug.LogWarning($"[EffetsReseau] '{prefab.name}' n'est pas dans 'Prefabs Effets' du NetworkManager : seul le serveur le verra.");

            Creer(prefab, position, rotation);
        }

        /// <summary>Crée l'effet sur ce PC, avec son bruit.</summary>
        private static void Creer(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            Object.Instantiate(prefab, position, rotation);
            if (prefab.name.Contains("Explosion")) Game.SonsJeu.Jouer("Explosion", position);
            else if (prefab.name.Contains("Rebond")) Game.SonsJeu.Jouer("Rebond", position, 0.8f);
        }

        /// <summary>Réception côté client.</summary>
        public static void SurMessage(MessageEffet message)
        {
            GameObject prefab = ParIndex(message.index);
            if (prefab != null)
                Creer(prefab, message.position, message.rotation);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques()
        {
            catalogue.Clear();
            dejaSignales.Clear();
        }
    }
}
