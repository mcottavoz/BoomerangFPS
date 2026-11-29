using UnityEngine;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Mur qui se déplace et écrase tout sur son passage.
    /// Inflige des dégâts mortels au contact.
    /// </summary>
    public class MurEcraseur : MonoBehaviour
    {
        [Header("=== Mouvement ===")]
        [SerializeField] private Transform pointA;
        [SerializeField] private Transform pointB;
        [SerializeField] private float vitesseAller = 8f;
        [SerializeField] private float vitesseRetour = 2f;
        [SerializeField] private float pauseAvantEcrasement = 2f;
        [SerializeField] private float pauseApresEcrasement = 1f;

        [Header("=== Dégâts ===")]
        [SerializeField] private float degats = 9999f;

        // === État ===
        private enum Etat { AttenteAller, Ecrase, AttenteRetour, Retour }
        private Etat etat = Etat.AttenteAller;
        private float timer = 0f;

        private void Start()
        {
            if (pointA != null)
                transform.position = pointA.position;
        }

        private void Update()
        {
            if (pointA == null || pointB == null) return;

            timer += Time.deltaTime;

            switch (etat)
            {
                case Etat.AttenteAller:
                    if (timer >= pauseAvantEcrasement)
                    {
                        timer = 0f;
                        etat = Etat.Ecrase;
                    }
                    break;

                case Etat.Ecrase:
                    // Fonce vite vers le point B
                    transform.position = Vector3.MoveTowards(
                        transform.position, pointB.position, vitesseAller * Time.deltaTime
                    );
                    if (Vector3.Distance(transform.position, pointB.position) < 0.01f)
                    {
                        timer = 0f;
                        etat = Etat.AttenteRetour;
                    }
                    break;

                case Etat.AttenteRetour:
                    if (timer >= pauseApresEcrasement)
                    {
                        timer = 0f;
                        etat = Etat.Retour;
                    }
                    break;

                case Etat.Retour:
                    // Revient lentement au point A
                    transform.position = Vector3.MoveTowards(
                        transform.position, pointA.position, vitesseRetour * Time.deltaTime
                    );
                    if (Vector3.Distance(transform.position, pointA.position) < 0.01f)
                    {
                        timer = 0f;
                        etat = Etat.AttenteAller;
                    }
                    break;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            // Écrase tout ce qui est damageable
            IDamageable cible = collision.gameObject.GetComponent<IDamageable>();
            if (cible != null && cible.EstEnVie)
            {
                cible.RecevoirDegats(degats, gameObject);
                Debug.Log($"🧱 Écrasé par le mur : {collision.gameObject.name} !");
            }
        }

        private void OnDrawGizmos()
        {
            if (pointA == null || pointB == null) return;
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(pointA.position, Vector3.one * 0.3f);
            Gizmos.DrawWireCube(pointB.position, Vector3.one * 0.3f);
            Gizmos.DrawLine(pointA.position, pointB.position);
        }
    }
}