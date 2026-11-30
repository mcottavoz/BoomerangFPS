using UnityEngine;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Direction artistique de l'interface : couleurs communes et sprites générés par code
    /// (coins arrondis, cercle, dégradés). Aucun fichier image à importer.
    ///
    /// Concept Unity : un sprite "9-slice" (bordures) garde ses coins intacts quand on l'étire :
    /// seul le centre s'agrandit. Il faut alors Image.type = Sliced.
    /// </summary>
    public static class ThemeUI
    {
        // ─── Couleurs ───
        public static readonly Color Accent = new Color(1f, 0.58f, 0.16f);          // orange boomerang
        public static readonly Color AccentClair = new Color(1f, 0.74f, 0.38f);
        public static readonly Color Secondaire = new Color(0.22f, 0.25f, 0.32f);
        public static readonly Color Panneau = new Color(0.07f, 0.08f, 0.11f, 0.94f);
        public static readonly Color PanneauClair = new Color(0.13f, 0.15f, 0.2f, 0.95f);
        public static readonly Color Champ = new Color(0.04f, 0.05f, 0.07f, 0.9f);
        public static readonly Color TexteDoux = new Color(1f, 1f, 1f, 0.65f);
        public static readonly Color Succes = new Color(0.4f, 0.9f, 0.45f);
        public static readonly Color Erreur = new Color(1f, 0.45f, 0.45f);

        private static Sprite arrondi, arrondiPetit, cercle, anneau, degradeVertical, degradeHorizontal, vignette;

        /// <summary>Rectangle aux coins arrondis (rayon 16 px), à utiliser en Image.type = Sliced.</summary>
        public static Sprite Arrondi => arrondi != null ? arrondi : (arrondi = CreerArrondi(64, 16, 0f));

        /// <summary>Coins plus serrés (barres de vie, petits éléments).</summary>
        public static Sprite ArrondiPetit => arrondiPetit != null ? arrondiPetit : (arrondiPetit = CreerArrondi(32, 6, 0f));

        /// <summary>Disque plein.</summary>
        public static Sprite Cercle => cercle != null ? cercle : (cercle = CreerArrondi(64, 32, 0f, sliced: false));

        /// <summary>Cercle creux (anneau de sélection).</summary>
        public static Sprite Anneau => anneau != null ? anneau : (anneau = CreerArrondi(64, 32, 5f, sliced: false));

        /// <summary>Blanc opaque en bas → transparent en haut (à teinter).</summary>
        public static Sprite DegradeVertical => degradeVertical != null ? degradeVertical : (degradeVertical = CreerDegrade(true));

        /// <summary>Blanc opaque à gauche → transparent à droite (à teinter).</summary>
        public static Sprite DegradeHorizontal => degradeHorizontal != null ? degradeHorizontal : (degradeHorizontal = CreerDegrade(false));

        /// <summary>Bords sombres, centre transparent.</summary>
        public static Sprite Vignette => vignette != null ? vignette : (vignette = CreerVignette());

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        public static Color Eclaircir(Color c, float t) => Color.Lerp(c, Color.white, t);

        // ─────────────────────────────────────────────────────────
        //  GÉNÉRATION DES TEXTURES
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Rectangle arrondi anti-aliasé. epaisseur > 0 : seulement le contour.
        /// Distance signée à un rectangle arrondi (formule classique des "SDF").
        /// </summary>
        private static Sprite CreerArrondi(int taille, float rayon, float epaisseur, bool sliced = true)
        {
            var tex = new Texture2D(taille, taille, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ThemeUI_Arrondi",
            };
            float demi = taille / 2f;
            var pixels = new Color32[taille * taille];
            for (int y = 0; y < taille; y++)
            {
                for (int x = 0; x < taille; x++)
                {
                    // Distance au bord du rectangle arrondi (négatif = dedans)
                    float px = Mathf.Abs(x + 0.5f - demi) - (demi - rayon);
                    float py = Mathf.Abs(y + 0.5f - demi) - (demi - rayon);
                    float dehors = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude;
                    float d = dehors + Mathf.Min(Mathf.Max(px, py), 0f) - rayon;

                    float alpha = Mathf.Clamp01(0.5f - d);
                    if (epaisseur > 0f) alpha *= Mathf.Clamp01(0.5f + d + epaisseur);
                    pixels[y * taille + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            Vector4 bordure = sliced ? new Vector4(rayon + 1, rayon + 1, rayon + 1, rayon + 1) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, taille, taille), new Vector2(0.5f, 0.5f), 100f, 0,
                                 SpriteMeshType.FullRect, bordure);
        }

        private static Sprite CreerDegrade(bool vertical)
        {
            const int n = 128;
            var tex = new Texture2D(vertical ? 1 : n, vertical ? n : 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ThemeUI_Degrade",
            };
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float a = 1f - Mathf.SmoothStep(0f, 1f, t);
                var c = new Color(1, 1, 1, a);
                if (vertical) tex.SetPixel(0, i, c); else tex.SetPixel(i, 0, c);
            }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreerVignette()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ThemeUI_Vignette",
            };
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    tex.SetPixel(x, y, new Color(0, 0, 0, Mathf.SmoothStep(0.35f, 1f, d)));
                }
            }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
