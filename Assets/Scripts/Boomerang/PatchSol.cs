using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Patch au sol laissé par le boomerang (feu ou glace).
    /// Reste un certain temps et affecte les ennemis qui le touchent.
    /// </summary>
    public class PatchSol : MonoBehaviour
    {
        public enum TypePatch { Feu, Glace }

        [Header("=== Configuration ===")]
        [SerializeField] private TypePatch type = TypePatch.Feu;

        [Tooltip("Durée de vie du patch en secondes")]
        [SerializeField] private float dureeVie = 3f;

        [Tooltip("Dégâts par seconde (pour le feu)")]
        [SerializeField] private float degatsParSeconde = 25f;

        [Tooltip("Durée du gel (pour la glace)")]
        [SerializeField] private float dureeGel = 1.5f;

        // === État interne ===
        private GameObject proprietaire;
        private float tempsCreation;
        private HashSet<NavMeshAgent> agentsGeles = new HashSet<NavMeshAgent>();

        public TypePatch Type => type;

        public void Initialiser(TypePatch typePatch, GameObject lanceur)
        {
            type = typePatch;
            proprietaire = lanceur;
            tempsCreation = Time.time;

            // Auto-destruction après la durée de vie
            Destroy(gameObject, dureeVie);
        }

        private void OnTriggerStay(Collider other)
        {
            // Ignore le lanceur
            if (other.gameObject == proprietaire) return;

            // Vérifie que c'est damageable
            IDamageable cible = other.GetComponent<IDamageable>();
            if (cible == null || !cible.EstEnVie) return;

            if (type == TypePatch.Feu)
            {
                // Dégâts continus
                cible.RecevoirDegats(degatsParSeconde * Time.deltaTime, proprietaire);
            }
            else if (type == TypePatch.Glace)
            {
                // Gèle l'ennemi
                NavMeshAgent agent = other.GetComponent<NavMeshAgent>();
                if (agent != null && !agentsGeles.Contains(agent))
                {
                    agentsGeles.Add(agent);
                    StartCoroutine(GelerAgent(agent));
                }
            }
        }

        private System.Collections.IEnumerator GelerAgent(NavMeshAgent agent)
        {
            agent.isStopped = true;
            yield return new WaitForSeconds(dureeGel);
            if (agent != null) agent.isStopped = false;
            agentsGeles.Remove(agent);
        }
    }
}