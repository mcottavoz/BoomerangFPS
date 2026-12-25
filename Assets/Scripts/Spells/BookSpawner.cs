using UnityEngine;
using System.Collections.Generic;
using BoomerangFPS.Network;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Gère les points de spawn des livres dans l'arène.
    /// Visualise les points de spawn dans la Scene view.
    /// </summary>
    public class BookSpawner : MonoBehaviour
    {
        [Header("=== Configuration ===")]
        [Tooltip("Prefab du livre à spawner")]
        [SerializeField] private GameObject prefabLivre;

        [Tooltip("Points de spawn (positions dans la scène)")]
        [SerializeField] private Transform[] pointsDeSpawn;

        [Tooltip("Nombre de livres présents simultanément")]
        [SerializeField] private int nombreLivresSimultanes = 3;

        [Tooltip("Délai entre deux spawns")]
        [SerializeField] private float delaiSpawn = 5f;

        private float timerSpawn = 0f;

        // Suivi : quel point est occupé par quel livre
        private Dictionary<Transform, GameObject> pointsOccupes = new Dictionary<Transform, GameObject>();

        private bool demarre = false;

        private void Update()
        {
            // Seul le serveur fait apparaître les livres. Dans une scène où l'on choisit
            // Host/Client à la main, on attend donc que le serveur soit lancé.
            if (!Reseau.PeutFaireApparaitre) return;

            if (!demarre)
            {
                demarre = true;
                Journal.Log($"📖 BookSpawner démarré ! Points: {pointsDeSpawn?.Length}");
                SpawnerLivres();
            }

            timerSpawn += Time.deltaTime;
            if (timerSpawn >= delaiSpawn)
            {
                timerSpawn = 0f;
                SpawnerLivres();
            }
        }

        private void SpawnerLivres()
        {
            if (prefabLivre == null || pointsDeSpawn == null) return;

            // Nettoie les entrées dont le livre a été détruit (ramassé)
            List<Transform> aLiberer = new List<Transform>();
            foreach (var kv in pointsOccupes)
                if (kv.Value == null) aLiberer.Add(kv.Key);
            foreach (var pt in aLiberer)
                pointsOccupes.Remove(pt);

            int livresActifs = pointsOccupes.Count;
            int aSpawner = nombreLivresSimultanes - livresActifs;

            Journal.Log($"📖 Spawn : {livresActifs} livres actifs, {aSpawner} à spawner");

            for (int i = 0; i < aSpawner; i++)
            {
                Transform point = ObtenirPointLibre();
                if (point != null)
                {
                    // Créé chez tous les joueurs (le prefab doit être dans "Spawn Prefabs" du NetworkManager)
                    GameObject livre = Reseau.Apparaitre(prefabLivre, point.position, Quaternion.identity);
                    pointsOccupes[point] = livre;
                    Journal.Log($"📖 Livre spawné à {point.position}");
                }
            }
        }

        private Transform ObtenirPointLibre()
        {
            // Mélange les points aléatoirement
            Transform[] shuffled = (Transform[])pointsDeSpawn.Clone();
            for (int i = shuffled.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Transform temp = shuffled[i];
                shuffled[i] = shuffled[j];
                shuffled[j] = temp;
            }

            foreach (Transform point in shuffled)
            {
                if (point == null) continue;
                if (!pointsOccupes.ContainsKey(point) || pointsOccupes[point] == null)
                    return point;
            }

            return null;
        }

        /// <summary>Réglage par l'outil de génération des arènes (éditeur).</summary>
        public void Configurer(GameObject prefab, Transform[] points, int simultanes)
        {
            prefabLivre = prefab;
            pointsDeSpawn = points;
            nombreLivresSimultanes = simultanes;
        }

        private void OnDrawGizmosSelected()
        {
            if (pointsDeSpawn == null) return;

            Gizmos.color = Color.cyan;
            foreach (Transform point in pointsDeSpawn)
            {
                if (point != null)
                {
                    Gizmos.DrawWireSphere(point.position, 0.5f);
                    Gizmos.DrawLine(point.position, point.position + Vector3.up * 1.5f);
                }
            }
        }
    }
}
