using System.Collections.Generic;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Patch au sol laissé par le boomerang (feu ou glace).
    /// Reste un certain temps et affecte ce qui le touche (sauf son lanceur).
    ///
    /// Réseau : le patch est un objet réseau (visible chez tous), mais ses effets
    /// (dégâts, gel) ne sont calculés que par le serveur.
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

        // === État interne (serveur) ===
        private GameObject proprietaire;
        private float tempsCreation;

        // Prochain moment où chaque cible pourra être regelée (évite de geler à chaque frame)
        private readonly Dictionary<GameObject, float> prochainGel = new Dictionary<GameObject, float>();

        public TypePatch Type => type;

        public void Initialiser(TypePatch typePatch, GameObject lanceur)
        {
            type = typePatch;
            proprietaire = lanceur;
            tempsCreation = Time.time;

            // Auto-destruction après la durée de vie.
            // Sur le serveur, Mirror retire aussi automatiquement l'objet chez les clients.
            Destroy(gameObject, dureeVie);
        }

        private void OnTriggerStay(Collider other)
        {
            if (!Reseau.AAutorite()) return;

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
                // Gèle la cible (ennemi OU joueur), une fois par durée de gel
                if (prochainGel.TryGetValue(other.gameObject, out float t) && Time.time < t) return;
                prochainGel[other.gameObject] = Time.time + dureeGel;
                BoomerangProjectile.GelerCible(other.gameObject, dureeGel);
            }
        }
    }
}
