using System;
using Mirror;
using UnityEngine;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Composant réseau posé sur la racine du prefab Player.
    /// Il prévient le reste du jeu quand le joueur LOCAL (celui contrôlé sur ce PC) est prêt.
    ///
    /// Pourquoi : le joueur n'est plus posé dans la scène, il est créé par le NetworkManager
    /// quelques frames après le chargement. Les objets de la scène (HUD, écran de mort...)
    /// ne peuvent donc plus le référencer dans l'Inspector : ils s'abonnent à cet événement.
    /// </summary>
    [DisallowMultipleComponent]
    public class JoueurReseau : NetworkBehaviour
    {
        /// <summary>Le joueur contrôlé sur ce PC (null tant qu'il n'est pas apparu).</summary>
        public static JoueurReseau Local { get; private set; }

        /// <summary>Déclenché une fois, quand le joueur local vient d'apparaître.</summary>
        public static event Action<JoueurReseau> SurJoueurLocalPret;

        // Concept Mirror : appelé uniquement sur le PC qui contrôle ce joueur.
        public override void OnStartLocalPlayer()
        {
            Local = this;
            SurJoueurLocalPret?.Invoke(this);
        }

        public override void OnStopLocalPlayer()
        {
            if (Local == this) Local = null;
        }

        private void OnDestroy()
        {
            if (Local == this) Local = null;
        }

        // Remet les statiques à zéro à chaque Play, même si le "Domain Reload" est désactivé.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques()
        {
            Local = null;
            SurJoueurLocalPret = null;
        }
    }
}
