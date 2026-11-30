using System.Collections;
using Mirror;
using UnityEngine;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Network;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Gère la mort et la réapparition du joueur.
    /// - Sur le PC du joueur : coupe les contrôles, libère le curseur, affiche l'écran de mort.
    /// - Sur le serveur : prévient le GameManager (solo : la manche est perdue)
    ///   ou, s'il n'y en a pas (multi), fait réapparaître le joueur après un délai.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerDeath : NetworkBehaviour
    {
        [Header("=== Références ===")]
        [SerializeField] private GameObject canvasMort;
        [SerializeField] private PlayerMovement scriptMouvement;
        [SerializeField] private BoomerangLauncher scriptLancer;

        // Référence directe à la caméra pour ne PAS la désactiver
        [SerializeField] private Camera cameraJoueur;

        [Header("=== Réapparition (multi) ===")]
        [Tooltip("Délai avant de réapparaître, quand aucun GameManager ne gère les manches")]
        [SerializeField] private float delaiReapparition = 3f;

        private Health health;

        public bool EstMort { get; private set; }

        private void Awake()
        {
            health = GetComponent<Health>();
            health.surMort.AddListener(SurMort);

            if (canvasMort != null)
                canvasMort.SetActive(false);
        }

        /// <summary>
        /// Donne l'écran de mort de la scène au joueur.
        /// Le joueur est un prefab créé par le réseau : il ne peut pas référencer
        /// un objet de la scène dans l'Inspector, on le lui passe donc à l'apparition.
        /// </summary>
        public void DefinirCanvasMort(GameObject canvas)
        {
            canvasMort = canvas;
            if (canvasMort != null)
                canvasMort.SetActive(false);
        }

        // Appelé sur le serveur ET sur chaque client (événement de Health)
        private void SurMort()
        {
            EstMort = true;
            Debug.Log("💀 Le joueur est mort !");

            if (Reseau.EstControleIci(this))
                CouperControlesLocaux();

            if (Reseau.AAutorite(this))
            {
                CompterLeKill();

                var gameManager = BoomerangFPS.Game.GameManager.Instance;
                if (gameManager != null && gameManager.GereLesManches)
                    gameManager.EnregistrerMortJoueur();        // solo : la manche est perdue, la scène sera rechargée
                else
                    StartCoroutine(ReapparaitreApresDelai());   // multi : on revient en jeu
            }
        }

        /// <summary>Serveur : +1 mort pour moi, +1 kill pour le joueur qui m'a eu (pas de kill pour un suicide).</summary>
        private void CompterLeKill()
        {
            JoueurReseau moi = GetComponent<JoueurReseau>();
            if (moi != null) moi.AjouterMort();

            GameObject source = health.DernierAttaquant;
            JoueurReseau tueur = source != null ? source.GetComponentInParent<JoueurReseau>() : null;
            if (tueur != null && tueur != moi)
            {
                tueur.AjouterKill();
                Debug.Log($"☠️ {tueur.Pseudo} a éliminé {(moi != null ? moi.Pseudo : name)}");
            }
        }

        private void CouperControlesLocaux()
        {
            // Désactive UNIQUEMENT les scripts de contrôle
            if (scriptMouvement != null) scriptMouvement.enabled = false;
            if (scriptLancer != null) scriptLancer.enabled = false;

            // Désactive aussi PlayerLook pour stopper la caméra
            PlayerLook look = GetComponent<PlayerLook>();
            if (look != null) look.enabled = false;

            // Libère le curseur
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Affiche l'écran de mort
            if (canvasMort != null)
                canvasMort.SetActive(true);
        }

        // ─────────────────────────────────────────────────────────
        //  RÉAPPARITION (décidée par le serveur)
        // ─────────────────────────────────────────────────────────

        private IEnumerator ReapparaitreApresDelai()
        {
            yield return new WaitForSeconds(delaiReapparition);

            Transform point = NetworkManager.singleton != null ? NetworkManager.singleton.GetStartPosition() : null;
            Vector3 position = point != null ? point.position : transform.position;
            Quaternion rotation = point != null ? point.rotation : transform.rotation;

            health.Reinitialiser();

            if (Reseau.EnLigne)
                RpcReapparaitre(position, rotation);
            else
                AppliquerReapparition(position, rotation);
        }

        // Concept Mirror : une [ClientRpc] est appelée par le serveur et s'exécute sur TOUS les clients.
        [ClientRpc]
        private void RpcReapparaitre(Vector3 position, Quaternion rotation)
        {
            AppliquerReapparition(position, rotation);
        }

        private void AppliquerReapparition(Vector3 position, Quaternion rotation)
        {
            EstMort = false;

            // Seul le PC qui contrôle le joueur peut le déplacer : sa position est envoyée
            // au serveur par le NetworkTransform (autorité client sur le mouvement).
            if (!Reseau.EstControleIci(this)) return;

            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false; // un CharacterController actif empêche de téléporter
            transform.SetPositionAndRotation(position, rotation);
            if (cc != null) cc.enabled = true;

            if (scriptMouvement != null) scriptMouvement.enabled = true;
            if (scriptLancer != null) scriptLancer.enabled = true;
            PlayerLook look = GetComponent<PlayerLook>();
            if (look != null) look.enabled = true;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (canvasMort != null)
                canvasMort.SetActive(false);

            Debug.Log("✨ Réapparition !");
        }

        public void Recommencer()
        {
            Debug.Log("🔄 Recommencer !");

            // Réinitialise le curseur avant de recharger
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Recharge la scène (en arrêtant d'abord le host réseau)
            ChargementScene.RechargerSceneActuelle();
        }
    }
}
