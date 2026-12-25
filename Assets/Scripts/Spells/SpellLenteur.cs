using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Spells
{
    [CreateAssetMenu(menuName = "BoomerangFPS/Spells/Malédiction Lenteur")]
    public class SpellLenteur : SpellBase
    {
        [Header("=== Lenteur ===")]
        public float multiplicateurVitesse = 0.4f;
        public float duree = 5f;

        public override void Activer(GameObject joueur)
        {
            // Activé sur le serveur ; JoueurReseau transmet l'effet au PC qui déplace ce joueur
            JoueurReseau reseau = joueur.GetComponent<JoueurReseau>();
            if (reseau != null)
            {
                reseau.Ralentir(multiplicateurVitesse, duree);
                Journal.Log("💀 Malédiction de lenteur !");
                return;
            }

            // Sans composant réseau (joueur de test hors réseau)
            var mouvement = joueur.GetComponent<BoomerangFPS.Player.PlayerMovement>();
            if (mouvement != null) mouvement.Ralentir(multiplicateurVitesse, duree);
        }
    }
}
