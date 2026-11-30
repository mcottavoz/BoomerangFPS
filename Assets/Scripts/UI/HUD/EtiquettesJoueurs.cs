using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BoomerangFPS.Network;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Pseudo et barre de vie au-dessus de chaque AUTRE joueur.
    /// Chaque étiquette est un petit Canvas "World Space" (placé dans le monde 3D),
    /// accroché au joueur, qui se tourne toujours vers la caméra (billboard).
    /// </summary>
    public class EtiquettesJoueurs : MonoBehaviour
    {
        [SerializeField] private float hauteur = 2.35f;
        [SerializeField] private float distanceMax = 45f;

        private class Etiquette
        {
            public GameObject racine;
            public Text nom;
            public RectTransform vie;
            public Image imageVie;
        }

        private readonly Dictionary<JoueurReseau, Etiquette> etiquettes = new Dictionary<JoueurReseau, Etiquette>();
        private readonly List<JoueurReseau> aRetirer = new List<JoueurReseau>();
        private Font police;

        private void Awake() => police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        private void OnDisable()
        {
            foreach (var e in etiquettes.Values)
                if (e.racine != null) e.racine.SetActive(false);
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;

            // Joueurs partis (ou changement de scène)
            aRetirer.Clear();
            foreach (var paire in etiquettes)
                if (paire.Key == null || paire.Value.racine == null) aRetirer.Add(paire.Key);
            foreach (var j in aRetirer) etiquettes.Remove(j);

            foreach (JoueurReseau j in JoueurReseau.Tous)
            {
                if (j == null || j == JoueurReseau.Local) continue;

                if (!etiquettes.TryGetValue(j, out Etiquette e))
                {
                    e = Creer(j);
                    etiquettes[j] = e;
                }

                Health h = j.Health;
                bool visible = cam != null && (h == null || h.EstEnVie)
                               && Vector3.Distance(cam.transform.position, j.transform.position) <= distanceMax;
                e.racine.SetActive(visible);
                if (!visible) continue;

                e.racine.transform.rotation = cam.transform.rotation; // face à la caméra
                e.nom.text = j.Pseudo;
                e.nom.color = j.Couleur;

                float ratio = h != null ? Mathf.Clamp01(h.RatioPv) : 1f;
                e.vie.anchorMax = new Vector2(ratio, 1f);
                e.imageVie.color = ratio > 0.5f ? new Color(0.35f, 0.9f, 0.4f) : ratio > 0.25f ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.25f, 0.25f);
            }
        }

        private Etiquette Creer(JoueurReseau j)
        {
            var racine = new GameObject("Etiquette", typeof(RectTransform));
            racine.transform.SetParent(j.transform, false);
            racine.transform.localPosition = new Vector3(0, hauteur, 0);
            racine.transform.localScale = Vector3.one * 0.01f; // 1 unité de canvas = 1 cm

            var canvas = racine.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)racine.transform).sizeDelta = new Vector2(200, 60);

            // Pseudo
            var goNom = new GameObject("Nom", typeof(RectTransform));
            var rtNom = (RectTransform)goNom.transform;
            rtNom.SetParent(racine.transform, false);
            rtNom.anchorMin = new Vector2(0, 0.45f);
            rtNom.anchorMax = new Vector2(1, 1);
            rtNom.sizeDelta = Vector2.zero;
            var nom = goNom.AddComponent<Text>();
            nom.font = police;
            nom.fontSize = 28;
            nom.fontStyle = FontStyle.Bold;
            nom.alignment = TextAnchor.MiddleCenter;
            nom.horizontalOverflow = HorizontalWrapMode.Overflow;
            goNom.AddComponent<Outline>().effectColor = Color.black;

            // Barre de vie
            var goFond = new GameObject("FondVie", typeof(RectTransform));
            var rtFond = (RectTransform)goFond.transform;
            rtFond.SetParent(racine.transform, false);
            rtFond.anchorMin = new Vector2(0.15f, 0.1f);
            rtFond.anchorMax = new Vector2(0.85f, 0.35f);
            rtFond.sizeDelta = Vector2.zero;
            goFond.AddComponent<Image>().color = new Color(0, 0, 0, 0.6f);

            var goVie = new GameObject("Vie", typeof(RectTransform));
            var rtVie = (RectTransform)goVie.transform;
            rtVie.SetParent(rtFond, false);
            rtVie.anchorMin = Vector2.zero;
            rtVie.anchorMax = Vector2.one;
            rtVie.sizeDelta = Vector2.zero;
            var img = goVie.AddComponent<Image>();

            return new Etiquette { racine = racine, nom = nom, vie = rtVie, imageVie = img };
        }
    }
}
