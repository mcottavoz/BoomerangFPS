using UnityEngine;

namespace BoomerangFPS.Spells
{
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Bouclier")]
    public class SpellBouclier : SpellBase
    {
        [Header("=== Bouclier ===")]
        public GameObject prefabVisuelBouclier;

        public override void Activer(GameObject joueur)
        {
            // Ajoute le composant BouclierActif sur le joueur
            // Il sera retiré quand il absorbe un coup
            BouclierActif bouclier = joueur.GetComponent<BouclierActif>();
            if (bouclier == null)
                bouclier = joueur.AddComponent<BouclierActif>();

            bouclier.Activer(prefabVisuelBouclier);
            Debug.Log("🛡️ Bouclier activé !");
        }
    }
}
