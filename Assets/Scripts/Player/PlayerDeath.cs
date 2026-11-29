using UnityEngine;
using UnityEngine.SceneManagement;
using BoomerangFPS.Boomerang;
namespace BoomerangFPS.Player
{
    /// <summary>
    /// Gère la mort du joueur.
    /// - Affiche l'écran de mort
    /// - Libère le curseur
    /// - Permet de recommencer
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerDeath : MonoBehaviour
    {
        [Header("=== Références ===")]
        [SerializeField] private GameObject canvasMort;
        [SerializeField] private PlayerMovement scriptMouvement;
        [SerializeField] private BoomerangLauncher scriptLancer;

        // Référence directe à la caméra pour ne PAS la désactiver
        [SerializeField] private Camera cameraJoueur;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
            health.surMort.AddListener(SurMort);

            if (canvasMort != null)
                canvasMort.SetActive(false);
        }

        private void SurMort()
        {
            // Notifie le GameManager
            BoomerangFPS.Game.GameManager.Instance?.EnregistrerMortJoueur();

            Debug.Log("💀 Le joueur est mort !");

            // Désactive UNIQUEMENT les scripts de contrôle
            if (scriptMouvement != null) scriptMouvement.enabled = false;
            if (scriptLancer != null) scriptLancer.enabled = false;

            // Désactive aussi PlayerLook pour stopper la caméra
            PlayerLook look = GetComponent<PlayerLook>();
            if (look != null) look.enabled = false;

            // Libère le curseur
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Affiche l'écran de mort
            if (canvasMort != null)
                canvasMort.SetActive(true);
        }

        public void Recommencer()
        {
            Debug.Log("🔄 Recommencer !");

            // Réinitialise le curseur avant de recharger
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Recharge la scène
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}