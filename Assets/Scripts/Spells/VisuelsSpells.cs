using System;
using System.Collections.Generic;
using UnityEngine;

namespace BoomerangFPS.Spells
{
    /// <summary>Accessoires affichés sur un boomerang selon les spells actifs (cumulables, d'où les puissances de 2).</summary>
    [Flags]
    public enum SortsVisuels : byte { Aucun = 0, Feu = 1, Glace = 2, Chaos = 4, Explosif = 8, Multi = 16, Secondaire = 32 }

    /// <summary>
    /// Relie chaque spell à son livre 3D, à son son et à l'accessoire posé sur le boomerang.
    /// La clé est le nom de l'asset (ex : "Spell_BoomerangFeu"). Pour un nouveau spell, ajouter une ligne ici.
    /// </summary>
    public static class VisuelsSpells
    {
        private readonly struct Fiche
        {
            public readonly string Livre, Son;
            public readonly SortsVisuels Accessoire;
            public Fiche(string livre, SortsVisuels accessoire = SortsVisuels.Aucun, string son = null) { Livre = livre; Accessoire = accessoire; Son = son; }
        }

        private static readonly Dictionary<string, Fiche> Fiches = new Dictionary<string, Fiche>
        {
            { "Spell_BoomerangFeu",      new Fiche("Feu", SortsVisuels.Feu) },
            { "Spell_BoomerangExplosif", new Fiche("Explosif", SortsVisuels.Explosif) },
            { "Spell_Glace",             new Fiche("Glace", SortsVisuels.Glace) },
            { "Spell_MultiBoomerang",    new Fiche("Multi", SortsVisuels.Multi) },
            { "Spell_Telekinesie",       new Fiche("Telekinesie", son: "Telekinesie") },
            { "Spell_Bouclier",          new Fiche("Bouclier", son: "BouclierOn") },
            { "Spell_Inversion",         new Fiche("Inversion", son: "Malus") },
            { "Spell_Lenteur",           new Fiche("Lenteur", son: "Malus") },
        };

        // Un spell ramassé est une copie : Unity ajoute "(Clone)" à son nom
        private static bool Trouver(SpellBase spell, out Fiche fiche)
        {
            fiche = default;
            return spell != null && Fiches.TryGetValue(spell.name.Replace("(Clone)", "").Trim(), out fiche);
        }

        /// <summary>Modèle du livre (Resources/Livres), ou null : on garde alors l'ancien livre coloré.</summary>
        public static GameObject ChargerLivre(SpellBase spell) =>
            Trouver(spell, out Fiche f) ? Resources.Load<GameObject>("Livres/" + f.Livre) : null;

        /// <summary>Son joué quand un joueur reçoit ce spell (null = seulement le bruit du livre).</summary>
        public static string Son(SpellBase spell) => Trouver(spell, out Fiche f) ? f.Son : null;

        public static SortsVisuels Accessoires(List<SpellBase> spells)
        {
            SortsVisuels s = SortsVisuels.Aucun;
            if (spells != null)
                foreach (SpellBase spell in spells)
                    if (Trouver(spell, out Fiche f)) s |= f.Accessoire;
            return s;
        }
    }
}
