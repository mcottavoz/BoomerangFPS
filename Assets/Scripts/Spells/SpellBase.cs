using UnityEngine;

namespace BoomerangFPS.Spells
{
    public enum TypeSpell { Positif, Negatif }

    /// <summary>
    /// Classe de base pour tous les spells.
    /// Chaque spell hérite de cette classe et implémente Activer().
    /// </summary>
    public abstract class SpellBase : ScriptableObject
    {
        [Header("=== Identité ===")]
        public string nomSpell = "Spell";
        public string description = "Description du spell";
        public Sprite icone;
        public TypeSpell type = TypeSpell.Positif;
        public Color couleur = Color.white;

        [Header("=== Cooldown ===")]
        public float cooldown = 5f;

        [Header("=== Durée d'effet ===")]
        [Tooltip("0 = instantané")]
        public float dureeEffet = 0f;

        // === État runtime (non sérialisé) ===
        [System.NonSerialized] public float dernierUtilisation = -999f;
        [System.NonSerialized] public bool estActif = false;

        public bool EstPret => Time.time - dernierUtilisation >= cooldown;
        public float RatioCooldown => Mathf.Clamp01(
            (Time.time - dernierUtilisation) / cooldown
        );

        /// <summary>
        /// Tente d'activer le spell.
        /// </summary>
        public void TenterActiver(GameObject joueur)
        {
            if (!EstPret)
            {
                Journal.Log($"⏳ {nomSpell} en cooldown ({RatioCooldown:P0})");
                return;
            }

            dernierUtilisation = Time.time;
            estActif = true;

            Activer(joueur);
        }

        /// <summary>
        /// Logique d'activation — à implémenter dans chaque spell.
        /// </summary>
        public abstract void Activer(GameObject joueur);

        /// <summary>
        /// Appelé quand la durée d'effet est écoulée ou quand le spell est retiré.
        /// </summary>
        public virtual void Desactiver(GameObject joueur)
        {
            estActif = false;
        }

        /// <summary>
        /// Reset l'état runtime du spell (utile quand il est retiré de l'inventaire).
        /// </summary>
        public void Reset()
        {
            dernierUtilisation = -999f;
            estActif = false;
        }
    }
}