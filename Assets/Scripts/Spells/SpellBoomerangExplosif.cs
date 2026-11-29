using UnityEngine;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Spells
{
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Boomerang Explosif")]
    public class SpellBoomerangExplosif : SpellBase
    {
        [Header("=== Explosion ===")]
        public float rayonExplosion = 4f;
        public float degatsExplosion = 80f;
        public GameObject prefabExplosion;

        public override void Activer(GameObject joueur)
        {
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher != null)
            {
                launcher.ActiverModeExplosif(rayonExplosion, degatsExplosion, prefabExplosion);
                Debug.Log("💥 Boomerang explosif activé !");
            }
        }
    }
}
