using UnityEngine;
using UnityEngine.AI;

namespace BoomerangFPS
{
    /// <summary>
    /// IA ennemie basique avec 3 états :
    /// - Patrouille : se déplace aléatoirement dans la zone
    /// - Poursuite : fonce vers le joueur quand il est détecté
    /// - Attaque : inflige des dégâts au contact
    /// Utilise NavMesh pour le pathfinding.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Health))]
    public class EnemyAI : MonoBehaviour
    {
        // === États de l'IA ===
        private enum EtatIA { Patrouille, Poursuite, Attaque }
        private EtatIA etat = EtatIA.Patrouille;

        [Header("=== Détection ===")]
        [Tooltip("Distance à laquelle l'ennemi détecte le joueur")]
        [SerializeField] private float rayonDetection = 10f;

        [Tooltip("Distance à laquelle l'ennemi perd le joueur de vue")]
        [SerializeField] private float rayonPerteDeSight = 15f;

        [Header("=== Patrouille ===")]
        [Tooltip("Rayon dans lequel l'ennemi choisit un point de patrouille aléatoire")]
        [SerializeField] private float rayonPatrouille = 8f;

        [Tooltip("Durée max d'attente entre deux points de patrouille")]
        [SerializeField] private float attentePatrouille = 2f;

        [Header("=== Attaque ===")]
        [Tooltip("Distance à laquelle l'ennemi attaque")]
        [SerializeField] private float distanceAttaque = 1.5f;

        [Tooltip("Dégâts infligés par attaque")]
        [SerializeField] private float degatsAttaque = 10f;

        [Tooltip("Délai entre deux attaques en secondes")]
        [SerializeField] private float delaiEntreAttaques = 1f;

        [Header("=== Vitesses ===")]
        [SerializeField] private float vitessePatrouille = 2f;
        [SerializeField] private float vitessePoursuite = 5f;

        // === Références ===
        private NavMeshAgent agent;
        private Health health;
        private Transform joueur;
        private Health healthJoueur;

        // === État interne ===
        private float timerAttaque = 0f;
        private float timerPatrouille = 0f;
        private float timerDestination = 0f;
        private const float intervalleDestination = 0.2f;
        private Vector3 pointPatrouille;

        // Gel et lenteur (serveur)
        private float multiplicateur = 1f, finRalenti = -1f;
        private bool Fige => Time.time < finRalenti && multiplicateur <= 0f;
        private float Allure => Time.time < finRalenti ? multiplicateur : 1f;

        public void Ralentir(float nouveau, float duree)
        {
            multiplicateur = Time.time < finRalenti ? Mathf.Min(multiplicateur, nouveau) : nouveau;
            finRalenti = Mathf.Max(finRalenti, Time.time + duree);
        }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            health.surMort.AddListener(SurMort);
        }

        private void Start()
        {
            // Réseau : l'IA ne réfléchit que sur le serveur. Chez les clients, l'ennemi est
            // déplacé par son NetworkTransform : son NavMeshAgent le contredirait.
            if (!Network.Reseau.AAutorite())
            {
                agent.enabled = false;
                enabled = false;
                return;
            }

            TrouverJoueur();
            ChoisirNouveauPointPatrouille();
        }

        /// <summary>
        /// Choisit sa cible : le joueur VIVANT le plus proche (il peut y en avoir jusqu'à 6).
        /// Réévalué toutes les 0,5 s : l'ennemi change de cible si un autre joueur est plus près.
        /// </summary>
        private void TrouverJoueur()
        {
            Network.JoueurReseau plusProche = Network.JoueurReseau.PlusProche(transform.position);
            GameObject go = plusProche != null ? plusProche.gameObject : null;

            // Joueur sans composant réseau (scène de test) : ancienne méthode
            if (go == null && Network.JoueurReseau.Tous.Count == 0)
                go = GameObject.FindWithTag("Player");

            joueur = go != null ? go.transform : null;
            healthJoueur = go != null ? go.GetComponent<Health>() : null;
        }

        private float timerRechercheJoueur = 0f;

