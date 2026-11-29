using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BoomerangFPS.Player;
using BoomerangFPS.UI;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Relie l'UI de la scène (HUD, écran de mort, bouton Recommencer) au joueur local
    /// dès qu'il apparaît. Remplace les références directes au joueur qu'on avait dans l'Inspector.
    ///
    /// Étape transitoire : en Phase 3, le HUD écoutera directement des événements
    /// et ce script disparaîtra.
    /// </summary>
    public class LiaisonJoueurLocal : MonoBehaviour
    {
        [Header("=== UI de la scène ===")]
        [SerializeField] private HUDManager hud;
        [SerializeField] private GameObject canvasMort;

        [Tooltip("Boutons qui appellent PlayerDeath.Recommencer()")]
        [SerializeField] private List<Button> boutonsRecommencer = new List<Button>();

        private void Awake()
        {
            // L'écran de mort reste caché tant que le joueur n'est pas mort
            if (canvasMort != null) canvasMort.SetActive(false);
        }

        private void OnEnable()
        {
            JoueurReseau.SurJoueurLocalPret += Lier;

            // Si le joueur est déjà apparu avant nous
            if (JoueurReseau.Local != null) Lier(JoueurReseau.Local);
        }

        private void OnDisable()
        {
            JoueurReseau.SurJoueurLocalPret -= Lier;
        }

        private void Lier(JoueurReseau joueur)
        {
            GameObject go = joueur.gameObject;

            if (hud != null) hud.LierJoueur(go);

            PlayerDeath mort = go.GetComponent<PlayerDeath>();
            if (mort != null)
            {
                mort.DefinirCanvasMort(canvasMort);

                foreach (Button bouton in boutonsRecommencer)
                {
                    if (bouton == null) continue;
                    bouton.onClick.RemoveListener(mort.Recommencer); // évite un double abonnement
                    bouton.onClick.AddListener(mort.Recommencer);
                }
            }

            Debug.Log($"🔗 UI reliée au joueur local ({go.name})");
        }

#if UNITY_EDITOR
        /// <summary>Utilisé par l'outil d'éditeur de l'étape 1.1.</summary>
        public void Configurer(HUDManager hudScene, GameObject canvasMortScene, List<Button> boutons)
        {
            hud = hudScene;
            canvasMort = canvasMortScene;
            boutonsRecommencer = boutons;
        }
#endif
    }
}
