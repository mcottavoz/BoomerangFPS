using UnityEngine;
using TMPro;
using BoomerangFPS.Game;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Gère l'affichage de l'écran de victoire/défaite.
    /// Met à jour les textes selon le résultat de la partie.
    /// </summary>
    public class VictoireUI : MonoBehaviour
    {
        [Header("=== Références ===")]
        [SerializeField] private TMP_Text texteVictoire;
        [SerializeField] private TMP_Text texteScore;
        [SerializeField] private TMP_Text texteManches;

        private void OnEnable()
        {
            // Récupère le résultat depuis le GameManager
            if (GameManager.Instance == null) return;

            // Récupère les scores depuis PlayerPrefs
            int mancheJoueur = PlayerPrefs.GetInt("MancheJoueur", 0);
            int mancheEnnemi = PlayerPrefs.GetInt("MancheEnnemi", 0);

            // Détermine si le joueur a gagné
            bool joueurGagne = mancheJoueur >= GameManager.Instance.KillsPourGagner;

            // Met à jour les textes
            if (texteVictoire != null)
            {
                texteVictoire.text = joueurGagne ? "VICTOIRE !" : "DÉFAITE...";
                texteVictoire.color = joueurGagne
                    ? new Color(1f, 0.85f, 0f)   // or
                    : new Color(0.8f, 0.1f, 0.1f); // rouge
            }

            if (texteScore != null)
            {
                texteScore.text = $"{mancheJoueur} - {mancheEnnemi}";
            }

            if (texteManches != null)
            {
                texteManches.text = joueurGagne
                    ? "Félicitations, vous avez gagné la partie !"
                    : "Les ennemis ont eu raison de vous...";
            }
        }
    }
}