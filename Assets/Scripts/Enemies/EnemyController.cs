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

        private float timerRechercheJoueur = 0f;

        private bool cibleFixe = false; // joueur assigné à la main dans l'Inspector

        private void Start()
        {
            // Réseau : la rotation est décidée par le serveur et recopiée par le NetworkTransform
            if (!Network.Reseau.AAutorite())
            {
                enabled = false;
                return;
            }

            cibleFixe = joueur != null;
            if (!cibleFixe) TrouverJoueur();
        }

        /// <summary>Regarde le joueur vivant le plus proche (réévalué toutes les 0,5 s).</summary>
        private void TrouverJoueur()
        {
            Network.JoueurReseau plusProche = Network.JoueurReseau.PlusProche(transform.position);
            if (plusProche != null) { joueur = plusProche.transform; return; }

            GameObject go = Network.JoueurReseau.Tous.Count == 0 ? GameObject.FindWithTag("Player") : null;
            joueur = go != null ? go.transform : null;
        }

        private void Update()
        {
            if (!cibleFixe)
            {
                timerRechercheJoueur += Time.deltaTime;
                if (timerRechercheJoueur >= 0.5f)
                {
                    timerRechercheJoueur = 0f;
                    TrouverJoueur();
                }
            }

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
            Journal.Log($"🤖 {gameObject.name} a été éliminé !");
            // TODO plus tard : score, spawn de loot, effets visuels...
        }
    }
}