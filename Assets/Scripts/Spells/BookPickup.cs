using Mirror;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Spells
{
    /// <summary>
    /// Livre à ramasser dans l'arène.
    /// Donne un spell aléatoire au joueur via la SpellDatabase.
    ///
    /// Réseau : le SERVEUR tire le spell et gère le ramassage. Les clients reçoivent
    /// le numéro du spell (pour la couleur du livre) et l'état visible/caché par SyncVar.
    /// Le livre n'est plus désactivé (SetActive ne passe pas par le réseau) : il est caché.
    /// </summary>
    public class BookPickup : NetworkBehaviour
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

        // Numéro du spell contenu (dans la SpellDatabase), synchronisé pour la couleur
        [SyncVar(hook = nameof(OnIndexSpellChange))] private int indexSpell = -1;

        // Visible et ramassable ?
        [SyncVar(hook = nameof(OnActifChange))] private bool estActif = true;

        private Vector3 positionInitiale;
        private SpellBase spellContenu;

        public SpellDatabase Database => spellDatabase;

        private void Start()
        {
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            positionInitiale = transform.position + Vector3.up * 0.3f;
            transform.position = positionInitiale;

            if (Reseau.AAutorite(this))
                GenererNouveauSpell();

            AppliquerCouleur();
            AppliquerVisibilite();
        }

        private void Update()
        {
            if (!estActif) return;

            // Rotation et lévitation : purement visuelles, calculées sur chaque PC
            transform.Rotate(Vector3.up, vitesseRotation * Time.deltaTime, Space.World);

            float y = Mathf.Sin(Time.time * vitesseLevitation) * amplitudeLevitation;
            transform.position = positionInitiale + Vector3.up * y;
        }

        // ─────────────────────────────────────────────────────────
        //  SERVEUR
        // ─────────────────────────────────────────────────────────

        private void GenererNouveauSpell()
        {
            if (spellDatabase == null) return;

            spellContenu = spellDatabase.ObtenirSpellAleatoire();
            indexSpell = spellDatabase.IndexDe(spellContenu);
            AppliquerCouleur();

            if (spellContenu != null)
                Debug.Log($"📖 Livre généré : {spellContenu.nomSpell} ({spellContenu.type})");
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!Reseau.AAutorite(this)) return; // seul le serveur décide qui ramasse
            if (!estActif) return;
            if (!other.CompareTag("Player")) return;

            SpellManager spellManager = other.GetComponent<SpellManager>();
            if (spellManager == null) return;
            if (spellContenu == null) return;

            // Donne le spell au joueur
            spellManager.AjouterEtActiverSpell(spellContenu, spellDatabase);

            // Effet visuel de ramassage, visible par tous
            EffetsReseau.Jouer(prefabEffetRamassage, transform.position, Quaternion.identity);

            // Cache le livre
            estActif = false;
            AppliquerVisibilite();

            // Réapparition
            if (tempsRespawn > 0f)
                Invoke(nameof(Reapparaitre), tempsRespawn);
        }

        private void Reapparaitre()
        {
            GenererNouveauSpell(); // nouveau spell à chaque réapparition
            estActif = true;
            AppliquerVisibilite();
            transform.position = positionInitiale;
        }

        // ─────────────────────────────────────────────────────────
        //  VISUEL (tous les PC)
        // ─────────────────────────────────────────────────────────

        private void OnIndexSpellChange(int ancien, int nouveau) => AppliquerCouleur();
        private void OnActifChange(bool ancien, bool nouveau) => AppliquerVisibilite();

        private void AppliquerCouleur()
        {
            SpellBase spell = spellDatabase != null ? spellDatabase.ParIndex(indexSpell) : null;
            if (spell == null || renderers == null) return;

            // Colore le livre selon le type de spell
            Color couleur = spell.type == TypeSpell.Positif
                ? spell.couleur
                : Color.Lerp(spell.couleur, Color.black, 0.5f);

            foreach (Renderer r in renderers)
            {
                if (r != null)
                    r.material.color = couleur;
            }
        }

        private void AppliquerVisibilite()
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                r.enabled = estActif;

            foreach (Collider c in GetComponentsInChildren<Collider>(true))
                c.enabled = estActif;
        }
    }
}
