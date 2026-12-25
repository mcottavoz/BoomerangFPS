using UnityEngine;
using BoomerangFPS.Boomerang;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Tant qu'on possède ce spell, la touche pouvoir (E) rappelle le boomerang en plein vol, plus vite que d'habitude.
    /// (Avant, il ne servait que si le boomerang était déjà en vol au moment de ramasser le livre.)
    /// </summary>
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Télékinésie")]
    public class SpellTelekinesie : SpellBase
    {
        public override void Activer(GameObject joueur) => Regler(joueur, true);

        public override void Desactiver(GameObject joueur)
        {
            base.Desactiver(joueur);
            Regler(joueur, false);
        }

        private static void Regler(GameObject joueur, bool possible)
        {
            if (joueur.TryGetComponent(out BoomerangLauncher lanceur)) lanceur.RappelPossible = possible;
        }
    }
}
