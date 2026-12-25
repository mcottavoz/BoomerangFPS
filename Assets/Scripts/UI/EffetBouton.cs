using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Survol d'un bouton : il grossit un peu, s'éclaircit et peut glisser sur le côté.
    /// Concept Unity : les interfaces IPointerEnterHandler/IPointerExitHandler sont appelées
    /// par l'EventSystem quand la souris entre ou sort de l'élément.
    /// Utilise le temps non mis à l'échelle (unscaledDeltaTime) : fonctionne même en pause.
    /// </summary>
    public class EffetBouton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float echelleSurvol = 1.04f;
        public float glissementSurvol;      // en pixels, vers la droite (menu principal)
        public Graphic cibleCouleur;
        public Color couleurNormale = Color.white;
        public Color couleurSurvol = Color.white;
        public Graphic barreSurvol;         // optionnel : barre d'accent qui apparaît au survol

        private bool survol, appui;
        private float t;
        private Vector2 positionDepart;
        private bool positionConnue;
        private RectTransform rt;

        private void Awake() => rt = (RectTransform)transform;

        private void OnEnable()
        {
            survol = appui = false;
            t = 0f;
            Appliquer();
        }

        public void OnPointerEnter(PointerEventData e) { survol = true; Game.SonsJeu.Jouer2D("UISurvol", 0.4f); }
        public void OnPointerExit(PointerEventData e) { survol = false; appui = false; }
        public void OnPointerDown(PointerEventData e) { appui = true; Game.SonsJeu.Jouer2D("UIClic", 0.6f); }
        public void OnPointerUp(PointerEventData e) => appui = false;

        private void Update()
        {
            // La position est lue une fois le layout calculé (après la 1re frame)
            if (!positionConnue && glissementSurvol != 0f)
            {
                positionDepart = rt.anchoredPosition;
                positionConnue = true;
            }

            float cible = survol ? 1f : 0f;
            t = Mathf.MoveTowards(t, cible, Time.unscaledDeltaTime * 8f);
            Appliquer();
        }

        private void Appliquer()
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            float echelle = Mathf.Lerp(1f, echelleSurvol, e) * (appui ? 0.97f : 1f);
            transform.localScale = new Vector3(echelle, echelle, 1f);

            if (cibleCouleur != null) cibleCouleur.color = Color.Lerp(couleurNormale, couleurSurvol, e);
            if (barreSurvol != null)
            {
                Color c = barreSurvol.color;
                c.a = e;
                barreSurvol.color = c;
            }
            if (positionConnue && rt != null && glissementSurvol != 0f)
                rt.anchoredPosition = positionDepart + new Vector2(glissementSurvol * e, 0f);
        }
    }
}
