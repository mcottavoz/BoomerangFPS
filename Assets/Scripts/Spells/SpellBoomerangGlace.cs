using UnityEngine;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Spell : Boomerang de Glace.
    /// Le boomerang laisse une traînée de glace au sol qui gèle les ennemis.
    /// </summary>
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Boomerang Glace")]
    public class SpellBoomerangGlace : SpellBase
    {
        [Header("=== Glace ===")]
        [Tooltip("Durée du gel pour les ennemis qui touchent la traînée")]
        public float dureeGel = 1.5f;

        [Tooltip("Prefab du patch de glace au sol (PatchGlace)")]
        public GameObject prefabGlace;

        public override void Activer(GameObject joueur)
        {
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher != null)
            {
                launcher.ActiverModeGlace(dureeGel, prefabGlace);
                Journal.Log("❄️ Boomerang de glace activé !");
            }
        }

        public override void Desactiver(GameObject joueur)
        {
            base.Desactiver(joueur);
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher != null)
                launcher.DesactiverModeGlace();
        }
    }
}