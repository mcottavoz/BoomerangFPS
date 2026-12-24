using UnityEngine;
using BoomerangFPS.Network;
using BoomerangFPS.Player;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Tremplin : propulse le joueur qui marche dessus (vers le haut, et éventuellement vers l'avant).
    ///
    /// Réseau : le mouvement du joueur est décidé par SON PC (NetworkTransform client → serveur).
    /// Chaque PC ne propulse donc que le joueur qu'il contrôle ; les autres voient le saut
    /// arriver par la synchronisation de position habituelle.
    /// </summary>
    public class Tremplin : MonoBehaviour
    {
        [Tooltip("Vitesse donnée au joueur (m/s). Y = vers le haut. X/Z en coordonnées locales du tremplin (Z = vers l'avant)")]
        [SerializeField] private Vector3 propulsion = new Vector3(0f, 14f, 0f);

        [Tooltip("Rayon de la zone de détection (mètres)")]
        [SerializeField] private float rayon = 1.1f;

        [SerializeField] private Renderer rendu;
        [SerializeField] private Color couleur = new Color(0.2f, 0.9f, 1f);

        private float dernierSaut = -99f;
        private MaterialPropertyBlock bloc;
        private Vector3 echelleDepart;

        private void Awake()
        {
            if (rendu == null) rendu = GetComponentInChildren<Renderer>();
            echelleDepart = rendu != null ? rendu.transform.localScale : Vector3.one;
        }

        private void Update()
        {
            foreach (JoueurReseau j in JoueurReseau.Tous)
            {
                if (j == null || !Reseau.EstControleIci(j)) continue;
                if (Time.time - dernierSaut < 0.4f) continue;

                // Pieds du joueur au-dessus du tremplin, à moins de "rayon" du centre
                Vector3 local = transform.InverseTransformPoint(j.transform.position);
                if (new Vector2(local.x, local.z).magnitude > rayon || local.y < -0.2f || local.y > 0.6f) continue;

                var mouvement = j.GetComponent<PlayerMovement>();
                if (mouvement == null || !mouvement.enabled) continue;

                Vector3 horizontal = transform.TransformDirection(new Vector3(propulsion.x, 0f, propulsion.z));
                mouvement.Propulser(new Vector3(horizontal.x, propulsion.y, horizontal.z));
                dernierSaut = Time.time;
                BoomerangFPS.Game.SonsJeu.Jouer("Tremplin", transform.position);
            }

            Animer();
        }

        /// <summary>Lueur qui pulse, et petit écrasement juste après un saut.</summary>
        private void Animer()
        {
            if (rendu == null) return;
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 4f);
            float apresSaut = Mathf.Clamp01(1f - (Time.time - dernierSaut) / 0.3f);
            bloc ??= new MaterialPropertyBlock();
            rendu.GetPropertyBlock(bloc);
            Color c = Color.Lerp(couleur * pulse, Color.white, apresSaut);
            bloc.SetColor("_BaseColor", c);
            bloc.SetColor("_EmissionColor", c * 0.8f);
            rendu.SetPropertyBlock(bloc);
            rendu.transform.localScale = new Vector3(echelleDepart.x, echelleDepart.y * (1f - 0.5f * apresSaut), echelleDepart.z);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = couleur;
            Gizmos.DrawWireSphere(transform.position, rayon);
            Vector3 v = transform.TransformDirection(new Vector3(propulsion.x, 0f, propulsion.z)) + Vector3.up * propulsion.y;
            Gizmos.DrawLine(transform.position, transform.position + v * 0.3f);
        }
    }
}
