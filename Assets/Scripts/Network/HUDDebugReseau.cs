using Mirror;
using UnityEngine;
using BoomerangFPS.Player;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Mini-affichage de test pour les scènes sans vrai HUD (MultiScene) :
    /// PV du joueur local, nombre de joueurs, ping, message de mort.
    /// Dessiné avec OnGUI : aucune configuration dans l'éditeur. Remplacé par le vrai HUD en Phase 3.
    /// </summary>
    public class HUDDebugReseau : MonoBehaviour
    {
        private GUIStyle style;

        private void OnGUI()
        {
            JoueurReseau local = JoueurReseau.Local;
            if (local == null) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
                style.normal.textColor = Color.white;
            }

            Health h = local.Health;
            string pv = h != null ? $"PV : {Mathf.CeilToInt(h.PvActuels)} / {Mathf.CeilToInt(h.PvMax)}" : "PV : ?";
            string ping = NetworkServer.active ? "host" : $"{Mathf.RoundToInt((float)(NetworkTime.rtt * 1000))} ms";

            GUI.Label(new Rect(20, Screen.height - 90, 400, 30), pv, style);
            GUI.Label(new Rect(20, Screen.height - 60, 400, 30), $"Joueurs : {JoueurReseau.Tous.Count}   Ping : {ping}", style);

            // Viseur
            GUI.Label(new Rect(Screen.width / 2f - 5, Screen.height / 2f - 12, 20, 30), "+", style);

            PlayerDeath mort = local.GetComponent<PlayerDeath>();
            if (mort != null && mort.EstMort)
            {
                var grand = new GUIStyle(style) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
                grand.normal.textColor = new Color(1f, 0.3f, 0.3f);
                GUI.Label(new Rect(0, Screen.height / 2f - 80, Screen.width, 50), "Éliminé... réapparition imminente", grand);
            }
        }
    }
}
