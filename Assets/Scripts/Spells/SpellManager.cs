using System.Collections.Generic;
using UnityEngine;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Gère les 3 slots de spells du joueur (système FIFO).
    /// Les spells s'activent automatiquement au ramassage du livre.
    /// Si 3 spells déjà présents → retire le plus ancien automatiquement.
    /// </summary>
    public class SpellManager : MonoBehaviour
    {
        [Header("=== Configuration ===")]
        [SerializeField] private int maxSpells = 3;
        [SerializeField] private bool debug = true;

        // === Slots de spells ===
        private List<SpellBase> listeSpells = new List<SpellBase>();

        // === Événement pour l'UI ===
        public System.Action<List<SpellBase>> surChangementSpells;

        public List<SpellBase> SpellsActifs => listeSpells;

        /// <summary>
        /// Ajoute un spell et l'active immédiatement.
        /// Si 3 spells déjà présents → retire le plus ancien (FIFO).
        /// </summary>
        public void AjouterEtActiverSpell(SpellBase nouveauSpell)
        {
            string spellRemplace = null;

            // FIFO : retire le plus ancien si plein
            if (listeSpells.Count >= maxSpells)
            {
                SpellBase ancien = listeSpells[0];
                spellRemplace = ancien.nomSpell;
                ancien.Desactiver(gameObject);
                ancien.Reset();
                listeSpells.RemoveAt(0);

                if (debug)
                    Debug.Log($"📤 Spell retiré : {spellRemplace}");
            }

            // Clone + ajoute
            SpellBase clone = Instantiate(nouveauSpell);
            listeSpells.Add(clone);

            // Message feedback
            string message = spellRemplace != null
                ? $"✨ '{spellRemplace}' remplacé par '{clone.nomSpell}'"
                : $"✨ Spell obtenu : '{clone.nomSpell}'";
            Debug.Log(message);

            // === ACTIVATION IMMÉDIATE ===
            clone.TenterActiver(gameObject);

            // Notifie l'UI
            surChangementSpells?.Invoke(listeSpells);
        }
    }
}