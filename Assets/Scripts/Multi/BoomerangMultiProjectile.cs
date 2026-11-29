using System.Collections.Generic;
using UnityEngine;
using Mirror;

namespace BoomerangFPS.Multi
{
    /// <summary>
    /// Boomerang version multijoueur.
    /// La logique de vol s'exécute UNIQUEMENT côté serveur (autorité serveur).
    /// La position est synchronisée aux clients via NetworkTransform.
    /// </summary>
    public class BoomerangMultiProjectile : NetworkBehaviour
    {
        [Header("=== Trajectoire ===")]
        [SerializeField] private float vitesse = 20f;
        [SerializeField] private float distanceMax = 15f;
        [SerializeField] private float vitesseRotation = 720f;

        [Header("=== Dégâts ===")]
        [SerializeField] private float degats = 35f;
        [Tooltip("Rayon de détection des joueurs touchés.")]
        [SerializeField] private float rayonTouche = 0.7f;
        [Tooltip("Durée de vie max (sécurité si le boomerang se coince).")]
        [SerializeField] private float dureeVieMax = 6f;

        // === État (serveur uniquement) ===
        private GameObject lanceur; // qui a lancé ce boomerang
        private PlayerMultiController lanceurJoueur;
        private Vector3 directionVol;
        private Vector3 positionLancement;
        private bool enRetour = false;
        private float tempsLancement;

        // Chaque joueur ne peut être touché qu'une fois à l'aller et une fois au retour
        private readonly HashSet<PlayerMultiController> touchesAller = new HashSet<PlayerMultiController>();
        private readonly HashSet<PlayerMultiController> touchesRetour = new HashSet<PlayerMultiController>();
        private readonly Collider[] tampon = new Collider[16];

        /// <summary>
        /// Lance le boomerang. Appelé UNIQUEMENT côté serveur.
        /// </summary>
        [Server]
        public void Lancer(GameObject lanceurInitial, Vector3 position, Vector3 direction)
        {
            lanceur = lanceurInitial;
            lanceurJoueur = lanceurInitial.GetComponent<PlayerMultiController>();
            transform.position = position;
            positionLancement = position;
            directionVol = direction.normalized;
            enRetour = false;
            tempsLancement = Time.time;

            // Ignore les collisions avec le lanceur
            Collider monCollider = GetComponent<Collider>();
            Collider colliderLanceur = lanceurInitial.GetComponent<Collider>();
            if (monCollider != null && colliderLanceur != null)
                Physics.IgnoreCollision(monCollider, colliderLanceur, true);
        }

        private void Update()
        {
            // Rotation visuelle sur TOUS les clients (effet visuel)
            transform.Rotate(Vector3.up, vitesseRotation * Time.deltaTime, Space.World);
        }

        private void FixedUpdate()
        {
            // La logique de vol s'exécute UNIQUEMENT côté serveur
            if (!isServer) return;

            if (Time.time - tempsLancement > dureeVieMax)
            {
                NetworkServer.Destroy(gameObject);
                return;
            }

            DetecterJoueurs();

            if (!enRetour)
                VolerEnAller();
            else
                VolerEnRetour();
        }

        /// <summary>
        /// Détection des joueurs touchés par sphère (plus fiable que OnCollisionEnter
        /// avec un CharacterController et un boomerang déplacé par transform).
        /// </summary>
        [Server]
        private void DetecterJoueurs()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position, rayonTouche, tampon, ~0, QueryTriggerInteraction.Ignore);
            HashSet<PlayerMultiController> dejaTouches = enRetour ? touchesRetour : touchesAller;

            for (int i = 0; i < n; i++)
            {
                PlayerMultiController joueur = tampon[i].GetComponentInParent<PlayerMultiController>();
                if (joueur == null || joueur == lanceurJoueur || joueur.EstMort) continue;
                if (!dejaTouches.Add(joueur)) continue;

                Debug.Log($"💥 Boomerang touche {joueur.Nom} !");
                joueur.RecevoirDegats(degats, lanceurJoueur);
            }
        }

        [Server]
        private void VolerEnAller()
        {
            transform.position += directionVol * vitesse * Time.fixedDeltaTime;

            // Atteint la distance max → retour
            if (Vector3.Distance(positionLancement, transform.position) >= distanceMax)
                enRetour = true;
        }

        [Server]
        private void VolerEnRetour()
        {
            if (lanceur == null)
            {
                NetworkServer.Destroy(gameObject);
                return;
            }

            Vector3 versLanceur = (lanceur.transform.position - transform.position).normalized;
            transform.position += versLanceur * vitesse * 1.3f * Time.fixedDeltaTime;

            // Récupération
            if (Vector3.Distance(transform.position, lanceur.transform.position) < 1f)
            {
                NetworkServer.Destroy(gameObject);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            // Les collisions sont gérées UNIQUEMENT côté serveur
            if (!isServer) return;

            // Les dégâts aux joueurs sont gérés dans DetecterJoueurs().
            bool estJoueur = collision.collider.GetComponentInParent<PlayerMultiController>() != null;

            // Rebond simple si on touche autre chose qu'un joueur
            if (!enRetour && !estJoueur)
            {
                Vector3 normale = collision.contacts[0].normal;
                directionVol = Vector3.Reflect(directionVol, normale).normalized;
                enRetour = true;
            }
        }
    }
}
