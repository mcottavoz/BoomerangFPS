using UnityEngine;
using System.Collections;
using BoomerangFPS.Player;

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
            PlayerMovement mouvement = joueur.GetComponent<PlayerMovement>();
            if (mouvement != null)
            {
                mouvement.StartCoroutine(AppliquerLenteur(mouvement));
                Debug.Log("💀 Malédiction de lenteur !");
            }
        }

        private IEnumerator AppliquerLenteur(PlayerMovement mouvement)
        {
            float vitesseOriginale = mouvement.VitesseMarche;
            mouvement.VitesseMarche = vitesseOriginale * multiplicateurVitesse;

            yield return new WaitForSeconds(duree);

            mouvement.VitesseMarche = vitesseOriginale;
            Debug.Log("💀 Lenteur dissipée !");
        }
    }
}
