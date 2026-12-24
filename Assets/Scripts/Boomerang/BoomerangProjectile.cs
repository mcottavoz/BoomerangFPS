using System;
using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.Spells;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Boomerang en vol.
    ///
    /// Réseau : toute la logique (trajectoire, rebonds, dégâts, spells) tourne sur le SERVEUR.
    /// Les clients reçoivent la position par le NetworkTransform du prefab, et les "modes
    /// visuels" (feu, glace, chaos) par une SyncVar pour colorer la traînée.
    /// Sur un client, le boomerang n'est qu'une image : pas de physique, pas de collider.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class BoomerangProjectile : NetworkBehaviour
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

        [Header("=== Réglages fins ===")]
        [Tooltip("Délai après le lancer pendant lequel le boomerang ne touche rien")]
        [SerializeField] private float tempsAvantDegats = 0.1f;
        [Tooltip("Intervalle de changement de direction en mode chaotique")]
        [SerializeField] private float intervalChaos = 0.5f;
        [Tooltip("Intervalle entre deux patches au sol (feu/glace)")]
        [SerializeField] private float intervalPatch = 0.15f;
        [Tooltip("Portée des boomerangs secondaires du Multi (fraction de la portée)")]
        [SerializeField] private float porteeSecondaire = 0.8f;

        // ─── Modes visuels, synchronisés pour colorer la traînée chez les clients ───
        [SyncVar(hook = nameof(OnModesChange))] private byte modesVisuels;
        [SyncVar] private int indexVisuelFeu = -1;   // index dans le catalogue d'effets (flammes attachées)
        [SyncVar] private bool enVol;

        // Qui a lancé ce boomerang (netId du joueur) : le HUD de son propriétaire peut le pointer
        [SyncVar] private uint netIdLanceur;
        public uint NetIdLanceur => netIdLanceur;
        public bool EnVol => enVol;

        /// <summary>Boomerangs présents (sur chaque PC).</summary>
        public static readonly List<BoomerangProjectile> Actifs = new List<BoomerangProjectile>();
        private void OnEnable() => Actifs.Add(this);
        private void OnDisable() => Actifs.Remove(this);

        // ─── État (serveur) ───
        private Rigidbody rb;
        private TrailRenderer trail;
        private AudioSource sonVol;
        private Transform proprietaire;
        private Vector3 directionVol;
        private Vector3 positionLancement;
        private Action onRecuperation;
        private bool aDejaRebondi;
        private float tempsApresLancement = 0f;

        // ─── Mode Feu ───
        private bool estEnFlammes = false;
        private float feuDPS;
        private float feuDuree;
        private GameObject feuVisuelInstance;

        // ─── Mode Glace ───
        private bool estGele = false;
        private float glaceDuree;

        // ─── Mode Explosif ───
        private bool estExplosif = false;
        private float explosifRayon;
        private float explosifDegats;
        private GameObject explosifPrefab;

        // ─── Mode Chaotique ───
        private bool estChaotique = false;
        private float timerChaos = 0f;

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
        private float timerPatch = 0f;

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

        // Concept Mirror : appelé sur chaque client quand l'objet apparaît chez lui.
        public override void OnStartClient()
        {
            if (!isServer)
            {
                // Simple image : la position vient du serveur (NetworkTransform)
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
                foreach (Collider c in GetComponentsInChildren<Collider>())
                    c.enabled = false;
            }

            AppliquerVisuels();
            ApparenceBoomerang.AppliquerPourLanceur(gameObject, netIdLanceur);
        }

        public void Lancer(Transform lanceur, Vector3 position, Vector3 direction,
                           float multiplicateurForce = 1f, Action callbackRecuperation = null)
        {
            proprietaire = lanceur;
            transform.position = position;
            netIdLanceur = lanceur != null && lanceur.TryGetComponent(out NetworkIdentity id) ? id.netId : 0;
            positionLancement = position;
            directionVol = direction.normalized;
            onRecuperation = callbackRecuperation;
            phase = Phase.Aller;
            aDejaRebondi = false;

            vitesse *= multiplicateurForce;
            distanceMax *= multiplicateurForce;

            IgnorerCollisionsAvec(lanceur);
            tempsApresLancement = 0f;

            enVol = true;
            MajModesVisuels();
        }

        // ─────────────────────────────────────────────────────────
        //  MODES (appelés par BoomerangLauncher AVANT Lancer, sur le serveur)
        // ─────────────────────────────────────────────────────────

        public void ActiverModeFeu(float dps, float duree, GameObject prefabPatch, GameObject prefabFlammes = null)
        {
            estEnFlammes = true;
            feuDPS = dps;
            feuDuree = duree;
            prefabPatchFeu = prefabPatch;

            // Flammes attachées au boomerang : visibles par tous si le prefab est dans le catalogue d'effets
            if (prefabFlammes != null)
            {
                indexVisuelFeu = EffetsReseau.Index(prefabFlammes);
                if (indexVisuelFeu < 0 && feuVisuelInstance == null)
                    feuVisuelInstance = Instantiate(prefabFlammes, transform); // hors catalogue : visible ici seulement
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
        //  UPDATE (serveur)
        // ─────────────────────────────────────────────────────────

        private void FixedUpdate()
        {
            if (!Reseau.AAutorite(this)) return;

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
            // Spawn des patches au sol pendant le vol
            timerPatch += Time.fixedDeltaTime;
            if (timerPatch >= intervalPatch)
            {
                timerPatch = 0f;
                SpawnerPatchs();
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
                    Reseau.Detruire(gameObject);
                else
                    BasculerEnRetour();
                return;
            }

            rb.MovePosition(rb.position + directionVol * vitesse * Time.fixedDeltaTime);
        }

        private void MajPhaseRetour()
        {
            // Spawn aussi pendant le retour
            timerPatch += Time.fixedDeltaTime;
            if (timerPatch >= intervalPatch)
            {
                timerPatch = 0f;
                SpawnerPatchs();
            }

            if (proprietaire == null) { Reseau.Detruire(gameObject); return; }

            Vector3 versJoueur = (proprietaire.position - transform.position).normalized;
            directionVol = versJoueur;

            rb.MovePosition(rb.position + directionVol * vitesse * multiplicateurVitesseRetour * Time.fixedDeltaTime);

            if (Vector3.Distance(transform.position, proprietaire.position) <= distanceRecuperation)
                EtreRecupere();
        }

        /// <summary>
        /// Laisse les patches au sol sous le boomerang : feu ET glace si les deux sont actifs
        /// (avant, un "else if" faisait que feu + glace ne laissait que du feu).
        /// </summary>
        private void SpawnerPatchs()
        {
            if (estEnFlammes && prefabPatchFeu != null)
                SpawnerPatch(prefabPatchFeu, PatchSol.TypePatch.Feu);

            if (estGele && prefabPatchGlace != null)
                SpawnerPatch(prefabPatchGlace, PatchSol.TypePatch.Glace);
        }

        private void SpawnerPatch(GameObject prefab, PatchSol.TypePatch type)
        {
            // Trouve le sol par raycast vers le bas
            if (!Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 50f)) return;

            Vector3 positionSol = hit.point + Vector3.up * 0.05f;
            GameObject patch = Instantiate(prefab, positionSol, Quaternion.identity);

            PatchSol patchScript = patch.GetComponent<PatchSol>();
            if (patchScript != null && proprietaire != null)
                patchScript.Initialiser(type, proprietaire.gameObject);

            Reseau.Publier(patch); // visible chez tous les clients
        }

        // ─────────────────────────────────────────────────────────
        //  COLLISIONS (serveur)
        // ─────────────────────────────────────────────────────────

        private void OnCollisionEnter(Collision collision)
        {
            if (!Reseau.AAutorite(this)) return;

            // Phase de grâce : ignore les collisions juste après le spawn
            if (tempsApresLancement < tempsAvantDegats) return;

            // ─── EXPLOSION ───
            if (estExplosif)
            {
                Exploser(collision.contacts[0].point);
                estExplosif = false;
                MajModesVisuels(); // la mèche a brûlé : on la retire du modèle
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
                        mb.StartCoroutine(AppliquerBrulure(cible, feuDPS, feuDuree, proprietaire != null ? proprietaire.gameObject : null));
                }

                // ─── GEL ───
                if (estGele)
                {
                    GelerCible(collision.gameObject, glaceDuree);
                }
            }

            // ─── REBOND ───
            if (phase == Phase.Aller)
            {
                Vector3 normale = collision.contacts[0].normal;

                EffetsReseau.Jouer(prefabEffetRebond, collision.contacts[0].point, Quaternion.LookRotation(normale));

                if (estSecondaire)
                {
                    Reseau.Detruire(gameObject);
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
        //  EFFETS DES SPELLS (serveur)
        // ─────────────────────────────────────────────────────────

        private void Exploser(Vector3 centre)
        {
            EffetsReseau.Jouer(explosifPrefab, centre, Quaternion.identity); // le bruit suit l'effet (EffetsReseau)

            // Une cible a souvent plusieurs colliders (corps, tête...) : on ne la touche qu'une fois.
            var dejaTouchees = new HashSet<IDamageable>();

            Collider[] touches = Physics.OverlapSphere(centre, explosifRayon);
            foreach (Collider c in touches)
            {
                IDamageable d = c.GetComponentInParent<IDamageable>();
                if (d == null || !d.EstEnVie || !dejaTouchees.Add(d)) continue;

                Component cible = d as Component;
                if (cible != null && proprietaire != null && cible.transform.IsChildOf(proprietaire)) continue;

                Vector3 positionCible = cible != null ? cible.transform.position : c.transform.position;
                float distance = Vector3.Distance(centre, positionCible);
                float ratio = 1f - Mathf.Clamp01(distance / explosifRayon);
                d.RecevoirDegats(explosifDegats * ratio, proprietaire?.gameObject);
            }

            Debug.Log($"💥 Explosion ! Rayon {explosifRayon}");
        }

        // Statique : la brûlure continue même si le boomerang est détruit entre-temps
        private static IEnumerator AppliquerBrulure(IDamageable cible, float dps, float duree, GameObject source)
        {
            float t = 0f;
            while (t < duree && cible != null && cible.EstEnVie)
            {
                cible.RecevoirDegats(dps * Time.deltaTime, source);
                t += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>
        /// Gèle une cible : un ennemi s'arrête, un joueur est figé sur place.
        /// (Avant, seuls les ennemis — NavMeshAgent — étaient affectés.)
        /// </summary>
        public static void GelerCible(GameObject cible, float duree)
        {
            JoueurReseau joueur = cible.GetComponentInParent<JoueurReseau>();
            if (joueur != null)
            {
                joueur.Ralentir(0f, duree);
                return;
            }

            UnityEngine.AI.NavMeshAgent agent = cible.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.isActiveAndEnabled)
            {
                MonoBehaviour hote = cible.GetComponent<MonoBehaviour>();
                if (hote != null) hote.StartCoroutine(GelTemporaire(agent, duree));
            }
        }

        private static IEnumerator GelTemporaire(UnityEngine.AI.NavMeshAgent agent, float duree)
        {
            agent.isStopped = true;
            yield return new WaitForSeconds(duree);
            if (agent != null && agent.isActiveAndEnabled) agent.isStopped = false;
        }

        // ─────────────────────────────────────────────────────────
        //  VISUELS (serveur et clients)
        // ─────────────────────────────────────────────────────────

        private void MajModesVisuels()
        {
            SortsVisuels m = SortsVisuels.Aucun;
            if (estEnFlammes) m |= SortsVisuels.Feu;
            if (estGele) m |= SortsVisuels.Glace;
            if (estChaotique) m |= SortsVisuels.Chaos;
            if (estExplosif) m |= SortsVisuels.Explosif;
            if (estMulti) m |= SortsVisuels.Multi;
            if (estSecondaire) m |= SortsVisuels.Secondaire;
            modesVisuels = (byte)m;
            AppliquerVisuels();
        }

        private void OnModesChange(byte ancien, byte nouveau) => AppliquerVisuels();

        private void AppliquerVisuels()
        {
            if (trail != null)
            {
                trail.emitting = enVol;
                AppliquerCouleurTrail((SortsVisuels)modesVisuels);
            }

            var sorts = (SortsVisuels)modesVisuels;
            ApparenceBoomerang.AppliquerSorts(gameObject, sorts);
            if (enVol && sonVol == null)
            {
                sonVol = SonsJeu.Attacher(gameObject, "Vol", 0.5f);
                if ((sorts & SortsVisuels.Feu) != 0) SonsJeu.Attacher(gameObject, "Feu", 0.5f);
                if ((sorts & SortsVisuels.Secondaire) != 0) SonsJeu.Jouer("Division", transform.position);
            }

            // Flammes attachées (catalogue d'effets)
            if (feuVisuelInstance == null && indexVisuelFeu >= 0)
            {
                GameObject prefabFlammes = EffetsReseau.ParIndex(indexVisuelFeu);
                if (prefabFlammes != null)
                    feuVisuelInstance = Instantiate(prefabFlammes, transform);
            }
        }

        private void AppliquerCouleurTrail(SortsVisuels modes)
        {
            Gradient g = new Gradient();
            Color couleur = Color.white;

            if ((modes & SortsVisuels.Feu) != 0) couleur = new Color(1f, 0.4f, 0f);          // orange
            else if ((modes & SortsVisuels.Glace) != 0) couleur = new Color(0.4f, 0.8f, 1f); // bleu glace
            else if ((modes & SortsVisuels.Chaos) != 0) couleur = new Color(1f, 0f, 1f);     // magenta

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
        /// L'écart entre eux vient maintenant du spell (avant : 45° codé en dur).
        /// </summary>
        private void SeDiviser()
        {
            aDejaDivise = true;
            Debug.Log($"💥 Multi : se divise en {multiNombre} boomerangs !");

            if (multiPrefab != null)
            {
                float angleDepart = -(multiAngle * (multiNombre - 1) / 2f);

                for (int i = 0; i < multiNombre; i++)
                {
                    float angle = angleDepart + multiAngle * i;
                    Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * directionVol;

                    GameObject go = Instantiate(multiPrefab, transform.position, Quaternion.LookRotation(dir));
                    BoomerangProjectile proj = go.GetComponent<BoomerangProjectile>();

                    if (proj != null)
                    {
                        proj.ConfigurerCommeSecondaire();
                        proj.LancerCommeSecondaire(proprietaire, transform.position, dir);
                        Reseau.Publier(go);
                    }
                    else
                    {
                        Destroy(go);
                    }
                }
            }

            // Le boomerang principal disparaît
            enVol = false;
            if (trail != null) trail.emitting = false;
            onRecuperation?.Invoke();
            Reseau.Detruire(gameObject);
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
            netIdLanceur = lanceur != null && lanceur.TryGetComponent(out NetworkIdentity id) ? id.netId : 0;
            positionLancement = position;
            directionVol = direction.normalized;
            phase = Phase.Aller;
            aDejaRebondi = true; // évite qu'il rebondisse et revienne
            estSecondaire = true;

            distanceMax *= porteeSecondaire;

            IgnorerCollisionsAvec(lanceur);
            tempsApresLancement = 0f;

            enVol = true;
            MajModesVisuels();
        }

        public void ResetTimerGrace()
        {
            tempsApresLancement = 0f;
        }

        private void EtreRecupere()
        {
            enVol = false;
            if (trail != null) trail.emitting = false;
            onRecuperation?.Invoke();
            Reseau.Detruire(gameObject);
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
