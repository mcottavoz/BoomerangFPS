using UnityEngine;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Livre à ramasser dans l'arène.
    /// Donne un spell aléatoire au joueur via la SpellDatabase.
    /// </summary>
    public class BookPickup : MonoBehaviour
    {
        [Header("=== Configuration ===")]
        [Tooltip("Base de données des spells")]
        [SerializeField] private SpellDatabase spellDatabase;

        [Tooltip("Temps de réapparition (0 = jamais)")]
        [SerializeField] private float tempsRespawn = 15f;

        [Header("=== Visuel ===")]
        [SerializeField] private float vitesseRotation = 90f;
        [SerializeField] private float amplitudeLevitation = 0.2f;
        [SerializeField] private float vitesseLevitation = 2f;
        [SerializeField] private GameObject prefabEffetRamassage;

        [Header("=== Rendu ===")]
        [SerializeField] private Renderer[] renderers;

        private Vector3 positionInitiale;
        private SpellBase spellContenu;
        private bool estActif = true;

        private void Start()
        {
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            positionInitiale = transform.position + Vector3.up * 0.3f;
            transform.position = positionInitiale;
            GenererNouveauSpell();
        }

        private void Update()
        {
            if (!estActif) return;

            // Rotation
            transform.Rotate(Vector3.up, vitesseRotation * Time.deltaTime, Space.World);

            // Lévitation
            float y = Mathf.Sin(Time.time * vitesseLevitation) * amplitudeLevitation;
            transform.position = positionInitiale + Vector3.up * y;
        }

        private void GenererNouveauSpell()
        {
            if (spellDatabase == null) return;

            spellContenu = spellDatabase.ObtenirSpellAleatoire();

            if (spellContenu == null) return;

            // Colore le livre selon le type de spell
            Color couleur = spellContenu.type == TypeSpell.Positif
                ? spellContenu.couleur
                : Color.Lerp(spellContenu.couleur, Color.black, 0.5f);

            foreach (Renderer r in renderers)
            {
                if (r != null)
                    r.material.color = couleur;
            }

            Debug.Log($"📖 Livre généré : {spellContenu.nomSpell} ({spellContenu.type})");
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!estActif) return;
            if (!other.CompareTag("Player")) return;

            SpellManager spellManager = other.GetComponent<SpellManager>();
            if (spellManager == null) return;
            if (spellContenu == null) return;

            // Donne le spell au joueur
            spellManager.AjouterEtActiverSpell(spellContenu);

            // Effet visuel de ramassage
            if (prefabEffetRamassage != null)
                Instantiate(prefabEffetRamassage, transform.position, Quaternion.identity);

            // Désactive le livre
            estActif = false;
            gameObject.SetActive(false);

            // Réapparition
            if (tempsRespawn > 0f)
                Invoke(nameof(Reapparaitre), tempsRespawn);
        }

        private void Reapparaitre()
        {
            estActif = true;
            gameObject.SetActive(true);
            GenererNouveauSpell(); // nouveau spell à chaque réapparition
            transform.position = positionInitiale;
        }
    }
}
