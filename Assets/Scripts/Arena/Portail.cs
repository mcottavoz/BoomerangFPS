using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Téléporte le joueur (et le boomerang) vers un autre portail.
    /// Fonctionne par paire : Portail A ↔ Portail B.
    /// </summary>
    public class Portail : MonoBehaviour
    {
        [Header("=== Configuration ===")]
        [Tooltip("Le portail de sortie (l'autre portail de la paire)")]
        [SerializeField] private Portail portailSortie;

        [Tooltip("Cooldown entre 2 téléportations (évite le ping-pong)")]
        [SerializeField] private float cooldown = 1f;

        [Header("=== Visuel ===")]
        [SerializeField] private Color couleurPortail = Color.blue;

        private float derniereTeleportation = -999f;

        private void OnTriggerEnter(Collider other)
        {
            // Vérifie le cooldown
            if (Time.time - derniereTeleportation < cooldown) return;
            if (portailSortie == null) return;

            // Téléporte les joueurs et les boomerangs
            if (other.CompareTag("Player") || other.GetComponent<BoomerangFPS.Boomerang.BoomerangProjectile>() != null)
            {
                // Réseau : un joueur n'est téléporté que sur le PC qui le contrôle (c'est lui qui
                // envoie sa position aux autres). Un boomerang n'est déplacé que par le serveur.
                var joueur = other.GetComponent<BoomerangFPS.Network.JoueurReseau>();
                if (joueur != null && !BoomerangFPS.Network.Reseau.EstControleIci(joueur)) return;
                if (joueur == null && !BoomerangFPS.Network.Reseau.AAutorite()) return;

                // Téléporte à la position du portail de sortie
                CharacterController cc = other.GetComponent<CharacterController>();

                if (cc != null)
                {
                    // Pour les CharacterController, il faut le désactiver temporairement
                    cc.enabled = false;
                    other.transform.position = portailSortie.transform.position;
                    cc.enabled = true;
                }
                else
                {
                    other.transform.position = portailSortie.transform.position;

                    // Réinitialise le timer de grâce pour éviter un hit immédiat après TP
                    BoomerangFPS.Boomerang.BoomerangProjectile boom = other.GetComponent<BoomerangFPS.Boomerang.BoomerangProjectile>();
                    if (boom != null) boom.ResetTimerGrace();
                }

                // Active le cooldown sur le portail de sortie (évite le ping-pong)
                portailSortie.derniereTeleportation = Time.time;

                BoomerangFPS.Game.SonsJeu.Jouer("Portail", transform.position);
                BoomerangFPS.Game.SonsJeu.Jouer("Portail", portailSortie.transform.position);
                Journal.Log($"🌀 {other.name} téléporté !");
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = couleurPortail;
            Gizmos.DrawWireSphere(transform.position, 0.5f);

            if (portailSortie != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(transform.position, portailSortie.transform.position);
            }
        }
    }
}