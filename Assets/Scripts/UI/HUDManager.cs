using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Spells;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Gère l'affichage du HUD complet :
    /// - Barre de vie du joueur
    /// - Slots de spells (3 max)
    /// - Barre de charge du boomerang
    /// </summary>
    public class HUDManager : MonoBehaviour
    {
        [Header("=== Références Joueur ===")]
        [SerializeField] private Health healthJoueur;
        [SerializeField] private BoomerangLauncher boomerangLauncher;
        [SerializeField] private SpellManager spellManager;

        [Header("=== Barre de Vie ===")]
        [SerializeField] private Image barreVieJoueur;
        [SerializeField] private TMP_Text texteVie;

        [Header("=== Slots Spells ===")]
        [SerializeField] private List<SlotSpellUI> slotsSpells;

        [Header("=== Barre de Charge ===")]
        [SerializeField] private Image barreCharge;
        [SerializeField] private GameObject groupeCharge;

        private bool chargeActive = false;

        [System.Serializable]
        public class SlotSpellUI
        {
            public Image fond;
            public Image icone;
            public TMP_Text nomSpell;
        }

        private bool abonne = false;

        private void Awake()
        {
            // S'abonne aux événements (si les références sont déjà remplies dans l'Inspector)
            Abonner();

            // Cache la barre de charge au départ
            if (groupeCharge != null)
                groupeCharge.SetActive(false);
        }

        private void OnDestroy()
        {
            Desabonner();
        }

        /// <summary>
        /// Relie le HUD au joueur local. Appelé quand le joueur apparaît
        /// (il est créé par le NetworkManager, donc absent de la scène dans l'éditeur).
        /// </summary>
        public void LierJoueur(GameObject joueur)
        {
            Desabonner();

            healthJoueur = joueur.GetComponent<Health>();
            boomerangLauncher = joueur.GetComponent<BoomerangLauncher>();
            spellManager = joueur.GetComponent<SpellManager>();

            Abonner();

            if (healthJoueur != null)
                MajBarreVie(healthJoueur.PvActuels);
        }

        private void Abonner()
        {
            if (abonne) return;

            if (healthJoueur != null)
            {
                // surPvModifie couvre aussi les soins et la réapparition (pas seulement les dégâts)
                healthJoueur.surPvModifie += MajBarreVie;
                healthJoueur.surMort.AddListener(SurMortJoueur);
            }

            if (spellManager != null)
            {
                spellManager.surChangementSpells += MajSlotsSpells;
            }

            abonne = true;
        }

        private void Desabonner()
        {
            if (!abonne) return;

            if (healthJoueur != null)
            {
                healthJoueur.surPvModifie -= MajBarreVie;
                healthJoueur.surMort.RemoveListener(SurMortJoueur);
            }

            if (spellManager != null)
            {
                spellManager.surChangementSpells -= MajSlotsSpells;
            }

            abonne = false;
        }

        private void Update()
        {
            MajBarreCharge();
        }

        // ─────────────────────────────────────────────────────────
        //  BARRE DE VIE
        // ─────────────────────────────────────────────────────────

        private void MajBarreVie(float pvRestants)
        {
            if (healthJoueur == null) return;

            // Réapparition : le HUD, caché à la mort, revient
            if (masqueParMort && pvRestants > 0f)
            {
                masqueParMort = false;
                gameObject.SetActive(true);
            }

            float ratio = healthJoueur.RatioPv;

            // Met à jour le fill
            if (barreVieJoueur != null)
            {
                barreVieJoueur.fillAmount = ratio;

                // Change la couleur selon le niveau de vie
                if (ratio > 0.5f)
                    barreVieJoueur.color = new Color(0.27f, 1f, 0.27f); // vert
                else if (ratio > 0.25f)
                    barreVieJoueur.color = new Color(1f, 0.85f, 0f);    // jaune
                else
                    barreVieJoueur.color = new Color(1f, 0.2f, 0.2f);   // rouge
            }

            // Met à jour le texte
            if (texteVie != null)
            {
                texteVie.text = $"{Mathf.CeilToInt(pvRestants)} / {Mathf.CeilToInt(healthJoueur.PvMax)}";
            }
        }

        private bool masqueParMort = false;

        private void SurMortJoueur()
        {
            // Cache le HUD à la mort
            masqueParMort = true;
            gameObject.SetActive(false);
        }

        // ─────────────────────────────────────────────────────────
        //  SLOTS SPELLS
        // ─────────────────────────────────────────────────────────

        private void MajSlotsSpells(List<SpellBase> spells)
        {
            for (int i = 0; i < slotsSpells.Count; i++)
            {
                SlotSpellUI slot = slotsSpells[i];
                if (slot == null) continue;

                if (i < spells.Count)
                {
                    SpellBase spell = spells[i];

                    // Affiche le spell dans le slot
                    if (slot.icone != null)
                    {
                        slot.icone.gameObject.SetActive(true);
                        slot.icone.sprite = spell.icone;
                        slot.icone.color = spell.icone != null
                            ? Color.white
                            : spell.couleur;
                    }

                    if (slot.nomSpell != null)
                        slot.nomSpell.text = spell.nomSpell;

                    // Colore le fond selon positif/négatif
                    if (slot.fond != null)
                    {
                        slot.fond.color = spell.type == TypeSpell.Positif
                            ? new Color(0.1f, 0.3f, 0.1f, 0.8f)  // vert foncé
                            : new Color(0.3f, 0.1f, 0.1f, 0.8f); // rouge foncé
                    }
                }
                else
                {
                    // Slot vide
                    if (slot.icone != null)
                        slot.icone.gameObject.SetActive(false);

                    if (slot.nomSpell != null)
                        slot.nomSpell.text = "Vide";

                    if (slot.fond != null)
                        slot.fond.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
                }
            }
        }

        // ─────────────────────────────────────────────────────────
        //  BARRE DE CHARGE
        // ─────────────────────────────────────────────────────────

        private void MajBarreCharge()
        {
            if (boomerangLauncher == null || groupeCharge == null) return;

            float ratio = boomerangLauncher.RatioCharge;
            bool enCharge = ratio > 0f;

            if (enCharge != chargeActive)
            {
                chargeActive = enCharge;
                groupeCharge.SetActive(enCharge);
            }

            if (barreCharge != null && enCharge)
            {
                barreCharge.fillAmount = ratio;
                barreCharge.color = Color.Lerp(
                    new Color(1f, 0.85f, 0f),
                    new Color(1f, 0.3f, 0f),
                    ratio
                );
            }
        }
    }
}