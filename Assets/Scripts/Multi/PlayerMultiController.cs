using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

namespace BoomerangFPS.Multi
{
    /// <summary>
    /// Contrôleur du joueur en multi.
    /// - Mouvement avec ZQSD
    /// - Caméra FPS qui suit la souris
    /// - Saut avec Espace
    /// - Vie / dégâts / mort / respawn (autorité serveur)
    /// - Score (kills / morts) + HUD (OnGUI, aucune config de scène requise)
    /// Hérite de NetworkBehaviour pour le multi.
    /// Seul le joueur LOCAL contrôle son perso (isLocalPlayer).
    /// </summary>
    public class PlayerMultiController : NetworkBehaviour
    {
        /// <summary>Tous les joueurs présents (sur chaque client) — utilisé pour le tableau des scores.</summary>
        public static readonly List<PlayerMultiController> TousLesJoueurs = new List<PlayerMultiController>();

        [Header("=== Mouvement ===")]
        [SerializeField] private float vitesseMarche = 5f;
        [SerializeField] private float forceSaut = 8f;
        [SerializeField] private float gravite = -20f;

        [Header("=== Caméra ===")]
        [SerializeField] private Camera cameraJoueur;
        [SerializeField] private float sensibilite = 0.15f;
        [SerializeField] private GameObject teteAcacher;

        [Header("=== Boomerang ===")]
        [SerializeField] private GameObject prefabBoomerang;
        [SerializeField] private Transform pointDeLancement;

        [Header("=== Sol ===")]
        [SerializeField] private float verifSolRayon = 0.3f;
        [SerializeField] private Vector3 verifSolOffset = new Vector3(0, -0.9f, 0);

        [Header("=== Vie ===")]
        [SerializeField] private float vieMax = 100f;
        [SerializeField] private float delaiRespawn = 3f;
        [SerializeField] private float rayonRespawn = 6f;
        [Tooltip("En dessous de cette hauteur, le joueur meurt (chute dans le vide).")]
        [SerializeField] private float hauteurMort = -30f;

        // SyncVar pour la couleur du joueur (synchronisée entre tous les clients)
        [SyncVar(hook = nameof(OnCouleurChangee))]
        private Color couleurJoueur = Color.white;

        [SyncVar(hook = nameof(OnVieChangee))] private float vie = 100f;
        [SyncVar(hook = nameof(OnMortChangee))] private bool estMort;
        [SyncVar] private int kills;
        [SyncVar] private int morts;

        [SerializeField] private Renderer rendererCorps;

        // === Accès publics (lecture) ===
        public bool EstMort => estMort;
        public float Vie => vie;
        public int Kills => kills;
        public int Morts => morts;
        public Color Couleur => couleurJoueur;
        public string Nom => $"Joueur {netId}";

        // === Composants ===
        private CharacterController characterController;
        private Renderer[] renderers;

        // === État ===
        private Vector3 velocite;
        private float rotationCameraX = 0f;
        private bool estAuSol;
        private Vector3 positionSpawn;   // serveur
        private float finRespawn;        // local : heure du respawn
        private float flashDegats;       // local : intensité du flash rouge
        private float hitMarker;         // local : durée restante du hit marker
        private string messageCentre;    // local : "Tu as éliminé ..."
        private float finMessage;
        private float flashCorps;        // tous : flash blanc du corps quand touché

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void OnEnable() => TousLesJoueurs.Add(this);
        private void OnDisable() => TousLesJoueurs.Remove(this);

        public override void OnStartServer()
        {
            positionSpawn = transform.position;
            vie = vieMax;
        }

        /// <summary>
        /// Appelé uniquement sur le joueur local (le joueur qu'on contrôle).
        /// </summary>
        public override void OnStartLocalPlayer()
        {
            // Trouve la caméra automatiquement si pas branchée
            if (cameraJoueur == null)
            {
                cameraJoueur = GetComponentInChildren<Camera>(true); // true = inclut les inactifs
            }

            // Active la caméra UNIQUEMENT pour notre joueur
            if (cameraJoueur != null)
            {
                cameraJoueur.gameObject.SetActive(true);
                Debug.Log("📷 Caméra activée pour le joueur local");
            }
            else
            {
                Debug.LogError("❌ CameraJoueur introuvable !");
            }

            // Cache le curseur
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // Cache la tête pour le joueur LOCAL
            if (teteAcacher != null)
                teteAcacher.SetActive(false);

            Debug.Log("✅ Mon joueur a spawné en multi !");

            // Demande au serveur de me donner une couleur
            CmdDemanderCouleur();
        }

