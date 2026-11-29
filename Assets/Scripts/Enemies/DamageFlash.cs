using System.Collections;
using UnityEngine;

namespace BoomerangFPS
{
    /// <summary>
    /// Fait flasher l'objet en rouge quand il reçoit des dégâts.
    /// À attacher sur tout objet qui a un Health.cs.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class DamageFlash : MonoBehaviour
    {
        [Header("=== Flash ===")]
        [Tooltip("Couleur du flash (rouge par défaut)")]
        [SerializeField] private Color couleurFlash = Color.red;

        [Tooltip("Durée du flash en secondes")]
        [SerializeField] private float dureeFlash = 0.15f;

        // === Références ===
        private Health health;
        private Renderer[] renderers;
        private Color[] couleursOriginales;
        private Coroutine flashEnCours;

        private void Awake()
        {
            health = GetComponent<Health>();

            // Récupère tous les renderers de l'objet et ses enfants
            renderers = GetComponentsInChildren<Renderer>();

            // Mémorise les couleurs originales de chaque renderer
            couleursOriginales = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                couleursOriginales[i] = renderers[i].material.color;
            }

            // S'abonne à l'événement de dégâts
            health.surDegats.AddListener(SurDegats);
        }

        private void SurDegats(float pvRestants)
        {
            // Arrête un flash en cours si il y en a un
            if (flashEnCours != null)
                StopCoroutine(flashEnCours);

            flashEnCours = StartCoroutine(AnimationFlash());
        }

        private IEnumerator AnimationFlash()
        {
            // Applique la couleur flash
            foreach (Renderer r in renderers)
                r.material.color = couleurFlash;

            yield return new WaitForSeconds(dureeFlash);

            // Restaure les couleurs originales
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].material.color = couleursOriginales[i];

            flashEnCours = null;
        }
    }
}