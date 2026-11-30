using UnityEngine;
using UnityEngine.UI;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Petites briques communes aux éléments du HUD (HUDJeu, HUDLobby) :
    /// rectangles ancrés, images, panneaux arrondis, textes avec contour.
    /// Rien ici n'attrape la souris (raycastTarget = false) : le HUD ne bloque jamais les clics.
    /// </summary>
    public static class HUDOutils
    {
        /// <summary>Crée un RectTransform ancré (ancres min/max, position, taille).</summary>
        public static RectTransform Rect(string nom, Transform parent, Vector2 ancreMin, Vector2 ancreMax, Vector2 position, Vector2 taille)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = ancreMin;
            rt.anchorMax = ancreMax;
            rt.pivot = new Vector2(ancreMin.x == ancreMax.x ? ancreMin.x : 0.5f, ancreMin.y == ancreMax.y ? ancreMin.y : 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = taille;
            return rt;
        }

        public static Image Img(RectTransform rt, Color couleur)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = couleur;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Fond arrondi (grand rayon) pour un bloc du HUD.</summary>
        public static Image Panneau(RectTransform rt, Color couleur)
        {
            Image img = Img(rt, couleur);
            img.sprite = ThemeUI.Arrondi;
            img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Fond arrondi serré (barres).</summary>
        public static Image Barre(RectTransform rt, Color couleur)
        {
            Image img = Img(rt, couleur);
            img.sprite = ThemeUI.ArrondiPetit;
            img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Fin liseré orange en haut d'un bloc (rappel du menu).</summary>
        public static void Lisere(RectTransform bloc)
        {
            RectTransform l = Rect("Lisere", bloc, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -1), new Vector2(-36, 4));
            Barre(l, ThemeUI.Accent);
        }

        public static Text Txt(RectTransform rt, string contenu, int taille, TextAnchor alignement, FontStyle style = FontStyle.Normal)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = ConstructeurUI.Police;
            t.text = contenu;
            t.fontSize = taille;
            t.fontStyle = style;
            t.alignment = alignement;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            rt.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            return t;
        }
    }
}
