using System.Collections;
using UnityEngine;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Gère les animations visuelles du boomerang en main :
    /// - Animation de swing (coup de mêlée) au tap
    /// - Effet de tournoiement progressif pendant la charge
    /// Toutes les animations se font via des coroutines, sans Animator Controller.
    /// </summary>
    public class BoomerangVisualAnimator : MonoBehaviour
    {
        [Header("=== Animation de Swing (Mêlée) ===")]
        [Tooltip("Durée totale de l'animation de swing en secondes")]
        [SerializeField] private float dureeSwing = 0.3f;

        [Tooltip("Angle de rotation max pendant le swing (degrés)")]
        [SerializeField] private float angleSwing = 90f;

        [Tooltip("Axe local autour duquel le boomerang tourne pendant le swing")]
        [SerializeField] private Vector3 axeSwing = new Vector3(0f, 0f, 1f);

        [Header("=== Effet de Tournoiement (Charge) ===")]
        [Tooltip("Vitesse de rotation maximale pendant la charge (degrés/seconde)")]
        [SerializeField] private float vitesseSpinMax = 720f;

        [Tooltip("Axe local autour duquel le boomerang tourne pendant la charge")]
        [SerializeField] private Vector3 axeSpin = new Vector3(0f, 1f, 0f);

        // === État interne ===
        private Quaternion rotationInitiale;
        private Coroutine animationEnCours = null;
        private bool enCharge = false;
        private float ratioChargeActuel = 0f;

        private void Awake()
        {
            // Mémorise la rotation de repos pour pouvoir y revenir
            rotationInitiale = transform.localRotation;

            // Le boomerang en main ne doit jamais afficher de trail
            TrailRenderer trail = GetComponentInChildren<TrailRenderer>();
            if (trail != null) trail.emitting = false;
        }

        private void Update()
        {
            // Tournoiement de charge désactivé
        }

        // ─────────────────────────────────────────────────────────
        //  ANIMATIONS PUBLIQUES (appelées par le Launcher)
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Joue l'animation de swing (coup de mêlée).
        /// Interrompt toute autre animation en cours.
        /// </summary>
        public void JouerSwing()
        {
            if (!gameObject.activeInHierarchy)
                gameObject.SetActive(true);

            ArreterAnimationEnCours();
            animationEnCours = StartCoroutine(AnimationSwing());
        }

        /// <summary>
        /// Met à jour l'intensité du tournoiement de charge.
        /// </summary>
        /// <param name="ratio">Entre 0 (pas de charge) et 1 (charge max)</param>
        public void MajCharge(float ratio)
        {
            enCharge = ratio > 0f;
            ratioChargeActuel = Mathf.Clamp01(ratio);
        }

        /// <summary>
        /// Arrête le tournoiement et remet le boomerang en position de repos.
        /// </summary>
        public void ResetVisuel()
        {
            ArreterAnimationEnCours();
            enCharge = false;
            ratioChargeActuel = 0f;
            transform.localRotation = rotationInitiale;
        }

        // ─────────────────────────────────────────────────────────
        //  COROUTINES INTERNES
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Coroutine du swing : rotation rapide vers l'avant puis retour à la position initiale.
        /// </summary>
        private IEnumerator AnimationSwing()
        {
            Quaternion rotationDepart = transform.localRotation;
            Quaternion rotationPic = rotationDepart * Quaternion.AngleAxis(angleSwing, axeSwing.normalized);

            // Phase 1 : aller vers le pic (0 → 60% de la durée)
            float dureeAller = dureeSwing * 0.6f;
            float t = 0f;
            while (t < dureeAller)
            {
                t += Time.deltaTime;
                float ratio = t / dureeAller;

                // Easing "out" : rapide au début, ralentit à la fin
                ratio = 1f - Mathf.Pow(1f - ratio, 3f);

                transform.localRotation = Quaternion.Slerp(rotationDepart, rotationPic, ratio);
                yield return null;
            }

            // Phase 2 : retour à la position de repos (40% restants)
            float dureeRetour = dureeSwing * 0.4f;
            t = 0f;
            while (t < dureeRetour)
            {
                t += Time.deltaTime;
                float ratio = t / dureeRetour;

                // Easing "in" : lent au début, accélère
                ratio = ratio * ratio;

                transform.localRotation = Quaternion.Slerp(rotationPic, rotationInitiale, ratio);
                yield return null;
            }

            transform.localRotation = rotationInitiale;
            animationEnCours = null;
        }

        /// <summary>
        /// Stoppe l'animation en cours si il y en a une.
        /// </summary>
        private void ArreterAnimationEnCours()
        {
            if (animationEnCours != null)
            {
                StopCoroutine(animationEnCours);
                animationEnCours = null;
            }
        }
    }
}