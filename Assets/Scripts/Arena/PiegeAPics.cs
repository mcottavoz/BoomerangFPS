using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Pics qui sortent du sol en cycle : rentrés → le socle rougit (alerte) → sortie éclair → rentrée.
    /// Synchronisé par l'horloge commune ; dégâts décidés par le serveur.
    ///
    /// Structure attendue (créée par l'outil Phase 4, prefab Kit_Pics) :
    ///   Pics (ce script)
    ///    ├─ Socle   : plaque au sol (renderer teinté pendant l'alerte)
    ///    └─ Pointes : groupe des pointes, qui monte et descend (sans collider)
    /// </summary>
    public class PiegeAPics : PiegeBase
    {
        [Header("=== Cycle (secondes) ===")]
        [SerializeField] private float dureeRentres = 3f;
        [SerializeField] private float dureeAlerte = 0.8f;   // à la fin de la phase "rentrés"
        [SerializeField] private float dureeSortis = 1.2f;

        [Header("=== Forme ===")]
        [Tooltip("Taille de la zone dangereuse au sol (X, Z)")]
        [SerializeField] private Vector2 taille = new Vector2(2f, 2f);
        [SerializeField] private float hauteurPics = 0.9f;

        [Header("=== Dégâts ===")]
        [SerializeField] private float degats = 40f;

        [Header("=== Visuel ===")]
        [SerializeField] private Transform pointes;
        [SerializeField] private Renderer socle;
        [SerializeField] private Color couleurSocle = new Color(0.25f, 0.25f, 0.28f);
        [SerializeField] private Color couleurAlerte = new Color(1f, 0.2f, 0.1f);

        private Vector3 pointesBas;

        public bool Sortis { get; private set; }

        private void Awake()
        {
            nomAffiche = string.IsNullOrEmpty(nomAffiche) || nomAffiche == "Piège" ? "Pics" : nomAffiche;
            if (pointes == null) pointes = transform.Find("Pointes");
            if (socle == null) { Transform s = transform.Find("Socle"); if (s != null) socle = s.GetComponent<Renderer>(); }
            if (pointes != null) pointesBas = pointes.localPosition;
        }

        private void Update()
        {
            float periode = dureeRentres + dureeSortis;
            float t = Mathf.Repeat(TempsPiege, periode);

            float sortie; // 0 = rentrés, 1 = sortis
            float alerte = 0f;
            if (t < dureeRentres)
            {
                sortie = 1f - Doux(t / 0.3f); // rentrée en 0,3 s
                float debutAlerte = dureeRentres - dureeAlerte;
                if (t > debutAlerte) alerte = (t - debutAlerte) / dureeAlerte;
            }
            else
            {
                sortie = Mathf.Clamp01((t - dureeRentres) / 0.08f); // sortie éclair
            }

            bool avant = Sortis;
            Sortis = sortie > 0.5f;
            if (Sortis && !avant) BoomerangFPS.Game.SonsJeu.Jouer("Pics", transform.position, 0.8f);

            if (pointes != null) pointes.localPosition = pointesBas + Vector3.up * (hauteurPics * sortie);
            if (socle != null)
            {
                // Clignote de plus en plus vite pendant l'alerte, rouge fixe quand c'est sorti
                float clignote = alerte > 0f ? 0.5f + 0.5f * Mathf.Sin(alerte * alerte * 40f) : 0f;
                Teinter(socle, Color.Lerp(couleurSocle, couleurAlerte, Sortis ? 1f : clignote * alerte));
            }

            if (Sortis)
            {
                Vector3 centre = transform.position + transform.up * (hauteurPics * 0.5f);
                Vector3 demi = new Vector3(taille.x * 0.5f, hauteurPics * 0.5f + 0.2f, taille.y * 0.5f);
                InfligerDansBoite(centre, demi, transform.rotation, degats, dureeSortis + 0.1f);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.up * (hauteurPics * 0.5f), new Vector3(taille.x, hauteurPics, taille.y));
        }
    }
}
