using UnityEngine;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Spells
{
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Télékinésie")]
    public class SpellTelekinesie : SpellBase
    {
        public override void Activer(GameObject joueur)
        {
            BoomerangLauncher launcher = joueur.GetComponent<BoomerangLauncher>();
            if (launcher == null) return;

            if (!launcher.BoomerangEnVol)
            {
                Debug.Log("⚡ Aucun boomerang en vol !");
                dernierUtilisation = -999f; // rembourse le cooldown
                return;
            }

            launcher.RappelerBoomerang();
            Debug.Log("⚡ Boomerang rappelé !");
        }
    }
}
