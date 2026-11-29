using UnityEngine;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Base de données de tous les spells disponibles dans le jeu.
    /// Définit les probabilités d'apparition de chaque spell.
    /// ScriptableObject → configurable dans l'Inspector sans toucher au code.
    /// </summary>
    [CreateAssetMenu(menuName = "BoomerangFPS/SpellDatabase")]
    public class SpellDatabase : ScriptableObject
    {
        [System.Serializable]
        public struct EntreeSpell
        {
            public SpellBase spell;
            [Range(0f, 100f)]
            [Tooltip("Probabilité relative d'apparition")]
            public float poids;
        }

        [Header("=== Spells Positifs (80%) ===")]
        public EntreeSpell[] spellsPositifs;

        [Header("=== Spells Négatifs (20%) ===")]
        public EntreeSpell[] spellsNegatifs;

        [Header("=== Répartition ===")]
        [Range(0f, 100f)]
        [Tooltip("Probabilité de tomber sur un spell positif")]
        public float probabilitePositif = 80f;

        // ─────────────────────────────────────────────────────────
        //  IDENTIFIANTS RÉSEAU
        //  On ne peut pas envoyer un ScriptableObject sur le réseau : on envoie son numéro.
        //  Numérotation : les positifs d'abord, puis les négatifs (même ordre sur tous les PC).
        // ─────────────────────────────────────────────────────────

        /// <summary>Numéro d'un spell dans cette base (-1 s'il n'y est pas).</summary>
        public int IndexDe(SpellBase spell)
        {
            if (spell == null) return -1;

            int n = spellsPositifs != null ? spellsPositifs.Length : 0;
            for (int i = 0; i < n; i++)
                if (spellsPositifs[i].spell == spell) return i;

            if (spellsNegatifs != null)
                for (int i = 0; i < spellsNegatifs.Length; i++)
                    if (spellsNegatifs[i].spell == spell) return n + i;

            return -1;
        }

        /// <summary>Spell correspondant à un numéro (null si invalide).</summary>
        public SpellBase ParIndex(int index)
        {
            if (index < 0) return null;

            int n = spellsPositifs != null ? spellsPositifs.Length : 0;
            if (index < n) return spellsPositifs[index].spell;

            index -= n;
            if (spellsNegatifs != null && index < spellsNegatifs.Length) return spellsNegatifs[index].spell;

            return null;
        }

        /// <summary>
        /// Retourne un spell aléatoire selon les probabilités définies.
        /// </summary>
        public SpellBase ObtenirSpellAleatoire()
        {
            // Détermine si positif ou négatif
            bool estPositif = Random.Range(0f, 100f) <= probabilitePositif;
            EntreeSpell[] pool = estPositif ? spellsPositifs : spellsNegatifs;

            if (pool == null || pool.Length == 0)
            {
                Debug.LogWarning("SpellDatabase : pool vide !");
                return null;
            }

            // Calcule le poids total
            float poidsTotal = 0f;
            foreach (EntreeSpell e in pool)
                poidsTotal += e.poids;

            // Tire au sort selon les poids
            float tirage = Random.Range(0f, poidsTotal);
            float cumul = 0f;

            foreach (EntreeSpell e in pool)
            {
                cumul += e.poids;
                if (tirage <= cumul)
                    return e.spell;
            }

            return pool[pool.Length - 1].spell;
        }
    }
}
