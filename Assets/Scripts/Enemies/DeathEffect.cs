using UnityEngine;

namespace BoomerangFPS
{
    /// <summary>
    /// Spawn un effet de particules quand l'objet meurt.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class DeathEffect : MonoBehaviour
    {
        [SerializeField] private GameObject prefabEffetMort;

        private void Awake()
        {
            GetComponent<Health>().surMort.AddListener(SurMort);
        }

        private void SurMort()
        {
            if (prefabEffetMort != null)
            {
                Instantiate(prefabEffetMort, transform.position, Quaternion.identity);
            }
        }
    }
}