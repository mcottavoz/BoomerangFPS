using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using BoomerangFPS.Game;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Panneau des réglages, partagé par le menu principal et le menu Échap en jeu.
    /// Chaque réglage est appliqué tout de suite et sauvegardé (ParametresJeu).
    /// </summary>
    public static class PanneauOptions
    {
        public static RectTransform Construire(Transform parent, UnityAction retour)
        {
            RectTransform p = ConstructeurUI.Panneau(parent, "PanneauOptions", new Vector2(660, 760));
            ConstructeurUI.Texte(p, "OPTIONS", 38, FontStyle.Bold, TextAnchor.MiddleCenter, 54);

            ConstructeurUI.Section(p, "Son et contrôles");
            ConstructeurUI.Curseur(p, "Volume", 0f, 1f, ParametresJeu.Volume,
                                   v => ParametresJeu.Volume = v, v => $"{Mathf.RoundToInt(v * 100)} %");
            ConstructeurUI.Curseur(p, "Musique", 0f, 1f, ParametresJeu.VolumeMusique,
                                   v => ParametresJeu.VolumeMusique = v, v => $"{Mathf.RoundToInt(v * 100)} %");
            ConstructeurUI.Curseur(p, "Sensibilité souris", 0.02f, 0.6f, ParametresJeu.Sensibilite,
                                   v => ParametresJeu.Sensibilite = v);

            ConstructeurUI.Section(p, "Affichage");
            ConstructeurUI.Curseur(p, "Champ de vision", 60f, 110f, ParametresJeu.Fov,
                                   v => ParametresJeu.Fov = v, v => $"{Mathf.RoundToInt(v)}°");
            ConstructeurUI.Liste(p, "Qualité graphique", QualitySettings.names.ToList(),
                                 ParametresJeu.Qualite, v => ParametresJeu.Qualite = v);
            ConstructeurUI.Liste(p, "Images par seconde", ParametresJeu.LimitesImages.Select(n => n > 0 ? n.ToString() : "Sans limite").ToList(),
                                 Mathf.Max(0, System.Array.IndexOf(ParametresJeu.LimitesImages, ParametresJeu.ImagesMax)), v => ParametresJeu.ImagesMax = ParametresJeu.LimitesImages[v]);
            ConstructeurUI.Case(p, "Secousses de la caméra", ParametresJeu.Secousses, v => ParametresJeu.Secousses = v);
            ConstructeurUI.Case(p, "Plein écran", ParametresJeu.PleinEcran, v => ParametresJeu.PleinEcran = v);

            ConstructeurUI.Espace(p, 6);
            ConstructeurUI.Bouton(p, "Retour", () => { ParametresJeu.Sauvegarder(); retour?.Invoke(); },
                                  principal: false, hauteur: 46);
            return p;
        }
    }
}
