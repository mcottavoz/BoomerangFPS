using UnityEngine;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Combat;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.Spells;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Habille le joueur avec le Look choisi à la place des cubes de "Personnage", et joue ses animations et ses bruits.
    /// Le gameplay ne change pas : CharacterController, caméra, lancer et colliders restent ceux du prefab Player.
    ///
    ///  - Joueurs DISTANTS : on voit le modèle animé.
    ///  - Joueur LOCAL : son modèle est sur le calque "InvisibleAuJoueur" (ma caméra est dans ma tête),
    ///    et un bras dédié est affiché devant la caméra (BrasPremierePersonne).
    ///
    /// Tout est déduit de l'état déjà synchronisé (position, vie, boomerang en vol) : aucun message réseau en plus.
    /// Ajouté automatiquement par JoueurReseau. Si un modèle manque, les cubes d'origine restent affichés.
    /// </summary>
    [DisallowMultipleComponent]
    public class ApparencePersonnage : MonoBehaviour
    {
        private const float DureeEclair = 0.14f;      // teinte rouge quand on est touché
        private const float LongueurFoulee = 1.9f;    // mètres entre deux bruits de pas

        public GameObject Modele => modele;

        private Look look;
        private bool habille;
        private GameObject modele;
        private Animation anim;
        private Renderer[] rendus = new Renderer[0];
        private Transform mainBoomerang;
        private Transform racineCubes;
        private BrasPremierePersonne bras;

        private CharacterController cc;
        private Health health;
        private BoomerangLauncher lanceur;
        private JoueurReseau joueur;
        private SpellManager spells;
        private int nombreSpells;

        private string clipCourant;
        private float finClipUnique, finEclair = -1f, finEtourdi = -1f, debutFin = -1f;
        private Color couleurEclair;
        private bool teinte, mort, enVolAvant, etourdiAvant;
        private float pvAvant = -1f;
        private Vector3 positionAvant;
        private bool positionConnue;
        private float debutAirs = -1f, distancePas;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            lanceur = GetComponent<BoomerangLauncher>();
            joueur = GetComponent<JoueurReseau>();
            spells = GetComponent<SpellManager>();
            if (spells != null) spells.surChangementSpells += SurSpells;
            racineCubes = AssembleurPersonnage.Chercher(transform, "Personnage");
        }

        private void OnDestroy()
        {
            if (spells != null) spells.surChangementSpells -= SurSpells;
        }

        /// <summary>Un livre a été ramassé : bruit du spell, et accessoires sur le boomerang en main.</summary>
        private void SurSpells(System.Collections.Generic.List<SpellBase> liste)
        {
            // Côté client, un remplacement arrive en deux temps (retrait puis ajout) : on n'annonce que l'ajout
            if (liste.Count > 0 && (liste.Count > nombreSpells || Reseau.AAutorite(joueur)))
            {
                string son = VisuelsSpells.Son(liste[liste.Count - 1]);
                if (son != null) SonsJeu.Jouer(son, PositionSon);
            }
            nombreSpells = liste.Count;
            MajSorts();
        }

        private void MajSorts()
        {
            if (spells == null) return;
            SortsVisuels sorts = VisuelsSpells.Accessoires(spells.SpellsActifs);
            if (mainBoomerang != null && mainBoomerang.childCount > 0)
                ApparenceBoomerang.MettreSorts(mainBoomerang.GetChild(0).gameObject, look.boomerang, sorts);
            if (bras != null) bras.MettreSorts(sorts);
        }

        private bool EstLocal => Reseau.EstControleIci(joueur);

        // ─────────────────────────────────────────────────────────
        //  LOOK
        // ─────────────────────────────────────────────────────────

        public void Appliquer(Look nouveau)
        {
            if (habille && nouveau.Code == look.Code) return;

            GameObject cree = AssembleurPersonnage.Creer(nouveau, transform);
            if (cree == null) return; // modèle introuvable : on garde ce qui est affiché

            if (modele != null) Destroy(modele);
            modele = cree;
            look = nouveau;
            habille = true;

            // Pieds au bas du CharacterController, même hauteur que la capsule
            float hauteur = cc != null ? cc.height : 1.8f;
            float bas = cc != null ? cc.center.y - cc.height * 0.5f : 0f;
            modele.transform.localPosition = new Vector3(0f, bas, 0f);
            modele.transform.localRotation = Quaternion.identity;
            modele.transform.localScale = Vector3.one * (hauteur / AssembleurPersonnage.HauteurModele);

            anim = modele.GetComponentInChildren<Animation>();
            // Personnage hors de l'écran : ni animation, ni calcul de peau. C'est aussi le cas de MON corps, que ma caméra ne voit jamais.
            if (anim != null) anim.cullingType = AnimationCullingType.BasedOnRenderers;
            foreach (SkinnedMeshRenderer peau in modele.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                peau.updateWhenOffscreen = false;
                Bounds b = peau.localBounds;
                b.Expand(1f); // les bras levés et la chute sortent de la pose de repos : sans marge, il disparaîtrait au bord de l'écran
                peau.localBounds = b;
            }
            rendus = modele.GetComponentsInChildren<Renderer>(true);
            mainBoomerang = AssembleurPersonnage.Chercher(modele.transform, "BoomerangEnMain");
            clipCourant = null;
            finClipUnique = 0f;
            Jouer("Idle", 0f);

            // Les cubes d'origine ne servent plus (leurs scripts et colliders continuent de fonctionner)
            if (racineCubes != null)
                foreach (Renderer r in racineCubes.GetComponentsInChildren<Renderer>(true))
                    if (!(r is TrailRenderer) && !(r is ParticleSystemRenderer)) r.enabled = false;

            // ... et leurs animations non plus
            foreach (PersonnageVisuelAnimator a in GetComponentsInChildren<PersonnageVisuelAnimator>(true)) a.enabled = false;
            foreach (BoomerangVisualAnimator a in GetComponentsInChildren<BoomerangVisualAnimator>(true)) a.enabled = false;

            MajVue(EstLocal);
        }

        /// <summary>Ce PC contrôle-t-il ce joueur ? Change ce que ma caméra voit.</summary>
        public void MajVue(bool local)
        {
            if (modele == null) return;

            int invisible = LayerMask.NameToLayer("InvisibleAuJoueur");
            AssembleurPersonnage.MettreCalque(modele, local && invisible >= 0 ? invisible : gameObject.layer);

            if (local)
            {
                Camera cam = GetComponentInChildren<Camera>(true);
                if (bras == null && cam != null) bras = cam.gameObject.AddComponent<BrasPremierePersonne>();
                if (cam != null && cam.GetComponent<SecousseCamera>() == null) cam.gameObject.AddComponent<SecousseCamera>();
                if (bras != null) bras.Appliquer(look, lanceur, transform);
            }
            else if (bras != null) Destroy(bras);
            MajSorts();
        }

        // ─────────────────────────────────────────────────────────
        //  ACTIONS (appelées sur tous les PC par le lanceur et le joueur)
        // ─────────────────────────────────────────────────────────

        public void JouerLancer()
        {
            JouerUnique("Lancer");
            if (bras != null) bras.JouerUnique("Lancer");
            SonsJeu.Jouer("Lancer", PositionSon, EstLocal ? 0.7f : 1f);
        }

        public void JouerMelee()
        {
            JouerUnique("Melee");
            if (bras != null) bras.JouerUnique("Melee");
            SonsJeu.Jouer("Melee", PositionSon, EstLocal ? 0.7f : 1f);
        }

        public void JouerParade()
        {
            JouerUnique("Parade");
            if (bras != null) bras.JouerUnique("Parade");
        }

        public void JouerEsquive()
        {
            JouerUnique("Esquive");
            SonsJeu.Jouer("Esquive", PositionSon, EstLocal ? 0.6f : 0.9f);
        }

        /// <summary>Sur tous les PC : ce joueur vient de renvoyer un coup.</summary>
        public void SurParadeReussie()
        {
            SonsJeu.Jouer("Parade", PositionSon);
            Eclat(new Color(1f, 0.9f, 0.45f));
            if (!EstLocal) return;
            if (TryGetComponent(out CombatJoueur combat)) combat.RechargerParade();
            SecousseCamera.Ajouter(0.45f);
            EvenementsJeu.SignalerCombat("Parade !", new Color(1f, 0.85f, 0.2f));
        }

        public void SurBouclierCasse()
        {
            SonsJeu.Jouer("BouclierCasse", PositionSon);
            Eclat(new Color(0.4f, 0.75f, 1f));
            if (!EstLocal) return;
            SecousseCamera.Ajouter(0.4f);
            EvenementsJeu.SignalerCombat("Bouclier brisé", new Color(0.5f, 0.8f, 1f));
        }

        private void Eclat(Color couleur)
        {
            couleurEclair = couleur;
            finEclair = Time.time + DureeEclair;
        }

        /// <summary>Gelé ou assommé : étoiles autour de la tête pendant "duree" secondes.</summary>
        public void JouerEtourdi(float duree)
        {
            if (Time.time >= finEtourdi) SonsJeu.Jouer("Gel", PositionSon);
            finEtourdi = Mathf.Max(finEtourdi, Time.time + duree);
        }

        private Vector3 PositionSon => transform.position + Vector3.up;

        // ─────────────────────────────────────────────────────────
        //  ÉTAT → ANIMATION ET SONS
        // ─────────────────────────────────────────────────────────

        private void Update()
        {
            if (!habille) return;

            SuivreBoomerang();
            MajTeinte();

            Vector3 v = MesurerVitesse();
            if (SuivreVie()) return;

            bool etourdi = Time.time < finEtourdi;
            if (etourdiAvant && !etourdi) SonsJeu.Jouer("BrisGlace", PositionSon);
            etourdiAvant = etourdi;

            bool auSol = Mathf.Abs(v.y) < 1.5f;
            float vitesse = new Vector2(v.x, v.z).magnitude;
            SuivreSauts(auSol, v.y);
            if (auSol) BruitsDePas(vitesse);

            if (Time.time < finClipUnique) return;

            PartieReseau partie = PartieReseau.Instance;
            bool gagnant = partie != null && partie.Terminee && joueur != null && partie.Gagnant == joueur.Pseudo;
            if (!gagnant) debutFin = -1f;
            else if (debutFin < 0f) debutFin = Time.time;

            if (gagnant) Jouer(Time.time - debutFin < 2f ? "Victoire" : "Danse", 0.2f); // pose, puis danse du personnage
            else if (etourdi) Jouer("Etourdi", 0.1f);
            else if (!auSol) Jouer(Time.time - debutAirs > 0.75f ? "Chute" : "Saut", 0.12f);
            else if (vitesse > 0.5f)
            {
                Jouer("Course", 0.15f);
                AnimationState course = anim != null ? anim["Course"] : null;
                if (course != null) course.speed = Mathf.Clamp(vitesse / 5f, 0.7f, 1.6f);
            }
            else Jouer("Idle", 0.2f);
        }

        /// <summary>Éclair de couleur sur un coup, une parade ou un bouclier brisé ; pulsation bleue tant qu'on est protégé.</summary>
        private void MajTeinte()
        {
            bool protege = joueur != null && (joueur.Etats & EtatCombat.Protege) != 0;
            if (finEclair < 0f && !protege)
            {
                if (!teinte) return;
                teinte = false;
                AssembleurPersonnage.Teinter(rendus, Color.white);
                return;
            }
            teinte = true;
            float reste = Mathf.Clamp01((finEclair - Time.time) / DureeEclair);
            if (reste <= 0f) finEclair = -1f;
            Color fond = protege ? Color.Lerp(Color.white, new Color(0.45f, 0.8f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 14f)) : Color.white;
            AssembleurPersonnage.Teinter(rendus, Color.Lerp(fond, couleurEclair, reste));
        }

        private Vector3 MesurerVitesse()
        {
            // Déplacement réel : marche aussi pour les joueurs distants (déplacés par le réseau)
            if (!positionConnue) { positionAvant = transform.position; positionConnue = true; }
            Vector3 d = transform.position - positionAvant;
            positionAvant = transform.position;
            if (Time.deltaTime <= 0f || d.sqrMagnitude > 9f) return Vector3.zero; // pause, ou téléportation
            return d / Time.deltaTime;
        }

        private void SuivreBoomerang()
        {
            if (lanceur == null) return;
            bool enVol = lanceur.BoomerangEnVol;
            if (mainBoomerang != null)
                foreach (Transform enfant in mainBoomerang)
                    if (enfant.gameObject.activeSelf == enVol) enfant.gameObject.SetActive(!enVol);

            if (enVolAvant && !enVol && !mort)
            {
                JouerUnique("Rattrape");
                if (bras != null) bras.JouerUnique("Rattrape");
                SonsJeu.Jouer("Rattraper", PositionSon, EstLocal ? 0.9f : 0.6f);
            }
            enVolAvant = enVol;
        }

        /// <returns>Vrai si le joueur est mort (plus rien d'autre à animer).</returns>
        private bool SuivreVie()
        {
            if (health == null) return false;
            float pv = health.PvActuels;

            if (!health.EstEnVie)
            {
                if (!mort)
                {
                    mort = true;
                    finEtourdi = -1f;
                    etourdiAvant = false;
                    Jouer("Mort", 0.08f);
                    if (EstLocal) SonsJeu.Jouer2D("Mort"); else SonsJeu.Jouer("Elimination", PositionSon);
                }
                pvAvant = pv;
                return true;
            }

            if (mort)
            {
                mort = false;
                finClipUnique = 0f;
                debutAirs = -1f;
                Jouer("Idle", 0f);
                SonsJeu.Jouer("Reapparition", PositionSon, 0.7f);
            }
            else if (pvAvant >= 0f && pv < pvAvant - 2f) // une brûlure (petits dégâts à chaque image) ne compte pas
            {
                Eclat(new Color(1f, 0.25f, 0.2f));
                if (EstLocal) SecousseCamera.Ajouter(0.35f);
                if (Time.time >= finClipUnique) JouerUnique("Touche");
                if (EstLocal) SonsJeu.Jouer2D("Degats"); else SonsJeu.Jouer("Impact", PositionSon);
            }
            pvAvant = pv;
            return false;
        }

        private void SuivreSauts(bool auSol, float vitesseY)
        {
            if (!auSol && debutAirs < 0f)
            {
                debutAirs = Time.time;
                if (vitesseY > 2.5f) SonsJeu.Jouer("Saut", transform.position, 0.6f);
            }
            else if (auSol && debutAirs >= 0f && Time.time - debutAirs > 0.08f)
            {
                if (Time.time - debutAirs > 0.3f) SonsJeu.Jouer("Atterrissage", transform.position, 0.7f);
                debutAirs = -1f;
            }
        }

        private void BruitsDePas(float vitesse)
        {
            if (vitesse < 1f) { distancePas = 0f; return; }
            distancePas += vitesse * Time.deltaTime;
            if (distancePas < LongueurFoulee) return;
            distancePas -= LongueurFoulee;
            SonsJeu.Jouer("Pas" + Random.Range(1, 4), transform.position, EstLocal ? 0.35f : 0.7f);
        }

        private void Jouer(string clip, float fondu)
        {
            if (anim == null || clipCourant == clip || anim[clip] == null) return;
            anim[clip].time = 0f;
            if (fondu <= 0f) anim.Play(clip); else anim.CrossFade(clip, fondu);
            clipCourant = clip;
        }

        private void JouerUnique(string clip)
        {
            if (anim == null || anim[clip] == null || mort) return;
            anim[clip].time = 0f;
            anim.CrossFade(clip, 0.05f);
            clipCourant = clip;
            finClipUnique = Time.time + anim[clip].length * 0.92f;
        }
    }
}
