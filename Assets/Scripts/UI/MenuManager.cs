using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Gère le menu principal : navigation, options, lancement du jeu.
    /// </summary>
    public class MenuManager : MonoBehaviour
    {
        [Header("=== Panneaux ===")]
        [SerializeField] private GameObject panneauOptions;

        [Header("=== Sliders ===")]
        [SerializeField] private Slider sliderVolume;
        [SerializeField] private Slider sliderSensibilite;

        private void Start()
        {
            // Assure que le curseur est visible dans le menu
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Assure que le temps tourne normalement
            Time.timeScale = 1f;

            // Reset les scores de manches
            PlayerPrefs.DeleteKey("MancheJoueur");
            PlayerPrefs.DeleteKey("MancheEnnemi");
            PlayerPrefs.DeleteKey("MancheActuelle");

            // Charge les paramètres sauvegardés
            ChargerParametres();

            // Cache le panneau Options
            if (panneauOptions != null)
                panneauOptions.SetActive(false);
        }

        // ─────────────────────────────────────────────────────────
        //  NAVIGATION
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Lance la partie — charge la scène de jeu.
        /// </summary>
        public void Jouer()
        {
            SauvegarderParametres();
            SceneManager.LoadScene("MainScene");
        }

        /// <summary>
        /// Affiche le panneau Options.
        /// </summary>
        public void AfficherOptions()
        {
            if (panneauOptions != null)
                panneauOptions.SetActive(true);
        }

        /// <summary>
        /// Cache le panneau Options.
        /// </summary>
        public void CacherOptions()
        {
            SauvegarderParametres();
            if (panneauOptions != null)
                panneauOptions.SetActive(false);
        }

        /// <summary>
        /// Ferme le jeu.
        /// </summary>
        public void Quitter()
        {
            Debug.Log("👋 Au revoir !");

            #if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
            #else
                Application.Quit();
            #endif
        }

        // ─────────────────────────────────────────────────────────
        //  PARAMÈTRES
        // ─────────────────────────────────────────────────────────

        private void SauvegarderParametres()
        {
            if (sliderVolume != null)
            {
                PlayerPrefs.SetFloat("Volume", sliderVolume.value);
                AudioListener.volume = sliderVolume.value;
            }

            if (sliderSensibilite != null)
            {
                PlayerPrefs.SetFloat("Sensibilite", sliderSensibilite.value);
            }

            PlayerPrefs.Save();
        }

        private void ChargerParametres()
        {
            // Volume
            float volume = PlayerPrefs.GetFloat("Volume", 1f);
            AudioListener.volume = volume;
            if (sliderVolume != null)
                sliderVolume.value = volume;

            // Sensibilité
            float sensibilite = PlayerPrefs.GetFloat("Sensibilite", 0.15f);
            if (sliderSensibilite != null)
                sliderSensibilite.value = sensibilite;
        }
    }
}