using UnityEngine;
using UnityEngine.InputSystem;

namespace BoomerangFPS.Player
{
    [DefaultExecutionOrder(-500)]
    public class InputManager : MonoBehaviour
    {
        public static InputManager Instance { get; private set; }
        public PlayerInputActions Actions { get; private set; }

        private void Awake()
        {
            // Détruit les doublons SANS DontDestroyOnLoad
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            // ❌ Retiré : DontDestroyOnLoad(gameObject);

            Actions = new PlayerInputActions();
            Actions.Player.Enable();

            Debug.Log("✅ InputManager initialisé !");
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Actions?.Dispose();
                Instance = null;
            }
        }
    }
}
