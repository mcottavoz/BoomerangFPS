using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Plateforme qui fait des allers-retours ("trajet" depuis sa position de départ).
    /// Synchronisée par l'horloge commune : même position sur tous les PC.
    ///
    /// Transport des joueurs : PlayerMovement regarde ce qu'il a sous les pieds et, si c'est
    /// une plateforme, se déplace de "Deplacement" (le mouvement de la plateforme cette frame).
    /// On n'utilise PAS SetParent : un joueur réseau ne doit pas changer de parent.
    /// </summary>
    public class PlateformeMovante : PiegeBase
    {
        [Header("=== Mouvement ===")]
        [Tooltip("Déplacement total (mètres, coordonnées monde) entre les deux extrémités")]
        [SerializeField] private Vector3 trajet = new Vector3(6f, 0f, 0f);
        [Tooltip("Durée d'un trajet (secondes)")]
        [SerializeField] private float dureeTrajet = 3f;
        [SerializeField] private float pauseAuxExtremites = 1f;

        private Vector3 depart;

        /// <summary>Plateformes présentes : les joueurs ne cherchent sous leurs pieds que s'il y en a.</summary>
        public static int Nombre { get; private set; }
        private void OnEnable() => Nombre++;
        private void OnDisable() => Nombre--;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques() => Nombre = 0;

        /// <summary>Mouvement de la plateforme pendant cette frame (à appliquer aux passagers).</summary>
        public Vector3 Deplacement { get; private set; }

        private void Awake()
        {
            depart = transform.position;
            nomAffiche = "Plateforme";
        }

        private void Update()
        {
            float cycle = 2f * (dureeTrajet + pauseAuxExtremites);
            float t = Mathf.Repeat(TempsPiege, cycle);

            float p;
            if (t < dureeTrajet) p = Doux(t / dureeTrajet);
            else if ((t -= dureeTrajet) < pauseAuxExtremites) p = 1f;
            else if ((t -= pauseAuxExtremites) < dureeTrajet) p = 1f - Doux(t / dureeTrajet);
            else p = 0f;

            Vector3 avant = transform.position;
            transform.position = depart + trajet * p;
            Deplacement = transform.position - avant;
        }

        private void OnDrawGizmos()
        {
            Vector3 origine = Application.isPlaying ? depart : transform.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(origine, origine + trajet);
            Gizmos.DrawWireCube(origine + trajet, transform.lossyScale);
        }
    }
}
