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
    /// </summary>
    public static class ConstructeurUI
    {
        public static readonly Color CouleurPanneau = new Color(0.08f, 0.09f, 0.12f, 0.92f);
        public static readonly Color CouleurBouton = new Color(0.95f, 0.55f, 0.15f);
        public static readonly Color CouleurBoutonSecondaire = new Color(0.25f, 0.27f, 0.32f);
        public static readonly Color CouleurTexte = Color.white;

        private static Font police;
        private static Font Police => police != null ? police : (police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        private static DefaultControls.Resources Ressources => new DefaultControls.Resources();

        /// <summary>Panneau centré, avec rangement vertical automatique.</summary>
        public static RectTransform Panneau(Transform parent, string nom, Vector2 taille)
        {
            var go = new GameObject(nom, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = taille;

            go.GetComponent<Image>().color = CouleurPanneau;

            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(30, 30, 24, 24);
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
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
            Hauteur(go, hauteur);
            return t;
        }

        public static Button Bouton(Transform parent, string libelle, UnityAction action, bool principal = true, float hauteur = 52)
        {
            GameObject go = DefaultControls.CreateButton(Ressources);
            go.name = "Bouton " + libelle;
            go.transform.SetParent(parent, false);

            go.GetComponent<Image>().color = principal ? CouleurBouton : CouleurBoutonSecondaire;
            Text t = go.GetComponentInChildren<Text>();
            t.text = libelle;
            t.font = Police;
            t.fontSize = 24;
            t.fontStyle = FontStyle.Bold;
            t.color = CouleurTexte;

            Button b = go.GetComponent<Button>();
            b.onClick.AddListener(action);
            Hauteur(go, hauteur);
            return b;
        }

        /// <summary>Curseur avec son libellé et sa valeur affichée.</summary>
        public static Slider Curseur(Transform parent, string libelle, float min, float max, float valeur,
                                     Action<float> changement, Func<float, string> format = null)
        {
            RectTransform ligne = Ligne(parent, 40);
            Text titre = Texte(ligne, "", 22, FontStyle.Normal, TextAnchor.MiddleLeft);
            void MajTitre(float v) => titre.text = $"{libelle} : <b>{(format != null ? format(v) : v.ToString("0.00"))}</b>";

            GameObject go = DefaultControls.CreateSlider(Ressources);
            go.transform.SetParent(ligne, false);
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
            t.fontSize = 22;
            t.color = CouleurTexte;
            Toggle tg = go.GetComponent<Toggle>();
            tg.isOn = valeur;
            tg.onValueChanged.AddListener(v => changement(v));
            Hauteur(go, 34);
            return tg;
        }

        public static Dropdown Liste(Transform parent, string libelle, List<string> options, int valeur, Action<int> changement)
        {
            RectTransform ligne = Ligne(parent, 40);
            Texte(ligne, libelle, 22, FontStyle.Normal, TextAnchor.MiddleLeft);

            GameObject go = DefaultControls.CreateDropdown(Ressources);
            go.transform.SetParent(ligne, false);
            foreach (Text t in go.GetComponentsInChildren<Text>(true)) { t.font = Police; t.fontSize = 20; }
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
            foreach (Text t in go.GetComponentsInChildren<Text>(true)) { t.font = Police; t.fontSize = 22; }
            InputField champ = go.GetComponent<InputField>();
            champ.text = valeur;
            champ.characterLimit = longueurMax;
            Text placeholder = champ.placeholder as Text;
            if (placeholder != null) placeholder.text = indice;
            Hauteur(go, 44);
            return champ;
        }

        /// <summary>Bouton carré de couleur (choix de la couleur du joueur).</summary>
        public static Button Pastille(Transform parent, Color couleur, UnityAction action)
        {
            GameObject go = DefaultControls.CreateButton(Ressources);
            go.name = "Couleur";
            go.transform.SetParent(parent, false);
            UnityEngine.Object.Destroy(go.GetComponentInChildren<Text>().gameObject);
            go.GetComponent<Image>().color = couleur;
            Button b = go.GetComponent<Button>();
            b.onClick.AddListener(action);
            return b;
        }

        private static void Hauteur(GameObject go, float hauteur)
        {
            if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
            le.preferredHeight = hauteur;
            le.minHeight = hauteur;
        }
    }
}
