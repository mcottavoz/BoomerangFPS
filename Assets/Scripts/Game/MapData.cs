using UnityEngine;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Fiche d'une arène : nom affiché, scène à charger, nombre de joueurs conseillé.
    /// Le lobby crée une zone de vote par MapData (menu Assets → Create → BoomerangFPS → Carte).
    /// </summary>
    [CreateAssetMenu(menuName = "BoomerangFPS/Carte (MapData)", fileName = "Carte_")]
    public class MapData : ScriptableObject
    {
        [Tooltip("Nom affiché dans le lobby")]
        public string nomAffiche = "Nouvelle arène";

        [Tooltip("Scène de l'arène (chemin, ex : Assets/Scenes/MainScene.unity). Elle doit être dans les Build Profiles.")]
        [Mirror.Scene] public string scene;

        [Tooltip("Couleur de la zone de vote dans le lobby")]
        public Color couleur = new Color(0.3f, 0.7f, 1f);

        [Header("=== Joueurs conseillés ===")]
        [Range(1, 6)] public int joueursMin = 2;
        [Range(1, 6)] public int joueursMax = 6;

        [TextArea] public string description;

        [Tooltip("Ordre d'affichage (lobby, menu solo) : le plus petit en premier")]
        public int ordre = 50;
    }
}
