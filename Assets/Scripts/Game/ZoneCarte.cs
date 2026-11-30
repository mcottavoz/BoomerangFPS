using UnityEngine;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Zone de vote du lobby : se tenir dedans = "je suis prêt et je vote pour cette arène".
    /// La présence est calculée par la distance (pas par un trigger) : chaque PC peut la calculer
    /// avec les positions synchronisées, et c'est fiable pour les joueurs distants.
    /// </summary>
    public class ZoneCarte : MonoBehaviour
    {
        [SerializeField] private MapData carte;
        [SerializeField] private float rayon = 2.5f;
        [Tooltip("Écart de hauteur toléré (un joueur qui saute reste dans la zone)")]
        [SerializeField] private float hauteurMax = 3f;

        public MapData Carte => carte;

        public bool Contient(Vector3 position)
        {
            Vector3 d = position - transform.position;
            if (Mathf.Abs(d.y) > hauteurMax) return false;
            d.y = 0f;
            return d.sqrMagnitude <= rayon * rayon;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = carte != null ? carte.couleur : Color.cyan;
            Gizmos.DrawWireSphere(transform.position, rayon);
        }

#if UNITY_EDITOR
        public void Configurer(MapData c, float r) { carte = c; rayon = r; }
#endif
    }
}
