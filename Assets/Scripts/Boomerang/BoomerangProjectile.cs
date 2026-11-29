using System;
using System.Collections;
using UnityEngine;

namespace BoomerangFPS.Boomerang
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class BoomerangProjectile : MonoBehaviour
    {
        private enum Phase { Repos, Aller, Retour }
        private Phase phase = Phase.Repos;

        [Header("=== Trajectoire ===")]
        [SerializeField] private float vitesse = 20f;
        [SerializeField] private float distanceMax = 15f;
        [SerializeField] private float multiplicateurVitesseRetour = 1.3f;

        [Header("=== Visuel ===")]
        [SerializeField] private float vitesseRotation = 720f;
        [SerializeField] private float distanceRecuperation = 1f;

        [Header("=== Effets ===")]
        [SerializeField] private GameObject prefabEffetRebond;

        [Header("=== Dégâts ===")]
        [SerializeField] private float degatsBase = 50f;

        // ─── État ───
        private Rigidbody rb;
        private TrailRenderer trail;
        private Transform proprietaire;
        private Vector3 directionVol;
        private Vector3 positionLancement;
        private Action onRecuperation;
        private bool aDejaRebondi;

        // ─── Délai de grâce après spawn ───
        private float tempsAvantDegats = 0.1f;
        private float tempsApresLancement = 0f;

        // ─── Mode Feu ───
        private bool estEnFlammes = false;
        private float feuDPS;
        private float feuDuree;
        private GameObject feuVisuelInstance;

        // ─── Mode Glace ───
        private bool estGele = false;
        private float glaceDuree;
        private GameObject glaceVisuelInstance;

        // ─── Mode Explosif ───
        private bool estExplosif = false;
        private float explosifRayon;
        private float explosifDegats;
        private GameObject explosifPrefab;

        // ─── Mode Chaotique ───
        private bool estChaotique = false;
        private float timerChaos = 0f;
        private float intervalChaos = 0.5f;

        // ─── Mode Multi ───
        private bool estMulti = false;
        private int multiNombre = 3;
        private float multiAngle = 20f;
        private GameObject multiPrefab;
        private bool aDejaDivise = false;

        // ─── Mode Secondaire (Multi) ───
        private bool estSecondaire = false;

        // ─── Prefabs des patches au sol ───
        private GameObject prefabPatchFeu;
        private GameObject prefabPatchGlace;

        // ─── Timing du spawn des patches ───
        private float timerPatch = 0f;
        private float intervalPatch = 0.15f;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.emitting = false;


        }

        public void Lancer(Transform lanceur, Vector3 position, Vector3 direction,
                           float multiplicateurForce = 1f, Action callbackRecuperation = null)
        {
            proprietaire = lanceur;
            transform.position = position;
            positionLancement = position;
            directionVol = direction.normalized;
            onRecuperation = callbackRecuperation;
            phase = Phase.Aller;
            aDejaRebondi = false;

            vitesse *= multiplicateurForce;
            distanceMax *= multiplicateurForce;

            IgnorerCollisionsAvec(lanceur);
            tempsApresLancement = 0f;

            // Active le trail
            if (trail != null) trail.emitting = true;

            // Change la couleur du trail selon les modes actifs
            AppliquerCouleurTrail();
        }

        // ─────────────────────────────────────────────────────────
        //  MODES (appelés par BoomerangLauncher AVANT Lancer)
        // ─────────────────────────────────────────────────────────

        public void ActiverModeFeu(float dps, float duree, GameObject prefab)
        {
            estEnFlammes = true;
            feuDPS = dps;
            feuDuree = duree;

            // Le "prefab" passé est le prefab des PATCHES de feu
            prefabPatchFeu = prefab;

            // Spawn aussi les flammes sur le boomerang lui-même (visuel)
            if (prefab != null)
            {
                // On utilise le prefab Flammes attaché si présent
                // Sinon juste le visuel du patch suffit pour identifier
            }
        }

        public void ActiverModeGlace(float duree, GameObject prefab)
        {
            estGele = true;
            glaceDuree = duree;
            prefabPatchGlace = prefab;
        }

        public void ActiverModeExplosif(float rayon, float degats, GameObject prefab)
        {
            estExplosif = true;
            explosifRayon = rayon;
            explosifDegats = degats;
            explosifPrefab = prefab;
        }

        public void ActiverChaotique()
        {
            estChaotique = true;
        }

        public void ActiverModeMulti(int nombre, float angle, GameObject prefab)
        {
            estMulti = true;
            multiNombre = nombre;
            multiAngle = angle;
            multiPrefab = prefab;
        }

        public void BasculerEnRetourPublic() => BasculerEnRetour();

        // ─────────────────────────────────────────────────────────
        //  UPDATE
        // ─────────────────────────────────────────────────────────

        private void FixedUpdate()
        {
            tempsApresLancement += Time.fixedDeltaTime;

            if (phase == Phase.Aller) MajPhaseAller();
            else if (phase == Phase.Retour) MajPhaseRetour();

            if (phase != Phase.Repos) AppliquerRotationVisuelle();
        }

        private void AppliquerRotationVisuelle()
        {
            Quaternion rotationDelta = Quaternion.AngleAxis(vitesseRotation * Time.fixedDeltaTime, Vector3.up);
            rb.MoveRotation(rotationDelta * rb.rotation);
        }

        private void MajPhaseAller()
        {
            // 🆕 Spawn des patches au sol pendant le vol
            timerPatch += Time.fixedDeltaTime;
            if (timerPatch >= intervalPatch)
            {
                timerPatch = 0f;
                SpawnerPatch();
            }

            // Chaotique : change de direction
            if (estChaotique)
            {
                timerChaos += Time.fixedDeltaTime;
                if (timerChaos >= intervalChaos)
                {
                    timerChaos = 0f;
                    directionVol = Quaternion.AngleAxis(
                        UnityEngine.Random.Range(-45f, 45f), Vector3.up
                    ) * directionVol;
                }
            }

            if (Vector3.Distance(positionLancement, transform.position) >= distanceMax)
            {
                if (estMulti && !aDejaDivise)
                    SeDiviser();
                else if (estSecondaire)
                    Destroy(gameObject);
                else
                    BasculerEnRetour();
                return;
            }

            rb.MovePosition(rb.position + directionVol * vitesse * Time.fixedDeltaTime);
        }

        private void MajPhaseRetour()
        {
            // 🆕 Spawn aussi pendant le retour
            timerPatch += Time.fixedDeltaTime;
            if (timerPatch >= intervalPatch)
            {
                timerPatch = 0f;
                SpawnerPatch();
            }

            if (proprietaire == null) { Destroy(gameObject); return; }

            Vector3 versJoueur = (proprietaire.position - transform.position).normalized;
            directionVol = versJoueur;

            rb.MovePosition(rb.position + directionVol * vitesse * multiplicateurVitesseRetour * Time.fixedDeltaTime);

            if (Vector3.Distance(transform.position, proprietaire.position) <= distanceRecuperation)
                EtreRecupere();
        }

        /// <summary>
        /// Spawn un patch au sol sous le boomerang.
        /// Utilise un Raycast vers le bas pour trouver le sol.
        /// </summary>
        private void SpawnerPatch()
        {
            GameObject prefab = null;
            if (estEnFlammes && prefabPatchFeu != null) prefab = prefabPatchFeu;
            else if (estGele && prefabPatchGlace != null) prefab = prefabPatchGlace;

            if (prefab == null) return;

            // Trouve le sol par raycast vers le bas
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 50f))
            {
                Vector3 positionSol = hit.point + Vector3.up * 0.05f;
                GameObject patch = Instantiate(prefab, positionSol, Quaternion.identity);

                // Initialise le patch
                PatchSol patchScript = patch.GetComponent<PatchSol>();
                if (patchScript != null && proprietaire != null)
                {
                    PatchSol.TypePatch type = estEnFlammes
                        ? PatchSol.TypePatch.Feu
                        : PatchSol.TypePatch.Glace;
                    patchScript.Initialiser(type, proprietaire.gameObject);
                }
            }
        }

        // ─────────────────────────────────────────────────────────
        //  COLLISIONS
        // ─────────────────────────────────────────────────────────

        private void OnCollisionEnter(Collision collision)
        {
            // Phase de grâce : ignore les collisions juste après le spawn
            if (tempsApresLancement < tempsAvantDegats) return;

            // ─── EXPLOSION ───
            if (estExplosif)
            {
                Exploser(collision.contacts[0].point);
                estExplosif = false;
            }

            // ─── DÉGÂTS ───
            IDamageable cible = collision.gameObject.GetComponent<IDamageable>();
            if (cible != null && cible.EstEnVie
                && collision.gameObject != proprietaire?.gameObject
                && collision.gameObject.transform != proprietaire)
            {
                cible.RecevoirDegats(degatsBase, proprietaire?.gameObject);

                // ─── BRÛLURE ───
                if (estEnFlammes)
                {
                    MonoBehaviour mb = collision.gameObject.GetComponent<MonoBehaviour>();
                    if (mb != null)
                        mb.StartCoroutine(AppliquerBrulure(cible, mb.gameObject));
                }

                // ─── GEL ───
                if (estGele)
                {
                    GelerCible(collision.gameObject);
                }
            }

            // ─── REBOND ───
            if (phase == Phase.Aller)
            {
                Vector3 normale = collision.contacts[0].normal;

                if (prefabEffetRebond != null)
                    Instantiate(prefabEffetRebond, collision.contacts[0].point, Quaternion.LookRotation(normale));

                if (estSecondaire)
                {
                    Destroy(gameObject);
                    return;
                }

                if (!aDejaRebondi)
                {
                    directionVol = Vector3.Reflect(directionVol, normale).normalized;
                    aDejaRebondi = true;
                    BasculerEnRetour();
                }
            }
        }

        // ─────────────────────────────────────────────────────────
        //  EFFETS DES SPELLS
        // ─────────────────────────────────────────────────────────

        private void Exploser(Vector3 centre)
        {
            if (explosifPrefab != null)
                Instantiate(explosifPrefab, centre, Quaternion.identity);

            Collider[] touches = Physics.OverlapSphere(centre, explosifRayon);
            foreach (Collider c in touches)
            {
                IDamageable d = c.GetComponent<IDamageable>();
                if (d != null && d.EstEnVie
                    && c.gameObject != proprietaire?.gameObject
                    && c.transform != proprietaire)
                {
                    float distance = Vector3.Distance(centre, c.transform.position);
                    float ratio = 1f - Mathf.Clamp01(distance / explosifRayon);
                    d.RecevoirDegats(explosifDegats * ratio, proprietaire?.gameObject);
                }
            }

            Debug.Log($"💥 Explosion ! Rayon {explosifRayon}");
        }

        private IEnumerator AppliquerBrulure(IDamageable cible, GameObject target)
        {
            float t = 0f;
            while (t < feuDuree && cible != null && cible.EstEnVie)
            {
                cible.RecevoirDegats(feuDPS * Time.deltaTime, proprietaire?.gameObject);
                t += Time.deltaTime;
                yield return null;
            }
        }

        private void GelerCible(GameObject cible)
        {
            // Désactive le mouvement de l'ennemi temporairement
            UnityEngine.AI.NavMeshAgent agent = cible.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null)
            {
                StartCoroutine(GelTemporaire(agent));
            }
        }

        private IEnumerator GelTemporaire(UnityEngine.AI.NavMeshAgent agent)
        {
            agent.isStopped = true;
            yield return new WaitForSeconds(glaceDuree);
            if (agent != null) agent.isStopped = false;
        }

        // ─────────────────────────────────────────────────────────
        //  TRAIL COULEUR
        // ─────────────────────────────────────────────────────────

        private void AppliquerCouleurTrail()
        {
            if (trail == null) return;

            Gradient g = new Gradient();
            Color couleur = Color.white;

            if (estEnFlammes) couleur = new Color(1f, 0.4f, 0f);     // orange
            else if (estGele) couleur = new Color(0.4f, 0.8f, 1f);    // bleu glace
            else if (estChaotique) couleur = new Color(1f, 0f, 1f);   // magenta

            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(couleur, 0f), new GradientColorKey(couleur, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            trail.colorGradient = g;
        }

        // ─────────────────────────────────────────────────────────
        //  UTILITAIRES
        // ─────────────────────────────────────────────────────────

        public void BasculerEnRetour()
        {
            if (phase == Phase.Aller) phase = Phase.Retour;
        }

        /// <summary>
        /// Le boomerang principal se divise en plusieurs boomerangs en éventail.
        /// Chaque enfant revient indépendamment vers le joueur.
        /// </summary>
        private void SeDiviser()
        {
            aDejaDivise = true;
            Debug.Log($"💥 Multi : se divise en {multiNombre} boomerangs !");

            float angleEntreBoomerangs = 45f;
            float angleDepart = -(angleEntreBoomerangs * (multiNombre - 1) / 2f);

            for (int i = 0; i < multiNombre; i++)
            {
                float angle = angleDepart + angleEntreBoomerangs * i;
                Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3 dir = rotation * directionVol;

                GameObject go = Instantiate(multiPrefab, transform.position, Quaternion.LookRotation(dir));
                BoomerangProjectile proj = go.GetComponent<BoomerangProjectile>();

                if (proj != null)
                {
                    proj.ConfigurerCommeSecondaire();
                    proj.LancerCommeSecondaire(proprietaire, transform.position, dir);
                }
            }

            // Le boomerang principal disparaît
            if (trail != null) trail.emitting = false;
            onRecuperation?.Invoke();
            Destroy(gameObject);
        }

        /// <summary>
        /// Configure ce boomerang comme un boomerang secondaire du Multi.
        /// Il ne reviendra PAS — il continue vers l'avant et disparaît à la fin.
        /// </summary>
        public void ConfigurerCommeSecondaire()
        {
            estSecondaire = true;
        }

        /// <summary>
        /// Lance ce boomerang en phase Aller, sans retour automatique.
        /// Utilisé pour les boomerangs secondaires du Multi.
        /// </summary>
        public void LancerCommeSecondaire(Transform lanceur, Vector3 position, Vector3 direction)
        {
            proprietaire = lanceur;
            transform.position = position;
            positionLancement = position;
            directionVol = direction.normalized;
            phase = Phase.Aller;
            aDejaRebondi = true; // évite qu'il rebondisse et revienne
            estSecondaire = true;

            // Portée réduite (80%)
            distanceMax *= 0.8f;

            IgnorerCollisionsAvec(lanceur);
            tempsApresLancement = 0f;

            if (trail != null) trail.emitting = true;
            AppliquerCouleurTrail();
        }

        /// <summary>
        /// Lance un boomerang enfant (issu de la division) en phase ALLER dans une direction donnée,
        /// sur une courte distance, puis il reviendra vers le joueur.
        /// </summary>
        public void LancerCommeEnfant(Transform lanceur, Vector3 position, Vector3 direction)
        {
            proprietaire = lanceur;
            transform.position = position;
            positionLancement = position;
            directionVol = direction.normalized;
            onRecuperation = null; // les enfants ne notifient pas le launcher
            phase = Phase.Aller;
            aDejaRebondi = false;

            // Petite distance d'éloignement avant de revenir
            distanceMax = 5f;

            IgnorerCollisionsAvec(lanceur);
            tempsApresLancement = 0f;
        }

        public void ResetTimerGrace()
        {
            tempsApresLancement = 0f;
        }

        private void EtreRecupere()
        {
            if (trail != null) trail.emitting = false;
            onRecuperation?.Invoke();
            Destroy(gameObject);
        }

        private void IgnorerCollisionsAvec(Transform cible)
        {
            if (cible == null) return;
            Collider monCollider = GetComponent<Collider>();
            foreach (Collider c in cible.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(monCollider, c, true);
        }
    }
}