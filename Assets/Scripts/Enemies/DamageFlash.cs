using UnityEngine;

namespace BoomerangFPS
{
    /// <summary>
    /// Fait flasher l'objet en rouge quand il reçoit des dégâts.
    /// À attacher sur tout objet qui a un Health.cs.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class DamageFlash : MonoBehaviour
    {
        [Header("=== Flash ===")]
        [Tooltip("Couleur du flash (rouge par défaut)")]
        [SerializeField] private Color couleurFlash = Color.red;

        [Tooltip("Durée du flash en secondes")]
        [SerializeField] private float dureeFlash = 0.15f;

        private Health health;
        private Renderer[] renderers;
        private MaterialPropertyBlock rouge;
        private float finFlash = -1f;

        private void Awake()
        {
            health = GetComponent<Health>();
            renderers = GetComponentsInChildren<Renderer>();

            // Un MaterialPropertyBlock change la couleur sans dupliquer le matériau.
            // (Avant, r.material créait une copie par objet : autant de matériaux à dessiner séparément.)
            rouge = new MaterialPropertyBlock();
            rouge.SetColor("_BaseColor", couleurFlash);
            rouge.SetColor("_Color", couleurFlash);

            health.surDegats.AddListener(SurDegats);
        }

        private void SurDegats(float pvRestants)
        {
            if (renderers.Length == 0 || !renderers[0].enabled) return; // cubes masqués : ApparencePersonnage a son propre éclair
            finFlash = Time.time + dureeFlash;
            foreach (Renderer r in renderers)
                if (r != null) r.SetPropertyBlock(rouge);
        }

        private void Update()
        {
            if (finFlash < 0f || Time.time < finFlash) return;
            Restaurer();
        }

        private void OnDisable() => Restaurer();

        private void Restaurer()
        {
            if (finFlash < 0f) return;
            finFlash = -1f;
            foreach (Renderer r in renderers)
                if (r != null) r.SetPropertyBlock(null); // retour au matériau d'origine
        }
    }
}
