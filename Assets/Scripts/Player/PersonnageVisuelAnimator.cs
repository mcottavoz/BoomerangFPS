using UnityEngine;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Anime le personnage low-poly de manière simple :
    /// - Bobbing (petit mouvement vertical) quand il marche
    /// - Balancement des bras et jambes quand il court
    /// - Animation de lancer (bras qui part en avant)
    /// </summary>
    public class PersonnageVisuelAnimator : MonoBehaviour
    {
        [Header("=== Références ===")]
        [SerializeField] private Transform brasDroit;
        [SerializeField] private Transform brasGauche;
        [SerializeField] private Transform jambeDroite;
        [SerializeField] private Transform jambeGauche;
        [SerializeField] private Transform corps;
        [SerializeField] private CharacterController characterController;

        [Header("=== Paramètres course ===")]
        [Tooltip("Vitesse de l'animation de balancement")]
        [SerializeField] private float vitesseAnim = 8f;

        [Tooltip("Amplitude du balancement des membres")]
        [SerializeField] private float amplitudeMembres = 30f;

        [Tooltip("Amplitude du bobbing vertical")]
        [SerializeField] private float amplitudeBobbing = 0.05f;

        // === État interne ===
        private float timer = 0f;
        private bool enAnimationLancer = false;

        // Rotations initiales (pose neutre)
        private Quaternion rotBrasDroitInit;
        private Quaternion rotBrasGaucheInit;
        private Quaternion rotJambeDroiteInit;
        private Quaternion rotJambeGaucheInit;
        private Vector3 posCorpsInit;

        private void Start()
        {
            // Mémorise les rotations de départ
            if (brasDroit != null) rotBrasDroitInit = brasDroit.localRotation;
            if (brasGauche != null) rotBrasGaucheInit = brasGauche.localRotation;
            if (jambeDroite != null) rotJambeDroiteInit = jambeDroite.localRotation;
            if (jambeGauche != null) rotJambeGaucheInit = jambeGauche.localRotation;
            if (corps != null) posCorpsInit = corps.localPosition;
        }

        // Position de la frame précédente : la vitesse est mesurée par le déplacement réel,
        // ce qui marche aussi pour les joueurs distants (déplacés par le réseau, pas par leur CharacterController)
        private Vector3 positionPrecedente;
        private bool positionInitialisee = false;

        private void Update()
        {
            Transform racine = characterController != null ? characterController.transform : transform.root;

            if (!positionInitialisee)
            {
                positionPrecedente = racine.position;
                positionInitialisee = true;
            }

            // Vitesse horizontale du joueur
            Vector3 vitesseHoriz = Time.deltaTime > 0f
                ? (racine.position - positionPrecedente) / Time.deltaTime
                : Vector3.zero;
            positionPrecedente = racine.position;
            vitesseHoriz.y = 0f;
            float vitesse = vitesseHoriz.magnitude;

            // Ne joue pas l'animation course pendant un lancer
            if (enAnimationLancer) return;

            if (vitesse > 0.5f)
            {
                AnimerCourse();
            }
            else
            {
                AnimerIdle();
            }
        }

        /// <summary>
        /// Anime les bras et jambes en alternance comme une course.
        /// </summary>
        private void AnimerCourse()
        {
            timer += Time.deltaTime * vitesseAnim;
            float sin = Mathf.Sin(timer);

            // Bras et jambes opposés (style course naturelle)
            float angleBras = sin * amplitudeMembres;
            float angleJambe = sin * amplitudeMembres;

            if (brasDroit != null)
                brasDroit.localRotation = rotBrasDroitInit * Quaternion.Euler(angleBras, 0, 0);

            if (brasGauche != null)
                brasGauche.localRotation = rotBrasGaucheInit * Quaternion.Euler(-angleBras, 0, 0);

            if (jambeDroite != null)
                jambeDroite.localRotation = rotJambeDroiteInit * Quaternion.Euler(-angleJambe, 0, 0);

            if (jambeGauche != null)
                jambeGauche.localRotation = rotJambeGaucheInit * Quaternion.Euler(angleJambe, 0, 0);

            // Petit bobbing vertical du corps
            if (corps != null)
            {
                float bobbing = Mathf.Abs(sin) * amplitudeBobbing;
                corps.localPosition = posCorpsInit + Vector3.up * bobbing;
            }
        }

        /// <summary>
        /// Pose immobile : revient progressivement aux rotations initiales.
        /// </summary>
        private void AnimerIdle()
        {
            timer = 0f;

            float vitesseRetour = 8f * Time.deltaTime;

            if (brasDroit != null)
                brasDroit.localRotation = Quaternion.Slerp(brasDroit.localRotation, rotBrasDroitInit, vitesseRetour);

            if (brasGauche != null)
                brasGauche.localRotation = Quaternion.Slerp(brasGauche.localRotation, rotBrasGaucheInit, vitesseRetour);

            if (jambeDroite != null)
                jambeDroite.localRotation = Quaternion.Slerp(jambeDroite.localRotation, rotJambeDroiteInit, vitesseRetour);

            if (jambeGauche != null)
                jambeGauche.localRotation = Quaternion.Slerp(jambeGauche.localRotation, rotJambeGaucheInit, vitesseRetour);

            if (corps != null)
                corps.localPosition = Vector3.Lerp(corps.localPosition, posCorpsInit, vitesseRetour);
        }

        // ─────────────────────────────────────────────────────────
        //  ANIMATION DE LANCER (appelée par BoomerangLauncher)
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Joue l'animation du bras qui lance le boomerang vers l'avant.
        /// </summary>
        public void JouerLancer()
        {
            if (enAnimationLancer) return;
            StartCoroutine(AnimationLancerCoroutine());
        }

        private System.Collections.IEnumerator AnimationLancerCoroutine()
        {
            enAnimationLancer = true;

            // Phase 1 : recul du bras (préparation)
            float dureeRecul = 0.15f;
            float t = 0f;
            Quaternion rotRecul = rotBrasDroitInit * Quaternion.Euler(-70f, 0f, 0f); // bras vers l'arrière

            while (t < dureeRecul)
            {
                t += Time.deltaTime;
                float ratio = t / dureeRecul;
                if (brasDroit != null)
                    brasDroit.localRotation = Quaternion.Slerp(rotBrasDroitInit, rotRecul, ratio);
                yield return null;
            }

            // Phase 2 : lancer (bras qui part en avant rapidement)
            float dureeLancer = 0.1f;
            t = 0f;
            Quaternion rotLancer = rotBrasDroitInit * Quaternion.Euler(80f, 0f, 0f); // bras vers l'avant

            while (t < dureeLancer)
            {
                t += Time.deltaTime;
                float ratio = t / dureeLancer;
                if (brasDroit != null)
                    brasDroit.localRotation = Quaternion.Slerp(rotRecul, rotLancer, ratio);
                yield return null;
            }

            // Phase 3 : retour à la pose neutre
            float dureeRetour = 0.2f;
            t = 0f;

            while (t < dureeRetour)
            {
                t += Time.deltaTime;
                float ratio = t / dureeRetour;
                if (brasDroit != null)
                    brasDroit.localRotation = Quaternion.Slerp(rotLancer, rotBrasDroitInit, ratio);
                yield return null;
            }

            enAnimationLancer = false;
        }
    }
}