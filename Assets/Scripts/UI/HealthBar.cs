using UnityEngine;
using UnityEngine.UI;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Affiche la barre de vie d'un Health en World Space.
    /// Se tourne automatiquement vers la caméra (billboard).
    /// </summary>
    public class HealthBar : MonoBehaviour
    {
        [Header("=== Références ===")]
        [SerializeField] private Health health;
        [SerializeField] private Image barreVie;

        [Header("=== Billboard ===")]
        [Tooltip("La barre de vie se tourne-t-elle vers la caméra ?")]
        [SerializeField] private bool billboard = true;

        private Camera cameraPrincipale;

        private void Awake()
        {
            cameraPrincipale = Camera.main;

            if (health != null)
            {
                // Met à jour la barre à chaque dégât
                health.surDegats.AddListener(MajBarre);
                // Cache la barre si l'ennemi est mort
                health.surMort.AddListener(() => gameObject.SetActive(false));
            }
        }

        private void LateUpdate()
        {
            // La caméra est dans le joueur, qui apparaît après le chargement de la scène
            if (cameraPrincipale == null)
                cameraPrincipale = Camera.main;

            // Billboard : fait toujours face à la caméra
            if (billboard && cameraPrincipale != null)
            {
                transform.LookAt(
                    transform.position + cameraPrincipale.transform.forward
                );
            }
        }

        private void MajBarre(float pvRestants){
            // Vérifie que les références existent encore
            if (barreVie == null || health == null) return;

            barreVie.fillAmount = health.RatioPv;

            if (health.RatioPv > 0.5f)
                barreVie.color = Color.green;
            else if (health.RatioPv > 0.25f)
                barreVie.color = Color.yellow;
            else
                barreVie.color = Color.red;
        }
    }
}