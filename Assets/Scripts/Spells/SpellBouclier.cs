using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Absorbe entièrement le prochain vrai coup (boomerang, explosion, piège, corps à corps), puis se casse.
    /// Géré par JoueurReseau.BloqueDegats, AVANT que les PV baissent : il protège donc même d'un coup mortel.
    /// </summary>
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Bouclier")]
    public class SpellBouclier : SpellBase
    {
        public override void Activer(GameObject joueur)
        {
            if (joueur.TryGetComponent(out JoueurReseau j)) j.DonnerBouclier();
        }

        public override void Desactiver(GameObject joueur)
        {
            base.Desactiver(joueur);
            if (joueur.TryGetComponent(out JoueurReseau j)) j.RetirerBouclier();
        }
    }
}
