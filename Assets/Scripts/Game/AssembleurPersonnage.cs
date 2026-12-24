using System.Collections.Generic;
using UnityEngine;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Assemble un personnage à partir d'un Look : modèle, couleurs, tenue, boomerang en main.
    /// Utilisé en jeu (ApparencePersonnage), dans la vue à la première personne et dans le menu.
    /// </summary>
    public static class AssembleurPersonnage
    {
        /// <summary>Hauteur du gabarit commun (pieds → haut de la tête), en mètres.</summary>
        public const float HauteurModele = 1.52f;

        // Noms des propriétés des shaders de glTFast (différents de ceux d'URP/Lit)
        private static readonly int TextureCouleur = Shader.PropertyToID("baseColorTexture");
        private static readonly int FacteurCouleur = Shader.PropertyToID("baseColorFactor");

        private static readonly HashSet<string> Boucles = new HashSet<string> { "Idle", "Course", "Chute", "Etourdi", "Victoire", "Danse", "Vide", "Flotte" };

        /// <summary>Instancie le personnage sous "parent". Null si le modèle est introuvable.</summary>
        public static GameObject Creer(Look look, Transform parent)
        {
            GameObject source = CataloguePersonnages.ChargerModele(look.personnage);
            if (source == null) return null;

            GameObject modele = Object.Instantiate(source, parent);
            modele.name = "Modele_" + CataloguePersonnages.Get(look.personnage).Fichier;
            SansCollider(modele);

            // La palette d'abord : elle ne doit concerner ni la tenue ni le boomerang
            AppliquerPalette(modele, look);

            GameObject tenue = CataloguePersonnages.ChargerTenue(look.tenue);
            Transform os = tenue != null ? Chercher(modele.transform, CataloguePersonnages.Tenues[look.tenue].Os) : null;
            if (os != null) Poser(tenue, os);

            AttacherBoomerang(Chercher(modele.transform, "BoomerangEnMain"), look.boomerang);
            PreparerAnimations(modele);
            return modele;
        }

        /// <summary>Met les couleurs de la variante choisie (une texture-palette remplace l'autre).</summary>
        public static void AppliquerPalette(GameObject modele, Look look)
        {
            Texture2D palette = CataloguePersonnages.ChargerPalette(look.personnage, look.variante);
            if (palette == null) return;
            var bloc = new MaterialPropertyBlock();
            foreach (Renderer r in modele.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(bloc);
                bloc.SetTexture(TextureCouleur, palette);
                r.SetPropertyBlock(bloc);
            }
        }

        private static MaterialPropertyBlock blocTeinte; // réutilisé : la teinte peut changer à chaque image

        /// <summary>Teinte passagère (éclair rouge quand on est touché). Blanc = couleurs normales.</summary>
        public static void Teinter(Renderer[] rendus, Color teinte)
        {
            blocTeinte ??= new MaterialPropertyBlock();
            MaterialPropertyBlock bloc = blocTeinte;
            foreach (Renderer r in rendus)
            {
                if (r == null) continue;
                r.GetPropertyBlock(bloc);
                bloc.SetColor(FacteurCouleur, teinte);
                r.SetPropertyBlock(bloc);
            }
        }

        /// <summary>
        /// Pose un boomerang dans une main. Chaque .glb contient un repère "Prise" (où et comment on le tient) :
        /// on place le modèle pour que ce repère tombe exactement sur la main.
        /// </summary>
        public static GameObject AttacherBoomerang(Transform main, int index)
        {
            GameObject source = main != null ? CataloguePersonnages.ChargerBoomerang(index) : null;
            if (source == null) return null;

            GameObject b = Poser(source, main);
            Transform prise = Chercher(b.transform, "Prise");
            if (prise != null)
            {
                Quaternion inverse = Quaternion.Inverse(prise.localRotation);
                b.transform.localRotation = inverse;
                b.transform.localPosition = -(inverse * prise.localPosition);
            }
            return b;
        }

        /// <summary>Règle le mode de lecture des clips (boucle ou une seule fois). Renvoie le lecteur, ou null.</summary>
        public static Animation PreparerAnimations(GameObject modele)
        {
            Animation anim = modele.GetComponentInChildren<Animation>();
            if (anim == null)
            {
                Debug.LogWarning($"⚠️ {modele.name} n'a pas de composant Animation : dans l'Inspector du .glb, " +
                                 "mets 'Animation Method' sur 'Legacy' puis Apply.", modele);
                return null;
            }
            anim.playAutomatically = false;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;
            foreach (AnimationState etat in anim)
                etat.wrapMode = Boucles.Contains(etat.name) ? WrapMode.Loop : WrapMode.ClampForever;
            return anim;
        }

        public static GameObject Poser(GameObject source, Transform parent)
        {
            GameObject go = Object.Instantiate(source, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            SansCollider(go);
            return go;
        }

        public static void MettreCalque(GameObject racine, int calque)
        {
            foreach (Transform t in racine.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = calque;
        }

        public static void SansCollider(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        }

        public static Transform Chercher(Transform racine, string nom)
        {
            if (racine == null) return null;
            foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
                if (t.name == nom) return t;
            return null;
        }
    }
}
