using UnityEngine;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Fiche d'une flaque au sol (feu ou glace) : ses réglages, posés sur le prefab.
    /// La logique et l'affichage sont dans ZonesAuSol, qui lit ces valeurs : le prefab n'est plus
    /// instancié à chaque flaque.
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

        public TypePatch Type => type;
        public float DureeVie => dureeVie;
        public float DegatsParSeconde => degatsParSeconde;
        public float DureeGel => dureeGel;
    }
}
