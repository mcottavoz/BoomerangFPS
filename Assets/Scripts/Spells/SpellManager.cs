using System.Collections.Generic;
using Mirror;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Gère les 3 slots de spells du joueur (système FIFO).
    /// Les spells s'activent automatiquement au ramassage du livre.
    /// Si 3 spells déjà présents → retire le plus ancien automatiquement.
    ///
    /// Réseau : le SERVEUR ramasse et active les spells. La liste est recopiée chez les clients
    /// sous forme de numéros (SyncList), pour que le HUD de chaque joueur affiche ses spells.
    /// </summary>
    public class SpellManager : NetworkBehaviour
    {
        [Header("=== Configuration ===")]
        [SerializeField] private int maxSpells = 3;
        [SerializeField] private bool debug = true;

        [Tooltip("Base des spells : sert à traduire les numéros reçus du réseau en spells")]
        [SerializeField] private SpellDatabase database;

        // === Slots de spells ===
        // Serveur : copies des spells (avec leur état). Client : les spells d'origine, pour l'affichage.
        private readonly List<SpellBase> listeSpells = new List<SpellBase>();

        // Concept Mirror : une SyncList est une liste que Mirror recopie chez tous les clients.
        private readonly SyncList<int> idsSpells = new SyncList<int>();

        // === Événement pour l'UI ===
        public System.Action<List<SpellBase>> surChangementSpells;

        /// <summary>Un spell vient d'être obtenu (sur tous les PC).</summary>
        public System.Action<SpellBase> surSpellObtenu;

        public List<SpellBase> SpellsActifs => listeSpells;

        public override void OnStartClient()
        {
            // Sur le serveur (et le host), la liste est tenue directement dans AjouterEtActiverSpell
            if (isServer) return;

            idsSpells.OnChange += SurListeReseauChangee;
            ReconstruireDepuisReseau();
        }

        public override void OnStopClient()
        {
            idsSpells.OnChange -= SurListeReseauChangee;
        }

        /// <summary>
        /// Ajoute un spell et l'active immédiatement (serveur uniquement).
        /// Si 3 spells déjà présents → retire le plus ancien (FIFO).
        /// </summary>
        public void AjouterEtActiverSpell(SpellBase nouveauSpell, SpellDatabase source = null)
        {
            if (!Reseau.AAutorite(this) || nouveauSpell == null) return;
            if (database == null) database = source;

            string spellRemplace = null;

            // Déjà possédé : on le renouvelle au lieu d'occuper deux cases. (Avec deux exemplaires, perdre le plus
            // ancien coupait aussi l'effet de l'autre.)
            for (int i = listeSpells.Count - 1; i >= 0; i--)
                if (listeSpells[i].GetType() == nouveauSpell.GetType()) Retirer(i);

            // FIFO : retire le plus ancien si plein
            if (listeSpells.Count >= maxSpells)
            {
                SpellBase ancien = listeSpells[0];
                spellRemplace = ancien.nomSpell;
                Retirer(0);

                if (debug)
                    Journal.Log($"📤 Spell retiré : {spellRemplace}");
            }

            // Clone + ajoute
            SpellBase clone = Instantiate(nouveauSpell);
            listeSpells.Add(clone);
            idsSpells.Add(database != null ? database.IndexDe(nouveauSpell) : -1);

            // Message feedback
            string message = spellRemplace != null
                ? $"✨ '{spellRemplace}' remplacé par '{clone.nomSpell}'"
                : $"✨ Spell obtenu : '{clone.nomSpell}'";
            Journal.Log(message);

            // === ACTIVATION IMMÉDIATE ===
            clone.TenterActiver(gameObject);

            // Notifie l'UI
            surChangementSpells?.Invoke(listeSpells);
            surSpellObtenu?.Invoke(clone);
        }

        /// <summary>Serveur : retire un spell et son effet.</summary>
        private void Retirer(int index)
        {
            SpellBase spell = listeSpells[index];
            spell.Desactiver(gameObject);
            listeSpells.RemoveAt(index);
            if (index < idsSpells.Count) idsSpells.RemoveAt(index);
            Destroy(spell); // c'est une copie créée au ramassage : sans ça, elle resterait en mémoire
        }

        /// <summary>Serveur : ce spell vient de servir (ex : bouclier cassé), sa case se libère.</summary>
        public void Consommer<T>() where T : SpellBase
        {
            for (int i = listeSpells.Count - 1; i >= 0; i--)
                if (listeSpells[i] is T) Retirer(i);
            surChangementSpells?.Invoke(listeSpells);
        }

        // ─────────────────────────────────────────────────────────
        //  CLIENT : reconstruit la liste à partir des numéros reçus
        // ─────────────────────────────────────────────────────────

        private void SurListeReseauChangee(SyncList<int>.Operation op, int index, int valeur)
        {
            ReconstruireDepuisReseau();
            if (op == SyncList<int>.Operation.OP_ADD && listeSpells.Count > 0) surSpellObtenu?.Invoke(listeSpells[listeSpells.Count - 1]);
        }

        private void ReconstruireDepuisReseau()
        {
            listeSpells.Clear();
            foreach (int id in idsSpells)
            {
                SpellBase spell = database != null ? database.ParIndex(id) : null;
                if (spell != null) listeSpells.Add(spell);
            }
            surChangementSpells?.Invoke(listeSpells);
        }

#if UNITY_EDITOR
        /// <summary>Utilisé par l'outil d'éditeur de la Phase 1.</summary>
        public void ConfigurerDatabase(SpellDatabase db) => database = db;
        public SpellDatabase Database => database;
#endif
    }
}
