using UnityEngine;
using UnityEngine.InputSystem;
using BoomerangFPS.Player;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Gère le lancer du boomerang ET les spells actifs.
    /// Les spells sont stockés comme des FLAGS qui s'appliquent à chaque nouveau boomerang lancé.
    /// Tap clic = mêlée. Maintien clic = lancer chargé.
    /// </summary>
    public class BoomerangLauncher : MonoBehaviour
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
        [SerializeField] private LayerMask layersMelee = ~0;

        [Header("=== Cooldown ===")]
        [SerializeField] private float delaiEntreActions = 0.3f;

        // ─── Input ───
        private InputAction fireAction;

        // ─── État interne ───
        private BoomerangProjectile boomerangEnVol = null;
        private int boomerangsEnVol = 0;
        private float derniereAction = -999f;
        private bool appuiEnCours = false;
        private float debutAppui = 0f;

        // ─── SPELLS ACTIFS (persistants) ───
        // Ces flags sont activés/désactivés par les spells.
        // Ils s'appliquent à CHAQUE nouveau boomerang lancé.
        public bool SpellFeuActif { get; private set; }
        public bool SpellExplosifActif { get; private set; }
        public bool SpellGlaceActif { get; private set; }
        public bool SpellMultiActif { get; private set; }
        public bool SpellChaotiqueActif { get; private set; }
        public bool ProchainLancerInverse { get; private set; } // one-shot

        // Données des spells
        private float feuDPS, feuDuree;
        private GameObject feuPrefab;
        private float explosifRayon, explosifDegats;
        private GameObject explosifPrefab;
        private float glaceDuree;
        private GameObject glacePrefab;
        private int multiNombre = 3;
        private float multiAngle = 20f;

        // ─── Propriétés publiques ───
        public bool BoomerangEnVol => boomerangsEnVol > 0;

        // Événement déclenché au lancer (utilisé pour les animations)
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

        private void Start()
        {
            if (InputManager.Instance == null)
            {
                Debug.LogError("InputManager introuvable !");
                return;
            }

            fireAction = InputManager.Instance.Actions.Player.Fire;
            fireAction.started += AuDebutAppui;
            fireAction.canceled += AuRelacheAppui;
        }

        private void Update()
        {
            if (animateurVisuel != null)
                animateurVisuel.MajCharge(RatioCharge);
        }

        private void OnDisable()
        {
            if (fireAction != null)
            {
                fireAction.started -= AuDebutAppui;
                fireAction.canceled -= AuRelacheAppui;
            }
        }

        // ─────────────────────────────────────────────────────────
        //  INPUT (inchangé)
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
                CoupDeMelee();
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
                LancerBoomerang(ratio);
            }

            derniereAction = Time.time;
        }

        // ─────────────────────────────────────────────────────────
        //  COUP DE MÊLÉE (inchangé)
        // ─────────────────────────────────────────────────────────

        private void CoupDeMelee()
        {
            if (animateurVisuel != null) animateurVisuel.JouerSwing();

            Vector3 origine = pointDeLancement.position;
            Vector3 direction = pointDeLancement.forward;
            Debug.DrawRay(origine, direction * porteeMelee, Color.red, 0.5f);

            if (Physics.Raycast(origine, direction, out RaycastHit hit, porteeMelee, layersMelee))
            {
                IDamageable cible = hit.collider.GetComponent<IDamageable>();
                if (cible != null && cible.EstEnVie && hit.collider.gameObject != gameObject
                    && !hit.collider.transform.IsChildOf(transform))
                    cible.RecevoirDegats(25f, gameObject);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  LANCER (APPLIQUE LES SPELLS)
        // ─────────────────────────────────────────────────────────

        private void LancerBoomerang(float ratioCharge)
        {
            if (prefabBoomerang == null || pointDeLancement == null) return;

            // Déclenche l'animation du personnage
            PersonnageVisuelAnimator anim = GetComponentInChildren<PersonnageVisuelAnimator>();
            if (anim != null) anim.JouerLancer();

            surLancer?.Invoke();

            float multiplicateurForce = Mathf.Lerp(forceMin, forceMax, ratioCharge);

            // Calcule direction (inversée si spell d'inversion actif)
            Vector3 directionBase = ProchainLancerInverse
                ? -pointDeLancement.forward
                : pointDeLancement.forward;
            ProchainLancerInverse = false; // consomme le one-shot

            Vector3 positionSpawn = pointDeLancement.position
                                  + pointDeLancement.right * offsetLancement.x
                                  + pointDeLancement.up * offsetLancement.y
                                  + pointDeLancement.forward * offsetLancement.z;

            // Spawn UN SEUL boomerang principal (il se divisera lui-même à la distance max si multi actif)
            SpawnerUnBoomerang(positionSpawn, directionBase, multiplicateurForce, true);

            // Cache le visuel en main
            if (boomerangEnMainVisuel != null) boomerangEnMainVisuel.SetActive(false);
            if (animateurVisuel != null) animateurVisuel.ResetVisuel();

            Debug.Log($"🪃 Lancer (charge {ratioCharge:P0}, multi={SpellMultiActif}, feu={SpellFeuActif}, explosif={SpellExplosifActif})");
        }

        /// <summary>
        /// Spawn UN boomerang et lui applique tous les spells actifs.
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
                proj.ActiverModeFeu(feuDPS, feuDuree, feuPrefab);

            if (SpellExplosifActif)
                proj.ActiverModeExplosif(explosifRayon, explosifDegats, explosifPrefab);

            if (SpellGlaceActif)
                proj.ActiverModeGlace(glaceDuree, glacePrefab);

            if (SpellChaotiqueActif)
                proj.ActiverChaotique();

            // 🆕 Mode multi : le boomerang principal se divisera à la distance max
            if (estPrincipal && SpellMultiActif)
                proj.ActiverModeMulti(multiNombre, multiAngle, prefabBoomerang);

            // Lance le boomerang
            proj.Lancer(
                lanceur: transform,
                position: position,
                direction: direction,
                multiplicateurForce: force,
                callbackRecuperation: estPrincipal ? AuBoomerangRecupere : AuBoomerangSecondaireRecupere
            );

            // Garde une référence au boomerang principal, compte tous les boomerangs
            boomerangsEnVol++;
            if (estPrincipal)
                boomerangEnVol = proj;
        }

        private void AuBoomerangRecupere()
        {
            boomerangEnVol = null;
            boomerangsEnVol = Mathf.Max(0, boomerangsEnVol - 1);

            if (boomerangsEnVol == 0)
            {
                if (boomerangEnMainVisuel != null) boomerangEnMainVisuel.SetActive(true);
                if (animateurVisuel != null) animateurVisuel.ResetVisuel();
            }
        }

        private void AuBoomerangSecondaireRecupere()
        {
            boomerangsEnVol = Mathf.Max(0, boomerangsEnVol - 1);
        }

        // ─────────────────────────────────────────────────────────
        //  API PUBLIQUE POUR LES SPELLS
        // ─────────────────────────────────────────────────────────

        /// <summary>Active le mode feu sur les futurs boomerangs.</summary>
        public void ActiverModeFeu(float dps, float duree, GameObject prefab)
        {
            SpellFeuActif = true;
            feuDPS = dps;
            feuDuree = duree;
            feuPrefab = prefab;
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