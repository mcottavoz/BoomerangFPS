using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using BoomerangFPS.Network;

namespace BoomerangFPS
{
    /// <summary>
    /// Fait apparaître des ennemis autour de l'arène (serveur uniquement), jusqu'à un maximum en vie.
    /// Par défaut seulement en solo : en multi, les joueurs s'affrontent entre eux.
    /// Les ennemis apparaissent sur le NavMesh, loin du joueur.
    /// </summary>
    public class SpawnerEnnemis : MonoBehaviour
    {
        [SerializeField] private GameObject prefabEnnemi;

        [Tooltip("Ennemis en vie en même temps")]
        [SerializeField] private int maxEnVie = 3;

        [Tooltip("Délai entre deux apparitions")]
        [SerializeField] private float delai = 4f;

        [Tooltip("Rayon autour de ce point où les ennemis peuvent apparaître")]
        [SerializeField] private float rayon = 12f;

        [Tooltip("Distance minimale avec un joueur")]
        [SerializeField] private float distanceMinJoueur = 6f;

        [SerializeField] private bool seulementEnSolo = true;

        private readonly List<GameObject> ennemis = new List<GameObject>();
        private float timer;

        private void Update()
        {
            if (prefabEnnemi == null || !Reseau.PeutFaireApparaitre) return;
            if (seulementEnSolo && Reseau.EnLigne && !NetworkManagerBoomerang.EstSolo) return;

            // Un ennemi mort est désactivé (Health) : on le retire de la partie, chez tout le monde
            for (int i = ennemis.Count - 1; i >= 0; i--)
            {
                if (ennemis[i] != null && ennemis[i].activeInHierarchy) continue;
                Reseau.Detruire(ennemis[i]);
                ennemis.RemoveAt(i);
            }

            timer += Time.deltaTime;
            if (timer < delai || ennemis.Count >= maxEnVie) return;
            timer = 0f;

            if (TrouverPoint(out Vector3 point))
                ennemis.Add(Reseau.Apparaitre(prefabEnnemi, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)));
        }

        private bool TrouverPoint(out Vector3 point)
        {
            for (int essai = 0; essai < 10; essai++)
            {
                Vector2 c = Random.insideUnitCircle * rayon;
                Vector3 candidat = transform.position + new Vector3(c.x, 0f, c.y);

                if (!NavMesh.SamplePosition(candidat, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;

                JoueurReseau proche = JoueurReseau.PlusProche(hit.position);
                if (proche != null && Vector3.Distance(proche.transform.position, hit.position) < distanceMinJoueur) continue;

                point = hit.position;
                return true;
            }
            point = Vector3.zero;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, rayon);
        }

#if UNITY_EDITOR
        public void Configurer(GameObject prefab) => prefabEnnemi = prefab;

        public void Configurer(GameObject prefab, float rayonApparition, int max)
        {
            prefabEnnemi = prefab;
            rayon = rayonApparition;
            maxEnVie = max;
        }
#endif
    }
}
