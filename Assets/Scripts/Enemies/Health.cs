using UnityEngine;
using UnityEngine.Events;

namespace BoomerangFPS
{
    /// <summary>
    /// Gère les points de vie d'un personnage (ennemi ou joueur).
    /// Implémente IDamageable pour être compatible avec tout système de dégâts.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [Header("=== Points de vie ===")]
        [Tooltip("Points de vie maximum")]
        [SerializeField] private float pvMax = 100f;

        [Tooltip("Points de vie actuels (modifiable dans l'Inspector pour tester)")]
        [SerializeField] private float pvActuels;

        [Header("=== Événements ===")]
        [Tooltip("Déclenché quand cet objet reçoit des dégâts")]
        public UnityEvent<float> surDegats;

        [Tooltip("Déclenché quand cet objet meurt")]
        public UnityEvent surMort;

        [Header("=== Debug ===")]
        [Tooltip("Affiche les dégâts reçus dans la console")]
        [SerializeField] private bool debugDegats = true;

        // === Propriétés publiques ===
        public float PvActuels => pvActuels;
        public float PvMax => pvMax;
        public float RatioPv => pvActuels / pvMax;
        public bool EstEnVie => pvActuels > 0f;

        private void Awake()
        {
            pvActuels = pvMax;
        }

        private void OnEnable()
        {
            // Réinitialise les PV à chaque activation (ex : respawn)
            pvActuels = pvMax;
        }

        /// <summary>
        /// Implémentation de IDamageable.
        /// Retire les dégâts et déclenche les événements appropriés.
        /// </summary>
        public void RecevoirDegats(float degats, GameObject source)
        {
            if (!EstEnVie) return;

            // Retire les dégâts
            pvActuels = Mathf.Max(0f, pvActuels - degats);

            if (debugDegats)
            {
                Debug.Log($"💥 {gameObject.name} reçoit {degats} dégâts de {source?.name ?? "inconnu"} → {pvActuels}/{pvMax} PV");
            }

            // Déclenche l'événement dégâts (utile pour une barre de vie, des effets...)
            surDegats?.Invoke(pvActuels);

            // Déclenche la mort si PV à 0
            if (!EstEnVie)
            {
                Mourir();
            }
        }

        /// <summary>
        /// Soigne cet objet d'un certain montant.
        /// </summary>
        public void Soigner(float montant)
        {
            if (!EstEnVie) return;
            pvActuels = Mathf.Min(pvMax, pvActuels + montant);
        }

        /// <summary>
        /// Déclenche la mort.
        /// </summary>
        private void Mourir()
        {
            Debug.Log($"💀 {gameObject.name} est mort !");
            surMort?.Invoke();

            // Ne désactive PAS si c'est le joueur (la caméra est enfant du Player !)
            // La désactivation des contrôles est gérée par PlayerDeath.cs
            if (!CompareTag("Player"))
            {
                gameObject.SetActive(false);
            }
        }
    }
}