        private void Update()
        {
            if (!health.EstEnVie) return;

            if (agent.isActiveAndEnabled && agent.isStopped != Fige) agent.isStopped = Fige;
            if (Fige) return; // gelé : ni déplacement, ni attaque

            timerRechercheJoueur += Time.deltaTime;
            if (timerRechercheJoueur >= 0.5f)
            {
                timerRechercheJoueur = 0f;
                TrouverJoueur();
            }

            timerAttaque += Time.deltaTime;
            timerDestination += Time.deltaTime;

            float dist = DistanceJoueur();

            switch (etat)
            {
                case EtatIA.Patrouille: MajPatrouille(dist); break;
                case EtatIA.Poursuite: MajPoursuite(dist); break;
                case EtatIA.Attaque: MajAttaque(dist); break;
            }
        }

        // ─────────────────────────────────────────────────────────
        //  ÉTAT : PATROUILLE
        // ─────────────────────────────────────────────────────────

        private void MajPatrouille(float dist)
        {
            agent.speed = vitessePatrouille * Allure;

            if (joueur != null && dist <= rayonDetection)
            {
                etat = EtatIA.Poursuite;
                return;
            }

            // Si on est arrivé au point de patrouille, attend puis en choisit un nouveau
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
            {
                timerPatrouille += Time.deltaTime;
                if (timerPatrouille >= attentePatrouille)
                {
                    timerPatrouille = 0f;
                    ChoisirNouveauPointPatrouille();
                }
            }
        }

        private void ChoisirNouveauPointPatrouille()
        {
            // Choisit un point aléatoire autour de la position actuelle
            Vector3 directionAleatoire = Random.insideUnitSphere * rayonPatrouille;
            directionAleatoire += transform.position;

            // Vérifie que ce point est sur le NavMesh
            if (NavMesh.SamplePosition(directionAleatoire, out NavMeshHit hit, rayonPatrouille, NavMesh.AllAreas))
            {
                pointPatrouille = hit.position;
                agent.SetDestination(pointPatrouille);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  ÉTAT : POURSUITE
        // ─────────────────────────────────────────────────────────

        private void MajPoursuite(float dist)
        {
            agent.speed = vitessePoursuite * Allure;

            if (joueur == null || dist > rayonPerteDeSight)
            {
                etat = EtatIA.Patrouille;
                ChoisirNouveauPointPatrouille();
                return;
            }

            if (dist <= distanceAttaque)
            {
                agent.ResetPath();
                etat = EtatIA.Attaque;
                return;
            }

            if (timerDestination >= intervalleDestination)
            {
                timerDestination = 0f;
                agent.SetDestination(joueur.position);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  ÉTAT : ATTAQUE
        // ─────────────────────────────────────────────────────────

        private void MajAttaque(float dist)
        {
            if (joueur == null || dist > distanceAttaque * 1.5f)
            {
                etat = EtatIA.Poursuite;
                return;
            }

            Vector3 direction = (joueur.position - transform.position);
            direction.y = 0f;
            if (direction != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(direction);

            // Attaque si le cooldown est écoulé
            if (timerAttaque >= delaiEntreAttaques)
            {
                timerAttaque = 0f;
                Attaquer();
            }
        }

        private void Attaquer()
        {
            if (healthJoueur != null && healthJoueur.EstEnVie)
            {
                healthJoueur.RecevoirDegats(degatsAttaque, gameObject);
                Journal.Log($"🤖 {gameObject.name} attaque le joueur pour {degatsAttaque} dégâts !");
            }
        }

        // ─────────────────────────────────────────────────────────
        //  UTILITAIRES
        // ─────────────────────────────────────────────────────────

        private float DistanceJoueur()
        {
            if (joueur == null) return Mathf.Infinity;
            return Vector3.Distance(transform.position, joueur.position);
        }

        private void SurMort()
        {
            // Désactive l'agent NavMesh à la mort
            agent.enabled = false;

            // Notifie le GameManager
            Game.GameManager.Instance?.EnregistrerKillJoueur();

            // Le joueur qui l'a eu gagne une élimination (tableau des scores, mode survie)
            // AjouterKill ne fait rien hors serveur.
            GameObject attaquant = health.DernierAttaquant;
            var tueur = attaquant != null ? attaquant.GetComponentInParent<Network.JoueurReseau>() : null;
            if (tueur != null) tueur.AjouterKill();
        }

        /// <summary>
        /// Dessine les rayons de détection dans la Scene view.
        /// </summary>
        private void OnDrawGizmosSelected()
        {
            // Rayon de détection (jaune)
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, rayonDetection);

            // Rayon de perte de vue (rouge)
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, rayonPerteDeSight);

            // Distance d'attaque (rouge vif)
            Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, distanceAttaque);
        }
    }
}