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
    public partial class JoueurReseau : NetworkBehaviour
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

        // ─── Profil et score, synchronisés chez tous ───
        // Le joueur est recréé à chaque changement de scène : son PC renvoie son profil à chaque fois.
        [SyncVar(hook = nameof(OnPseudoChange))] private string pseudo = "Joueur";
        [SyncVar(hook = nameof(OnCouleurChange))] private int couleurIndex = 0;
        [SyncVar(hook = nameof(OnLookChange))] private int codeLook = Game.Look.ParDefaut.Code;
        [SyncVar] private int kills;
        [SyncVar] private int morts;

        public string Pseudo => pseudo;
        public int CouleurIndex => couleurIndex;
        /// <summary>Personnage, boomerang, couleurs et tenue choisis (visuel seulement).</summary>
        public Game.Look Look => Reseau.EnLigne ? Game.Look.DepuisCode(codeLook) : Game.ParametresJeu.Look; // hors réseau : choix local
        public Color Couleur => Game.ParametresJeu.Palette[Mathf.Clamp(couleurIndex, 0, Game.ParametresJeu.Palette.Length - 1)];
        public int Kills => kills;
        public int Morts => morts;

        /// <summary>Déclenché sur ce PC quand le pseudo ou la couleur d'un joueur change.</summary>
        public static event Action<JoueurReseau> SurProfilChange;

        private ApparencePersonnage apparence;

        private void Awake()
        {
            health = GetComponent<Health>();
            // Le modèle du personnage choisi remplace les cubes (rien à configurer dans le prefab)
            apparence = GetComponent<ApparencePersonnage>();
            if (apparence == null) apparence = gameObject.AddComponent<ApparencePersonnage>();
            if (GetComponent<Combat.CombatJoueur>() == null) gameObject.AddComponent<Combat.CombatJoueur>();
        }

        private void OnEnable() => Tous.Add(this);
        private void OnDisable() => Tous.Remove(this);

        // Concept Mirror : appelé uniquement sur le PC qui contrôle ce joueur.
        public override void OnStartLocalPlayer()
        {
            Local = this;
            MasquerTetePourMaCamera();
            AppliquerFov();

            // Envoie mon profil (pseudo, couleur, look) au serveur, qui le diffuse à tous
            if (Reseau.EnLigne)
                CmdDefinirProfil(Game.ParametresJeu.Pseudo, Game.ParametresJeu.Couleur, Game.ParametresJeu.Look.Code);
            apparence.MajVue(true);
            StartCoroutine(Game.CataloguePersonnages.Precharger());

            SurJoueurLocalPret?.Invoke(this);
        }

        public override void OnStartClient()
        {
            AppliquerCouleur();
            apparence.Appliquer(Game.Look.DepuisCode(codeLook));
        }

        [Command]
        private void CmdDefinirProfil(string nouveauPseudo, int nouvelleCouleur, int nouveauLook)
        {
            // Le serveur ne fait pas confiance au client : il nettoie les valeurs
            pseudo = PseudoLibre(Game.ParametresJeu.NettoyerPseudo(nouveauPseudo));
            couleurIndex = Mathf.Clamp(nouvelleCouleur, 0, Game.ParametresJeu.Palette.Length - 1);
            codeLook = Game.Look.DepuisCode(nouveauLook).Code; // corrige les numéros impossibles
            name = $"Player [{pseudo}]";
        }

        /// <summary>Deux joueurs du même nom : « Joueur » puis « Joueur 2 ». Le fil des éliminations et la victoire s'affichent par nom.</summary>
        private string PseudoLibre(string voulu)
        {
            string essai = voulu;
            for (int n = 2; n < 20 && Tous.Exists(j => j != null && j != this && j.pseudo == essai); n++) essai = $"{voulu} {n}";
            return essai;
        }

        // ─── Score (serveur) ───
        public void AjouterKill()
        {
            if (!Reseau.AAutorite(this)) return;
            kills++;
            if (health != null) health.Soigner(Combat.ReglesCombat.SoinParElimination); // récompense l'attaque
        }
        public void AjouterMort() { if (Reseau.AAutorite(this)) morts++; }

        private void OnPseudoChange(string ancien, string nouveau) => SurProfilChange?.Invoke(this);

        private void OnLookChange(int ancien, int nouveau)
        {
            apparence.Appliquer(Game.Look.DepuisCode(nouveau));
            SurProfilChange?.Invoke(this);
        }

        private void OnCouleurChange(int ancien, int nouveau)
        {
            AppliquerCouleur();
            SurProfilChange?.Invoke(this);
        }

        /// <summary>Teint le corps du personnage (objet "Corps") à la couleur du joueur.</summary>
        private void AppliquerCouleur()
        {
            var bloc = new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name != "Corps") continue;
                r.GetPropertyBlock(bloc);
                bloc.SetColor("_BaseColor", Couleur); // shaders URP
                bloc.SetColor("_Color", Couleur);     // shaders classiques
                r.SetPropertyBlock(bloc);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  SIGNAUX POUR LE HUD (le serveur prévient le PC concerné)
        // ─────────────────────────────────────────────────────────

        [SyncVar] private int pingMs;
        public int PingMs => pingMs;
        private float prochainPing;

        // Limite d'envoi : une brûlure inflige des dégâts à chaque frame, on regroupe
        private float prochainSignalDegats, prochainSignalTouche;
        private float degatsCumules;

        [ServerCallback]
        private void Update()
        {
            MajEtatsCombat();
            if (Time.time < prochainPing || netIdentity == null || connectionToClient == null) return;
            prochainPing = Time.time + 1f;
            pingMs = Mathf.RoundToInt((float)(connectionToClient.rtt * 1000.0));
        }

        /// <summary>Serveur : ce joueur a reçu des dégâts venant de cette position.</summary>
        public void SignalerDegatsRecus(Vector3 source, float montant)
        {
            degatsCumules += montant;
            if (Time.time < prochainSignalDegats) return;
            prochainSignalDegats = Time.time + 0.15f;

            float total = degatsCumules;
            degatsCumules = 0f;
            if (Reseau.EnLigne && netIdentity != null && connectionToClient != null) TargetDegatsRecus(source, total);
            else if (!Reseau.EnLigne) Game.EvenementsJeu.SignalerDegatsRecus(source, total);
        }

        /// <summary>Serveur : ce joueur a touché quelqu'un.</summary>
        public void SignalerTouche(bool elimine)
        {
            if (!elimine && Time.time < prochainSignalTouche) return;
            prochainSignalTouche = Time.time + 0.1f;

            if (Reseau.EnLigne && netIdentity != null && connectionToClient != null) TargetTouche(elimine);
            else if (!Reseau.EnLigne) Game.EvenementsJeu.SignalerTouche(elimine);
        }

        [TargetRpc] private void TargetDegatsRecus(Vector3 source, float montant) => Game.EvenementsJeu.SignalerDegatsRecus(source, montant);
        [TargetRpc] private void TargetTouche(bool elimine) => Game.EvenementsJeu.SignalerTouche(elimine);

        /// <summary>Champ de vision choisi dans les options.</summary>
        public void AppliquerFov()
        {
            foreach (Camera cam in GetComponentsInChildren<Camera>(true))
                cam.fieldOfView = Game.ParametresJeu.Fov;
        }

        public override void OnStartServer()
        {
            // Un Player posé à la main dans la scène devient un 2e joueur fantôme
            if (netIdentity.sceneId != 0)
                Debug.LogWarning($"⚠️ '{name}' est posé dans la scène : supprime-le de la Hierarchy. " +
                                 "Le joueur est créé par le NetworkManager (pour modifier le joueur, ouvre Player.prefab).", this);
        }

        public override void OnStopLocalPlayer()
        {
            if (Local == this) Local = null;
        }

        private void Start()
        {
            if (Reseau.EstControleIci(this))
            {
                // Hors réseau, OnStartLocalPlayer n'est jamais appelé
                if (!Reseau.EnLigne)
                {
                    MasquerTetePourMaCamera(); AppliquerFov();
                    apparence.Appliquer(Game.ParametresJeu.Look);
                }
                return;
            }
            DesactiverComposantsLocaux();
        }

        /// <summary>
        /// Ma caméra est dans ma tête : elle ne filme pas le layer "InvisibleAuJoueur" (la tête).
        /// Les autres joueurs, eux, voient ma tête avec leur propre caméra.
        /// </summary>
        private void MasquerTetePourMaCamera()
        {
            int layer = LayerMask.NameToLayer("InvisibleAuJoueur");
            if (layer < 0) return;

            foreach (Camera cam in GetComponentsInChildren<Camera>(true))
                cam.cullingMask &= ~(1 << layer);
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

            // Gelé sur place : tout le monde le voit étourdi
            if (multiplicateur <= 0f)
            {
                if (Reseau.EnLigne && isServer) RpcEtourdi(duree);
                else apparence.JouerEtourdi(duree);
            }
        }

        [ClientRpc] private void RpcEtourdi(float duree) => apparence.JouerEtourdi(duree);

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

        /// <summary>Joueur avec le plus d'éliminations (à égalité : celui qui est mort le moins). Sans allocation : appelé souvent.</summary>
        public static JoueurReseau EnTete()
        {
            JoueurReseau tete = null;
            foreach (JoueurReseau j in Tous)
                if (j != null && (tete == null || j.kills > tete.kills || (j.kills == tete.kills && j.morts < tete.morts))) tete = j;
            return tete;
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
