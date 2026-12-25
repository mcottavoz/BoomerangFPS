using UnityEngine;
using UnityEngine.InputSystem;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Point d'accès unique aux actions du New Input System (PlayerInputActions).
    ///
    /// Il se crée tout seul au premier accès à InputManager.Instance : inutile de le poser
    /// dans la scène ou sur le joueur. Avant, il était sur le prefab Player : avec plusieurs
    /// joueurs, le doublon détruisait tout le GameObject... donc le 2e joueur entier !
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class InputManager : MonoBehaviour
    {
        private static InputManager instance;

        public static InputManager Instance
        {
            get
            {
                // "== null" est aussi vrai pour un objet détruit (changement de scène)
                if (instance == null && Application.isPlaying)
                {
                    var go = new GameObject("InputManager (auto)");
                    instance = go.AddComponent<InputManager>(); // Awake s'exécute ici
                }
                return instance;
            }
        }

        public PlayerInputActions Actions { get; private set; }

        // Actions de combat, créées par code (pas besoin de modifier l'asset PlayerInputActions)
        public InputAction Parade { get; private set; }
        public InputAction Esquive { get; private set; }
        public InputAction Pouvoir { get; private set; }

        private static InputAction Bouton(string nom, string clavierSouris, string manette)
        {
            var action = new InputAction(nom, InputActionType.Button, clavierSouris);
            action.AddBinding(manette);
            action.Enable();
            return action;
        }

        private void Awake()
        {
            // Un seul InputManager : un doublon retire seulement CE composant, jamais son GameObject
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }

            instance = this;
            Actions = new PlayerInputActions();
            Actions.Player.Enable();
            Parade = Bouton("Parade", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            Esquive = Bouton("Esquive", "<Keyboard>/leftShift", "<Gamepad>/buttonEast");
            Pouvoir = Bouton("Pouvoir", "<Keyboard>/e", "<Gamepad>/buttonNorth");

            Journal.Log("✅ InputManager initialisé !");
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                Actions?.Dispose();
                Parade?.Dispose();
                Esquive?.Dispose();
                Pouvoir?.Dispose();
                instance = null;
            }
        }
    }
}
