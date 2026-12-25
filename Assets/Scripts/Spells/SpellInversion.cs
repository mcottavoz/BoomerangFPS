using UnityEngine;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Spells
{
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Inversion Contrôle")]
    public class SpellInversion : SpellBase
    {
        public override void Activer(GameObject joueur)
        {
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher != null)
            {
                launcher.ActiverInversionProchainLancer();
                Journal.Log("🎯 Inversion de contrôle !");
            }
        }
    }
}
