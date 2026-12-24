using System;
using UnityEngine;

namespace BoomerangFPS.Game
{
    /// <summary>Une élimination, pour le fil des éliminations (kill feed).</summary>
    public struct InfosElimination
    {
        public string tueur;          // vide si personne (chute, piège...)
        public int couleurTueur;      // index dans ParametresJeu.Palette, -1 si ce n'est pas un joueur
        public string victime;
        public int couleurVictime;    // -1 si ce n'est pas un joueur (ennemi)
    }

    /// <summary>
    /// "Bus d'événements" entre le gameplay et l'interface.
    /// Le gameplay ANNONCE ce qui se passe (dégâts reçus, cible touchée, élimination...)
    /// sans savoir qui écoute. Le HUD s'abonne et affiche. Ainsi, aucun script de gameplay
    /// ne dépend de l'interface : on peut refaire le HUD sans toucher au jeu.
    /// </summary>
    public static class EvenementsJeu
    {
        /// <summary>Le joueur local a reçu des dégâts (position de la source, montant).</summary>
        public static event Action<Vector3, float> DegatsRecusLocal;

        /// <summary>Le joueur local a touché quelqu'un (vrai = la cible est éliminée).</summary>
        public static event Action<bool> ToucheLocal;

        /// <summary>Quelqu'un a été éliminé (diffusé à tous les joueurs).</summary>
        public static event Action<InfosElimination> Elimination;

        /// <summary>Grand message au centre de l'écran.</summary>
        public static event Action<string, Color> Annonce;

        /// <summary>Petit message sous le viseur (parade, rattrapage parfait, série...).</summary>
        public static event Action<string, Color> Combat;

        public static void SignalerCombat(string texte, Color couleur) => Combat?.Invoke(texte, couleur);
        public static void SignalerDegatsRecus(Vector3 source, float montant) => DegatsRecusLocal?.Invoke(source, montant);
        public static void SignalerTouche(bool elimine) => ToucheLocal?.Invoke(elimine);
        public static void SignalerElimination(InfosElimination infos) => Elimination?.Invoke(infos);
        public static void SignalerAnnonce(string texte, Color couleur) => Annonce?.Invoke(texte, couleur);

        // Les abonnés (le HUD) vivent tout le jeu : on vide seulement en entrant en Play
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques()
        {
            DegatsRecusLocal = null;
            ToucheLocal = null;
            Elimination = null;
            Annonce = null;
            Combat = null;
        }
    }
}
