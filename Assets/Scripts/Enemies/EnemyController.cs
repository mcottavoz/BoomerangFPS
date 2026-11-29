using UnityEngine;

namespace BoomerangFPS
{
    /// <summary>
    /// Contrôleur de base pour un ennemi simple.
    /// Pour l'instant : une cible statique qui regarde le joueur.
    /// On ajoutera l'IA de déplacement plus tard.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class EnemyController : MonoBehaviour
    {
        [Header("=== Références ===")]
        [Tooltip("Transform du joueur (pour regarder vers lui)")]
        [SerializeField] private Transform joueur;

        [Header("=== Comportement ===")]
        [Tooltip("L'ennemi regarde-t-il le joueur en permanence ?")]
        [SerializeField] private bool regardeLeJoueur = true;

        // === Composants ===
        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();

            // S'abonne aux événements de mort
            health.surMort.AddListener(SurMort);
        }

        private void Start()
        {
            // Auto-trouve le joueur si pas assigné
            if (joueur == null)
            {
                GameObject go = GameObject.FindWithTag("Player");
                if (go != null)
                {
                    joueur = go.transform;
                }
                else
                {
                    Debug.LogWarning("EnemyController : aucun joueur trouvé ! Assigne le tag 'Player' au joueur.");
                }
            }
        }

        private void Update()
        {
            // Regarde le joueur en permanence (rotation sur l'axe Y uniquement)
            if (regardeLeJoueur && joueur != null && health.EstEnVie)
            {
                Vector3 direction = joueur.position - transform.position;
                direction.y = 0f; // ignore la hauteur
                if (direction != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(direction);
                }
            }
        }

        private void SurMort()
        {
            Debug.Log($"🤖 {gameObject.name} a été éliminé !");
            // TODO plus tard : score, spawn de loot, effets visuels...
        }
    }
}