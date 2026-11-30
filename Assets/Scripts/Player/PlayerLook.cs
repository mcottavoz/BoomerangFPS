using UnityEngine;
using UnityEngine.InputSystem;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Gère la rotation de la caméra et du joueur avec la souris.
    /// - Mouvement horizontal de la souris → fait tourner le JOUEUR (axe Y)
    /// - Mouvement vertical de la souris → fait tourner la CAMÉRA uniquement (axe X)
    /// </summary>
    public class PlayerLook : MonoBehaviour
    {
        [Header("=== Références ===")]
        [Tooltip("La caméra du joueur (enfant du Player)")]
        [SerializeField] private Transform cameraTransform;

        [Header("=== Sensibilité ===")]
        [Tooltip("Sensibilité de la souris")]
        [SerializeField] private float sensibilite = 0.15f;

        [Tooltip("Inverser l'axe Y (style avion)")]
        [SerializeField] private bool inverserY = false;

        [Header("=== Limites verticales ===")]
        [Tooltip("Angle maximum vers le haut (regarder en l'air)")]
        [SerializeField] private float angleMaxHaut = 85f;

        [Tooltip("Angle maximum vers le bas (regarder au sol)")]
        [SerializeField] private float angleMaxBas = 85f;

        // === État interne ===
        private float rotationVerticale = 0f; // pitch de la caméra
        private InputAction lookAction;

        private void Start() // ← était OnEnable
        {
            // Charge la sensibilité depuis les paramètres sauvegardés
            sensibilite = BoomerangFPS.Game.ParametresJeu.Sensibilite;

            // Récupère l'instance unique au lieu d'en créer une nouvelle
            if (InputManager.Instance == null)
            {
                Debug.LogError("InputManager introuvable !");
                return;
            }

            lookAction = InputManager.Instance.Actions.Player.Look;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            // Ne déverrouille le curseur que si c'est une vraie désactivation (mort),
            // pas lors du déchargement de la scène (rechargement)
            if (gameObject.scene.isLoaded)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void Update()
        {
            // Lit la valeur de la souris (delta = mouvement depuis la dernière frame)
            Vector2 lookInput = lookAction.ReadValue<Vector2>();

            // Applique la sensibilité
            float mouseX = lookInput.x * sensibilite;
            float mouseY = lookInput.y * sensibilite * (inverserY ? 1f : -1f);

            // === Rotation horizontale : tourne tout le joueur ===
            transform.Rotate(Vector3.up, mouseX);

            // === Rotation verticale : tourne uniquement la caméra ===
            rotationVerticale += mouseY;
            rotationVerticale = Mathf.Clamp(rotationVerticale, -angleMaxHaut, angleMaxBas);

            cameraTransform.localRotation = Quaternion.Euler(rotationVerticale, 0f, 0f);
        }
    }
}