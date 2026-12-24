using UnityEngine;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Composant temporaire ajouté au joueur quand le bouclier est actif.
    /// Intercepte les dégâts et se détruit après un coup.
    /// </summary>
    public class BouclierActif : MonoBehaviour
    {
        private Health health;
        private GameObject visuel;

        public void Activer(GameObject prefabVisuel)
        {
            health = GetComponent<Health>();
            if (health != null)
                health.surDegats.AddListener(SurDegats);

            if (prefabVisuel != null)
                visuel = Instantiate(prefabVisuel, transform);

            Debug.Log("🛡️ Bouclier en place !");
        }

        private void SurDegats(float pvRestants)
        {
            // Soigne les dégâts reçus (simule l'absorption)
            Health h = GetComponent<Health>();
            if (h != null) h.Soigner(999f); // soigne tout

            Debug.Log("🛡️ Coup absorbé par le bouclier !");
            BoomerangFPS.Game.SonsJeu.Jouer("BouclierCasse", transform.position);
            Desactiver();
        }

        private void Desactiver()
        {
            if (health != null)
                health.surDegats.RemoveListener(SurDegats);

            if (visuel != null)
                Destroy(visuel);

            Destroy(this);
        }
    }
}