        /// <summary>
        /// Appelé sur TOUS les clients quand l'objet est créé.
        /// Désactive la caméra pour les joueurs distants.
        /// </summary>
        public override void OnStartClient()
        {
            // Désactive la caméra par défaut (on l'active uniquement pour notre perso)
            if (cameraJoueur != null && !isLocalPlayer)
            {
                cameraJoueur.gameObject.SetActive(false);
            }

            // Applique l'état initial (un joueur qui rejoint en cours de partie)
            AppliquerVisibilite(!estMort);
        }

        private void Update()
        {
            MettreAJourFlashCorps();

            // On ne traite les inputs QUE pour notre propre joueur
            if (!isLocalPlayer) return;

            flashDegats = Mathf.MoveTowards(flashDegats, 0f, Time.deltaTime * 1.5f);
            hitMarker = Mathf.MoveTowards(hitMarker, 0f, Time.deltaTime);

            if (estMort) return;

            VerifierSol();
            GererCamera();
            GererMouvement();
            GererLancer();

            // Chute dans le vide
            if (transform.position.y < hauteurMort)
                CmdTomberDansLeVide();
        }

        private void VerifierSol()
        {
            Vector3 positionVerif = transform.position + verifSolOffset;
            LayerMask masque = ~(1 << gameObject.layer);
            estAuSol = Physics.CheckSphere(positionVerif, verifSolRayon, masque);

            if (estAuSol && velocite.y < 0)
                velocite.y = -2f; // colle au sol
        }

        private void GererCamera()
        {
            if (cameraJoueur == null) return;

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 delta = mouse.delta.ReadValue() * sensibilite;

            // Rotation horizontale du joueur (yaw)
            transform.Rotate(Vector3.up, delta.x);

            // Rotation verticale de la caméra (pitch) avec limites
            rotationCameraX -= delta.y;
            rotationCameraX = Mathf.Clamp(rotationCameraX, -85f, 85f);
            cameraJoueur.transform.localRotation = Quaternion.Euler(rotationCameraX, 0, 0);
        }

        private void GererMouvement()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // === Déplacement ===
            float h = 0f;
            float v = 0f;

            if (kb.qKey.isPressed || kb.aKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed) h += 1f;
            if (kb.sKey.isPressed) v -= 1f;
            if (kb.zKey.isPressed || kb.wKey.isPressed) v += 1f;

            Vector3 mouvement = transform.right * h + transform.forward * v;
            characterController.Move(mouvement * vitesseMarche * Time.deltaTime);

            // === Saut ===
            if (kb.spaceKey.wasPressedThisFrame && estAuSol)
            {
                velocite.y = forceSaut;
            }

            // === Gravité ===
            velocite.y += gravite * Time.deltaTime;
            characterController.Move(velocite * Time.deltaTime);
        }

        private void GererLancer()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            // Clic gauche : lance le boomerang
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Vector3 origine = pointDeLancement != null
                    ? pointDeLancement.position
                    : transform.position + transform.forward;
                Vector3 direction = cameraJoueur != null
                    ? cameraJoueur.transform.forward
                    : transform.forward;

