using Mirror;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Menu Échap minimal pour les scènes sans menu pause (lobby, arènes de test) :
    /// "Retour au jeu" ou "Quitter vers le menu". Ne fige pas le temps (multijoueur).
    /// Affichage provisoire en OnGUI, remplacé en Phase 3.
    /// </summary>
    public class MenuEchapSimple : MonoBehaviour
    {
        private bool ouvert;

        private void LateUpdate()
        {
            var clavier = UnityEngine.InputSystem.Keyboard.current;
            if (clavier != null && clavier.escapeKey.wasPressedThisFrame)
                Afficher(!ouvert);
        }

        private void OnDisable()
        {
            if (ouvert) Afficher(false);
        }

        private void Afficher(bool afficher)
        {
            ouvert = afficher;
            Cursor.lockState = afficher ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = afficher;

            // Pendant le menu, la souris ne fait plus tourner la caméra ni lancer de boomerang
            JoueurReseau local = JoueurReseau.Local;
            if (local == null) return;
            var look = local.GetComponent<BoomerangFPS.Player.PlayerLook>();
            if (look != null) look.enabled = !afficher;
            var lanceur = local.GetComponent<BoomerangFPS.Boomerang.BoomerangLauncher>();
            if (lanceur != null) lanceur.enabled = !afficher;
        }

        private void OnGUI()
        {
            if (!ouvert) return;
            float e = StyleGUI.Echelle;

            Rect m = new Rect(Screen.width / 2f - 170 * e, Screen.height / 2f - 75 * e, 340 * e, 150 * e);
            GUI.Box(m, GUIContent.none, StyleGUI.Boite);

            if (GUI.Button(new Rect(m.x + 20 * e, m.y + 20 * e, m.width - 40 * e, 48 * e), "Retour au jeu"))
                Afficher(false);

            string quitter = NetworkServer.active && !NetworkManagerBoomerang.EstSolo
                ? "Fermer la partie (menu)" : "Quitter vers le menu";
            if (GUI.Button(new Rect(m.x + 20 * e, m.y + 82 * e, m.width - 40 * e, 48 * e), quitter))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                NetworkManagerBoomerang.Instance?.QuitterPartie();
            }
        }
    }
}
