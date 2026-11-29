using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using BoomerangFPS.Player;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Composant réseau posé sur la racine du prefab Player.
    /// - Prévient le reste du jeu quand le joueur LOCAL (celui contrôlé sur ce PC) est prêt.
    /// - Tient la liste de tous les joueurs (pour l'IA, le score...).
    /// - Sur les joueurs DISTANTS, coupe ce qui ne doit tourner que chez leur propriétaire :
    ///   lecture du clavier/souris, caméra, son.
    /// - Transmet au propriétaire les effets qui touchent son mouvement (lenteur, gel),
    ///   car c'est son PC qui déplace son personnage.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)] // avant les scripts de contrôle
    public class JoueurReseau : NetworkBehaviour
    {
        /// <summary>Le joueur contrôlé sur ce PC (null tant qu'il n'est pas apparu).</summary>
        public static JoueurReseau Local { get; private set; }

        /// <summary>Tous les joueurs présents.</summary>
        public static readonly List<JoueurReseau> Tous = new List<JoueurReseau>();

        /// <summary>Déclenché une fois, quand le joueur local vient d'apparaître.</summary>
        public static event Action<JoueurReseau> SurJoueurLocalPret;

        private Health health;
        public Health Health => health;
        public bool EstEnVie => health == null || health.EstEnVie;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void OnEnable() => Tous.Add(this);
        private void OnDisable() => Tous.Remove(this);

        // Concept Mirror : appelé uniquement sur le PC qui contrôle ce joueur.
        public override void OnStartLocalPlayer()
        {
            Local = this;
            SurJoueurLocalPret?.Invoke(this);
        }

        public override void OnStopLocalPlayer()
        {
            if (Local == this) Local = null;
        }

        private void Start()
        {
            // Hors réseau, le joueur est forcément contrôlé ici : on ne coupe rien
            if (Reseau.EstControleIci(this)) return;
            DesactiverComposantsLocaux();
        }

        /// <summary>Un joueur distant n'écoute pas notre clavier et ne filme pas pour nous.</summary>
        private void DesactiverComposantsLocaux()
        {
            var mouvement = GetComponent<PlayerMovement>();
            if (mouvement != null) mouvement.enabled = false;

            var look = GetComponent<PlayerLook>();
            if (look != null) look.enabled = false;

            foreach (Camera cam in GetComponentsInChildren<Camera>(true))
                cam.enabled = false;

            foreach (AudioListener ecoute in GetComponentsInChildren<AudioListener>(true))
                ecoute.enabled = false;

            // Sa caméra ne doit pas être prise pour "la" caméra principale par Camera.main
            foreach (Camera cam in GetComponentsInChildren<Camera>(true))
                if (cam.CompareTag("MainCamera")) cam.tag = "Untagged";
        }

        private void OnDestroy()
        {
            if (Local == this) Local = null;
        }

        // ─────────────────────────────────────────────────────────
        //  EFFETS SUR LE MOUVEMENT (décidés par le serveur, appliqués par le propriétaire)
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Ralentit ce joueur (multiplicateur 0 = gelé). À appeler sur le serveur.
        /// </summary>
        public void Ralentir(float multiplicateur, float duree)
        {
            if (Reseau.EnLigne && netIdentity != null && connectionToClient != null)
                TargetRalentir(multiplicateur, duree);
            else
                AppliquerRalentissement(multiplicateur, duree);
        }

        // Concept Mirror : une [TargetRpc] s'exécute uniquement chez le propriétaire de l'objet.
        [TargetRpc]
        private void TargetRalentir(float multiplicateur, float duree)
        {
            AppliquerRalentissement(multiplicateur, duree);
        }

        private void AppliquerRalentissement(float multiplicateur, float duree)
        {
            var mouvement = GetComponent<PlayerMovement>();
            if (mouvement != null) mouvement.Ralentir(multiplicateur, duree);
        }

        /// <summary>Joueur vivant le plus proche d'une position (null s'il n'y en a aucun).</summary>
        public static JoueurReseau PlusProche(Vector3 position)
        {
            JoueurReseau meilleur = null;
            float meilleureDistance = float.MaxValue;

            foreach (JoueurReseau j in Tous)
            {
                if (j == null || !j.EstEnVie) continue;
                float d = (j.transform.position - position).sqrMagnitude;
                if (d < meilleureDistance)
                {
                    meilleureDistance = d;
                    meilleur = j;
                }
            }
            return meilleur;
        }

        // Remet les statiques à zéro à chaque Play, même si le "Domain Reload" est désactivé.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques()
        {
            Local = null;
            Tous.Clear();
            SurJoueurLocalPret = null;
        }
    }
}
