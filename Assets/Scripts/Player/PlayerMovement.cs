using UnityEngine;
using UnityEngine.InputSystem;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Gère le déplacement du joueur en première personne.
    /// - WASD pour bouger horizontalement
    /// - Espace pour sauter (avec détection de sol manuelle + coyote time + jump buffer)
    /// - Gravité appliquée en permanence
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("=== Vitesses ===")]
        [Tooltip("Vitesse de marche normale en m/s")]
        [SerializeField] private float vitesseMarche = 6f;
        public float VitesseMarche
        {
            get => vitesseMarche;
            set => vitesseMarche = value;
        }

        [Tooltip("Hauteur du saut en mètres")]
        [SerializeField] private float hauteurSaut = 1.5f;

        [Header("=== Physique ===")]
        [Tooltip("Force de gravité (positive = vers le bas)")]
        [SerializeField] private float gravite = 20f;

        [Header("=== Détection du sol ===")]
        [Tooltip("Position relative du point de détection du sol (sous les pieds)")]
        [SerializeField] private Vector3 groundCheckOffset = new Vector3(0f, 0f, 0f);

        [Tooltip("Rayon de la sphère de détection du sol")]
        [SerializeField] private float groundCheckRadius = 0.3f;

        [Tooltip("Layers considérés comme sol")]
        [SerializeField] private LayerMask groundLayer;

        [Header("=== Confort du saut ===")]
        [Tooltip("Délai pendant lequel on peut sauter après avoir quitté le sol (Coyote Time)")]
        [SerializeField] private float coyoteTime = 0.15f;

        [Tooltip("Délai pendant lequel un appui sur saut reste valable même si pas encore au sol (Jump Buffer)")]
        [SerializeField] private float jumpBuffer = 0.15f;

        // === Composants ===
        private CharacterController characterController;

        // === Input System ===
        private InputAction moveAction;
        private InputAction jumpAction;

        // === État interne ===
        private Vector3 velociteVerticale = Vector3.zero;
        private float derniereFoisAuSol = -999f;       // pour le Coyote Time
        private float dernierAppuiSaut = -999f;        // pour le Jump Buffer
        private bool estAuSol = false;

        // === Élan horizontal (tremplins) : s'ajoute aux touches, puis s'estompe ===
        private Vector3 elan = Vector3.zero;
        private float finImpulsion = -1f; // juste après une propulsion, on ignore le sol

        /// <summary>
        /// Propulse le joueur (tremplin). Y = vitesse vers le haut, X/Z = élan horizontal.
        /// À appeler uniquement sur le PC qui contrôle ce joueur.
        /// </summary>
        public void Propulser(Vector3 vitesse)
        {
            velociteVerticale.y = vitesse.y;
            elan = new Vector3(vitesse.x, 0f, vitesse.z);
            derniereFoisAuSol = -999f; // pas de "coyote time" juste après
            finImpulsion = Time.time + 0.15f;
        }

        /// <summary>Recul après un coup : s'ajoute au mouvement. Le saut n'est jamais freiné par un recul plus faible.</summary>
        public void Pousser(Vector3 vitesse)
        {
            elan += new Vector3(vitesse.x, 0f, vitesse.z);
            if (vitesse.y <= 0f) return;
            velociteVerticale.y = Mathf.Max(velociteVerticale.y, vitesse.y);
            derniereFoisAuSol = -999f;
            finImpulsion = Time.time + 0.15f;
        }

        /// <summary>Esquive : élan dans la direction des touches (vers l'arrière si on ne bouge pas).</summary>
        public void Elancer(float vitesse)
        {
            Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
            Vector3 d = transform.right * input.x + transform.forward * input.y;
            if (d.sqrMagnitude < 0.01f) d = -transform.forward;
            elan = d.normalized * (estAuSol ? vitesse : vitesse * 0.55f); // en l'air rien ne freine : élan réduit
        }

        // === Ralentissement (lenteur, gel) ===
        private float multiplicateurRalenti = 1f;
        private float finRalentissement = -1f;

        /// <summary>Multiplicateur de vitesse actuel (1 = normal, 0 = gelé).</summary>
        public float MultiplicateurVitesse => Time.time < finRalentissement ? multiplicateurRalenti : 1f;

        /// <summary>
        /// Ralentit le joueur pendant une durée (0 = gelé sur place).
        /// Si plusieurs effets se cumulent, on garde le plus fort, jusqu'à la fin du plus long.
        /// </summary>
        public void Ralentir(float multiplicateur, float duree)
        {
            bool dejaRalenti = Time.time < finRalentissement;
            multiplicateurRalenti = dejaRalenti ? Mathf.Min(multiplicateurRalenti, multiplicateur) : multiplicateur;
            finRalentissement = Mathf.Max(finRalentissement, Time.time + duree);
        }

        /// <summary>Réapparition : plus de chute, d'élan ni de gel de la vie d'avant.</summary>
        public void Reinitialiser()
        {
            velociteVerticale = elan = Vector3.zero;
            finRalentissement = finImpulsion = -1f;
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
        }

        private void Start() // ← était OnEnable
        {
            if (InputManager.Instance == null)
            {
                Debug.LogError("InputManager introuvable !");
                return;
            }

            moveAction = InputManager.Instance.Actions.Player.Move;
            jumpAction = InputManager.Instance.Actions.Player.Jump;
        }

        private void OnDisable() { }

        private void Update()
        {
            VerifierSol();
            SuivrePlateforme();
            Vector3 horizontal = LireDeplacementHorizontal();
            GererSautEtGravite();

            // Un seul Move par image : chaque appel balaie toute la capsule contre le décor, c'est le calcul le plus cher ici
            CollisionFlags contacts = characterController.Move((horizontal + velociteVerticale) * Time.deltaTime);
            if ((contacts & CollisionFlags.Above) != 0 && velociteVerticale.y > 0f) velociteVerticale.y = 0f; // plafond
        }

        /// <summary>
        /// Debout sur une plateforme mobile : on bouge avec elle.
        /// (Les plateformes se mettent à jour avant les joueurs : voir PiegeBase.)
        /// </summary>
        private void SuivrePlateforme()
        {
            if (!estAuSol || Arena.PlateformeMovante.Nombre == 0) return; // rien à chercher dans une arène sans plateforme
            if (!Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 0.8f,
                                 groundLayer, QueryTriggerInteraction.Ignore)) return;

            var plateforme = hit.collider.GetComponentInParent<Arena.PlateformeMovante>();
            if (plateforme != null && plateforme.Deplacement != Vector3.zero)
                characterController.Move(plateforme.Deplacement);
        }

        /// <summary>
        /// Détecte si le joueur est au sol via une sphère sous ses pieds.
        /// Plus fiable que CharacterController.isGrounded.
        /// </summary>
        private void VerifierSol()
        {
            Vector3 positionVerification = transform.position + groundCheckOffset;
            estAuSol = Time.time >= finImpulsion
                       && Physics.CheckSphere(positionVerification, groundCheckRadius, groundLayer, QueryTriggerInteraction.Ignore);

            if (estAuSol)
            {
                derniereFoisAuSol = Time.time;
            }
        }

        /// <summary>
        /// Lit les touches : vitesse voulue dans la direction où regarde le joueur, plus l'élan.
        /// </summary>
        private Vector3 LireDeplacementHorizontal()
        {
            Vector2 input = moveAction.ReadValue<Vector2>();
            Vector3 direction = transform.right * input.x + transform.forward * input.y;

            // L'élan d'un tremplin s'estompe vite au sol, lentement en l'air
            elan = Vector3.MoveTowards(elan, Vector3.zero, (estAuSol ? 25f : 3f) * Time.deltaTime);

            return direction * (vitesseMarche * MultiplicateurVitesse) + elan;
        }

        /// <summary>
        /// Gère le saut avec Coyote Time et Jump Buffer.
        /// </summary>
        private void GererSautEtGravite()
        {
            // === Bufferise l'appui de saut ===
            if (jumpAction.WasPressedThisFrame())
            {
                dernierAppuiSaut = Time.time;
            }

            // === Conditions pour sauter ===
            bool peutSauter = (Time.time - derniereFoisAuSol) <= coyoteTime;
            bool sautDemandeRecemment = (Time.time - dernierAppuiSaut) <= jumpBuffer;

            if (peutSauter && sautDemandeRecemment)
            {
                velociteVerticale.y = Mathf.Sqrt(2f * gravite * hauteurSaut);

                // Reset des timers pour éviter un double-saut accidentel
                derniereFoisAuSol = -999f;
                dernierAppuiSaut = -999f;
            }

            // === Gravité ===
            if (estAuSol && velociteVerticale.y < 0)
            {
                // Petit poids vers le bas pour rester collé au sol
                velociteVerticale.y = -2f;
            }
            else
            {
                velociteVerticale.y -= gravite * Time.deltaTime;
            }
        }

        /// <summary>
        /// Affiche la sphère de détection du sol dans l'éditeur (utile pour le debug).
        /// </summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = estAuSol ? Color.green : Color.red;
            Vector3 positionVerification = transform.position + groundCheckOffset;
            Gizmos.DrawWireSphere(positionVerification, groundCheckRadius);
        }
    }
}