using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using BoomerangFPS.Game;
using BoomerangFPS.Network;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Menu principal, entièrement construit par code au lancement :
    ///  - fond 3D animé (DecorMenu3D) + dégradé sombre à gauche pour la lisibilité ;
    ///  - titre, boutons JOUER / OPTIONS / QUITTER (survol animé) ;
    ///  - panneau Jouer : profil (pseudo, couleur), solo (choix de l'arène), multijoueur ;
    ///  - panneau Options (partagé avec le menu Échap).
    /// L'ancienne interface posée dans la scène est simplement masquée.
    /// </summary>
    public class MenuManager : MonoBehaviour
    {
        private const string Version = "v0.4 • prototype";

        private static readonly string[] Astuces =
        {
            "Astuce : maintiens le clic pour charger un lancer plus puissant.",
            "Astuce : ton boomerang revient vers toi. Ne te trouve pas sur son chemin… ni sur celui des autres.",
            "Astuce : les livres donnent des sorts. Certains sont des malus !",
            "Astuce : Tab affiche le tableau des scores.",
            "Astuce : les tremplins t'envoient en hauteur. Pratique pour surprendre.",
            "Astuce : les pics prennent une teinte rouge juste avant de sortir.",
        };

        private RectTransform racine;
        private RectTransform panneauJouer;
        private RectTransform panneauReglages;
        private RectTransform colonneBoutons;
        private Text texteStatut;
        private Text texteAstuce;
        private InputField champPseudo;
        private InputField champAdresse;
        private Dropdown listeArenes;
        private readonly List<Button> pastilles = new List<Button>();
        private readonly List<Button> boutonsPerso = new List<Button>();
        private Button boutonCouleurs, boutonTenue, boutonBoomerang;
        private ApercuPersonnageMenu apercu;
        private List<MapData> arenes = new List<MapData>();
        private int indexAstuce;
        private float prochaineAstuce;

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;

            // Reset les scores de manches (mode solo)
            PlayerPrefs.DeleteKey("MancheJoueur");
            PlayerPrefs.DeleteKey("MancheEnnemi");
            PlayerPrefs.DeleteKey("MancheActuelle");

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("MenuManager : aucun Canvas dans la scène.");
                return;
            }
            PreparerCanvas(canvas);

            // L'ancienne interface de la scène est masquée : tout est reconstruit ci-dessous
            foreach (Transform enfant in canvas.transform)
                enfant.gameObject.SetActive(false);

            racine = PleinEcran("MenuPrincipal (auto)", canvas.transform);
            DecorMenu3D.Creer();
            apercu = ApercuPersonnageMenu.Creer();

            ConstruireFond();
            ConstruireTitreEtBoutons();
            ConstruirePiedDePage();
            ConstruirePanneauJouer();
            panneauReglages = PanneauOptions.Construire(racine, CacherOptions);
            Decaler(panneauReglages);

            panneauJouer.gameObject.SetActive(false);
            panneauReglages.gameObject.SetActive(false);

            // Revenu au menu après une déconnexion : on explique pourquoi
            if (!string.IsNullOrEmpty(NetworkManagerBoomerang.DernierMessage))
            {
                Jouer();
                Statut(NetworkManagerBoomerang.DernierMessage, ThemeUI.Erreur);
                NetworkManagerBoomerang.DernierMessage = "";
            }
        }

        private void Update()
        {
            // Échap ferme le panneau ouvert
            var clavier = UnityEngine.InputSystem.Keyboard.current;
            if (clavier != null && clavier.escapeKey.wasPressedThisFrame) CacherOptions();

            if (texteAstuce != null && Time.unscaledTime >= prochaineAstuce)
            {
                texteAstuce.text = Astuces[indexAstuce % Astuces.Length];
                indexAstuce++;
                prochaineAstuce = Time.unscaledTime + 7f;
            }
        }

        // ─────────────────────────────────────────────────────────
        //  ACTIONS (noms inchangés : d'anciens boutons de la scène peuvent les appeler)
        // ─────────────────────────────────────────────────────────

        public void Jouer()
        {
            if (panneauReglages != null) panneauReglages.gameObject.SetActive(false);
            if (panneauJouer != null) panneauJouer.gameObject.SetActive(true);
            MajAmis();
        }

        public void AfficherOptions()
        {
            if (panneauJouer != null) panneauJouer.gameObject.SetActive(false);
            if (panneauReglages != null) panneauReglages.gameObject.SetActive(true);
        }

        public void CacherOptions()
        {
            ParametresJeu.Sauvegarder();
            if (panneauReglages != null) panneauReglages.gameObject.SetActive(false);
            if (panneauJouer != null) panneauJouer.gameObject.SetActive(false);
        }

        public void Quitter()
        {
            ParametresJeu.Sauvegarder();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ─────────────────────────────────────────────────────────
        //  FOND, TITRE, BOUTONS
        // ─────────────────────────────────────────────────────────

        private static void PreparerCanvas(Canvas canvas)
        {
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        }

        private void ConstruireFond()
        {
            // Dégradé sombre à gauche (sous le titre et les boutons), vignette sur les bords
            RectTransform gauche = Ancre("DegradeGauche", racine, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0), new Vector2(1100, 0));
            gauche.pivot = new Vector2(0, 0.5f);
            Image g = gauche.gameObject.AddComponent<Image>();
            g.sprite = ThemeUI.DegradeHorizontal;
            g.color = new Color(0.02f, 0.025f, 0.045f, 0.92f);
            g.raycastTarget = false;

            Image v = PleinEcran("Vignette", racine).gameObject.AddComponent<Image>();
            v.sprite = ThemeUI.Vignette;
            v.color = new Color(1, 1, 1, 0.8f);
            v.raycastTarget = false;
        }

        private void ConstruireTitreEtBoutons()
        {
            RectTransform titre = Ancre("Titre", racine, new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -150), new Vector2(900, 140));
            titre.pivot = new Vector2(0, 1);
            Text t = Texte(titre, $"BOOMERANG<color=#{ThemeUI.Hex(ThemeUI.Accent)}>FPS</color>", 118, FontStyle.Bold, TextAnchor.UpperLeft);
            var ombre = t.gameObject.AddComponent<Shadow>();
            ombre.effectColor = new Color(0, 0, 0, 0.6f);
            ombre.effectDistance = new Vector2(5, -5);

            RectTransform sousTitre = Ancre("SousTitre", racine, new Vector2(0, 1), new Vector2(0, 1), new Vector2(136, -292), new Vector2(900, 40));
            sousTitre.pivot = new Vector2(0, 1);
            Text st = Texte(sousTitre, "LANCE.  RATTRAPE.  ÉLIMINE.", 26, FontStyle.Bold, TextAnchor.UpperLeft);
            st.color = ThemeUI.AccentClair;

            // Trait d'accent sous le sous-titre
            RectTransform trait = Ancre("Trait", racine, new Vector2(0, 1), new Vector2(0, 1), new Vector2(136, -342), new Vector2(120, 5));
            trait.pivot = new Vector2(0, 1);
            Image it = trait.gameObject.AddComponent<Image>();
            ConstructeurUI.Habiller(it, ThemeUI.ArrondiPetit, ThemeUI.Accent);
            it.raycastTarget = false;

            colonneBoutons = Ancre("Boutons", racine, new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -430), new Vector2(520, 320));
            colonneBoutons.pivot = new Vector2(0, 1);
            BoutonMenu("JOUER", 0, Jouer);
            BoutonMenu("OPTIONS", 1, AfficherOptions);
            BoutonMenu("QUITTER", 2, Quitter);
        }

        /// <summary>Gros bouton texte du menu : au survol, il devient orange, glisse et une barre apparaît.</summary>
        private void BoutonMenu(string libelle, int rang, UnityEngine.Events.UnityAction action)
        {
            RectTransform rt = Ancre("Bouton " + libelle, colonneBoutons, new Vector2(0, 1), new Vector2(0, 1),
                                     new Vector2(0, -rang * 92), new Vector2(480, 80));
            rt.pivot = new Vector2(0, 1);
            Image zone = rt.gameObject.AddComponent<Image>();
            zone.color = Color.clear; // invisible, mais attrape la souris

            RectTransform barre = Ancre("Barre", rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(8, 46));
            barre.pivot = new Vector2(0, 0.5f);
            Image imgBarre = barre.gameObject.AddComponent<Image>();
            ConstructeurUI.Habiller(imgBarre, ThemeUI.ArrondiPetit, new Color(ThemeUI.Accent.r, ThemeUI.Accent.g, ThemeUI.Accent.b, 0f));
            imgBarre.raycastTarget = false;

            RectTransform rtTexte = Ancre("Texte", rt, Vector2.zero, Vector2.one, new Vector2(28, 0), new Vector2(-28, 0));
            Text texte = Texte(rtTexte, libelle, 54, FontStyle.Bold, TextAnchor.MiddleLeft);
            texte.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);

            Button b = rt.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(action);

            var effet = rt.gameObject.AddComponent<EffetBouton>();
            effet.echelleSurvol = 1.03f;
            effet.glissementSurvol = 18f;
            effet.cibleCouleur = texte;
            effet.couleurNormale = Color.white;
            effet.couleurSurvol = ThemeUI.Accent;
            effet.barreSurvol = imgBarre;
        }

        private void ConstruirePiedDePage()
        {
            RectTransform astuce = Ancre("Astuce", racine, new Vector2(0, 0), new Vector2(0, 0), new Vector2(136, 50), new Vector2(1200, 34));
            astuce.pivot = new Vector2(0, 0);
            texteAstuce = Texte(astuce, "", 21, FontStyle.Italic, TextAnchor.MiddleLeft);
            texteAstuce.color = ThemeUI.TexteDoux;

            RectTransform version = Ancre("Version", racine, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 30), new Vector2(400, 30));
            version.pivot = new Vector2(1, 0);
            Text v = Texte(version, Version, 18, FontStyle.Normal, TextAnchor.MiddleRight);
            v.color = new Color(1, 1, 1, 0.35f);
        }

        // ─────────────────────────────────────────────────────────
        //  PANNEAU JOUER
        // ─────────────────────────────────────────────────────────

        private void ConstruirePanneauJouer()
        {
            panneauJouer = ConstructeurUI.Panneau(racine, "PanneauJouer", new Vector2(660, 962));
            Decaler(panneauJouer);
            ConstructeurUI.Texte(panneauJouer, "JOUER", 38, FontStyle.Bold, TextAnchor.MiddleCenter, 54);

            // ─── Profil ───
            ConstructeurUI.Section(panneauJouer, "Ton profil");
            champPseudo = ConstructeurUI.Champ(panneauJouer, ParametresJeu.Pseudo, "Pseudo", ParametresJeu.LongueurMaxPseudo);
            champPseudo.onEndEdit.AddListener(p => { ParametresJeu.Pseudo = p; champPseudo.text = ParametresJeu.Pseudo; });

            RectTransform couleurs = ConstructeurUI.Ligne(panneauJouer, 46);
            var layout = couleurs.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandWidth = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 16;
            layout.padding = new RectOffset(4, 0, 0, 0);
            for (int i = 0; i < ParametresJeu.Palette.Length; i++)
            {
                int index = i;
                pastilles.Add(ConstructeurUI.Pastille(couleurs, ParametresJeu.Palette[i], () => ChoisirCouleur(index)));
            }
            ChoisirCouleur(ParametresJeu.Couleur);

            // ─── Personnage, couleurs, tenue, boomerang ───
            ConstructeurUI.Section(panneauJouer, "Ton personnage");
            RectTransform lignePerso = ConstructeurUI.Ligne(panneauJouer, 44);
            lignePerso.GetComponent<HorizontalLayoutGroup>().spacing = 6;
            for (int i = 0; i < CataloguePersonnages.Tous.Length; i++)
            {
                int index = i;
                var fiche = CataloguePersonnages.Tous[i];
                boutonsPerso.Add(ConstructeurUI.BoutonColore(lignePerso, fiche.Court, () => ChoisirPersonnage(index), fiche.Couleur, 44, 16));
            }
            // Un clic = le choix suivant (visuel seulement : aucun avantage en jeu)
            RectTransform ligneLook = ConstructeurUI.Ligne(panneauJouer, 54);
            ligneLook.GetComponent<HorizontalLayoutGroup>().spacing = 6;
            boutonCouleurs = ConstructeurUI.BoutonColore(ligneLook, "", () => ModifierLook((ref Look l) => l.variante = (l.variante + 1) % CataloguePersonnages.NombreVariantes), ThemeUI.Secondaire, 54, 16);
            boutonTenue = ConstructeurUI.BoutonColore(ligneLook, "", () => ModifierLook((ref Look l) => l.tenue = (l.tenue + 1) % CataloguePersonnages.Tenues.Length), ThemeUI.Secondaire, 54, 16);
            boutonBoomerang = ConstructeurUI.BoutonColore(ligneLook, "", () => ModifierLook((ref Look l) => l.boomerang = (l.boomerang + 1) % CataloguePersonnages.Tous.Length), ThemeUI.Secondaire, 54, 16);
            AfficherLook();

            // ─── Solo ───
            ConstructeurUI.Section(panneauJouer, "Solo contre l'IA");
            RectTransform ligneSolo = ConstructeurUI.Ligne(panneauJouer, 52);
            arenes = ArenesDisponibles();
            if (arenes.Count > 0)
            {
                listeArenes = ConstructeurUI.Liste(ligneSolo, null, arenes.Select(a => a.nomAffiche).ToList(), 0, _ => { });
                listeArenes.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
            }
            ConstructeurUI.Bouton(ligneSolo, "Lancer", LancerSolo);

            // ─── Multijoueur ───
            ConstructeurUI.Section(panneauJouer, "Multijoueur (jusqu'à 6)");
            RectTransform ligneHeberger = ConstructeurUI.Ligne(panneauJouer, 52);
            ConstructeurUI.Bouton(ligneHeberger, "Héberger (Steam)", HebergerSteam);
            ConstructeurUI.Bouton(ligneHeberger, "Héberger (adresse IP)", Heberger, principal: false);
            RectTransform ligneRejoindre = ConstructeurUI.Ligne(panneauJouer, 50);
            champAdresse = ConstructeurUI.Champ(ligneRejoindre, ParametresJeu.DerniereAdresse, "Adresse IP de l'hôte");
            ConstructeurUI.Bouton(ligneRejoindre, "Rejoindre", Rejoindre, principal: false);
            ConstruireAmisSteam();

            texteStatut = ConstructeurUI.Texte(panneauJouer, "", 20, FontStyle.Italic, TextAnchor.MiddleCenter, 34);
            ConstructeurUI.Bouton(panneauJouer, "Retour", CacherOptions, principal: false, hauteur: 46);
        }

        /// <summary>Arènes connues du NetworkManager (fiches MapData), sans doublon de scène.</summary>
        private static List<MapData> ArenesDisponibles()
        {
            var nm = NetworkManagerBoomerang.Instance;
            if (nm == null || nm.cartes == null) return new List<MapData>();
            return nm.cartes.Where(c => c != null && !string.IsNullOrEmpty(c.scene))
                            .GroupBy(c => c.scene).Select(g => g.First()).ToList();
        }

        private void ChoisirCouleur(int index)
        {
            ParametresJeu.Couleur = index;
            for (int i = 0; i < pastilles.Count; i++)
                ConstructeurUI.SelectionnerPastille(pastilles[i], i == ParametresJeu.Couleur);
        }

        private void ChoisirPersonnage(int index)
        {
            // Un nouveau personnage arrive avec son boomerang et ses couleurs d'origine ; la tenue est gardée
            Look look = ParametresJeu.Look;
            if (look.personnage != index) { look.personnage = index; look.boomerang = index; look.variante = 0; }
            ParametresJeu.Look = look;
            AfficherLook();
        }

        private delegate void Modification(ref Look look);

        private void ModifierLook(Modification modifier)
        {
            Look look = ParametresJeu.Look;
            modifier(ref look);
            ParametresJeu.Look = look;
            AfficherLook();
        }

        private void AfficherLook()
        {
            Look look = ParametresJeu.Look;
            int choisi = look.personnage;
            for (int i = 0; i < boutonsPerso.Count; i++)
            {
                Color c = CataloguePersonnages.Tous[i].Couleur;
                Color fond = i == choisi ? c : Color.Lerp(c, ThemeUI.Panneau, 0.6f);
                var effet = boutonsPerso[i].GetComponent<EffetBouton>();
                if (effet != null) { effet.couleurNormale = fond; effet.couleurSurvol = ThemeUI.Eclaircir(fond, 0.18f); }
                boutonsPerso[i].GetComponent<Image>().color = fond;
            }
            Libelle(boutonCouleurs, "Couleurs", CataloguePersonnages.NomVariante(choisi, look.variante));
            Libelle(boutonTenue, "Tenue", CataloguePersonnages.Tenues[look.tenue].Nom);
            Libelle(boutonBoomerang, "Boomerang", CataloguePersonnages.Get(look.boomerang).Boomerang);
            if (apercu != null) apercu.Afficher(look);
        }

        private static void Libelle(Button bouton, string titre, string valeur)
        {
            Text texte = bouton != null ? bouton.GetComponentInChildren<Text>() : null;
            if (texte != null) texte.text = $"<size=12>{titre}</size>\n{valeur}  ›";
        }

        private void Statut(string texte, Color couleur)
        {
            texteStatut.text = texte;
            texteStatut.color = couleur;
        }

        private bool PreparerLancement()
        {
            ParametresJeu.Pseudo = champPseudo.text;
            ParametresJeu.Sauvegarder();

            if (NetworkManagerBoomerang.Instance == null)
            {
                Statut("NetworkManager absent : lance l'outil BoomerangFPS → Configurer le projet.", ThemeUI.Erreur);
                return false;
            }
            return true;
        }

        private void LancerSolo()
        {
            if (!PreparerLancement()) return;
            MapData arene = listeArenes != null && listeArenes.value < arenes.Count ? arenes[listeArenes.value] : null;
            Statut(arene != null ? $"Chargement de {arene.nomAffiche}…" : "Chargement de l'arène…", ThemeUI.TexteDoux);
            NetworkManagerBoomerang.Instance.LancerSolo(arene != null ? arene.scene : null);
        }

        private void Heberger()
        {
            if (!PreparerLancement()) return;
            Statut("Création de la partie…", ThemeUI.TexteDoux);
            NetworkManagerBoomerang.Instance.Heberger();
        }

        // ─── Steam ───

        private List<SteamBoomerang.Ami> amis = new List<SteamBoomerang.Ami>();
        private Dropdown listeAmis;

        private void ConstruireAmisSteam()
        {
            if (!SteamBoomerang.Pret) return; // Steam n'est pas ouvert : la ligne n'apparaît pas
            RectTransform ligne = ConstructeurUI.Ligne(panneauJouer, 50);
            listeAmis = ConstructeurUI.Liste(ligne, null, new List<string> { "" }, 0, _ => { });
            listeAmis.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
            ConstructeurUI.Bouton(ligne, "Rejoindre", RejoindreSteam, principal: false);
            MajAmis();
        }

        private void MajAmis()
        {
            if (listeAmis == null) return;
            amis = SteamBoomerang.AmisEnPartie();
            listeAmis.ClearOptions();
            listeAmis.AddOptions(amis.Count > 0 ? amis.Select(a => a.nom).ToList() : new List<string> { "Aucun ami Steam en partie" });
        }

        private bool SteamDisponible()
        {
            if (SteamBoomerang.Pret) return true;
            Statut("Steam n'est pas ouvert. Lance Steam, puis relance le jeu.", ThemeUI.Erreur);
            return false;
        }

        private void HebergerSteam()
        {
            if (!SteamDisponible() || !PreparerLancement()) return;
            Statut("Création de la partie sur Steam…", ThemeUI.TexteDoux);
            SteamBoomerang.Heberger();
        }

        private void RejoindreSteam()
        {
            if (!SteamDisponible() || !PreparerLancement()) return;
            if (listeAmis.value >= amis.Count) { MajAmis(); Statut("Aucun ami Steam en partie pour l'instant.", ThemeUI.TexteDoux); return; }
            Statut($"Connexion à {amis[listeAmis.value].nom}…", ThemeUI.TexteDoux);
            SteamBoomerang.Rejoindre(amis[listeAmis.value].lobby);
        }

        private void SurEchecSteam(string message)
        {
            Jouer();
            Statut(message, ThemeUI.Erreur);
        }

        private void OnEnable() => SteamBoomerang.SurEchec += SurEchecSteam;
        private void OnDisable() => SteamBoomerang.SurEchec -= SurEchecSteam;

        private void Rejoindre()
        {
            if (!PreparerLancement()) return;
            ParametresJeu.DerniereAdresse = champAdresse.text;
            ParametresJeu.Sauvegarder();
            Statut($"Connexion à {ParametresJeu.DerniereAdresse}…", ThemeUI.TexteDoux);
            NetworkManagerBoomerang.Instance.Rejoindre(ParametresJeu.DerniereAdresse);
        }

        // ─────────────────────────────────────────────────────────
        //  BRIQUES
        // ─────────────────────────────────────────────────────────

        /// <summary>Les panneaux s'ouvrent à droite (le titre et les boutons restent visibles à gauche).</summary>
        private static void Decaler(RectTransform panneau) => panneau.anchoredPosition = new Vector2(400, 0);

        private static RectTransform PleinEcran(string nom, Transform parent) =>
            Ancre(nom, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        private static RectTransform Ancre(string nom, Transform parent, Vector2 min, Vector2 max, Vector2 position, Vector2 taille)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.anchoredPosition = position;
            rt.sizeDelta = taille;
            return rt;
        }

        private static Text Texte(RectTransform rt, string contenu, int taille, FontStyle style, TextAnchor alignement)
        {
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = ConstructeurUI.Police;
            t.text = contenu;
            t.fontSize = taille;
            t.fontStyle = style;
            t.alignment = alignement;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
