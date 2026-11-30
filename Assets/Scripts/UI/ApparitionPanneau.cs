using UnityEngine;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Apparition douce d'un panneau à chaque activation : fondu + léger zoom.
    /// Concept Unity : un CanvasGroup règle la transparence de tout un groupe d'éléments d'un coup.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ApparitionPanneau : MonoBehaviour
    {
        public float duree = 0.18f;
        public float echelleDepart = 0.96f;
        public Vector2 decalageDepart = Vector2.zero;

        private CanvasGroup groupe;
        private float debut;
        private RectTransform rt;
        private Vector2 positionFinale;
        private bool positionConnue;

        private void Awake()
        {
            groupe = GetComponent<CanvasGroup>();
            rt = (RectTransform)transform;
        }

        private void OnEnable()
        {
            debut = Time.unscaledTime;
            if (!positionConnue)
            {
                positionFinale = rt.anchoredPosition;
                positionConnue = true;
            }
            Appliquer(0f);
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - debut) / duree);
            Appliquer(t);
        }

        private void Appliquer(float t)
        {
            float e = 1f - (1f - t) * (1f - t); // "ease out" : rapide puis doux
            groupe.alpha = e;
            float s = Mathf.Lerp(echelleDepart, 1f, e);
            transform.localScale = new Vector3(s, s, 1f);
            rt.anchoredPosition = positionFinale + decalageDepart * (1f - e);
        }
    }
}
