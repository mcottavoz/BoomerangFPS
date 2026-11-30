using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Zone dangereuse (le vide sous l'arène, la lave...) : dégâts instantanés ou continus.
    /// La zone est le BoxCollider de l'objet (mettre "Is Trigger" pour pouvoir y entrer).
    /// Le serveur regarde régulièrement qui est dedans (voir PiegeBase).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ZoneMortelle : PiegeBase
    {
        [Header("=== Configuration ===")]
        [Tooltip("Dégâts infligés (9999 = mort instantanée)")]
        [SerializeField] private float degats = 9999f;

        [Tooltip("Dégâts par seconde au lieu d'instantanés (pour la lave)")]
        [SerializeField] private bool degatsContinuels = false;

        [Tooltip("Dégâts par seconde si en mode continu")]
        [SerializeField] private float degatsParSeconde = 50f;

        private const float IntervalleContinu = 0.2f;
        private BoxCollider box;

        private void Awake()
        {
            box = GetComponent<BoxCollider>();
            if (string.IsNullOrEmpty(nomAffiche) || nomAffiche == "Piège")
                nomAffiche = degatsContinuels ? "Lave" : "Le vide";
        }

        private void Update()
        {
            Vector3 centre, demi;
            Quaternion rotation;
            if (box != null) BoiteMonde(box, 0f, out centre, out demi, out rotation);
            else if (TryGetComponent(out Collider autre)) { centre = autre.bounds.center; demi = autre.bounds.extents; rotation = Quaternion.identity; }
            else return;

            if (degatsContinuels)
                InfligerDansBoite(centre, demi, rotation, degatsParSeconde * IntervalleContinu, IntervalleContinu);
            else
                InfligerDansBoite(centre, demi, rotation, degats, 0.5f);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = degatsContinuels ? new Color(1f, 0.4f, 0f, 0.3f) : new Color(1f, 0f, 0f, 0.3f);
            BoxCollider b = GetComponent<BoxCollider>();
            if (b == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(b.center, b.size);
        }
    }
}
