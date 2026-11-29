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
            GererDeplacementHorizontal();
            GererSautEtGravite();
        }

        /// <summary>
        /// Détecte si le joueur est au sol via une sphère sous ses pieds.
        /// Plus fiable que CharacterController.isGrounded.
        /// </summary>
        private void VerifierSol()
        {
            Vector3 positionVerification = transform.position + groundCheckOffset;
            estAuSol = Physics.CheckSphere(positionVerification, groundCheckRadius, groundLayer);

            if (estAuSol)
            {
                derniereFoisAuSol = Time.time;
            }
        }

        /// <summary>
        /// Lit l'input WASD et déplace le joueur dans la direction où il regarde.
        /// </summary>
        private void GererDeplacementHorizontal()
        {
            Vector2 input = moveAction.ReadValue<Vector2>();
            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            characterController.Move(direction * vitesseMarche * MultiplicateurVitesse * Time.deltaTime);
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

            // Applique la vélocité verticale
            characterController.Move(velociteVerticale * Time.deltaTime);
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