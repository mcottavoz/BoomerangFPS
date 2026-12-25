using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Mur qui fonce d'un coup sur une distance ("course"), écrase tout sur son passage,
    /// puis revient lentement. Il clignote juste avant de partir.
    /// Synchronisé par l'horloge commune ; dégâts décidés par le serveur.
    /// Le mur lui-même porte un BoxCollider (il bloque joueurs et boomerangs).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class MurEcraseur : PiegeBase
    {
        [Header("=== Mouvement ===")]
        [Tooltip("Déplacement du mur quand il écrase (en mètres, coordonnées monde)")]
        [SerializeField] private Vector3 course = new Vector3(0f, 0f, 6f);
        [SerializeField] private float dureeAttente = 2.5f;
        [SerializeField] private float dureeAller = 0.35f;
        [SerializeField] private float dureePause = 0.8f;
        [SerializeField] private float dureeRetour = 2.5f;
        [SerializeField] private float dureeAlerte = 0.7f;

        [Header("=== Dégâts ===")]
        [SerializeField] private float degats = 9999f;

        [Header("=== Visuel ===")]
        [SerializeField] private Renderer rendu;
        [SerializeField] private Color couleurNormale = new Color(0.55f, 0.55f, 0.6f);
        [SerializeField] private Color couleurAlerte = new Color(1f, 0.3f, 0.1f);

        private Vector3 depart;
        private BoxCollider box;
        private bool ecrasait;

        private void Awake()
        {
            nomAffiche = string.IsNullOrEmpty(nomAffiche) || nomAffiche == "Piège" ? "Écraseur" : nomAffiche;
            depart = transform.position;
            box = GetComponent<BoxCollider>();
            if (rendu == null) rendu = GetComponentInChildren<Renderer>();
        }

        private void Update()
        {
            float periode = dureeAttente + dureeAller + dureePause + dureeRetour;
            float t = Mathf.Repeat(TempsPiege, periode);

            float avance;
            bool ecrase = false;
            float alerte = 0f;
            if (t < dureeAttente)
            {
                avance = 0f;
                float debutAlerte = dureeAttente - dureeAlerte;
                if (t > debutAlerte) alerte = (t - debutAlerte) / dureeAlerte;
            }
            else if ((t -= dureeAttente) < dureeAller)
            {
                float p = t / dureeAller;
                avance = p * p; // accélère
                ecrase = true;
            }
            else if ((t -= dureeAller) < dureePause) avance = 1f;
            else avance = 1f - Doux((t - dureePause) / dureeRetour);

            transform.position = depart + course * avance;

            // Le choc s'entend au moment où le mur arrive en bout de course
            if (ecrasait && !ecrase) BoomerangFPS.Game.SonsJeu.Jouer("Ecraseur", transform.position);
            ecrasait = ecrase;

            if (rendu != null)
            {
                float clignote = alerte > 0f ? 0.5f + 0.5f * Mathf.Sin(alerte * 30f) : 0f;
                Teinter(rendu, Color.Lerp(couleurNormale, couleurAlerte, ecrase ? 1f : clignote));
            }

            if (ecrase)
            {
                BoiteMonde(box, 0.15f, out Vector3 c, out Vector3 demi, out Quaternion r);
                InfligerDansBoite(c, demi, r, degats, 1f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origine = Application.isPlaying ? depart : transform.position;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(origine, origine + course);
            Gizmos.DrawWireCube(origine + course, transform.lossyScale);
        }
    }
}
