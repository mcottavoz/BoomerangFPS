using UnityEngine;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Spells
{
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Multi-Boomerang")]
    public class SpellMultiBoomerang : SpellBase
    {
        [Header("=== Multi ===")]
        public int nombreBoomerangs = 3;
        public float angleSeparation = 20f;
        public GameObject prefabBoomerang;

        public override void Activer(GameObject joueur)
        {
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher != null)
            {
                launcher.ActiverModeMulti(nombreBoomerangs, angleSeparation);
            }
        }

        public override void Desactiver(GameObject joueur)
        {
            base.Desactiver(joueur);
            if (joueur.TryGetComponent(out BoomerangLauncher launcher)) launcher.DesactiverModeMulti();
        }
    }
}
