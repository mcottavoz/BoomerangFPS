using System.Collections.Generic;
using UnityEngine;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Game;
using BoomerangFPS.Network;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Habille le joueur avec le personnage choisi (modèle .glb rigué et animé) à la place
    /// des cubes de "Personnage". Le gameplay ne change pas : CharacterController, caméra,
    /// BoomerangLauncher et colliders restent ceux du prefab Player.
    ///
    /// - Joueur LOCAL : le modèle est sur le calque "InvisibleAuJoueur" (ma caméra ne voit pas
    ///   mon propre corps), on garde le bras droit en cubes et le boomerang en main, repeint.
    /// - Joueurs DISTANTS : tout le personnage en cubes est masqué, on voit le modèle animé.
    ///
    /// Animations (clips Legacy importés par glTFast) : Idle, Course, Saut, Lancer, Touche, Mort, Victoire.
    /// Ajouté automatiquement par JoueurReseau : rien à placer dans le prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public class ApparencePersonnage : MonoBehaviour
    {
        /// <summary>Hauteur du gabarit commun des modèles (pieds → haut de la tête), en mètres.</summary>
        private const float HauteurModele = 1.52f;

        private static readonly HashSet<string> Boucles = new HashSet<string> { "Idle", "Course", "Victoire" };

        public int Index { get; private set; } = -1;
        public GameObject Modele => modele;

        private GameObject modele;
        private Animation anim;
        private GameObject boomerangModele;   // BoomerangEnMain du modèle (vu par les autres)
        private GameObject boomerangAncien;   // BoomerangVisuel du prefab (vu par ma caméra)
        private Transform racineCubes;        // "Personnage" du prefab
        private bool estLocal;

        private CharacterController cc;
        private Health health;
        private float pvPrecedents = -1f;
        private bool mort;
        private string clipCourant;
        private float finClipUnique;
        private Vector3 positionPrecedente;
        private bool positionInitialisee;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            racineCubes = Chercher(transform, "Personnage");
            boomerangAncien = Chercher(transform, "BoomerangVisuel")?.gameObject;
        }

        /// <summary>Change de personnage (index dans CataloguePersonnages).</summary>
        public void Appliquer(int index)
        {
            index = CataloguePersonnages.Borner(index);
            if (index == Index && modele != null) return;

            GameObject source = CataloguePersonnages.ChargerModele(index);
            if (source == null) return;

            if (modele != null) Destroy(modele);
            modele = Instantiate(source, transform);
            modele.name = "Modele_" + CataloguePersonnages.Get(index).Fichier;
            foreach (Collider c in modele.GetComponentsInChildren<Collider>(true)) Destroy(c);

            // Pieds au bas du CharacterController, même hauteur que la capsule
            float hauteur = cc != null ? cc.height : 2f;
            float bas = cc != null ? cc.center.y - cc.height * 0.5f : 0f;
            modele.transform.localPosition = new Vector3(0f, bas, 0f);
            modele.transform.localRotation = Quaternion.identity;
            modele.transform.localScale = Vector3.one * (hauteur / HauteurModele);

            anim = modele.GetComponentInChildren<Animation>();
            if (anim != null)
            {
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (AnimationState etat in anim)
                    etat.wrapMode = Boucles.Contains(etat.name) ? WrapMode.Loop : WrapMode.ClampForever;
                clipCourant = null;
                Jouer("Idle", 0f);
            }
            else
            {
                Debug.LogWarning($"⚠️ {modele.name} n'a pas de composant Animation : dans l'Inspector du .glb, " +
                                 "mets 'Animation Method' sur 'Legacy' puis Apply.", modele);
            }

            Transform bm = Chercher(modele.transform, "BoomerangEnMain");
            boomerangModele = bm != null ? bm.gameObject : null;

            // Le boomerang tenu en main (vue à la 1re personne) prend aussi l'apparence choisie
            if (boomerangAncien != null) ApparenceBoomerang.Appliquer(boomerangAncien, index);

            Index = index;
            MajVue(Reseau.EstControleIci(GetComponent<JoueurReseau>()));
        }

        /// <summary>Ce PC contrôle-t-il ce joueur ? Change ce que ma caméra voit.</summary>
        public void MajVue(bool local)
        {
            estLocal = local;
            if (modele == null) return;

            int calqueInvisible = LayerMask.NameToLayer("InvisibleAuJoueur");
            int calque = local && calqueInvisible >= 0 ? calqueInvisible : gameObject.layer;
            foreach (Transform t in modele.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = calque;

            if (racineCubes == null) return;
            Transform brasDroit = Chercher(racineCubes, "BrasDroit");
            Transform boom = boomerangAncien != null ? boomerangAncien.transform : null;
            bool boomHabille = boom != null && Chercher(boom, "Modele_" + CataloguePersonnages.Get(Index).FichierBoomerang) != null;
            var bloc = new MaterialPropertyBlock();
            Color teinte = CataloguePersonnages.Get(Index).Couleur;

            foreach (Renderer r in racineCubes.GetComponentsInChildren<Renderer>(true))
            {
                if (r is TrailRenderer || r is ParticleSystemRenderer) continue;

                if (boom != null && r.transform.IsChildOf(boom))
                {
                    // Boomerang en main (vue 1re personne) : seulement pour moi, et l'ancien maillage reste masqué
                    bool estNouveau = EstSousModele(r.transform, boom);
                    r.enabled = local && (estNouveau || !boomHabille);
                }
                else if (brasDroit != null && r.transform.IsChildOf(brasDroit))
                {
                    // Mon bras droit en cubes reste visible dans ma vue, à la couleur du personnage
                    r.enabled = local;
                    r.GetPropertyBlock(bloc);
                    bloc.SetColor("_BaseColor", teinte);
                    bloc.SetColor("_Color", teinte);
                    r.SetPropertyBlock(bloc);
                }
                else r.enabled = false;
            }
        }

        private static bool EstSousModele(Transform t, Transform arret)
        {
            for (; t != null && t != arret; t = t.parent)
                if (t.name.StartsWith("Modele_")) return true;
            return false;
        }

        // ─────────────────────────────────────────────────────────
        //  ANIMATIONS
        // ─────────────────────────────────────────────────────────

        /// <summary>Appelé par BoomerangLauncher au moment du lancer (sur tous les PC).</summary>
        public void JouerLancer() => JouerUnique("Lancer");

        public void JouerVictoire() { if (anim != null) { finClipUnique = float.MaxValue; Jouer("Victoire", 0.15f); } }

        private void Update()
        {
            if (anim == null) return;

            // Mort / dégâts : lus sur la santé (synchronisée chez tous)
            if (health != null)
            {
                if (!health.EstEnVie)
                {
                    if (!mort) { mort = true; finClipUnique = float.MaxValue; Jouer("Mort", 0.1f); }
                    pvPrecedents = health.PvActuels;
                    return;
                }
                if (mort) { mort = false; finClipUnique = 0f; Jouer("Idle", 0f); }
                if (pvPrecedents >= 0f && health.PvActuels < pvPrecedents - 0.5f && Time.time >= finClipUnique)
                    JouerUnique("Touche");
                pvPrecedents = health.PvActuels;
            }

            // Vitesse mesurée par le déplacement réel (marche aussi pour les joueurs distants)
            if (!positionInitialisee) { positionPrecedente = transform.position; positionInitialisee = true; }
            Vector3 v = Time.deltaTime > 0f ? (transform.position - positionPrecedente) / Time.deltaTime : Vector3.zero;
            positionPrecedente = transform.position;

            if (Time.time < finClipUnique) return;

            bool auSol = estLocal && cc != null && cc.enabled ? cc.isGrounded : Mathf.Abs(v.y) < 1.5f;
            float vitesse = new Vector2(v.x, v.z).magnitude;

            if (!auSol) Jouer("Saut", 0.1f);
            else if (vitesse > 0.5f)
            {
                Jouer("Course", 0.15f);
                AnimationState course = anim["Course"];
                if (course != null) course.speed = Mathf.Clamp(vitesse / 5f, 0.7f, 1.6f);
            }
            else Jouer("Idle", 0.2f);
        }

        private void LateUpdate()
        {
            // Le boomerang tenu par le modèle suit l'état du lanceur (en main ou en vol)
            if (boomerangModele != null && boomerangAncien != null && boomerangModele.activeSelf != boomerangAncien.activeSelf)
                boomerangModele.SetActive(boomerangAncien.activeSelf);
        }

        private void Jouer(string clip, float fondu)
        {
            if (anim == null || clipCourant == clip || anim[clip] == null) return;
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

        private static Transform Chercher(Transform racine, string nom)
        {
            if (racine == null) return null;
            foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
                if (t.name == nom) return t;
            return null;
        }
    }
}
