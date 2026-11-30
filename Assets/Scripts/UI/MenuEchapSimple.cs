using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BoomerangFPS.Network;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Menu Échap des scènes sans menu pause (lobby, arènes) : Reprendre, Options, Quitter.
    /// Construit par code. Ne fige pas le temps (en multijoueur, la partie continue).
    /// </summary>
    public class MenuEchapSimple : MonoBehaviour
    {
        private bool ouvert;
        private GameObject racine;
        private RectTransform panneauPause;
        private RectTransform panneauOptions;
        private Text texteQuitter;

        private void LateUpdate()
        {
            var clavier = UnityEngine.InputSystem.Keyboard.current;
            if (clavier == null || !clavier.escapeKey.wasPressedThisFrame) return;

            // Échap dans les options : retour au menu pause
            if (ouvert && panneauOptions != null && panneauOptions.gameObject.activeSelf)
                MontrerOptions(false);
            else
                Afficher(!ouvert);
        }

        private void OnDisable()
        {
            if (ouvert) Afficher(false);
        }

        private void OnDestroy()
        {
            if (racine != null) Destroy(racine);
        }

        private void Afficher(bool afficher)
        {
            ouvert = afficher;
            if (afficher && racine == null) Construire();
            if (racine != null)
            {
                racine.SetActive(afficher);
                MontrerOptions(false);
                if (texteQuitter != null)
                    texteQuitter.text = NetworkServer.active && !NetworkManagerBoomerang.EstSolo
                        ? "Fermer la partie" : "Quitter vers le menu";
            }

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

        private void MontrerOptions(bool options)
        {
            if (panneauPause != null) panneauPause.gameObject.SetActive(!options);
            if (panneauOptions != null) panneauOptions.gameObject.SetActive(options);
        }

        private void Quitter()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            NetworkManagerBoomerang.Instance?.QuitterPartie();
        }

        // ─────────────────────────────────────────────────────────
        //  CONSTRUCTION
        // ─────────────────────────────────────────────────────────

        private void Construire()
        {
            AssurerEventSystem();

            racine = new GameObject("MenuEchap (auto)");
            var canvas = racine.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // au-dessus du HUD
            var scaler = racine.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            racine.AddComponent<GraphicRaycaster>();

            // Voile sombre sur le jeu
            var voile = new GameObject("Voile", typeof(RectTransform), typeof(Image));
            var rtV = (RectTransform)voile.transform;
            rtV.SetParent(racine.transform, false);
            rtV.anchorMin = Vector2.zero;
            rtV.anchorMax = Vector2.one;
            rtV.sizeDelta = Vector2.zero;
            voile.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.6f);

            panneauPause = ConstructeurUI.Panneau(racine.transform, "PanneauPause", new Vector2(480, 430));
            ConstructeurUI.Texte(panneauPause, "PAUSE", 40, FontStyle.Bold, TextAnchor.MiddleCenter, 60);
            Text info = ConstructeurUI.Texte(panneauPause, "", 18, FontStyle.Italic, TextAnchor.MiddleCenter, 26);
            info.color = ThemeUI.TexteDoux;
            info.text = NetworkManagerBoomerang.EstSolo ? "" : "La partie continue pendant ce temps !";
            ConstructeurUI.Espace(panneauPause, 4);
            ConstructeurUI.Bouton(panneauPause, "Reprendre", () => Afficher(false));
            ConstructeurUI.Bouton(panneauPause, "Options", () => MontrerOptions(true), principal: false);
            Button quitter = ConstructeurUI.BoutonColore(panneauPause, "Quitter", Quitter, new Color(0.55f, 0.18f, 0.2f));
            texteQuitter = quitter.GetComponentInChildren<Text>();

            panneauOptions = PanneauOptions.Construire(racine.transform, () => MontrerOptions(false));
            racine.SetActive(false);
        }

        /// <summary>Sans EventSystem, les clics sur l'interface ne sont pas détectés (scène générée, ex : Lobby).</summary>
        private static void AssurerEventSystem()
        {
            if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem (auto)", typeof(EventSystem),
                                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            // Suit la scène : détruit au changement de scène comme le reste
            go.transform.SetParent(null);
        }
    }
}
