using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Combat;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.Player;
using BoomerangFPS.Spells;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// HUD du joueur local, entièrement construit par code (rien à configurer dans l'éditeur).
    /// Il existe une seule fois pour tout le jeu et s'affiche dès qu'un joueur local existe.
    ///
    /// Il LIT l'état du joueur (PV, boomerang, spells...) et ÉCOUTE EvenementsJeu (dégâts reçus,
    /// cible touchée, éliminations, annonces). Le gameplay ne connaît pas le HUD.
    ///
    ///  Bas gauche  : pseudo, barre de vie        Centre : viseur, hit-marker, jauge de charge
    ///  Bas droite  : boomerang, spells actifs    Autour du centre : direction des dégâts, flèche du boomerang
    ///  Haut centre : annonces, infos de partie   Haut droite : fil des éliminations
    ///  Tab         : tableau des scores           Mort / fin de partie : écrans dédiés
    /// </summary>
    public class HUDJeu : MonoBehaviour
    {
        // ─── Style (direction artistique : coloré, lisible, contours sombres) ───
        private static readonly Color Accent = new Color(1f, 0.6f, 0.15f);
        private static readonly Color FondSombre = new Color(0.05f, 0.06f, 0.09f, 0.65f);
        private static readonly Color Vert = new Color(0.35f, 0.9f, 0.4f);
        private static readonly Color Jaune = new Color(1f, 0.85f, 0.2f);
        private static readonly Color Rouge = new Color(1f, 0.25f, 0.25f);

        private static HUDJeu instance;
        private Font police;
        private Canvas canvas;

        // ─── Joueur suivi ───
        private JoueurReseau joueur;
        private Health health;
        private BoomerangLauncher lanceur;
        private SpellManager spells;
        private PlayerDeath mort;
        private CombatJoueur combat;

        private (GameObject racine, RectTransform rt) jaugeParade, jaugeEsquive;
        private Text texteCombat;
        private float finCombat = -1f, finIndicateurs = -1f, prochaineInfo;
        private int serie;
        private float finSerie = -1f;

        // ─── Éléments ───
        private Text textePseudo, texteVie;
        private Image pastille;
        private RectTransform remplissageVie, retardVie;
        private Image imageVie, imageCharge;
        private int pvAffiches = -1, pvMaxAffiches = -1; // un texte n'est refait que si sa valeur change
        private float ratioRetard = 1f;

        private readonly RectTransform[] branchesViseur = new RectTransform[4];
        private RectTransform hitMarker;
        private Image[] traitsHit;
        private float finHit;
        private bool hitElimination;

        private RectTransform groupeCharge, remplissageCharge;

        private Text texteBoomerang;
        private RectTransform flecheBoomerang;

        private readonly List<(Image fond, Image icone, Text nom)> slotsSpells = new List<(Image, Image, Text)>();

        private readonly List<(RectTransform rt, Image img, float fin, Vector3 source)> indicateurs = new List<(RectTransform, Image, float, Vector3)>();

        private Text texteAnnonce;
        private float debutAnnonce = -99f, finAnnonce;

        private Text texteInfo;

        private readonly List<(Text texte, float fin)> lignesFeed = new List<(Text, float)>();

        private RectTransform ecranMort;
        private Text texteMortTitre, texteMortDetail;
        private string dernierTueur = "";
        private bool etaitMort;

        private RectTransform panneauScores;
        private Text titreScores;
        private readonly List<Text[]> lignesScores = new List<Text[]>();

        private EtiquettesJoueurs etiquettes;

        // ─────────────────────────────────────────────────────────
        //  CRÉATION (une fois pour tout le jeu)
        // ─────────────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Creer()
        {
            if (instance != null) return;
            var go = new GameObject("HUD (auto)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HUDJeu>();
        }

        private void Awake()
        {
            police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            // Pas de GraphicRaycaster : le HUD ne bloque jamais les clics des menus

            ConstruireVie();
            ConstruireViseur();
            ConstruireBoomerangEtSpells();
            ConstruireIndicateurs();
            ConstruireCombat();
            ConstruireHaut();
            ConstruireFeed();
            ConstruireEcranMort();
            ConstruireScores();
            gameObject.AddComponent<HUDLobby>().Construire(transform);

            etiquettes = gameObject.AddComponent<EtiquettesJoueurs>();

            EvenementsJeu.DegatsRecusLocal += SurDegatsRecus;
            EvenementsJeu.ToucheLocal += SurTouche;
            EvenementsJeu.Elimination += SurElimination;
            EvenementsJeu.Annonce += Annoncer;
            EvenementsJeu.Combat += SurCombat;

            canvas.enabled = etiquettes.enabled = false;
            foreach (Canvas c in sousCanvas) c.enabled = false;
        }

        private void OnDestroy()
        {
            EvenementsJeu.DegatsRecusLocal -= SurDegatsRecus;
            EvenementsJeu.ToucheLocal -= SurTouche;
            EvenementsJeu.Elimination -= SurElimination;
            EvenementsJeu.Annonce -= Annoncer;
            EvenementsJeu.Combat -= SurCombat;
            if (instance == this) instance = null;
        }

        // ─────────────────────────────────────────────────────────
        //  MISE À JOUR
        // ─────────────────────────────────────────────────────────

        private void Update()
        {
            JoueurReseau local = JoueurReseau.Local;
            if (canvas.enabled != (local != null))
            {
                canvas.enabled = etiquettes.enabled = local != null;
                foreach (Canvas c in sousCanvas) c.enabled = local != null;
            }
            if (local == null) { joueur = null; return; }

            if (local != joueur) SuivreJoueur(local);

            MajVie();
            MajViseur();
            MajBoomerang();
            MajSpells();
            MajIndicateurs();
            MajCombat();
            MajAnnonce();
            MajInfoPartie();
            MajFeed();
            MajMort();
            MajScores();
        }

        private void SuivreJoueur(JoueurReseau j)
        {
            joueur = j;
            health = j.GetComponent<Health>();
            lanceur = j.GetComponent<BoomerangLauncher>();
            spells = j.GetComponent<SpellManager>();
            mort = j.GetComponent<PlayerDeath>();
            combat = j.GetComponent<CombatJoueur>();
            serie = 0;
            ratioRetard = 1f;
            dernierTueur = "";
            foreach (var ind in indicateurs) ind.img.color = Color.clear;

            // Annonce d'entrée selon le mode
            if (PartieReseau.Instance != null && PartieReseau.Instance.EstActive)
                Annoncer($"Premier à {PartieReseau.Instance.KillsPourGagner} éliminations !", Accent);
            else if (GameManager.Instance != null && GameManager.Instance.GereLesManches)
                Annoncer($"Manche {GameManager.Instance.MancheActuelle}", Accent);
        }

        private void MajVie()
        {
            textePseudo.text = joueur.Pseudo;
            pastille.color = joueur.Couleur;
            if (health == null) return;

            float ratio = Mathf.Clamp01(health.RatioPv);
            remplissageVie.anchorMax = new Vector2(ratio, 1f);
            imageVie.color = ratio > 0.5f ? Vert : ratio > 0.25f ? Jaune : Rouge;

            // Barre "retard" blanche qui rattrape la vraie : on voit combien on vient de perdre
            ratioRetard = ratio > ratioRetard ? ratio : Mathf.MoveTowards(ratioRetard, ratio, Time.deltaTime * 0.6f);
            retardVie.anchorMax = new Vector2(ratioRetard, 1f);

            int pv = Mathf.CeilToInt(health.PvActuels), max = Mathf.CeilToInt(health.PvMax);
            if (pv == pvAffiches && max == pvMaxAffiches) return;
            pvAffiches = pv;
            pvMaxAffiches = max;
            texteVie.text = $"{pv} / {max}";
        }

        private void MajViseur()
        {
            float charge = lanceur != null ? lanceur.RatioCharge : 0f;

            // Les branches s'écartent pendant la charge
            float ecart = 10f + charge * 18f;
            branchesViseur[0].anchoredPosition = new Vector2(0, ecart);
            branchesViseur[1].anchoredPosition = new Vector2(0, -ecart);
            branchesViseur[2].anchoredPosition = new Vector2(ecart, 0);
            branchesViseur[3].anchoredPosition = new Vector2(-ecart, 0);

            if (groupeCharge.gameObject.activeSelf != charge > 0f) groupeCharge.gameObject.SetActive(charge > 0f);
            remplissageCharge.anchorMax = new Vector2(charge, 1f);
            imageCharge.color = Color.Lerp(Jaune, Accent, charge);

            // Hit-marker : un X blanc (rouge si la cible est éliminée), qui s'efface
            float restant = finHit - Time.time;
            float alpha = Mathf.Clamp01(restant / 0.3f);
            Color c = hitElimination ? Rouge : Color.white;
            c.a = alpha;
            foreach (Image t in traitsHit) t.color = c;
            float taille = hitElimination ? 1.4f : 1f;
            hitMarker.localScale = Vector3.one * Mathf.Lerp(taille, taille * 1.3f, alpha);
        }

        private void MajBoomerang()
        {
            bool enVol = lanceur != null && lanceur.BoomerangEnVol;
            bool rappel = enVol && spells != null && APouvoirRappel();
            string texte = !enVol ? "<b>Boomerang en main</b>"
                : rappel ? "<color=#BBBBBB>En vol</color>   <b>E</b> : rappeler" : "<color=#BBBBBB>Boomerang en vol...</color>";
            if (!ReferenceEquals(texte, texteBoomerang.text)) texteBoomerang.text = texte;

            // Flèche autour du viseur, qui pointe vers MON boomerang en vol
            BoomerangProjectile mien = null;
            if (enVol)
                foreach (BoomerangProjectile b in BoomerangProjectile.Actifs)
                    if (b != null && b.EnVol && b.NetIdLanceur == joueur.netId) { mien = b; break; }
            Camera cam = Camera.main;
            flecheBoomerang.gameObject.SetActive(mien != null && cam != null);
            if (mien == null || cam == null) return;

            Vector3 dansCamera = cam.transform.InverseTransformPoint(mien.transform.position);
            Vector2 direction = new Vector2(dansCamera.x, dansCamera.y + (dansCamera.z < 0 ? -0.01f : 0f));
            if (dansCamera.z < 0) direction = -direction; // derrière : on inverse
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
            direction.Normalize();

            flecheBoomerang.anchoredPosition = direction * 70f;
            flecheBoomerang.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }

        private void MajSpells()
        {
            List<SpellBase> actifs = spells != null ? spells.SpellsActifs : null;
            for (int i = 0; i < slotsSpells.Count; i++)
            {
                (Image fond, Image icone, Text nom) = slotsSpells[i];
                SpellBase s = actifs != null && i < actifs.Count ? actifs[i] : null;
                if (s == null)
                {
                    fond.color = new Color(1f, 1f, 1f, 0.08f);
                    nom.text = "";
                    icone.enabled = false;
                    continue;
                }
                Color c = s.couleur;
                c.a = 0.9f;
                fond.color = s.type == TypeSpell.Positif ? c : Color.Lerp(c, Color.black, 0.45f);
                icone.sprite = s.icone;
                icone.enabled = s.icone != null;
                // Avec une icône, le nom passe en petit dessous ; sans icône, il occupe toute la case
                nom.fontSize = s.icone != null ? 13 : 18;
                nom.alignment = s.icone != null ? TextAnchor.LowerCenter : TextAnchor.MiddleCenter;
                nom.text = s.type == TypeSpell.Positif || s.icone != null ? s.nomSpell : $"{s.nomSpell}\n<size=14>(malus)</size>";
            }
        }

        private bool APouvoirRappel()
        {
            foreach (SpellBase s in spells.SpellsActifs)
                if (s is SpellTelekinesie) return true;
            return false;
        }

        // ─── Parade et esquive : deux jauges de recharge sous le viseur ───

        private void MajCombat()
        {
            float parade = combat != null ? combat.RatioParade : 1f, esquive = combat != null ? combat.RatioEsquive : 1f;
            MajJauge(jaugeParade, parade);
            MajJauge(jaugeEsquive, esquive);

            // Message court : il grossit un peu à l'arrivée, puis s'efface
            float reste = finCombat - Time.time;
            if (reste <= 0f) { if (texteCombat.enabled) texteCombat.enabled = false; return; }
            texteCombat.enabled = true;
            Color c = texteCombat.color;
            c.a = Mathf.Clamp01(reste / 0.4f);
            texteCombat.color = c;
            texteCombat.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, reste - 1f) * 1.5f);
        }

        /// <summary>Prête, la jauge se cache : on ne voit que ce qui manque.</summary>
        private static void MajJauge((GameObject racine, RectTransform rt) jauge, float ratio)
        {
            bool visible = ratio < 1f;
            if (jauge.racine.activeSelf != visible) jauge.racine.SetActive(visible);
            if (visible) jauge.rt.anchorMax = new Vector2(ratio, 1f);
        }

        private void SurCombat(string texte, Color couleur)
        {
            texteCombat.text = texte;
            texteCombat.color = couleur;
            finCombat = Time.time + 1.15f;
        }

        private void ConstruireCombat()
        {
            RectTransform zone = Rect("Combat", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            jaugeParade = CreerJauge(zone, "Parade", -46f, new Color(1f, 0.85f, 0.3f));
            jaugeEsquive = CreerJauge(zone, "Esquive", 46f, new Color(0.5f, 0.85f, 1f));
            texteCombat = Txt(Rect("Message", zone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(600, 50)),
                              "", 32, TextAnchor.MiddleCenter, FontStyle.Bold);
            texteCombat.enabled = false;
            Separer(zone);
        }

        private (GameObject, RectTransform) CreerJauge(RectTransform parent, string nom, float x, Color couleur)
        {
            RectTransform racine = Rect(nom, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -88), new Vector2(82, 6));
            HUDOutils.Barre(racine, new Color(0f, 0f, 0f, 0.6f));
            RectTransform rt = Remplissage(racine, couleur);
            Txt(Rect("Nom", racine, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, -12), new Vector2(90, 18)), nom, 13, TextAnchor.MiddleCenter);
            return (racine.gameObject, rt);
        }

        /// <summary>
        /// Donne son propre Canvas à une partie du HUD qui bouge tout le temps.
        /// Concept Unity : quand un élément change, Unity reconstruit TOUT le Canvas qui le contient. Séparés, le viseur
        /// et les jauges ne forcent plus la reconstruction des scores, des sorts et des textes.
        /// </summary>
        private void Separer(RectTransform partie) => sousCanvas.Add(partie.gameObject.AddComponent<Canvas>());
        private readonly List<Canvas> sousCanvas = new List<Canvas>();

        private void MajIndicateurs()
        {
            if (Time.time > finIndicateurs) return; // aucun coup récent : rien à dessiner
            Camera cam = Camera.main;
            for (int i = 0; i < indicateurs.Count; i++)
            {
                var ind = indicateurs[i];
                float alpha = Mathf.Clamp01((ind.fin - Time.time) / 1f);
                ind.img.color = new Color(Rouge.r, Rouge.g, Rouge.b, alpha * 0.85f);
                if (alpha <= 0f || cam == null) continue;

                // Recalculé chaque frame : l'indicateur suit la rotation de la caméra
                Vector3 avant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                Vector3 versSource = Vector3.ProjectOnPlane(ind.source - cam.transform.position, Vector3.up);
                float angle = versSource.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(avant, versSource, Vector3.up);
                ind.rt.localRotation = Quaternion.Euler(0, 0, -angle);
                ind.rt.anchoredPosition = Quaternion.Euler(0, 0, -angle) * new Vector3(0, 150f, 0);
            }
        }

        private void MajAnnonce()
        {
            float t = Time.time - debutAnnonce;
            float alpha = t < 0.2f ? t / 0.2f : Mathf.Clamp01((finAnnonce - Time.time) / 0.5f);
            Color c = texteAnnonce.color;
            c.a = alpha;
            texteAnnonce.color = c;
            texteAnnonce.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.25f - t) * 1.2f);
        }

        private void MajInfoPartie()
        {
            // Ces infos changent rarement : 4 fois par seconde suffisent (avant : tri des joueurs et textes refaits à chaque image)
            if (Time.unscaledTime < prochaineInfo) return;
            prochaineInfo = Time.unscaledTime + 0.25f;

            PartieReseau partie = PartieReseau.Instance;
            GameManager gm = GameManager.Instance;

            if (partie != null && partie.EstActive)
            {
                JoueurReseau tete = JoueurReseau.EnTete();
                string enTete = tete != null && tete.Kills > 0 ? $"   •   En tête : {tete.Pseudo} ({tete.Kills})" : "";
                texteInfo.text = $"Premier à <b>{partie.KillsPourGagner}</b> éliminations{enTete}   •   Tab : scores";
            }
            else if (gm != null && gm.GereLesManches)
            {
                texteInfo.text = $"Manche <b>{gm.MancheActuelle}</b>   •   Ennemis éliminés : <b>{gm.KillsJoueur}/{gm.KillsPourGagner}</b>";
            }
            else if (NetworkManagerBoomerang.EstSolo && joueur != null)
            {
                // Solo dans une arène sans manches : mode survie
                texteInfo.text = $"Survie   •   Ennemis éliminés : <b>{joueur.Kills}</b>   •   Morts : <b>{joueur.Morts}</b>";
            }
            else
            {
                texteInfo.text = "";
            }
        }

        private void MajFeed()
        {
            foreach (var (texte, fin) in lignesFeed)
            {
                if (texte.color.a <= 0f && Time.time >= fin) continue;
                Color c = texte.color;
                c.a = Mathf.Clamp01((fin - Time.time) / 0.6f);
                texte.color = c;
            }
        }

        private void MajMort()
        {
            bool estMort = mort != null && mort.EstMort;
            if (ecranMort.gameObject.activeSelf != estMort) ecranMort.gameObject.SetActive(estMort);

            // On oublie le tueur à la réapparition (pas avant : le message d'élimination
            // peut arriver un peu AVANT la mort elle-même)
            if (etaitMort && !estMort) dernierTueur = "";
            etaitMort = estMort;
            if (!estMort) return;

            texteMortTitre.text = "ÉLIMINÉ";
            string par = string.IsNullOrEmpty(dernierTueur) ? "" : $"par {dernierTueur}\n";

            if (GameManager.Instance != null && GameManager.Instance.GereLesManches)
                texteMortDetail.text = par + "La manche est perdue...";
            else
            {
                int secondes = Mathf.Max(0, Mathf.CeilToInt(mort.DebutMort + mort.DelaiReapparition - Time.time));
                texteMortDetail.text = par + (secondes > 0 ? $"Réapparition dans {secondes} s" : "Réapparition...");
            }
        }

        private void MajScores()
        {
            PartieReseau partie = PartieReseau.Instance;
            bool fin = partie != null && partie.Terminee;
            var clavier = UnityEngine.InputSystem.Keyboard.current;
            bool tab = clavier != null && clavier.tabKey.isPressed;

            panneauScores.gameObject.SetActive(tab || fin);
            if (!panneauScores.gameObject.activeSelf) return;

            var classement = JoueurReseau.Tous.Where(j => j != null)
                                              .OrderByDescending(j => j.Kills).ThenBy(j => j.Morts).ToList();

            if (fin)
            {
                JoueurReseau mvp = classement.FirstOrDefault();
                titreScores.text = $"<color=#{StyleGUI.Hex(Jaune)}>VICTOIRE DE {partie.Gagnant.ToUpper()}</color>" +
                                   (mvp != null ? $"\n<size=22>MVP : {mvp.Pseudo} — {mvp.Kills} élim. / {mvp.Morts} morts   •   retour au lobby...</size>" : "");
            }
            else titreScores.text = "SCORES";

            for (int i = 0; i < lignesScores.Count; i++)
            {
                Text[] col = lignesScores[i];
                bool visible = i < classement.Count;
                foreach (Text t in col) t.gameObject.SetActive(visible);
                if (!visible) continue;

                JoueurReseau j = classement[i];
                string moi = j == joueur ? " (toi)" : "";
                col[0].text = $"{i + 1}.  <color=#{StyleGUI.Hex(j.Couleur)}>■</color>  {j.Pseudo}{moi}";
                col[1].text = j.Kills.ToString();
                col[2].text = j.Morts.ToString();
                col[3].text = j.isServer && j.isLocalPlayer ? "hôte" : $"{j.PingMs} ms";
                Color c = j == joueur ? Accent : Color.white;
                foreach (Text t in col) t.color = c;
            }
        }

        // ─────────────────────────────────────────────────────────
        //  ÉVÉNEMENTS
        // ─────────────────────────────────────────────────────────

        private void SurDegatsRecus(Vector3 source, float montant)
        {
            // Réutilise l'indicateur le plus ancien
            int i = 0;
            for (int k = 1; k < indicateurs.Count; k++)
                if (indicateurs[k].fin < indicateurs[i].fin) i = k;
            var ind = indicateurs[i];
            indicateurs[i] = (ind.rt, ind.img, Time.time + 1f, source);
            finIndicateurs = Time.time + 1.1f;
        }

        private void SurTouche(bool elimine)
        {
            finHit = Time.time + 0.3f;
            hitElimination = elimine;
        }

        private void SurElimination(InfosElimination e)
        {
            string victime = Colorer(e.victime, e.couleurVictime);
            string texte = string.IsNullOrEmpty(e.tueur)
                ? $"{victime} a été éliminé"
                : $"{Colorer(e.tueur, e.couleurTueur)}  →  {victime}";

            // Mes éliminations rapprochées : doublé, triplé...
            if (joueur != null && e.couleurTueur >= 0 && e.tueur == joueur.Pseudo)
            {
                serie = Time.time < finSerie ? serie + 1 : 1;
                finSerie = Time.time + 5f;
                if (serie >= 2) SurCombat(serie == 2 ? "Doublé !" : serie == 3 ? "Triplé !" : $"{serie} d'affilée !", Accent);
            }

            // Décale les lignes vers le bas, la plus récente en haut
            for (int k = lignesFeed.Count - 1; k > 0; k--)
            {
                lignesFeed[k].texte.text = lignesFeed[k - 1].texte.text;
                lignesFeed[k] = (lignesFeed[k].texte, lignesFeed[k - 1].fin);
            }
            lignesFeed[0].texte.text = texte;
            lignesFeed[0] = (lignesFeed[0].texte, Time.time + 6f);

            // Qui m'a eu ? (pour l'écran de mort)
            if (joueur != null && e.victime == joueur.Pseudo && e.couleurVictime >= 0)
                dernierTueur = string.IsNullOrEmpty(e.tueur) ? "" : Colorer(e.tueur, e.couleurTueur);
        }

        private void Annoncer(string texte, Color couleur)
        {
            texteAnnonce.text = texte;
            texteAnnonce.color = couleur;
            debutAnnonce = Time.time;
            finAnnonce = Time.time + 2.8f;
        }

        private static string Colorer(string nom, int couleur) =>
            couleur >= 0 && couleur < ParametresJeu.Palette.Length
                ? $"<color=#{StyleGUI.Hex(ParametresJeu.Palette[couleur])}><b>{nom}</b></color>"
                : $"<color=#DDDDDD>{nom}</color>";

        // ─────────────────────────────────────────────────────────
        //  CONSTRUCTION DES ÉLÉMENTS
        // ─────────────────────────────────────────────────────────

        private void ConstruireVie()
        {
            RectTransform bloc = Rect("Vie", transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 40), new Vector2(420, 96));
            HUDOutils.Panneau(bloc, FondSombre);
            HUDOutils.Lisere(bloc);

            pastille = Img(Rect("Pastille", bloc, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -16), new Vector2(22, 22)), Color.white);
            pastille.sprite = ThemeUI.Cercle;
            textePseudo = Txt(Rect("Pseudo", bloc, new Vector2(0, 1), new Vector2(1, 1), new Vector2(50, -6), new Vector2(-60, 40)),
                              "", 26, TextAnchor.MiddleLeft, FontStyle.Bold);

            RectTransform fond = Rect("FondBarre", bloc, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 18), new Vector2(-32, 30));
            HUDOutils.Barre(fond, new Color(0f, 0f, 0f, 0.6f));
            retardVie = Remplissage(fond, new Color(1f, 1f, 1f, 0.7f));
            remplissageVie = Remplissage(fond, Vert);
            imageVie = remplissageVie.GetComponent<Image>();
            texteVie = Txt(Rect("TexteVie", fond, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), "", 20, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private void ConstruireViseur()
        {
            RectTransform centre = Rect("Viseur", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Vector2[] tailles = { new Vector2(3, 12), new Vector2(3, 12), new Vector2(12, 3), new Vector2(12, 3) };
            for (int i = 0; i < 4; i++)
            {
                branchesViseur[i] = Rect("Branche", centre, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, tailles[i]);
                Img(branchesViseur[i], Color.white);
                branchesViseur[i].gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            }
            Img(Rect("Point", centre, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 3)), Color.white);

            hitMarker = Rect("HitMarker", centre, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
            traitsHit = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                RectTransform trait = Rect("Trait", hitMarker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 30));
                trait.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45f : -45f);
                traitsHit[i] = Img(trait, Color.clear);
            }

            Separer(centre);

            groupeCharge = Rect("Charge", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(160, 10));
            HUDOutils.Barre(groupeCharge, new Color(0f, 0f, 0f, 0.6f));
            remplissageCharge = Remplissage(groupeCharge, Jaune);
            imageCharge = remplissageCharge.GetComponent<Image>();
            Separer(groupeCharge);

            // Repère allongé qui tourne autour du viseur, dans la direction du boomerang
            flecheBoomerang = Rect("FlecheBoomerang", centre, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 26));
            Image fleche = Img(flecheBoomerang, Accent);
            fleche.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        private void ConstruireBoomerangEtSpells()
        {
            RectTransform bloc = Rect("Equipement", transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(470, 150));
            bloc.pivot = new Vector2(1, 0);
            HUDOutils.Panneau(bloc, FondSombre);
            HUDOutils.Lisere(bloc);

            texteBoomerang = Txt(Rect("Boomerang", bloc, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -6), new Vector2(-24, 40)),
                                 "", 24, TextAnchor.MiddleCenter);

            for (int i = 0; i < 3; i++)
            {
                RectTransform slot = Rect($"Spell{i + 1}", bloc, new Vector2(0, 0), new Vector2(0, 0),
                                          new Vector2(16 + i * 150, 14), new Vector2(140, 84));
                slot.pivot = Vector2.zero;
                Image fond = HUDOutils.Barre(slot, Color.clear);
                RectTransform zoneIcone = Rect("Icone", slot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(58, 58));
                zoneIcone.pivot = new Vector2(0.5f, 1f);
                Image icone = zoneIcone.gameObject.AddComponent<Image>();
                icone.preserveAspect = true;
                icone.raycastTarget = false;
                icone.enabled = false;
                Text nom = Txt(Rect("Nom", slot, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, -8)), "", 18, TextAnchor.MiddleCenter, FontStyle.Bold);
                slotsSpells.Add((fond, icone, nom));
            }
        }

        private void ConstruireIndicateurs()
        {
            RectTransform centre = Rect("IndicateursDegats", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                RectTransform rt = Rect("Indicateur", centre, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 14));
                indicateurs.Add((rt, Img(rt, Color.clear), 0f, Vector3.zero));
            }
        }

        private void ConstruireHaut()
        {
            texteInfo = Txt(Rect("InfoPartie", transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1100, 40)),
                            "", 24, TextAnchor.MiddleCenter);
            texteAnnonce = Txt(Rect("Annonce", transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1600, 110)),
                               "", 64, TextAnchor.MiddleCenter, FontStyle.Bold);
            texteAnnonce.color = Color.clear;
        }

        private void ConstruireFeed()
        {
            for (int i = 0; i < 5; i++)
            {
                RectTransform rt = Rect($"Feed{i}", transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30 - i * 36), new Vector2(620, 34));
                rt.pivot = new Vector2(1, 1);
                Text t = Txt(rt, "", 22, TextAnchor.MiddleRight);
                t.color = new Color(1, 1, 1, 0);
                lignesFeed.Add((t, 0f));
            }
        }

        private void ConstruireEcranMort()
        {
            ecranMort = Rect("EcranMort", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Img(ecranMort, new Color(0.5f, 0f, 0f, 0.35f));
            texteMortTitre = Txt(Rect("Titre", ecranMort, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1200, 120)),
                                 "", 96, TextAnchor.MiddleCenter, FontStyle.Bold);
            texteMortTitre.color = Rouge;
            texteMortDetail = Txt(Rect("Detail", ecranMort, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1200, 100)),
                                  "", 32, TextAnchor.MiddleCenter);
            ecranMort.gameObject.SetActive(false);
        }

        private void ConstruireScores()
        {
            panneauScores = Rect("Scores", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 440));
            HUDOutils.Panneau(panneauScores, new Color(0.05f, 0.06f, 0.09f, 0.9f));
            HUDOutils.Lisere(panneauScores);

            titreScores = Txt(Rect("Titre", panneauScores, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -14), new Vector2(-40, 80)),
                              "SCORES", 38, TextAnchor.MiddleCenter, FontStyle.Bold);

            string[] entetes = { "Joueur", "Élim.", "Morts", "Ping" };
            float[] x = { 40, 520, 640, 760 };
            float[] largeurs = { 470, 110, 110, 110 };
            for (int c = 0; c < 4; c++)
            {
                Text t = Txt(Rect("Entete", panneauScores, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x[c], -110), new Vector2(largeurs[c], 32)),
                             entetes[c], 20, c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, FontStyle.Bold);
                t.rectTransform.pivot = new Vector2(0, 1);
                t.color = new Color(1, 1, 1, 0.6f);
            }

            for (int ligne = 0; ligne < 6; ligne++)
            {
                var cols = new Text[4];
                for (int c = 0; c < 4; c++)
                {
                    cols[c] = Txt(Rect("Case", panneauScores, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x[c], -150 - ligne * 44), new Vector2(largeurs[c], 40)),
                                  "", 26, c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                    cols[c].rectTransform.pivot = new Vector2(0, 1);
                }
                lignesScores.Add(cols);
            }
            panneauScores.gameObject.SetActive(false);
        }

        // ─── Petites briques ───

        /// <summary>Crée un RectTransform ancré (ancres min/max, position, taille).</summary>
        private static RectTransform Rect(string nom, Transform parent, Vector2 ancreMin, Vector2 ancreMax, Vector2 position, Vector2 taille) =>
            HUDOutils.Rect(nom, parent, ancreMin, ancreMax, position, taille);

        private static Image Img(RectTransform rt, Color couleur) => HUDOutils.Img(rt, couleur);

        /// <summary>Barre de remplissage : on fait varier anchorMax.x de 0 à 1.</summary>
        private static RectTransform Remplissage(RectTransform fond, Color couleur)
        {
            RectTransform rt = Rect("Remplissage", fond, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0, 0.5f);
            HUDOutils.Barre(rt, couleur);
            return rt;
        }

        private Text Txt(RectTransform rt, string contenu, int taille, TextAnchor alignement, FontStyle style = FontStyle.Normal)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = police;
            t.text = contenu;
            t.fontSize = taille;
            t.fontStyle = style;
            t.alignment = alignement;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            rt.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            return t;
        }
    }
}
