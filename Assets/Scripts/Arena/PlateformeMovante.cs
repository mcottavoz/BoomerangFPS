using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Plateforme qui se déplace entre 2 points en boucle.
    /// Peut transporter les joueurs et les ennemis.
    /// </summary>
    public class PlateformeMovante : MonoBehaviour
    {
        [Header("=== Mouvement ===")]
        [Tooltip("Point de départ (position actuelle par défaut)")]
        [SerializeField] private Transform pointA;

        [Tooltip("Point d'arrivée")]
        [SerializeField] private Transform pointB;

        [Tooltip("Vitesse de déplacement")]
        [SerializeField] private float vitesse = 2f;

        [Tooltip("Temps de pause à chaque extrémité")]
        [SerializeField] private float pauseAuxExtremites = 1f;

        // === État interne ===
        private Vector3 cible;
        private float timerPause = 0f;
        private bool enPause = false;

        private void Start()
        {
            if (pointA == null || pointB == null)
            {
                Debug.LogError("PlateformeMovante : points A et B non assignés !");
                return;
            }

            // Commence par aller vers le point B
            transform.position = pointA.position;
            cible = pointB.position;
        }

        private void Update()
        {
            if (pointA == null || pointB == null) return;

            if (enPause)
            {
                timerPause += Time.deltaTime;
                if (timerPause >= pauseAuxExtremites)
                {
                    enPause = false;
                    timerPause = 0f;
                }
                return;
            }

            // Déplace vers la cible
            transform.position = Vector3.MoveTowards(
                transform.position, cible, vitesse * Time.deltaTime
            );

            // Arrivé à la cible → inverse la direction
            if (Vector3.Distance(transform.position, cible) < 0.01f)
            {
                cible = cible == pointA.position ? pointB.position : pointA.position;
                enPause = true;
            }
        }

        /// <summary>
        /// Quand le joueur monte sur la plateforme, il devient enfant
        /// pour suivre le mouvement automatiquement.
        /// </summary>
        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                other.transform.SetParent(transform);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                other.transform.SetParent(null);
            }
        }

        /// <summary>
        /// Visualise le trajet dans l'éditeur.
        /// </summary>
        private void OnDrawGizmos()
        {
            if (pointA == null || pointB == null) return;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(pointA.position, Vector3.one * 0.3f);
            Gizmos.DrawWireCube(pointB.position, Vector3.one * 0.3f);
            Gizmos.DrawLine(pointA.position, pointB.position);
        }
    }
}