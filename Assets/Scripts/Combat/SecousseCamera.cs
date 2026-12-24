using UnityEngine;
using BoomerangFPS.Game;

namespace BoomerangFPS.Combat
{
    /// <summary>
    /// Petite secousse de la caméra du joueur local (coup reçu, parade, explosion proche).
    /// Se coupe dans les options. Ajouté par ApparencePersonnage à la caméra.
    /// </summary>
    public class SecousseCamera : MonoBehaviour
    {
        private static SecousseCamera active;
        private float force; // 0 à 1
        private Vector3 position;

        private void Awake() => position = transform.localPosition;
        private void OnEnable() => active = this;
        private void OnDisable()
        {
            if (active == this) active = null;
            transform.localPosition = position;
        }

        public static void Ajouter(float quantite)
        {
            if (active != null && ParametresJeu.Secousses) active.force = Mathf.Clamp01(active.force + quantite);
        }

        /// <summary>Secousse d'autant plus forte que l'événement est proche.</summary>
        public static void Autour(Vector3 centre, float rayon, float quantite)
        {
            if (active == null) return;
            float d = Vector3.Distance(centre, active.transform.position);
            if (d < rayon) Ajouter(quantite * (1f - d / rayon));
        }

        // Après PlayerLook, qui remet la rotation de la caméra à chaque Update
        private void LateUpdate()
        {
            if (force <= 0f) return;
            force = Mathf.Max(0f, force - Time.deltaTime * 2.5f);
            float a = force * force, t = Time.time * 28f; // au carré : fort au début, puis s'éteint vite
            transform.localPosition = position + new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * (a * 0.16f);
            transform.localRotation *= Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, t) - 0.5f) * a * 7f);
        }
    }
}
