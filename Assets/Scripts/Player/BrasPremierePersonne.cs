using UnityEngine;
using UnityEngine.Rendering;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Game;

namespace BoomerangFPS.Player
{
    /// <summary>
    /// Le bras du personnage devant la caméra du joueur local, avec son boomerang en main.
    /// N'existe que sur le PC du joueur : rien à synchroniser. Ajouté par ApparencePersonnage.
    ///
    /// Le bras est affiché plus petit ET plus près de la caméra : à l'écran la taille est la même,
    /// mais il ne traverse presque plus les murs.
    /// </summary>
    public class BrasPremierePersonne : MonoBehaviour
    {
        private const float Echelle = 0.4f;

        private GameObject modele, boomerang;
        private Animation anim;
        private BoomerangLauncher lanceur;
        private Transform joueur;
        private Health health;
        private string clipCourant;
        private float finUnique;
        private bool enCharge;
        private Vector3 positionAvant;
        private int indexBoomerang;

        public void Appliquer(Look look, BoomerangLauncher boomerangLauncher, Transform racineJoueur)
        {
            lanceur = boomerangLauncher;
            joueur = racineJoueur;
            health = racineJoueur.GetComponent<Health>();
            positionAvant = racineJoueur.position;
            indexBoomerang = look.boomerang;
            if (modele != null) Destroy(modele);

            GameObject source = CataloguePersonnages.ChargerBras(look.personnage);
            if (source == null) return;

            modele = AssembleurPersonnage.Poser(source, transform);
            modele.name = "BrasFPS";
            modele.transform.localScale = Vector3.one * Echelle;
            AssembleurPersonnage.AppliquerPalette(modele, look);
            boomerang = AssembleurPersonnage.AttacherBoomerang(AssembleurPersonnage.Chercher(modele.transform, "BoomerangEnMain"), look.boomerang);
            anim = AssembleurPersonnage.PreparerAnimations(modele);
            foreach (Renderer r in modele.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

            Camera cam = GetComponent<Camera>();
            if (cam != null) cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);

            clipCourant = null;
            Jouer("Idle", 0f);
        }

        public void MettreSorts(Spells.SortsVisuels sorts) => ApparenceBoomerang.MettreSorts(boomerang, indexBoomerang, sorts);

        private void OnDestroy()
        {
            if (modele != null) Destroy(modele);
        }

        public void JouerUnique(string clip)
        {
            if (anim == null || anim[clip] == null) return;
            enCharge = false;
            anim[clip].time = 0f;
            anim[clip].speed = 1f;
            anim.CrossFade(clip, 0.04f);
            clipCourant = clip;
            finUnique = Time.time + anim[clip].length;
        }

        private void Update()
        {
            if (modele == null || lanceur == null) return;

            bool visible = health == null || health.EstEnVie;
            if (modele.activeSelf != visible) { modele.SetActive(visible); clipCourant = null; }
            if (!visible) return;

            bool enVol = lanceur.BoomerangEnVol;
            // Pendant le lancer, c'est l'animation qui cache le boomerang au bon moment
            if (boomerang != null && Time.time >= finUnique && boomerang.activeSelf == enVol) boomerang.SetActive(!enVol);
            if (boomerang != null && !enVol && !boomerang.activeSelf) boomerang.SetActive(true);

            Vector3 d = joueur.position - positionAvant;
            positionAvant = joueur.position;
            d.y = 0f;
            float vitesse = Time.deltaTime > 0f ? d.magnitude / Time.deltaTime : 0f;

            // Charge : le bras recule en suivant la jauge
            float charge = enVol ? 0f : lanceur.RatioCharge;
            if (charge > 0f && anim != null && anim["Charge"] != null)
            {
                if (!enCharge)
                {
                    enCharge = true;
                    anim["Charge"].speed = 0f;
                    anim.CrossFade("Charge", 0.08f);
                    clipCourant = "Charge";
                    SonsJeu.DemarrerCharge();
                }
                anim["Charge"].normalizedTime = charge * 0.98f;
                return;
            }
            if (enCharge) { enCharge = false; SonsJeu.ArreterCharge(); }

            if (Time.time < finUnique) return;
            if (enVol) Jouer("Vide", 0.12f);
            else if (vitesse > 0.8f) Jouer("Course", 0.15f);
            else Jouer("Idle", 0.2f);
        }

        private void OnDisable() => SonsJeu.ArreterCharge();

        private void Jouer(string clip, float fondu)
        {
            if (anim == null || clipCourant == clip || anim[clip] == null) return;
            if (fondu <= 0f) anim.Play(clip); else anim.CrossFade(clip, fondu);
            clipCourant = clip;
        }
    }
}
