using UnityEngine;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.Player;

namespace BoomerangFPS.Combat
{
    /// <summary>
    /// Commandes de combat du joueur local : parade, esquive et pouvoir (télékinésie).
    /// Ajouté tout seul au Player par JoueurReseau. Chez les autres joueurs, il n'affiche que le bouclier.
    /// </summary>
    [DisallowMultipleComponent]
    public class CombatJoueur : MonoBehaviour
    {
        private JoueurReseau joueur;
        private BoomerangLauncher lanceur;
        private PlayerMovement mouvement;
        private ApparencePersonnage apparence;
        private GameObject bouclier;
        private float prochaineParade, prochaineEsquive;

        /// <summary>Recharge de 0 (vient de servir) à 1 (prêt), pour le HUD.</summary>
        public float RatioParade => Ratio(prochaineParade, ReglesCombat.RechargeParade);
        public float RatioEsquive => Ratio(prochaineEsquive, ReglesCombat.RechargeEsquive);
        private static float Ratio(float prochaine, float duree) => Mathf.Clamp01(1f - (prochaine - Time.time) / duree);

        private void Awake()
        {
            joueur = GetComponent<JoueurReseau>();
            lanceur = GetComponent<BoomerangLauncher>();
            mouvement = GetComponent<PlayerMovement>();
        }

        private void Start() => apparence = GetComponent<ApparencePersonnage>();

        /// <summary>La parade vient de renvoyer un coup : elle est de nouveau prête.</summary>
        public void RechargerParade() => prochaineParade = 0f;

        private void Update()
        {
            MajBouclier();

            // Le lanceur est désactivé quand on est mort, en pause ou dans un menu : le reste du combat suit
            if (lanceur == null || !lanceur.enabled || !Reseau.EstControleIci(joueur) || !joueur.EstEnVie) return;
            InputManager entrees = InputManager.Instance;
            if (entrees == null) return;

            if (entrees.Parade.WasPressedThisFrame() && Time.time >= prochaineParade)
            {
                prochaineParade = Time.time + ReglesCombat.RechargeParade;
                lanceur.AnnulerCharge();
                apparence.JouerParade();
                joueur.DemanderParade();
            }

            if (entrees.Esquive.WasPressedThisFrame() && Time.time >= prochaineEsquive && mouvement.MultiplicateurVitesse > 0.1f)
            {
                prochaineEsquive = Time.time + ReglesCombat.RechargeEsquive;
                mouvement.Elancer(ReglesCombat.VitesseEsquive);
                apparence.JouerEsquive();
                joueur.DemanderEsquive();
            }

            if (entrees.Pouvoir.WasPressedThisFrame()) lanceur.DemanderRappel();
        }

        /// <summary>Plaques qui tournent autour du porteur. Pas affichées sur moi : elles boucheraient la vue (le HUD l'indique).</summary>
        private void MajBouclier()
        {
            bool visible = (joueur.Etats & EtatCombat.Bouclier) != 0 && joueur.EstEnVie && joueur != JoueurReseau.Local;
            if (visible && bouclier == null)
            {
                var source = Resources.Load<GameObject>("Effets/Bouclier");
                if (source == null) return;
                bouclier = AssembleurPersonnage.Poser(source, transform);
            }
            if (bouclier == null) return;
            if (bouclier.activeSelf != visible) bouclier.SetActive(visible);
            if (visible) bouclier.transform.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
        }
    }
}
