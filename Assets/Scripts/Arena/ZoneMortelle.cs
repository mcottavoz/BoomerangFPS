using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Zone qui tue instantanément tout ce qui entre dedans.
    /// Peut être utilisée pour le vide, la lave, les pics, etc.
    /// </summary>
    public class ZoneMortelle : MonoBehaviour
    {
        [Header("=== Configuration ===")]
        [Tooltip("Dégâts infligés (9999 = mort instantanée)")]
        [SerializeField] private float degats = 9999f;

        [Tooltip("Dégâts par seconde au lieu d'instantanés (pour la lave)")]
        [SerializeField] private bool degatsContinuels = false;

        [Tooltip("Dégâts par seconde si en mode continu")]
        [SerializeField] private float degatsParSeconde = 50f;

        private void OnTriggerEnter(Collider other)
        {
            if (degatsContinuels) return;

            IDamageable cible = other.GetComponent<IDamageable>();
            if (cible != null && cible.EstEnVie)
            {
                cible.RecevoirDegats(degats, gameObject);
                Debug.Log($"💀 Zone mortelle : {other.name} éliminé !");
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (!degatsContinuels) return;

            IDamageable cible = other.GetComponent<IDamageable>();
            if (cible != null && cible.EstEnVie)
            {
                cible.RecevoirDegats(degatsParSeconde * Time.deltaTime, gameObject);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
            {
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawCube(box.center, box.size);
            }
        }
    }
}