using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Pics qui sortent du sol à intervalles réguliers.
    /// Infligent des dégâts quand ils sont sortis.
    /// </summary>
    public class PiegeAPics : MonoBehaviour
    {
        [Header("=== Timing ===")]
        [SerializeField] private float dureeActif = 1.5f;
        [SerializeField] private float dureeInactif = 3f;
        [SerializeField] private float decalageDepart = 0f;

        [Header("=== Mouvement ===")]
        [SerializeField] private float hauteurPics = 0.8f;
        [SerializeField] private float vitesseSortie = 10f;
        [SerializeField] private float vitesseRentree = 3f;

        [Header("=== Dégâts ===")]
        [SerializeField] private float degats = 50f;

        // === État ===
        private bool actif = false;
        private float timer;
        private Vector3 positionBasse;
        private Vector3 positionHaute;
        private Collider picsCollider;

        private void Start()
        {
            positionBasse = transform.position;
            positionHaute = positionBasse + Vector3.up * hauteurPics;
            timer = decalageDepart;

            picsCollider = GetComponent<Collider>();
            if (picsCollider != null)
                picsCollider.enabled = false;
        }

        private void Update()
        {
            timer += Time.deltaTime;

            if (!actif)
            {
                // Phase inactive — pics rentrés
                transform.position = Vector3.MoveTowards(
                    transform.position, positionBasse, vitesseRentree * Time.deltaTime
                );

                if (timer >= dureeInactif)
                {
                    actif = true;
                    timer = 0f;
                    if (picsCollider != null)
                        picsCollider.enabled = true;
                }
            }
            else
            {
                // Phase active — pics sortis
                transform.position = Vector3.MoveTowards(
                    transform.position, positionHaute, vitesseSortie * Time.deltaTime
                );

                if (timer >= dureeActif)
                {
                    actif = false;
                    timer = 0f;
                    if (picsCollider != null)
                        picsCollider.enabled = false;
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!actif) return;

            IDamageable cible = other.GetComponent<IDamageable>();
            if (cible != null && cible.EstEnVie)
            {
                cible.RecevoirDegats(degats, gameObject);
                Debug.Log($"⚡ Pics ! {other.name} prend {degats} dégâts !");
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = actif ? Color.red : Color.gray;
            Gizmos.DrawWireCube(transform.position, new Vector3(1f, 0.2f, 1f));

            if (Application.isPlaying) return;
            Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * hauteurPics);
        }
    }
}