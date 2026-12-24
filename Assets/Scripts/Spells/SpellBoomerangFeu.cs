using UnityEngine;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Spells
{
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Boomerang Enflammé")]
    public class SpellBoomerangFeu : SpellBase
    {
        [Header("=== Feu ===")]
        public float degatsParSeconde = 10f;
        public float dureeBrulure = 3f;

        [Tooltip("Prefab des particules de feu attachées au boomerang (visuel)")]
        public GameObject prefabFlammes;

        [Tooltip("Prefab du patch de feu au sol (doit avoir le script PatchSol)")]
        public GameObject prefabPatchFeu;

        public override void Activer(GameObject joueur)
        {
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher != null)
            {
                // prefabFlammes était ignoré avant : il est maintenant attaché au boomerang en vol
                launcher.ActiverModeFeu(degatsParSeconde, dureeBrulure, prefabPatchFeu, prefabFlammes);
                Journal.Log("🔥 Boomerang enflammé activé !");
            }
        }

        public override void Desactiver(GameObject joueur)
        {
            base.Desactiver(joueur);
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher != null)
                launcher.DesactiverModeFeu();
        }
    }
}
