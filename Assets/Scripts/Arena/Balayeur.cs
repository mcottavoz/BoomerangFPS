using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Barre qui tourne autour d'un pilier, à hauteur des jambes : il faut sauter par-dessus.
    /// Synchronisé par l'horloge commune ; dégâts décidés par le serveur.
    ///
    /// Structure attendue (prefab Kit_Balayeur) :
    ///   Balayeur (ce script)
    ///    ├─ Pilier : cylindre central (avec collider)
    ///    └─ Rotor  : tourne ; contient "Bras" (la barre, SANS collider)
    /// </summary>
    public class Balayeur : PiegeBase
    {
        [Header("=== Rotation ===")]
        [Tooltip("Degrés par seconde (négatif = sens inverse)")]
        [SerializeField] private float vitesse = 60f;

        [Header("=== Barre ===")]
        [Tooltip("Longueur de chaque côté du pilier (mètres)")]
        [SerializeField] private float rayon = 6f;
        [Tooltip("La barre dépasse des deux côtés du pilier")]
        [SerializeField] private bool deuxCotes = true;
        [SerializeField] private float hauteurBarre = 0.55f;
        [SerializeField] private float epaisseur = 0.35f;

        [Header("=== Dégâts ===")]
        [SerializeField] private float degats = 35f;

        [SerializeField] private Transform rotor;
        [SerializeField] private Transform bras;

        private void Awake()
        {
            nomAffiche = string.IsNullOrEmpty(nomAffiche) || nomAffiche == "Piège" ? "Balayeur" : nomAffiche;
            if (rotor == null) rotor = transform.Find("Rotor");
            if (bras == null && rotor != null) bras = rotor.Find("Bras");
            AjusterBras();
        }

        private void OnValidate() => AjusterBras();

        /// <summary>Met la barre à la bonne longueur (aussi dans l'éditeur, quand on change "rayon").</summary>
        private void AjusterBras()
        {
            if (bras == null) return;
            float longueur = deuxCotes ? rayon * 2f : rayon;
            bras.localScale = new Vector3(longueur, epaisseur, epaisseur);
            bras.localPosition = new Vector3(deuxCotes ? 0f : rayon * 0.5f, hauteurBarre, 0f);
        }

        private void Update()
        {
            if (rotor == null || bras == null) return;
            rotor.localRotation = Quaternion.Euler(0f, TempsPiege * vitesse, 0f);

            // Zone dangereuse = la barre, un peu élargie (plus juste qu'un collider qui gênerait les déplacements)
            Vector3 demi = Vector3.Scale(bras.localScale, transform.lossyScale) * 0.5f + new Vector3(0f, 0.1f, 0.15f);
            InfligerDansBoite(bras.position, demi, bras.rotation, degats, 0.9f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * hauteurBarre, rayon);
        }
    }
}
