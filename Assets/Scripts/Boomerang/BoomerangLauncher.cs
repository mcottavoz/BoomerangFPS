using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;
using BoomerangFPS.Combat;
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
        private float dernierAppui = -999f;          // pour le rattrapage parfait
        private float finBonusParfait = -999f;       // jusque-là, le prochain lancer part à pleine charge
        private float finMemoire = -999f;            // lancer relâché trop tôt : il part dès le retour du boomerang
        private float ratioMemoire;
        private bool appuiValable, volAvant;
        private float prochaineMelee, prochainLancer; // serveur : cadence maximale (un client modifié ne peut pas spammer)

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

        /// <summary>
        /// Le boomerang a-t-il quitté la main, à l'écran ? Vrai dès mon clic (image prédite), alors que BoomerangEnVol
        /// attend la réponse du serveur.
        /// </summary>
        public bool EnVolAffiche => boomerangsEnVol > 0 || (prediction != null && prediction.Actif);
        private BoomerangPredit prediction;

        /// <summary>Rattrapage parfait réussi : le prochain lancer est chargé d'office.</summary>
        public bool BonusParfait => Time.time < finBonusParfait;

        /// <summary>Télékinésie : le boomerang peut être rappelé (serveur).</summary>
        public bool RappelPossible { get; set; }

        // Événement déclenché au lancer (utilisé pour les animations), sur tous les PC
        public System.Action surLancer;

        public float RatioCharge
        {
            get
            {
                if (!appuiEnCours || EnVolAffiche) return 0f;
                if (BonusParfait) return 1f;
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
            // Serveur : le boomerang a disparu sans revenir (détruit par autre chose) : on le rend, sinon plus aucun lancer possible
            if (boomerangsEnVol > 0 && boomerangEnVol == null && Reseau.AAutorite(this)) AuBoomerangRecupere();

            bool enVol = EnVolAffiche;
            if (volAvant && !enVol && Reseau.EstControleIci(this)) SurRetourEnMain();
            volAvant = enVol;
        }

        /// <summary>Le boomerang vient de revenir dans ma main (PC du joueur).</summary>
        private void SurRetourEnMain()
        {
            // Clic juste avant le retour : rattrapage parfait
            if (appuiValable && Time.time - dernierAppui <= ReglesCombat.FenetreParfaite)
            {
                finBonusParfait = Time.time + ReglesCombat.DureeBonusParfait;
                appuiEnCours = false; // ce clic a servi à rattraper : le suivant lancera
                Game.SonsJeu.Jouer2D("RattraperParfait", 0.8f);
                Game.EvenementsJeu.SignalerCombat("Rattrapage parfait !", new Color(1f, 0.85f, 0.2f));
            }
            // La charge commencée pendant le vol ne compte qu'à partir de maintenant
            if (appuiEnCours) debutAppui = Mathf.Max(debutAppui, Time.time - seuilTapVsCharge);

            if (Time.time < finMemoire)
            {
                finMemoire = -999f;
                derniereAction = Time.time;
                DemanderLancer(BonusParfait ? 1f : ratioMemoire);
                finBonusParfait = -999f;
            }
        }

        /// <summary>La parade interrompt la charge en cours.</summary>
        public void AnnulerCharge()
        {
            appuiEnCours = false;
            finMemoire = -999f;
        }

        // ─────────────────────────────────────────────────────────
        //  1. INPUT (PC du joueur)
        // ─────────────────────────────────────────────────────────

        private void AuDebutAppui(InputAction.CallbackContext ctx)
        {
            appuiValable = Time.time - dernierAppui > 0.45f; // cliquer sans arrêt ne donne pas de rattrapage parfait
            dernierAppui = Time.time;
            if (Time.time - derniereAction < delaiEntreActions) return;
            appuiEnCours = true;
            debutAppui = Time.time;
        }

        private void AuRelacheAppui(InputAction.CallbackContext ctx)
        {
            if (!appuiEnCours) return;

            float dureeAppui = Time.time - debutAppui;

            if (BonusParfait && !EnVolAffiche)
            {
                // Bonus de rattrapage : même un clic court lance à pleine puissance
                appuiEnCours = false;
                finBonusParfait = -999f;
                DemanderLancer(1f);
            }
            else if (dureeAppui < seuilTapVsCharge)
            {
                appuiEnCours = false;
                // Un clic pour rattraper le boomerang ne doit pas partir en coup de poing
                if (!EnVolAffiche || !RetourImminent()) DemanderMelee();
            }
            else
            {
                if (EnVolAffiche)
                {
                    // Relâché un peu trop tôt : on s'en souvient un instant
                    finMemoire = Time.time + ReglesCombat.MemoireLancer;
                    ratioMemoire = Mathf.Clamp01((dureeAppui - seuilTapVsCharge) / dureeChargeMax) * 0.5f;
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

        /// <summary>Mon boomerang est-il sur le point d'arriver dans ma main ?</summary>
        private bool RetourImminent()
        {
            foreach (BoomerangProjectile b in BoomerangProjectile.Actifs)
                if (b.NetIdLanceur == netId && (b.transform.position - transform.position).sqrMagnitude < 64f) return true;
            return false;
        }

        /// <summary>Touche pouvoir : rappelle le boomerang si la télékinésie est active.</summary>
        public void DemanderRappel()
        {
            if (!BoomerangEnVol) return;
            if (Reseau.EnLigne) CmdRappeler(); else ExecuterRappel();
        }

        [Command] private void CmdRappeler() => ExecuterRappel();

        private void ExecuterRappel()
        {
            if (!RappelPossible || boomerangEnVol == null) return;
            boomerangEnVol.Rappeler();
            if (Reseau.EnLigne) RpcRappel(); else Game.SonsJeu.Jouer("Telekinesie", transform.position);
        }

        [ClientRpc] private void RpcRappel() => Game.SonsJeu.Jouer("Telekinesie", transform.position);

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
            Vector3 direction = ViserLeCentre(position);

            if (Reseau.EnLigne)
            {
                if (!isServer) Predire(position, direction, ratioCharge);
                CmdLancer(position, direction, ratioCharge);
            }
            else ExecuterLancer(position, direction, ratioCharge);
        }

        /// <summary>Client : fait partir une image du boomerang sans attendre le serveur (voir BoomerangPredit).</summary>
        private void Predire(Vector3 position, Vector3 direction, float ratioCharge)
        {
            if (!TryGetComponent(out JoueurReseau moi)) return;
            if (prediction == null) prediction = gameObject.AddComponent<BoomerangPredit>();

            // Mêmes règles que ExecuterLancer sur le serveur
            var sorts = Spells.SortsVisuels.Aucun;
            if (TryGetComponent(out Spells.SpellManager spells))
            {
                sorts = Spells.VisuelsSpells.Accessoires(spells.SpellsActifs);
                foreach (Spells.SpellBase s in spells.SpellsActifs)
                    if (s is Spells.SpellInversion) { direction = -direction; break; }
            }
            prediction.Lancer(prefabBoomerang, moi.Look.boomerang, sorts, position, direction, Mathf.Lerp(forceMin, forceMax, ratioCharge));
        }

        /// <summary>
        /// Le boomerang part de la main, à droite de la caméra : tiré tout droit, il passait à côté du viseur.
        /// On cherche ce que vise vraiment le centre de l'écran, et on lance vers ce point.
        /// </summary>
        private Vector3 ViserLeCentre(Vector3 depart)
        {
            Vector3 origine = pointDeLancement.position, avant = pointDeLancement.forward;
            const float portee = 25f, minimum = 3f; // trop près, l'angle deviendrait absurde
            float distance = portee;
            int n = Physics.RaycastNonAlloc(origine, avant, tamponVisee, portee, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (tamponVisee[i].distance < distance && !tamponVisee[i].transform.IsChildOf(transform)) distance = tamponVisee[i].distance;
            return (origine + avant * Mathf.Max(distance, minimum) - depart).normalized;
        }

        private static readonly RaycastHit[] tamponVisee = new RaycastHit[16];

        // Concept Mirror : une [Command] est appelée par le client propriétaire et s'exécute sur le SERVEUR.
        [Command]
        private void CmdMelee(Vector3 origine, Vector3 direction)
        {
            if (Time.time < prochaineMelee) return;
            prochaineMelee = Time.time + delaiEntreActions * 0.8f;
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
            ApparencePersonnage apparence = GetComponent<ApparencePersonnage>();
            if (apparence != null) apparence.JouerMelee();
        }

        private void JouerAnimationLancer()
        {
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
            if (TryGetComponent(out Health vie) && !vie.EstEnVie) return;
            origine = ValiderPoint(origine);
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;

            JoueurReseau moi = GetComponent<JoueurReseau>();
            if (moi != null) moi.SurAttaque();

            // Un coup a une épaisseur (SphereCast), et la portée compense le chemin que la cible a fait
            // pendant le trajet du message : ce que le joueur touche sur son écran doit compter
            float latence = connectionToClient != null && !isLocalPlayer ? Mathf.Min((float)connectionToClient.rtt, ReglesCombat.ToleranceLatence) : 0f;
            float portee = porteeMelee + latence * 6f;
            Vector3 depart = origine - direction * ReglesCombat.RayonMelee;
            int n = Physics.SphereCastNonAlloc(depart, ReglesCombat.RayonMelee, direction, tamponVisee, portee, layersMelee, QueryTriggerInteraction.Ignore);

            Health cible = null;
            float plusPres = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = tamponVisee[i];
                if (h.distance >= plusPres || h.transform.IsChildOf(transform)) continue;
                plusPres = h.distance;
                cible = h.collider.GetComponentInParent<Health>(); // null si c'est un mur : il arrête le coup
            }
            if (cible == null || !cible.EstEnVie) return;

            float avant = cible.PvActuels;
            cible.RecevoirDegats(degatsMelee, gameObject);
            if (cible.PvActuels < avant) cible.Repousser(transform.position, ReglesCombat.ReculMelee, 2f);
        }

        /// <returns>Vrai si le boomerang a bien été lancé.</returns>
        private bool ExecuterLancer(Vector3 position, Vector3 direction, float ratioCharge)
        {
            if (prefabBoomerang == null) return false;
            if (Time.time < prochainLancer) return false;
            if (TryGetComponent(out Health vie) && !vie.EstEnVie) return false; // un ordre parti juste avant de mourir
            if (BoomerangEnVol) return false; // déjà en vol : le serveur a le dernier mot

            prochainLancer = Time.time + delaiEntreActions * 0.8f;
            JoueurReseau lanceurReseau = GetComponent<JoueurReseau>();
            if (lanceurReseau != null) lanceurReseau.SurAttaque();

            position = ValiderPoint(position);
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            ratioCharge = Mathf.Clamp01(ratioCharge);

            float multiplicateurForce = Mathf.Lerp(forceMin, forceMax, ratioCharge);

            // Direction inversée si le spell d'inversion est actif
            if (ProchainLancerInverse)
            {
                direction = -direction;
                ProchainLancerInverse = false; // ne sert qu'une fois : la case du sort se libère
                if (TryGetComponent(out Spells.SpellManager spells)) spells.Consommer<Spells.SpellInversion>();
            }

            // Spawn UN SEUL boomerang principal (il se divisera lui-même à la distance max si multi actif)
            SpawnerUnBoomerang(position, direction, multiplicateurForce, true, Mathf.Lerp(ReglesCombat.DegatsChargeMin, ReglesCombat.DegatsChargeMax, ratioCharge));

            Journal.Log($"🪃 Lancer (charge {ratioCharge:P0}, multi={SpellMultiActif}, feu={SpellFeuActif}, explosif={SpellExplosifActif})");
            return true;
        }

        /// <summary>
        /// Spawn UN boomerang, lui applique tous les spells actifs, puis le fait apparaître chez tous.
        /// </summary>
        private void SpawnerUnBoomerang(Vector3 position, Vector3 direction, float force, bool estPrincipal, float degats = 1f)
        {
            GameObject go = Instantiate(prefabBoomerang, position, Quaternion.LookRotation(direction));
            BoomerangProjectile proj = go.GetComponent<BoomerangProjectile>();

            if (proj == null)
            {
                Destroy(go);
                return;
            }

            proj.MultiplicateurDegats = degats;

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
            Journal.Log("🔥 Mode FEU activé sur les futurs boomerangs !");
        }

        /// <summary>Active le mode explosif.</summary>
        public void ActiverModeExplosif(float rayon, float degats, GameObject prefab)
        {
            SpellExplosifActif = true;
            explosifRayon = rayon;
            explosifDegats = degats;
            explosifPrefab = prefab;
            Journal.Log("💥 Mode EXPLOSIF activé !");
        }

        /// <summary>Active le mode glace.</summary>
        public void ActiverModeGlace(float duree, GameObject prefab)
        {
            SpellGlaceActif = true;
            glaceDuree = duree;
            glacePrefab = prefab;
            Journal.Log("❄️ Mode GLACE activé !");
        }

        /// <summary>Active le mode multi-boomerang.</summary>
        public void ActiverModeMulti(int nombre = 3, float angle = 20f)
        {
            SpellMultiActif = true;
            multiNombre = nombre;
            multiAngle = angle;
            Journal.Log($"🌀 Mode MULTI activé ({nombre} boomerangs) !");
        }

        /// <summary>Active le mode chaotique.</summary>
        public void ActiverModeChaotique()
        {
            SpellChaotiqueActif = true;
            Journal.Log("🔄 Mode CHAOTIQUE activé !");
        }

        /// <summary>Inverse le PROCHAIN lancer (one-shot).</summary>
        public void ActiverInversionProchainLancer()
        {
            ProchainLancerInverse = true;
            Journal.Log("🎯 Prochain lancer INVERSÉ !");
        }

        /// <summary>Désactive le mode feu.</summary>
        public void DesactiverModeFeu()
        {
            SpellFeuActif = false;
            feuPrefab = null;
            feuFlammesPrefab = null;
        }

        public void DesactiverModeExplosif() => SpellExplosifActif = false;
        public void DesactiverModeMulti() => SpellMultiActif = false;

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
