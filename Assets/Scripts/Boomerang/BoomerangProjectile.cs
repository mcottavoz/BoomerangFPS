using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using BoomerangFPS.Combat;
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
        [Tooltip("Distance (mètres) entre deux flaques au sol (feu/glace)")]
        [SerializeField] private float espacementFlaques = 2.5f;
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
        public SortsVisuels Sorts => (SortsVisuels)modesVisuels;
        public float Vitesse => vitesse;
        public float DistanceMax => distanceMax;

        /// <summary>Boomerangs présents (sur chaque PC).</summary>
        public static readonly List<BoomerangProjectile> Actifs = new List<BoomerangProjectile>();
        private void OnEnable() => Actifs.Add(this);
        private void OnDisable() => Actifs.Remove(this);

        // ─── État (serveur) ───
        private Rigidbody rb;
        private TrailRenderer trail;
        private AudioSource sonVol;
        private Color couleurTrail = Color.clear;
        private Transform proprietaire;   // celui à qui le boomerang revient
        private Transform attaquant;      // celui pour qui il frappe : change quand il est renvoyé par une parade
        private float facteurRetour = 1f;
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
        private Vector3 derniereFlaque;
        private int numeroCoup; // change à chaque renvoi : un coup en attente ne compte que pour SON passage

        /// <summary>Dégâts selon la charge du lancer (réglé par le lanceur).</summary>
        public float MultiplicateurDegats { get; set; } = 1f;
        private GameObject Attaquant => attaquant != null ? attaquant.gameObject : null;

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

            // Mon propre lancer, sur un client : une image est déjà partie de ma main, elle représente ce boomerang
            if (!isServer && JoueurReseau.Local != null && netIdLanceur == JoueurReseau.Local.netId && (Sorts & SortsVisuels.Secondaire) == 0
                && JoueurReseau.Local.TryGetComponent(out BoomerangPredit predit) && predit.Raccorder(this))
            {
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                    if (!(r is ParticleSystemRenderer)) r.enabled = false;
                return;
            }
            ApparenceBoomerang.AppliquerPourLanceur(gameObject, netIdLanceur);
        }

        // Appelé juste avant la destruction, chez chaque client (et chez l'hôte)
        public override void OnStopClient() => ApparenceBoomerang.Liberer(gameObject);

        public void Lancer(Transform lanceur, Vector3 position, Vector3 direction,
                           float multiplicateurForce = 1f, Action callbackRecuperation = null)
        {
            proprietaire = attaquant = lanceur;
            transform.position = derniereFlaque = position;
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

        /// <summary>Télékinésie : revient tout de suite, et plus vite.</summary>
        public void Rappeler()
        {
            facteurRetour = ReglesCombat.VitesseRappel;
            BasculerEnRetour();
        }

        /// <summary>
        /// Serveur : une parade renvoie le boomerang. Il repart plus vite, frappe pour le pareur (et peut toucher
        /// son propre lanceur), puis revient quand même à son propriétaire.
        /// </summary>
        public void Renvoyer(Transform pareur, Vector3 direction)
        {
            if (!Reseau.AAutorite(this) || phase == Phase.Repos) return;
            IgnorerCollisionsAvec(attaquant, false);
            attaquant = pareur;
            IgnorerCollisionsAvec(pareur);
            numeroCoup++;

            phase = Phase.Aller;
            directionVol = direction.normalized;
            positionLancement = rb.position;
            distanceMax = Mathf.Max(distanceMax, 12f);
            vitesse = Mathf.Min(vitesse * ReglesCombat.VitesseRenvoi, ReglesCombat.VitesseMax);
            aDejaRebondi = estSecondaire;
            tempsApresLancement = 0f;
            if (traverse)
            {
                traverse = false;
                foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = false;
            }
        }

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

        private const float DureeAllerMax = 3f;

        private void MajPhaseAller()
        {
            PoserFlaques();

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

            // DureeAllerMax : un aller qui n'avance plus (coincé entre deux caisses, chaos en rond) finit quand même
            if (Vector3.Distance(positionLancement, transform.position) >= distanceMax || tempsApresLancement > DureeAllerMax)
            {
                // Renvoyé par une parade, il ne se divise pas : les morceaux frapperaient pour le lanceur, pas pour le pareur
                if (estMulti && !aDejaDivise && attaquant == proprietaire)
                    SeDiviser();
                else if (estSecondaire)
                    Reseau.Detruire(gameObject);
                else
                    BasculerEnRetour();
                return;
            }

            Avancer(vitesse);
        }

        private void MajPhaseRetour()
        {
            PoserFlaques();

            if (proprietaire == null) { Reseau.Detruire(gameObject); return; }

            // Vers la poitrine : la position d'un joueur est à ses pieds, le boomerang raclait le sol en arrivant
            Vector3 main = proprietaire.position + Vector3.up * 0.9f;
            directionVol = (main - transform.position).normalized;

            Avancer(vitesse * multiplicateurVitesseRetour * facteurRetour);

            float distance = Vector3.Distance(transform.position, main);
            if (distance <= distanceRecuperation) EtreRecupere();
            else SurveillerBlocage(distance);
        }

        /// <summary>
        /// Un pas de vol. MovePosition déplace d'un coup (jusqu'à 1 m par pas pour un boomerang renvoyé) :
        /// un mur fin pouvait être sauté. On s'arrête donc juste devant l'obstacle, et la collision a bien lieu.
        /// </summary>
        private void Avancer(float allure)
        {
            // Les chocs lui donnent une vitesse propre, que rien ne freine : elle s'ajouterait à la trajectoire jusqu'au bout
            rb.linearVelocity = rb.angularVelocity = Vector3.zero;

            float pas = allure * Time.fixedDeltaTime;
            if (!traverse && Physics.Raycast(rb.position, directionVol, out RaycastHit mur, pas, Obstacles, QueryTriggerInteraction.Ignore)
                && mur.collider.attachedRigidbody != rb && mur.collider.GetComponentInParent<Health>() == null)
                pas = Mathf.Max(0f, mur.distance - 0.05f);
            rb.MovePosition(rb.position + directionVol * pas);
        }

        /// <summary>Calques que le boomerang heurte vraiment (Project Settings > Physics). S'arrêter devant un autre le figerait.</summary>
        private int Obstacles
        {
            get
            {
                if (obstacles != 0) return obstacles;
                for (int i = 0; i < 32; i++)
                    if (!Physics.GetIgnoreLayerCollision(gameObject.layer, i)) obstacles |= 1 << i;
                return obstacles;
            }
        }
        private int obstacles;

        // ─── Retour bloqué par le décor ───
        private const float PatienceBlocage = 0.35f;
        private float meilleureDistance = float.MaxValue, dernierProgres;
        private bool traverse;

        /// <summary>
        /// Le retour va tout droit vers son joueur. Si un mur l'en empêche, le boomerang finirait coincé et le joueur
        /// n'aurait plus d'arme : après un court instant sans se rapprocher, il traverse le décor jusqu'à la main.
        /// </summary>
        private void SurveillerBlocage(float distance)
        {
            if (distance < meilleureDistance - 0.3f)
            {
                meilleureDistance = distance;
                dernierProgres = Time.time;
            }
            else if (!traverse && Time.time - dernierProgres > PatienceBlocage)
            {
                traverse = true;
                foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = true;
            }
        }

        /// <summary>
        /// Laisse des flaques au sol sous le boomerang : feu ET glace si les deux sont actifs.
        /// Espacées en mètres et non en secondes : un boomerang lent n'en empile plus au même endroit.
        /// </summary>
        private void PoserFlaques()
        {
            if (!estEnFlammes && !estGele) return;
            if ((rb.position - derniereFlaque).sqrMagnitude < espacementFlaques * espacementFlaques) return;
            derniereFlaque = rb.position;

            // Seulement le calque du sol : avant, le rayon pouvait s'arrêter sur un joueur ou un livre
            if (!Physics.Raycast(rb.position, Vector3.down, out RaycastHit hit, 50f, CalqueSol, QueryTriggerInteraction.Ignore)) return;
            Vector3 sol = hit.point + Vector3.up * 0.05f;
            if (estEnFlammes && prefabPatchFeu != null) ZonesAuSol.Poser(prefabPatchFeu.GetComponent<PatchSol>(), sol, Attaquant);
            if (estGele && prefabPatchGlace != null) ZonesAuSol.Poser(prefabPatchGlace.GetComponent<PatchSol>(), sol, Attaquant);
        }

        private const int CalqueSol = 1 << 6; // "Ground", le même que PlayerMovement

        // ─────────────────────────────────────────────────────────
        //  COLLISIONS (serveur)
        // ─────────────────────────────────────────────────────────

        private void OnCollisionEnter(Collision collision)
        {
            if (!Reseau.AAutorite(this)) return;

            // Phase de grâce : ignore les collisions juste après le spawn
            if (tempsApresLancement < tempsAvantDegats) return;

            Health cible = collision.gameObject.GetComponentInParent<Health>();
            bool toucheCible = cible != null && cible.EstEnVie && cible.gameObject != Attaquant;

            // Une cible distante reçoit le coup après un court délai (voir JoueurReseau.Encaisser) :
            // sa parade, faite à temps sur son écran, est peut-être encore en route
            if (toucheCible)
            {
                JoueurReseau joueur = cible.GetComponent<JoueurReseau>();
                int coup = numeroCoup;
                GameObject source = Attaquant;
                // D'où vient le coup, noté MAINTENANT : après le délai, le boomerang aura rebondi et volera dans l'autre sens
                Vector3 provenance = rb.position - directionVol;
                if (joueur != null) joueur.Encaisser(() => Toucher(cible, joueur, source, coup, provenance));
                else Toucher(cible, null, source, coup, provenance);
                if (this == null || numeroCoup != coup) return; // paré : déjà reparti dans l'autre sens
            }

            if (estExplosif)
            {
                Exploser(collision.GetContact(0).point);
                estExplosif = false;
                MajModesVisuels(); // la mèche a brûlé : on la retire du modèle
            }

            // ─── REBOND ───
            if (phase == Phase.Aller)
            {
                Vector3 normale = collision.GetContact(0).normal;

                EffetsReseau.Jouer(prefabEffetRebond, collision.GetContact(0).point, Quaternion.LookRotation(normale));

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

            // La liste des personnages suffit : pas besoin de chercher tous les colliders autour
            for (int i = Health.Actifs.Count - 1; i >= 0; i--)
            {
                if (i >= Health.Actifs.Count) continue; // une cible éliminée quitte la liste pendant la boucle
                Health cible = Health.Actifs[i];
                if (!cible.EstEnVie) continue;

                float distance = Vector3.Distance(centre, cible.transform.position + (cible.EstJoueur ? Vector3.up * 0.9f : Vector3.zero));
                if (distance > explosifRayon) continue;
                float ratio = 1f - distance / explosifRayon;

                // Le souffle pousse aussi celui qui l'a causé, sans le blesser : on peut s'en servir pour sauter
                cible.Repousser(centre, ReglesCombat.ReculExplosion * (0.4f + 0.6f * ratio), ReglesCombat.HauteurExplosion * (0.4f + 0.6f * ratio));
                if (cible.gameObject != Attaquant) cible.RecevoirDegats(explosifDegats * ratio, Attaquant);
            }

            Journal.Log($"💥 Explosion ! Rayon {explosifRayon}");
        }

        /// <summary>
        /// Serveur : applique un coup direct, sauf s'il est paré. Peut être appelé un peu après le contact :
        /// le boomerang a pu être détruit entre-temps (ramassé), le coup compte quand même.
        /// </summary>
        private void Toucher(Health cible, JoueurReseau joueur, GameObject source, int coup, Vector3 provenance)
        {
            if (cible == null || !cible.EstEnVie) return;
            bool existe = this != null;

            Vector3 origine = source != null ? source.transform.position : cible.transform.position;
            if (joueur != null && joueur.TenterParade(provenance))
            {
                // Renvoyé vers celui qui l'a lancé, à hauteur de poitrine
                if (existe && numeroCoup == coup)
                {
                    Vector3 vers = source != null ? origine + Vector3.up * 1.1f - rb.position : joueur.transform.forward;
                    Renvoyer(joueur.transform, vers.sqrMagnitude > 0.1f ? vers : joueur.transform.forward);
                }
                return;
            }

            float avant = cible.PvActuels;
            cible.RecevoirDegats(degatsBase * MultiplicateurDegats, source);
            if (cible.PvActuels >= avant) return; // esquive, bouclier ou protection : aucun effet

            if (estEnFlammes) cible.Bruler(feuDPS, feuDuree, source);
            if (estGele) cible.Ralentir(0f, glaceDuree);
            cible.Repousser(origine, ReglesCombat.ReculBoomerang);
        }

        /// <summary>Gèle une cible, joueur ou ennemi.</summary>
        public static void GelerCible(GameObject cible, float duree)
        {
            Health h = cible.GetComponentInParent<Health>();
            if (h != null) h.Ralentir(0f, duree);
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

        public static Color CouleurTrainee(SortsVisuels modes)
        {
            if ((modes & SortsVisuels.Feu) != 0) return new Color(1f, 0.4f, 0f);          // orange
            if ((modes & SortsVisuels.Glace) != 0) return new Color(0.4f, 0.8f, 1f);      // bleu glace
            if ((modes & SortsVisuels.Chaos) != 0) return new Color(1f, 0f, 1f);          // magenta
            return Color.white;
        }

        private void AppliquerCouleurTrail(SortsVisuels modes)
        {
            Color couleur = CouleurTrainee(modes);

            if (couleur == couleurTrail) return;
            couleurTrail = couleur;
            var g = new Gradient();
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
            if (phase != Phase.Aller) return;
            phase = Phase.Retour;
            meilleureDistance = float.MaxValue;
            dernierProgres = Time.time;

            // Après un renvoi, il revient à son propriétaire sans le blesser
            if (attaquant == proprietaire) return;
            IgnorerCollisionsAvec(attaquant, false);
            attaquant = proprietaire;
            IgnorerCollisionsAvec(proprietaire);
        }

        /// <summary>
        /// Le boomerang principal se divise en plusieurs boomerangs en éventail.
        /// L'écart entre eux vient maintenant du spell (avant : 45° codé en dur).
        /// </summary>
        private void SeDiviser()
        {
            aDejaDivise = true;
            Journal.Log($"💥 Multi : se divise en {multiNombre} boomerangs !");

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
                        proj.MultiplicateurDegats = MultiplicateurDegats;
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
            proprietaire = attaquant = lanceur;
            transform.position = derniereFlaque = position;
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

        private void IgnorerCollisionsAvec(Transform cible, bool ignorer = true)
        {
            if (cible == null) return;
            Collider monCollider = GetComponent<Collider>();
            foreach (Collider c in cible.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(monCollider, c, ignorer);
        }
    }
}
