using System;
using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.Events;
using BoomerangFPS.Combat;
using BoomerangFPS.Network;

namespace BoomerangFPS
{
    /// <summary>
    /// Gère les points de vie d'un personnage (ennemi ou joueur), synchronisés en réseau.
    ///
    /// Concept Mirror : seul le SERVEUR modifie les PV (autorité serveur, pas de triche possible).
    /// La valeur est une [SyncVar] : Mirror l'envoie automatiquement à tous les clients,
    /// et le "hook" OnPvChange est appelé chez eux pour déclencher les mêmes événements.
    /// En solo (host), serveur et client sont le même programme : tout se passe localement.
    /// </summary>
    public class Health : NetworkBehaviour, IDamageable
    {
        [Header("=== Points de vie ===")]
        [Tooltip("Points de vie maximum")]
        [SerializeField] private float pvMax = 100f;

        [Tooltip("Points de vie actuels (modifiable dans l'Inspector pour tester)")]
        [SyncVar(hook = nameof(OnPvChange))]
        [SerializeField] private float pvActuels;

        [Header("=== Événements ===")]
        [Tooltip("Déclenché quand cet objet reçoit des dégâts (sur le serveur ET les clients)")]
        public UnityEvent<float> surDegats;

        [Tooltip("Déclenché quand cet objet meurt (sur le serveur ET les clients)")]
        public UnityEvent surMort;

        /// <summary>Déclenché à chaque changement de PV : dégâts, soin, réapparition. Paramètre : PV actuels.</summary>
        public event Action<float> surPvModifie;

        [Header("=== Debug ===")]
        [Tooltip("Affiche les dégâts reçus dans la console")]
        [SerializeField] private bool debugDegats = true;

        // === Propriétés publiques ===
        public float PvActuels => pvActuels;
        public float PvMax => pvMax;
        public float RatioPv => pvActuels / pvMax;
        public bool EstEnVie => pvActuels > 0f;

        /// <summary>Serveur : dernier objet qui a infligé des dégâts (joueur, piège...). Remis à zéro à la réapparition.</summary>
        public GameObject DernierAttaquant { get; private set; }

        /// <summary>Tous les objets vivants ou morts présents dans la scène (pour les zones et explosions, sans passer par la physique).</summary>
        public static readonly List<Health> Actifs = new List<Health>();

        public bool EstJoueur => joueur != null;
        private JoueurReseau joueur; // null pour un ennemi

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques() => Actifs.Clear();

        private void Awake()
        {
            joueur = GetComponent<JoueurReseau>();
            pvActuels = pvMax;
        }

        private void OnDisable()
        {
            Actifs.Remove(this);
            brulure = null; // Unity arrête les coroutines d'un objet désactivé
        }

        private void OnEnable()
        {
            Actifs.Add(this);
            // Réinitialise les PV à chaque activation (ex : réapparition d'un ennemi).
            // Seul celui qui a l'autorité le fait : sur un client, la valeur vient du serveur.
            if (Reseau.AAutorite(this))
                pvActuels = pvMax;
        }

        public override void OnStartServer()
        {
            pvActuels = pvMax;
        }

        /// <summary>
        /// Implémentation de IDamageable. N'a d'effet que sur le serveur :
        /// sur un client, l'appel est ignoré (le serveur fait le même calcul de son côté).
        /// </summary>
        public void RecevoirDegats(float degats, GameObject source)
        {
            if (!Reseau.AAutorite(this)) return;
            if (!EstEnVie) return;
            if (joueur != null && joueur.BloqueDegats(degats, source)) return; // parade, esquive, bouclier, protection

            float ancien = pvActuels;
            pvActuels = Mathf.Max(0f, pvActuels - degats);
            if (source != null) DernierAttaquant = source; // pour savoir qui a fait le kill

            if (debugDegats)
            {
                Journal.Log($"💥 {gameObject.name} reçoit {degats:0.#} dégâts de {(source != null ? source.name : "inconnu")} → {pvActuels:0.#}/{pvMax} PV");
            }

            NotifierChangement(ancien, pvActuels);
            SignalerAuxJoueurs(source, degats);
        }

        /// <summary>
        /// Serveur : prévient la victime (indicateur de direction des dégâts)
        /// et l'attaquant (hit-marker) s'il s'agit de joueurs.
        /// </summary>
        private void SignalerAuxJoueurs(GameObject source, float degats)
        {
            JoueurReseau victime = joueur;
            Vector3 positionSource = source != null ? source.transform.position : transform.position;
            if (victime != null) victime.SignalerDegatsRecus(positionSource, degats);

            JoueurReseau attaquant = source != null ? source.GetComponentInParent<JoueurReseau>() : null;
            if (attaquant != null && attaquant != victime) attaquant.SignalerTouche(!EstEnVie);
        }

        // ─────────────────────────────────────────────────────────
        //  EFFETS DANS LA DURÉE (serveur)
        // ─────────────────────────────────────────────────────────

        private Coroutine brulure;
        private float finBrulure, dpsBrulure;
        private GameObject sourceBrulure;
        private static readonly WaitForSeconds attenteBrulure = new WaitForSeconds(ReglesCombat.PasEffets);

