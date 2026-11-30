using UnityEngine;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Styles communs des affichages OnGUI provisoires (lobby, scores de partie).
    /// OnGUI = interface dessinée en code, sans rien configurer dans l'éditeur.
    /// Elle sera remplacée par le vrai HUD en Phase 3.
    /// </summary>
    public static class StyleGUI
    {
        private static GUIStyle texte, titre, grand, texteCentre, boite;

        /// <summary>Échelle selon la hauteur d'écran (pensé pour du 1080p).</summary>
        public static float Echelle => Mathf.Max(0.6f, Screen.height / 1080f);

        public static GUIStyle Texte => texte ??= Creer(20, FontStyle.Normal, TextAnchor.MiddleLeft);
        public static GUIStyle Titre => titre ??= Creer(26, FontStyle.Bold, TextAnchor.MiddleLeft);
        public static GUIStyle Grand => grand ??= Creer(44, FontStyle.Bold, TextAnchor.MiddleCenter);
        public static GUIStyle TexteCentre => texteCentre ??= Creer(22, FontStyle.Normal, TextAnchor.MiddleCenter);

        public static GUIStyle Boite
        {
            get
            {
                if (boite == null)
                {
                    boite = new GUIStyle(GUI.skin.box);
                    boite.normal.background = Texture(new Color(0f, 0f, 0f, 0.6f));
                }
                return boite;
            }
        }

        private static GUIStyle Creer(int taille, FontStyle style, TextAnchor alignement)
        {
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(taille * Echelle),
                fontStyle = style,
                alignment = alignement,
                richText = true,
            };
            s.normal.textColor = Color.white;
            return s;
        }

        /// <summary>Texte avec une ombre noire (lisible sur n'importe quel fond).</summary>
        public static void Ombre(Rect r, string contenu, GUIStyle style, Color couleur)
        {
            Color avant = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), contenu, style);
            style.normal.textColor = couleur;
            GUI.Label(r, contenu, style);
            style.normal.textColor = avant;
        }

        /// <summary>Petit carré de couleur (pastille du joueur).</summary>
        public static void Pastille(Rect r, Color couleur)
        {
            Color avant = GUI.color;
            GUI.color = couleur;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = avant;
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        private static Texture2D Texture(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
