using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;
using BoomerangFPS.Network;
using BoomerangFPS.Player;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Gère le lancer du boomerang ET les spells actifs.
    /// Tap clic = mêlée. Maintien clic = lancer chargé.
    /// Les spells sont stockés comme des FLAGS qui s'appliquent à chaque nouveau boomerang lancé.
    ///
    /// Réseau, en trois couches :
    ///  1. INPUT (PC du joueur uniquement) : lit la souris et calcule la direction de visée ;
    ///  2. DEMANDE : envoie au serveur une [Command] "je lance / je frappe" ;
    ///  3. LOGIQUE (serveur) : crée le boomerang, applique les spells, inflige les dégâts.
    /// Les flags des spells n'existent que sur le serveur (c'est lui qui les applique).
    /// </summary>
    public class BoomerangLauncher : NetworkBehaviour
    {
        [Header("=== Configuration du lancer ===")]
        [SerializeField] private GameObject prefabBoomerang;
        [SerializeField] private Transform pointDeLancement;
        [SerializeField] private Vector3 offsetLancement = new Vector3(0.3f, -0.2f, 0.5f);

        [Header("=== Visuel ===")]
        [SerializeField] private GameObject boomerangEnMainVisuel;
        [SerializeField] private BoomerangVisualAnimator animateurVisuel;

        [Header("=== Tap vs Charge ===")]
        [SerializeField] private float seuilTapVsCharge = 0.15f;

        [Header("=== Charge ===")]
        [SerializeField] private float dureeChargeMax = 1f;
        [SerializeField] private float forceMin = 0.6f;
        [SerializeField] private float forceMax = 1.8f;

        [Header("=== Mêlée ===")]
        [SerializeField] private float porteeMelee = 2f;
        [SerializeField] private float degatsMelee = 25f;
        [SerializeField] private LayerMask layersMelee = ~0;

        [Header("=== Cooldown ===")]
        [SerializeField] private float delaiEntreActions = 0.3f;

        [Header("=== Anti-triche (serveur) ===")]
        [Tooltip("Distance max acceptée entre le joueur et le point de lancer envoyé par son PC")]
        [SerializeField] private float distanceMaxPointLancer = 3f;

        // ─── Input ───
        private InputAction fireAction;
        private bool abonneInput = false;

        // ─── État local (PC du joueur) ───
        private float derniereAction = -999f;
        private bool appuiEnCours = false;
        private float debutAppui = 0f;

        // ─── État serveur ───
        private BoomerangProjectile boomerangEnVol = null;

        // Nombre de boomerangs en vol, synchronisé : chaque client sait s'il faut afficher
        // le boomerang dans la main de ce joueur.
        [SyncVar(hook = nameof(OnBoomerangsEnVolChange))]
        private int boomerangsEnVol = 0;

        // ─── SPELLS ACTIFS (persistants, serveur) ───
        public bool SpellFeuActif { get; private set; }
        public bool SpellExplosifActif { get; private set; }
        public bool SpellGlaceActif { get; private set; }
        public bool SpellMultiActif { get; private set; }
        public bool SpellChaotiqueActif { get; private set; }
        public bool ProchainLancerInverse { get; private set; } // one-shot

        // Données des spells
        private float feuDPS, feuDuree;
        private GameObject feuPrefab, feuFlammesPrefab;
        private float explosifRayon, explosifDegats;
        private GameObject explosifPrefab;
        private float glaceDuree;
        private GameObject glacePrefab;
        private int multiNombre = 3;
        private float multiAngle = 20f;

        // ─── Propriétés publiques ───
        public bool BoomerangEnVol => boomerangsEnVol > 0;

        // Événement déclenché au lancer (utilisé pour les animations), sur tous les PC
        public System.Action surLancer;

        public float RatioCharge
        {
            get
            {
                if (!appuiEnCours) return 0f;
                float duree = Time.time - debutAppui;
                if (duree < seuilTapVsCharge) return 0f;
                return Mathf.Clamp01((duree - seuilTapVsCharge) / dureeChargeMax);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  CYCLE DE VIE
        // ─────────────────────────────────────────────────────────

        private void OnEnable() => MajAbonnementInput();

        private void OnDisable()
        {
            appuiEnCours = false;
            MajAbonnementInput();
        }

        // Le statut "joueur local" n'est connu qu'ici : on peut alors écouter la souris
        public override void OnStartLocalPlayer() => MajAbonnementInput();

        private void Start() => MajAbonnementInput();

        /// <summary>
        /// S'abonne à l'input seulement si ce composant est actif ET que ce joueur est contrôlé ici.
        /// Réabonné à chaque réactivation (avant : après une pause, le clic ne marchait plus).
        /// </summary>
        private void MajAbonnementInput()
        {
            bool doitEcouter = isActiveAndEnabled && Reseau.EstControleIci(this);

            if (doitEcouter && fireAction == null && InputManager.Instance != null)
                fireAction = InputManager.Instance.Actions.Player.Fire;

            if (doitEcouter && !abonneInput && fireAction != null)
            {
                fireAction.started += AuDebutAppui;
                fireAction.canceled += AuRelacheAppui;
                abonneInput = true;
            }
            else if (!doitEcouter && abonneInput)
            {
                fireAction.started -= AuDebutAppui;
                fireAction.canceled -= AuRelacheAppui;
                abonneInput = false;
            }
        }

        private void Update()
        {
            if (animateurVisuel != null)
                animateurVisuel.MajCharge(RatioCharge);
        }

        // ─────────────────────────────────────────────────────────
        //  1. INPUT (PC du joueur)
        // ─────────────────────────────────────────────────────────

        private void AuDebutAppui(InputAction.CallbackContext ctx)
        {
            if (Time.time - derniereAction < delaiEntreActions) return;
            appuiEnCours = true;
            debutAppui = Time.time;
        }

        private void AuRelacheAppui(InputAction.CallbackContext ctx)
        {
            if (!appuiEnCours) return;

            float dureeAppui = Time.time - debutAppui;

            if (dureeAppui < seuilTapVsCharge)
            {
                appuiEnCours = false;
                DemanderMelee();
            }
            else
            {
                if (BoomerangEnVol)
                {
                    Debug.Log("Boomerang déjà en vol !");
                    appuiEnCours = false;
                    return;
                }

                float ratio = RatioCharge;
                appuiEnCours = false;
                DemanderLancer(ratio);
            }

            derniereAction = Time.time;
        }

        // ─────────────────────────────────────────────────────────
        //  2. DEMANDES AU SERVEUR
        // ─────────────────────────────────────────────────────────

        private void DemanderMelee()
        {
            if (pointDeLancement == null) return;

            // Retour visuel immédiat chez le joueur, sans attendre le serveur
            JouerAnimationSwing();

            Vector3 origine = pointDeLancement.position;
            Vector3 direction = pointDeLancement.forward;

            if (Reseau.EnLigne) CmdMelee(origine, direction);
            else ExecuterMelee(origine, direction);
        }

        private void DemanderLancer(float ratioCharge)
        {
            if (prefabBoomerang == null || pointDeLancement == null) return;

            JouerAnimationLancer();

            // La visée (rotation de la caméra) n'existe que sur ce PC : on l'envoie au serveur
            Vector3 position = pointDeLancement.position
                             + pointDeLancement.right * offsetLancement.x
                             + pointDeLancement.up * offsetLancement.y
                             + pointDeLancement.forward * offsetLancement.z;
            Vector3 direction = pointDeLancement.forward;

            if (Reseau.EnLigne) CmdLancer(position, direction, ratioCharge);
            else ExecuterLancer(position, direction, ratioCharge);
        }

        // Concept Mirror : une [Command] est appelée par le client propriétaire et s'exécute sur le SERVEUR.
        [Command]
        private void CmdMelee(Vector3 origine, Vector3 direction)
        {
            ExecuterMelee(origine, direction);
            RpcAnimationSwing();
        }

        [Command]
        private void CmdLancer(Vector3 position, Vector3 direction, float ratioCharge)
        {
            if (ExecuterLancer(position, direction, ratioCharge))
                RpcAnimationLancer();
        }

        // includeOwner = false : le propriétaire a déjà joué l'animation lui-même
        [ClientRpc(includeOwner = false)]
        private void RpcAnimationSwing() => JouerAnimationSwing();

        [ClientRpc(includeOwner = false)]
        private void RpcAnimationLancer() => JouerAnimationLancer();

        private void JouerAnimationSwing()
        {
            if (animateurVisuel != null) animateurVisuel.JouerSwing();
            ApparencePersonnage apparence = GetComponent<ApparencePersonnage>();
            if (apparence != null) apparence.JouerMelee();
        }

        private void JouerAnimationLancer()
        {
            PersonnageVisuelAnimator anim = GetComponentInChildren<PersonnageVisuelAnimator>();
            if (anim != null) anim.JouerLancer();
            ApparencePersonnage apparence = GetComponent<ApparencePersonnage>();
            if (apparence != null) apparence.JouerLancer();
            surLancer?.Invoke();
        }

        // ─────────────────────────────────────────────────────────
        //  3. LOGIQUE (serveur)
        // ─────────────────────────────────────────────────────────

        /// <summary>Le serveur refuse un point de lancer trop loin du joueur (client modifié).</summary>
        private Vector3 ValiderPoint(Vector3 point)
        {
            if (Vector3.Distance(point, transform.position) <= distanceMaxPointLancer) return point;
            return pointDeLancement != null ? pointDeLancement.position : transform.position + Vector3.up * 1.5f;
        }

        private void ExecuterMelee(Vector3 origine, Vector3 direction)
        {
            origine = ValiderPoint(origine);
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            Debug.DrawRay(origine, direction * porteeMelee, Color.red, 0.5f);

            if (Physics.Raycast(origine, direction, out RaycastHit hit, porteeMelee, layersMelee))
            {
                IDamageable cible = hit.collider.GetComponent<IDamageable>();
                if (cible != null && cible.EstEnVie && hit.collider.gameObject != gameObject
                    && !hit.collider.transform.IsChildOf(transform))
                    cible.RecevoirDegats(degatsMelee, gameObject);
            }
        }

        /// <returns>Vrai si le boomerang a bien été lancé.</returns>
        private bool ExecuterLancer(Vector3 position, Vector3 direction, float ratioCharge)
        {
            if (prefabBoomerang == null) return false;
            if (BoomerangEnVol) return false; // déjà en vol : le serveur a le dernier mot

            position = ValiderPoint(position);
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            ratioCharge = Mathf.Clamp01(ratioCharge);

            float multiplicateurForce = Mathf.Lerp(forceMin, forceMax, ratioCharge);

            // Direction inversée si le spell d'inversion est actif
            if (ProchainLancerInverse) direction = -direction;
            ProchainLancerInverse = false; // consomme le one-shot

            // Spawn UN SEUL boomerang principal (il se divisera lui-même à la distance max si multi actif)
            SpawnerUnBoomerang(position, direction, multiplicateurForce, true);

            Debug.Log($"🪃 Lancer (charge {ratioCharge:P0}, multi={SpellMultiActif}, feu={SpellFeuActif}, explosif={SpellExplosifActif})");
            return true;
        }

        /// <summary>
        /// Spawn UN boomerang, lui applique tous les spells actifs, puis le fait apparaître chez tous.
        /// </summary>
        private void SpawnerUnBoomerang(Vector3 position, Vector3 direction, float force, bool estPrincipal)
        {
            GameObject go = Instantiate(prefabBoomerang, position, Quaternion.LookRotation(direction));
            BoomerangProjectile proj = go.GetComponent<BoomerangProjectile>();

            if (proj == null)
            {
                Destroy(go);
                return;
            }

            // Configure les spells AVANT de lancer
            if (SpellFeuActif)
                proj.ActiverModeFeu(feuDPS, feuDuree, feuPrefab, feuFlammesPrefab);

            if (SpellExplosifActif)
                proj.ActiverModeExplosif(explosifRayon, explosifDegats, explosifPrefab);

            if (SpellGlaceActif)
                proj.ActiverModeGlace(glaceDuree, glacePrefab);

            if (SpellChaotiqueActif)
                proj.ActiverChaotique();

            // Mode multi : le boomerang principal se divisera à la distance max
            if (estPrincipal && SpellMultiActif)
                proj.ActiverModeMulti(multiNombre, multiAngle, prefabBoomerang);

            proj.Lancer(
                lanceur: transform,
                position: position,
                direction: direction,
                multiplicateurForce: force,
                callbackRecuperation: estPrincipal ? AuBoomerangRecupere : AuBoomerangSecondaireRecupere
            );

            // Apparence : le boomerang du personnage qui lance (les clients refont la même chose dans OnStartClient)
            JoueurReseau joueur = GetComponent<JoueurReseau>();
            if (joueur != null) ApparenceBoomerang.Appliquer(go, joueur.Look.boomerang);

            // Les SyncVars du boomerang sont remplies : on peut l'envoyer aux clients
            Reseau.Publier(go);

            boomerangsEnVol++;
            if (estPrincipal)
                boomerangEnVol = proj;

            MajVisuelEnMain();
        }

        private void AuBoomerangRecupere()
        {
            boomerangEnVol = null;
            boomerangsEnVol = Mathf.Max(0, boomerangsEnVol - 1);
            MajVisuelEnMain();
        }

        private void AuBoomerangSecondaireRecupere()
        {
            boomerangsEnVol = Mathf.Max(0, boomerangsEnVol - 1);
            MajVisuelEnMain();
        }

        // ─────────────────────────────────────────────────────────
        //  BOOMERANG EN MAIN (tous les PC)
        // ─────────────────────────────────────────────────────────

        private void OnBoomerangsEnVolChange(int ancien, int nouveau) => MajVisuelEnMain();

        public override void OnStartClient() => MajVisuelEnMain();

        private void MajVisuelEnMain()
        {
            bool enMain = boomerangsEnVol == 0;
            if (boomerangEnMainVisuel != null && boomerangEnMainVisuel.activeSelf != enMain)
            {
                boomerangEnMainVisuel.SetActive(enMain);
                if (animateurVisuel != null) animateurVisuel.ResetVisuel();
            }
        }

        // ─────────────────────────────────────────────────────────
        //  API PUBLIQUE POUR LES SPELLS (serveur)
        // ─────────────────────────────────────────────────────────

        /// <summary>Active le mode feu sur les futurs boomerangs.</summary>
        public void ActiverModeFeu(float dps, float duree, GameObject prefabPatch, GameObject prefabFlammes = null)
        {
            SpellFeuActif = true;
            feuDPS = dps;
            feuDuree = duree;
            feuPrefab = prefabPatch;
            feuFlammesPrefab = prefabFlammes;
            Debug.Log("🔥 Mode FEU activé sur les futurs boomerangs !");
        }

        /// <summary>Active le mode explosif.</summary>
        public void ActiverModeExplosif(float rayon, float degats, GameObject prefab)
        {
            SpellExplosifActif = true;
            explosifRayon = rayon;
            explosifDegats = degats;
            explosifPrefab = prefab;
            Debug.Log("💥 Mode EXPLOSIF activé !");
        }

        /// <summary>Active le mode glace.</summary>
        public void ActiverModeGlace(float duree, GameObject prefab)
        {
            SpellGlaceActif = true;
            glaceDuree = duree;
            glacePrefab = prefab;
            Debug.Log("❄️ Mode GLACE activé !");
        }

        /// <summary>Active le mode multi-boomerang.</summary>
        public void ActiverModeMulti(int nombre = 3, float angle = 20f)
        {
            SpellMultiActif = true;
            multiNombre = nombre;
            multiAngle = angle;
            Debug.Log($"🌀 Mode MULTI activé ({nombre} boomerangs) !");
        }

        /// <summary>Active le mode chaotique.</summary>
        public void ActiverModeChaotique()
        {
            SpellChaotiqueActif = true;
            Debug.Log("🔄 Mode CHAOTIQUE activé !");
        }

        /// <summary>Inverse le PROCHAIN lancer (one-shot).</summary>
        public void ActiverInversionProchainLancer()
        {
            ProchainLancerInverse = true;
            Debug.Log("🎯 Prochain lancer INVERSÉ !");
        }

        /// <summary>Rappelle immédiatement le boomerang en vol.</summary>
        public void RappelerBoomerang()
        {
            if (boomerangEnVol != null)
            {
                boomerangEnVol.BasculerEnRetourPublic();
                Debug.Log("⚡ Boomerang rappelé !");
            }
        }

        /// <summary>Désactive le mode feu.</summary>
        public void DesactiverModeFeu()
        {
            SpellFeuActif = false;
            feuPrefab = null;
            feuFlammesPrefab = null;
        }

        /// <summary>Désactive le mode glace.</summary>
        public void DesactiverModeGlace()
        {
            SpellGlaceActif = false;
            glacePrefab = null;
        }

        /// <summary>Désactive tous les spells (utilisé en debug).</summary>
        public void ReinitialiserSpells()
        {
            SpellFeuActif = false;
            SpellExplosifActif = false;
            SpellGlaceActif = false;
            SpellMultiActif = false;
            SpellChaotiqueActif = false;
            ProchainLancerInverse = false;
        }
    }
}