        /// <summary>
        /// Fait brûler cette cible. Une nouvelle brûlure prolonge l'ancienne au lieu de s'y ajouter.
        /// Dégâts 4 fois par seconde : avant, c'était à chaque image, soit autant de messages réseau.
        /// </summary>
        public void Bruler(float degatsParSeconde, float duree, GameObject source)
        {
            if (!Reseau.AAutorite(this) || !EstEnVie || duree <= 0f) return;
            finBrulure = Mathf.Max(finBrulure, Time.time + duree);
            dpsBrulure = degatsParSeconde;
            sourceBrulure = source;
            if (brulure == null && isActiveAndEnabled) brulure = StartCoroutine(Bruler());
        }

        private IEnumerator Bruler()
        {
            while (true)
            {
                yield return attenteBrulure;
                if (!EstEnVie || Time.time > finBrulure + 0.05f) break;
                RecevoirDegats(dpsBrulure * ReglesCombat.PasEffets, sourceBrulure);
            }
            brulure = null;
        }

        /// <summary>Ralentit cette cible, joueur ou ennemi (0 = figée).</summary>
        public void Ralentir(float multiplicateur, float duree)
        {
            if (!Reseau.AAutorite(this) || !EstEnVie) return;
            if (joueur != null) joueur.Ralentir(multiplicateur, duree);
            else if (TryGetComponent(out EnemyAI ia)) ia.Ralentir(multiplicateur, duree);
        }

        /// <summary>Repousse cette cible depuis "origine" (recul en m/s, hauteur en m/s vers le haut).</summary>
        public void Repousser(Vector3 origine, float recul, float hauteur = 0f)
        {
            if (!Reseau.AAutorite(this) || !EstEnVie) return;
            Vector3 d = transform.position - origine;
            d.y = 0f;
            d = d.sqrMagnitude > 0.01f ? d.normalized : -transform.forward;
            if (joueur != null) joueur.Pousser(d * recul + Vector3.up * hauteur);
            else if (TryGetComponent(out UnityEngine.AI.NavMeshAgent agent) && agent.isActiveAndEnabled) agent.velocity = d * recul;
        }

        /// <summary>Soigne cet objet d'un certain montant (serveur uniquement).</summary>
        public void Soigner(float montant)
        {
            if (!Reseau.AAutorite(this)) return;
            if (!EstEnVie) return;

            float ancien = pvActuels;
            pvActuels = Mathf.Min(pvMax, pvActuels + montant);
            NotifierChangement(ancien, pvActuels);
        }

        /// <summary>Remet les PV au maximum, même si l'objet est mort (serveur uniquement, pour la réapparition).</summary>
        public void Reinitialiser()
        {
            if (!Reseau.AAutorite(this)) return;

            float ancien = pvActuels;
            pvActuels = pvMax;
            DernierAttaquant = null;
            finBrulure = 0f;
            NotifierChangement(ancien, pvActuels);
        }

        // ─────────────────────────────────────────────────────────
        //  NOTIFICATIONS
        // ─────────────────────────────────────────────────────────

        // Hook de la SyncVar : appelé quand la valeur change (chez les clients, et aussi sur le host).
        // Celui qui a l'autorité a déjà déclenché les événements dans RecevoirDegats/Soigner.
        private void OnPvChange(float ancien, float nouveau)
        {
            if (Reseau.AAutorite(this)) return;
            NotifierChangement(ancien, nouveau);
        }

        private void NotifierChangement(float ancien, float nouveau)
        {
            surPvModifie?.Invoke(nouveau);

            if (nouveau < ancien)
                surDegats?.Invoke(nouveau);

            if (ancien > 0f && nouveau <= 0f)
                Mourir();
        }

        private Game.InfosElimination DecrireElimination()
        {
            JoueurReseau victime = GetComponent<JoueurReseau>();
            JoueurReseau tueur = DernierAttaquant != null ? DernierAttaquant.GetComponentInParent<JoueurReseau>() : null;
            if (tueur == victime) tueur = null; // pas de kill pour soi-même

            // Éliminé par un piège : on affiche son nom (« Pics → Joueur »)
            Arena.PiegeBase piege = tueur == null && DernierAttaquant != null
                ? DernierAttaquant.GetComponentInParent<Arena.PiegeBase>() : null;

            return new Game.InfosElimination
            {
                tueur = tueur != null ? tueur.Pseudo : piege != null ? piege.NomAffiche : "",
                couleurTueur = tueur != null ? tueur.CouleurIndex : -1,
                victime = victime != null ? victime.Pseudo : NomLisible(gameObject.name),
                couleurVictime = victime != null ? victime.CouleurIndex : -1,
            };
        }

        /// <summary>"Ennemi(Clone)" → "Ennemi".</summary>
        private static string NomLisible(string nom)
        {
            int i = nom.IndexOf('(');
            return (i > 0 ? nom.Substring(0, i) : nom).Trim();
        }

        private void Mourir()
        {
            Journal.Log($"💀 {gameObject.name} est mort !");

            // Serveur : annonce l'élimination à tous (fil des éliminations)
            if (Reseau.AAutorite(this))
                MessagesJeu.DiffuserElimination(DecrireElimination());

            surMort?.Invoke();

            // Ne désactive PAS le joueur (la caméra est enfant du Player !)
            // La mort du joueur est gérée par PlayerDeath.cs
            if (!CompareTag("Player"))
            {
                gameObject.SetActive(false);
            }
        }
    }
}