                // Demande au serveur de spawn le boomerang
                CmdLancerBoomerang(origine, direction);
            }
        }

        [Command]
        private void CmdLancerBoomerang(Vector3 origine, Vector3 direction)
        {
            if (prefabBoomerang == null || estMort) return;

            // Spawn le boomerang côté serveur
            GameObject boomerang = Instantiate(prefabBoomerang, origine, Quaternion.LookRotation(direction));

            // Configure le boomerang
            BoomerangMultiProjectile proj = boomerang.GetComponent<BoomerangMultiProjectile>();
            if (proj != null)
            {
                proj.Lancer(gameObject, origine, direction);
            }

            // IMPORTANT : Spawn réseau pour que tous les clients le voient
            NetworkServer.Spawn(boomerang);

            Debug.Log("🪃 Boomerang spawné côté serveur");
        }

        [Command]
        private void CmdDemanderCouleur()
        {
            // Le serveur génère une couleur vive aléatoire pour ce joueur
            couleurJoueur = Color.HSVToRGB(Random.value, 0.8f, 1f);
        }

        [Command]
        private void CmdTomberDansLeVide()
        {
            if (estMort) return;
            vie = 0f;
            Mourir(null);
        }

        private void OnCouleurChangee(Color ancienne, Color nouvelle)
        {
            if (rendererCorps != null)
                rendererCorps.material.color = nouvelle;
        }

        // =====================================================================
        //  VIE / DÉGÂTS / MORT  (logique serveur)
        // =====================================================================

        /// <summary>
        /// Inflige des dégâts à ce joueur. Appelé UNIQUEMENT côté serveur (par le boomerang).
        /// </summary>
        [Server]
        public void RecevoirDegats(float degats, PlayerMultiController attaquant)
        {
            if (estMort) return;

            vie = Mathf.Max(0f, vie - degats);

            RpcToucheVisuel();
            if (attaquant != null && attaquant != this)
                attaquant.TargetHitMarker(attaquant.connectionToClient);

            if (vie <= 0f)
                Mourir(attaquant);
        }

        [Server]
        private void Mourir(PlayerMultiController tueur)
        {
            estMort = true;
            morts++;

            if (tueur != null && tueur != this)
            {
                tueur.kills++;
                tueur.TargetMessage(tueur.connectionToClient, $"Tu as éliminé {Nom} !");
            }

            TargetMortLocale(connectionToClient, tueur != null ? tueur.Nom : null, delaiRespawn);
            StartCoroutine(RespawnApresDelai());
        }

        [Server]
        private IEnumerator RespawnApresDelai()
        {
            yield return new WaitForSeconds(delaiRespawn);

            Vector2 offset = Random.insideUnitCircle * rayonRespawn;
            Vector3 position = positionSpawn + new Vector3(offset.x, 0f, offset.y);

            vie = vieMax;
            estMort = false;
            TargetTeleporter(connectionToClient, position);
        }

        // =====================================================================
        //  RÉSEAU → CLIENTS (visuel)
        // =====================================================================

        [ClientRpc]
        private void RpcToucheVisuel()
        {
            flashCorps = 1f;
        }

        [TargetRpc]
        private void TargetHitMarker(NetworkConnectionToClient cible)
        {
            hitMarker = 0.25f;
        }

        [TargetRpc]
        private void TargetMessage(NetworkConnectionToClient cible, string message)
        {
            messageCentre = message;
            finMessage = Time.time + 2.5f;
        }

        [TargetRpc]
        private void TargetMortLocale(NetworkConnectionToClient cible, string nomTueur, float delai)
        {
            finRespawn = Time.time + delai;
            messageCentre = nomTueur != null ? $"Éliminé par {nomTueur}" : "Tu es tombé...";
            finMessage = finRespawn;
            velocite = Vector3.zero;
        }

        /// <summary>
        /// Le mouvement est en autorité client (NetworkTransform ClientToServer),
        /// donc c'est le propriétaire qui doit se téléporter.
        /// </summary>
        [TargetRpc]
        private void TargetTeleporter(NetworkConnectionToClient cible, Vector3 position)
        {
            characterController.enabled = false;
            transform.position = position;
            characterController.enabled = true;
            velocite = Vector3.zero;
            messageCentre = null;
        }

        private void OnVieChangee(float ancienne, float nouvelle)
        {
            if (isLocalPlayer && nouvelle < ancienne)
                flashDegats = Mathf.Clamp01(flashDegats + 0.6f);
        }

        private void OnMortChangee(bool ancien, bool nouveau)
        {
            AppliquerVisibilite(!nouveau);
        }

        /// <summary>Cache/affiche le perso et désactive ses collisions quand il est mort.</summary>
        private void AppliquerVisibilite(bool visible)
        {
            foreach (Renderer r in renderers)
                if (r != null) r.enabled = visible;

            if (characterController != null)
                characterController.enabled = visible;
        }

        private void MettreAJourFlashCorps()
        {
            if (flashCorps <= 0f || rendererCorps == null) return;

            flashCorps = Mathf.MoveTowards(flashCorps, 0f, Time.deltaTime * 5f);
            rendererCorps.material.color = Color.Lerp(couleurJoueur, Color.white, flashCorps);
        }

        // =====================================================================
        //  HUD (OnGUI — fonctionne sans Canvas ni réglage de scène)
        // =====================================================================

        private static Texture2D texBlanche;
        private static GUIStyle styleTexte, styleGros, styleNom;

        private static void InitGUI()
        {
            if (texBlanche != null) return;

            texBlanche = Texture2D.whiteTexture;
            styleTexte = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            styleTexte.normal.textColor = Color.white;
            styleGros = new GUIStyle(styleTexte) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            styleNom = new GUIStyle(styleTexte) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
        }

        private static void Carre(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, texBlanche);
            GUI.color = old;
        }

        private static void TexteOmbre(Rect r, string texte, GUIStyle style)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), texte, style);
            style.normal.textColor = old;
            GUI.Label(r, texte, style);
        }

        private void OnGUI()
        {
            InitGUI();

            if (!isLocalPlayer)
            {
                DessinerBarreAuDessus();
                return;
            }

            float w = Screen.width, h = Screen.height;

            // --- Flash rouge quand on prend des dégâts ---
            if (flashDegats > 0f)
                Carre(new Rect(0, 0, w, h), new Color(1f, 0f, 0f, flashDegats * 0.35f));

            if (estMort)
            {
                Carre(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.55f));
                float reste = Mathf.Max(0f, finRespawn - Time.time);
                TexteOmbre(new Rect(0, h * 0.4f, w, 50), messageCentre ?? "Éliminé", styleGros);
                TexteOmbre(new Rect(0, h * 0.4f + 50, w, 40), $"Réapparition dans {reste:0.0}s", styleTexte.Center());
            }
            else
            {
                // --- Viseur ---
                Color cViseur = hitMarker > 0f ? Color.red : Color.white;
                float taille = hitMarker > 0f ? 10f : 6f;
                Carre(new Rect(w / 2 - taille, h / 2 - 1, taille * 2, 2), cViseur);
                Carre(new Rect(w / 2 - 1, h / 2 - taille, 2, taille * 2), cViseur);

                // --- Message central (kill) ---
                if (!string.IsNullOrEmpty(messageCentre) && Time.time < finMessage)
                    TexteOmbre(new Rect(0, h * 0.3f, w, 50), messageCentre, styleGros);
            }

            // --- Barre de vie ---
            float bw = 300f, bh = 26f, bx = 30f, by = h - 60f;
            float ratio = vieMax > 0 ? vie / vieMax : 0f;
            Carre(new Rect(bx - 3, by - 3, bw + 6, bh + 6), new Color(0, 0, 0, 0.6f));
            Carre(new Rect(bx, by, bw * ratio, bh), Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.2f, 0.85f, 0.3f), ratio));
            TexteOmbre(new Rect(bx + 8, by, bw, bh), $"{Mathf.CeilToInt(vie)} / {Mathf.CeilToInt(vieMax)}", styleTexte);

            // --- Mon score + couleur ---
            Carre(new Rect(bx, by - 34, 22, 22), couleurJoueur);
            TexteOmbre(new Rect(bx + 30, by - 36, 400, 26), $"{Nom}   Kills {kills}   Morts {morts}", styleTexte);

            // --- Tableau des scores (Tab) ---
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.tabKey.isPressed)
                DessinerTableauScores(w, h);
            else
                TexteOmbre(new Rect(w - 230, 20, 220, 26), "[Tab] Scores", styleTexte);
        }

        private void DessinerTableauScores(float w, float h)
        {
            List<PlayerMultiController> tries = new List<PlayerMultiController>(TousLesJoueurs);
            tries.Sort((a, b) => b.kills != a.kills ? b.kills.CompareTo(a.kills) : a.morts.CompareTo(b.morts));

            float lw = 420f, lh = 32f;
            float x = (w - lw) / 2f, y = h * 0.2f;
            Carre(new Rect(x - 10, y - 10, lw + 20, lh * (tries.Count + 1) + 20), new Color(0, 0, 0, 0.7f));
            TexteOmbre(new Rect(x, y, lw, lh), "JOUEUR                         KILLS    MORTS", styleTexte);

            for (int i = 0; i < tries.Count; i++)
            {
                PlayerMultiController p = tries[i];
                float ly = y + lh * (i + 1);
                if (p == this) Carre(new Rect(x - 4, ly, lw + 8, lh - 2), new Color(1, 1, 1, 0.12f));
                Carre(new Rect(x, ly + 6, 18, 18), p.couleurJoueur);
                TexteOmbre(new Rect(x + 28, ly, 220, lh), p.Nom + (p.estMort ? "  (mort)" : ""), styleTexte);
                TexteOmbre(new Rect(x + 270, ly, 60, lh), p.kills.ToString(), styleTexte);
                TexteOmbre(new Rect(x + 350, ly, 60, lh), p.morts.ToString(), styleTexte);
            }
        }

        /// <summary>Nom + mini barre de vie au-dessus des autres joueurs.</summary>
        private void DessinerBarreAuDessus()
        {
            if (estMort) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 ecran = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
            if (ecran.z <= 0f || ecran.z > 60f) return;

            float x = ecran.x, y = Screen.height - ecran.y;
            float bw = 70f, bh = 7f;
            float ratio = vieMax > 0 ? vie / vieMax : 0f;

            TexteOmbre(new Rect(x - 80, y - 26, 160, 20), Nom, styleNom);
            Carre(new Rect(x - bw / 2 - 1, y - 1, bw + 2, bh + 2), new Color(0, 0, 0, 0.7f));
            Carre(new Rect(x - bw / 2, y, bw * ratio, bh), Color.Lerp(Color.red, Color.green, ratio));
        }
    }

    internal static class GUIStyleExt
    {
        public static GUIStyle Center(this GUIStyle s) => new GUIStyle(s) { alignment = TextAnchor.MiddleCenter };
    }
}
