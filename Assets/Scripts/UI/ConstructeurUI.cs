using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Crée des éléments d'interface (uGUI) par code : panneaux, boutons, curseurs, champs texte...
    /// Les panneaux utilisent un VerticalLayoutGroup : les éléments se rangent tout seuls l'un sous l'autre,
    /// sans placer quoi que ce soit à la main dans l'éditeur.
    /// Le style (coins arrondis, couleurs, survol animé) vient de ThemeUI.
    /// </summary>
    public static class ConstructeurUI
    {
        public static Color CouleurPanneau => ThemeUI.Panneau;
        public static Color CouleurBouton => ThemeUI.Accent;
        public static Color CouleurBoutonSecondaire => ThemeUI.Secondaire;
        public static readonly Color CouleurTexte = Color.white;

        private static Font police;
        public static Font Police => police != null ? police : (police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        private static DefaultControls.Resources Ressources => new DefaultControls.Resources();

        // ─────────────────────────────────────────────────────────
        //  CONTENEURS
        // ─────────────────────────────────────────────────────────

        /// <summary>Panneau centré, arrondi, avec rangement vertical automatique et apparition animée.</summary>
        public static RectTransform Panneau(Transform parent, string nom, Vector2 taille)
        {
            var go = new GameObject(nom, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = taille;

            Habiller(go.GetComponent<Image>(), ThemeUI.Arrondi, CouleurPanneau);
            go.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);

            // Liseré d'accent en haut du panneau
            var lisere = new GameObject("Lisere", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var rtL = (RectTransform)lisere.transform;
            rtL.SetParent(rt, false);
            rtL.anchorMin = new Vector2(0, 1);
            rtL.anchorMax = new Vector2(1, 1);
            rtL.pivot = new Vector2(0.5f, 1);
            rtL.sizeDelta = new Vector2(-40, 4);
            rtL.anchoredPosition = new Vector2(0, -1);
            lisere.GetComponent<LayoutElement>().ignoreLayout = true;
            Habiller(lisere.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.Accent);

            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(36, 36, 28, 28);
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            go.AddComponent<ApparitionPanneau>().decalageDepart = new Vector2(0, -16);
            return rt;
        }

        /// <summary>Ligne horizontale pour mettre plusieurs éléments côte à côte.</summary>
        public static RectTransform Ligne(Transform parent, float hauteur = 44)
        {
            var go = new GameObject("Ligne", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 10;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            go.GetComponent<LayoutElement>().preferredHeight = hauteur;
            return (RectTransform)go.transform;
        }

        /// <summary>Espace vide (pour aérer un panneau).</summary>
        public static void Espace(Transform parent, float hauteur)
        {
            var go = new GameObject("Espace", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = hauteur;
        }

        /// <summary>Petit titre de section en majuscules, couleur atténuée, avec un trait.</summary>
        public static Text Section(Transform parent, string titre)
        {
            Text t = Texte(parent, titre.ToUpperInvariant(), 16, FontStyle.Bold, TextAnchor.LowerLeft, 26);
            t.color = ThemeUI.AccentClair;
            Separateur(parent);
            return t;
        }

        public static void Separateur(Transform parent)
        {
            var go = new GameObject("Separateur", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.08f);
            go.GetComponent<Image>().raycastTarget = false;
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = 2;
        }

        // ─────────────────────────────────────────────────────────
        //  ÉLÉMENTS
        // ─────────────────────────────────────────────────────────

        public static Text Texte(Transform parent, string contenu, int taille = 22, FontStyle style = FontStyle.Normal,
                                 TextAnchor alignement = TextAnchor.MiddleCenter, float hauteur = 36)
        {
            GameObject go = DefaultControls.CreateText(Ressources);
            go.name = "Texte";
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.text = contenu;
            t.font = Police;
            t.fontSize = taille;
            t.fontStyle = style;
            t.alignment = alignement;
            t.color = CouleurTexte;
            t.supportRichText = true;
            t.raycastTarget = false;
            Hauteur(go, hauteur);
            return t;
        }

        /// <summary>Bouton arrondi. principal = orange ; sinon gris. Survol animé.</summary>
        public static Button Bouton(Transform parent, string libelle, UnityAction action, bool principal = true, float hauteur = 52)
        {
            Color fond = principal ? CouleurBouton : CouleurBoutonSecondaire;
            return BoutonColore(parent, libelle, action, fond, hauteur);
        }

        public static Button BoutonColore(Transform parent, string libelle, UnityAction action, Color fond, float hauteur = 52, int taillePolice = 22)
        {
            GameObject go = DefaultControls.CreateButton(Ressources);
            go.name = "Bouton " + libelle;
            go.transform.SetParent(parent, false);

            Image img = go.GetComponent<Image>();
            Habiller(img, ThemeUI.Arrondi, Color.white);
            go.AddComponent<Shadow>().effectDistance = new Vector2(0, -3);

            Text t = go.GetComponentInChildren<Text>();
            t.text = libelle;
            t.font = Police;
            t.fontSize = taillePolice;
            t.fontStyle = FontStyle.Bold;
            t.color = CouleurTexte;
            t.supportRichText = true;
            t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.35f);

            Button b = go.GetComponent<Button>();
            // Les couleurs du survol sont gérées par EffetBouton (transition douce) : on coupe celles du Button
            ColorBlock cb = b.colors;
            cb.normalColor = cb.highlightedColor = cb.selectedColor = cb.pressedColor = Color.white;
            cb.disabledColor = new Color(1, 1, 1, 0.4f);
            b.colors = cb;
            b.onClick.AddListener(action);

            var effet = go.AddComponent<EffetBouton>();
            effet.cibleCouleur = img;
            effet.couleurNormale = fond;
            effet.couleurSurvol = ThemeUI.Eclaircir(fond, 0.18f);
            img.color = fond;

            Hauteur(go, hauteur);
            return b;
        }

        /// <summary>Curseur avec son libellé et sa valeur affichée.</summary>
        public static Slider Curseur(Transform parent, string libelle, float min, float max, float valeur,
                                     Action<float> changement, Func<float, string> format = null)
        {
            RectTransform ligne = Ligne(parent, 40);
            Text titre = Texte(ligne, "", 21, FontStyle.Normal, TextAnchor.MiddleLeft);
            void MajTitre(float v) => titre.text = $"{libelle}   <color=#{ThemeUI.Hex(ThemeUI.AccentClair)}><b>{(format != null ? format(v) : v.ToString("0.00"))}</b></color>";

            GameObject go = DefaultControls.CreateSlider(Ressources);
            go.transform.SetParent(ligne, false);
            StylerCurseur(go);

            Slider s = go.GetComponent<Slider>();
            s.minValue = min;
            s.maxValue = max;
            s.value = valeur;
            MajTitre(valeur);
            s.onValueChanged.AddListener(v => { MajTitre(v); changement(v); });
            return s;
        }

        public static Toggle Case(Transform parent, string libelle, bool valeur, Action<bool> changement)
        {
            GameObject go = DefaultControls.CreateToggle(Ressources);
            go.transform.SetParent(parent, false);
            Text t = go.GetComponentInChildren<Text>();
            t.text = libelle;
            t.font = Police;
            t.fontSize = 21;
            t.color = CouleurTexte;

            // Case plus grande et arrondie
            Transform fond = go.transform.Find("Background");
            if (fond != null)
            {
                var rtF = (RectTransform)fond;
                rtF.sizeDelta = new Vector2(26, 26);
                rtF.anchoredPosition = new Vector2(13, -13);
                Habiller(fond.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.Champ);
                Transform coche = fond.Find("Checkmark");
                if (coche != null)
                {
                    var rtC = (RectTransform)coche;
                    rtC.anchorMin = Vector2.zero;
                    rtC.anchorMax = Vector2.one;
                    rtC.sizeDelta = new Vector2(-8, -8);
                    rtC.anchoredPosition = Vector2.zero;
                    Habiller(coche.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.Accent);
                }
            }
            var rtT = (RectTransform)t.transform;
            rtT.offsetMin = new Vector2(36, rtT.offsetMin.y);

            Toggle tg = go.GetComponent<Toggle>();
            tg.isOn = valeur;
            tg.onValueChanged.AddListener(v => changement(v));
            Hauteur(go, 34);
            return tg;
        }

        public static Dropdown Liste(Transform parent, string libelle, List<string> options, int valeur, Action<int> changement)
        {
            // Sans libellé, la liste est posée directement dans le parent (ex : une ligne existante)
            Transform ligne = parent;
            if (!string.IsNullOrEmpty(libelle))
            {
                ligne = Ligne(parent, 40);
                Texte(ligne, libelle, 21, FontStyle.Normal, TextAnchor.MiddleLeft);
            }

            GameObject go = DefaultControls.CreateDropdown(Ressources);
            go.transform.SetParent(ligne, false);
            foreach (Text t in go.GetComponentsInChildren<Text>(true))
            {
                t.font = Police;
                t.fontSize = 19;
                t.color = CouleurTexte;
            }
            Habiller(go.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.Champ);

            // Liste déroulante : fond sombre, éléments survolés en orange
            Transform modele = go.transform.Find("Template");
            if (modele != null)
            {
                Habiller(modele.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.PanneauClair);
                foreach (Toggle item in modele.GetComponentsInChildren<Toggle>(true))
                {
                    Transform fondItem = item.transform.Find("Item Background");
                    if (fondItem != null) fondItem.GetComponent<Image>().color = ThemeUI.PanneauClair;
                    ColorBlock cb = item.colors;
                    cb.highlightedColor = ThemeUI.Accent;
                    cb.selectedColor = ThemeUI.Secondaire;
                    item.colors = cb;
                    Transform coche = item.transform.Find("Item Checkmark");
                    if (coche != null) coche.GetComponent<Image>().color = ThemeUI.Accent;
                }
                Transform barre = modele.Find("Scrollbar");
                if (barre != null) barre.GetComponent<Image>().color = ThemeUI.Champ;
            }
            Transform fleche = go.transform.Find("Arrow");
            if (fleche != null) fleche.GetComponent<Image>().color = ThemeUI.AccentClair;

            Dropdown d = go.GetComponent<Dropdown>();
            d.ClearOptions();
            d.AddOptions(options);
            d.value = valeur;
            d.onValueChanged.AddListener(v => changement(v));
            return d;
        }

        public static InputField Champ(Transform parent, string valeur, string indice, int longueurMax = 0)
        {
            GameObject go = DefaultControls.CreateInputField(Ressources);
            go.transform.SetParent(parent, false);
            Habiller(go.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.Champ);
            go.AddComponent<Outline>().effectColor = new Color(1, 1, 1, 0.08f);

            InputField champ = go.GetComponent<InputField>();
            foreach (Text t in go.GetComponentsInChildren<Text>(true))
            {
                t.font = Police;
                t.fontSize = 21;
                t.alignment = TextAnchor.MiddleLeft;
                var rtT = (RectTransform)t.transform;
                rtT.offsetMin = new Vector2(14, rtT.offsetMin.y);
            }
            champ.textComponent.color = CouleurTexte;
            champ.caretColor = ThemeUI.Accent;
            champ.customCaretColor = true;
            champ.selectionColor = new Color(ThemeUI.Accent.r, ThemeUI.Accent.g, ThemeUI.Accent.b, 0.4f);
            champ.text = valeur;
            champ.characterLimit = longueurMax;
            if (champ.placeholder is Text placeholder)
            {
                placeholder.text = indice;
                placeholder.color = new Color(1, 1, 1, 0.3f);
            }
            Hauteur(go, 44);
            return champ;
        }

        /// <summary>Pastille ronde de couleur (choix de la couleur du joueur), avec un anneau de sélection.</summary>
        public static Button Pastille(Transform parent, Color couleur, UnityAction action)
        {
            var go = new GameObject("Couleur", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 40;
            le.flexibleWidth = 0;

            Image img = go.GetComponent<Image>();
            img.sprite = ThemeUI.Cercle;
            img.color = couleur;
            img.preserveAspect = true;

            var anneau = new GameObject("Anneau", typeof(RectTransform), typeof(Image));
            var rtA = (RectTransform)anneau.transform;
            rtA.SetParent(go.transform, false);
            rtA.anchorMin = Vector2.zero;
            rtA.anchorMax = Vector2.one;
            rtA.sizeDelta = new Vector2(12, 12);
            Image imgA = anneau.GetComponent<Image>();
            imgA.sprite = ThemeUI.Anneau;
            imgA.preserveAspect = true;
            imgA.raycastTarget = false;
            imgA.enabled = false;

            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(action);
            go.AddComponent<EffetBouton>().echelleSurvol = 1.15f;
            return b;
        }

        /// <summary>Affiche ou cache l'anneau de sélection d'une pastille.</summary>
        public static void SelectionnerPastille(Button pastille, bool selectionnee)
        {
            Transform anneau = pastille.transform.Find("Anneau");
            if (anneau != null) anneau.GetComponent<Image>().enabled = selectionnee;
        }

        // ─────────────────────────────────────────────────────────
        //  STYLE
        // ─────────────────────────────────────────────────────────

        /// <summary>Applique un sprite arrondi (9-slice) et une couleur à une Image.</summary>
        public static void Habiller(Image img, Sprite sprite, Color couleur)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = couleur;
        }

        private static void StylerCurseur(GameObject slider)
        {
            Transform fond = slider.transform.Find("Background");
            if (fond != null) Habiller(fond.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.Champ);

            Transform remplissage = slider.transform.Find("Fill Area/Fill");
            if (remplissage != null) Habiller(remplissage.GetComponent<Image>(), ThemeUI.ArrondiPetit, ThemeUI.Accent);

            Transform poignee = slider.transform.Find("Handle Slide Area/Handle");
            if (poignee != null)
            {
                Image img = poignee.GetComponent<Image>();
                img.sprite = ThemeUI.Cercle;
                img.type = Image.Type.Simple;
                img.color = Color.white;
                ((RectTransform)poignee).sizeDelta = new Vector2(24, 0);
            }
        }

        public static void Hauteur(GameObject go, float hauteur)
        {
            if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
            le.preferredHeight = hauteur;
            le.minHeight = hauteur;
        }
    }
}
