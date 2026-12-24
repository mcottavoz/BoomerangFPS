using Mirror;
using UnityEngine;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.Spells;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Remplace le visuel d'un boomerang en vol par le modèle choisi par son lanceur, et lui ajoute
    /// les accessoires des spells actifs (flammes, givre, mèche...). La physique, les colliders et la
    /// traînée ne changent pas : seuls les MeshRenderer d'origine sont masqués, et le modèle est mis à la même taille.
    /// </summary>
    [DisallowMultipleComponent]
    public class ApparenceBoomerang : MonoBehaviour
    {
        private int indexActuel = -1;
        private SortsVisuels sorts;
        private GameObject modele;
        private float tailleOrigine = -1f;
        private static readonly System.Collections.Generic.Dictionary<int, float> tailles = new System.Collections.Generic.Dictionary<int, float>();
        private static readonly SortsVisuels[] Tous = { SortsVisuels.Feu, SortsVisuels.Glace, SortsVisuels.Explosif, SortsVisuels.Multi, SortsVisuels.Chaos };

        /// <summary>Habille ce boomerang avec le modèle n°index du catalogue.</summary>
        public static void Appliquer(GameObject cible, int index)
        {
            if (cible != null) Obtenir(cible).Habiller(index);
        }

        /// <summary>Affiche les accessoires des spells actifs.</summary>
        public static void AppliquerSorts(GameObject cible, SortsVisuels sorts)
        {
            if (cible == null) return;
            ApparenceBoomerang app = Obtenir(cible);
            app.sorts = sorts;
            if (app.modele != null) MettreSorts(app.modele, app.indexActuel, sorts);
        }

        /// <summary>Retrouve le lanceur par son netId (côté client comme serveur) et habille le boomerang.</summary>
        public static void AppliquerPourLanceur(GameObject cible, uint netIdLanceur)
        {
            if (netIdLanceur == 0) return;
            NetworkIdentity id = null;
            if (NetworkClient.active) NetworkClient.spawned.TryGetValue(netIdLanceur, out id);
            if (id == null && NetworkServer.active) NetworkServer.spawned.TryGetValue(netIdLanceur, out id);
            if (id == null) return;
            var joueur = id.GetComponent<JoueurReseau>();
            if (joueur != null) Appliquer(cible, joueur.Look.boomerang);
        }

        /// <summary>
        /// Pose sur un modèle de boomerang les accessoires voulus. Le fichier {Boomerang}_Sorts.glb contient
        /// un groupe par spell (Feu, Glace, Explosif, Multi, Chaos) : on n'allume que ceux qui servent.
        /// </summary>
        public static void MettreSorts(GameObject modeleBoomerang, int index, SortsVisuels sorts)
        {
            if (modeleBoomerang == null) return;
            sorts &= ~SortsVisuels.Secondaire;
            Transform groupe = modeleBoomerang.transform.Find("Sorts");
            if (groupe == null)
            {
                if (sorts == SortsVisuels.Aucun) return;
                GameObject source = CataloguePersonnages.ChargerSorts(index);
                if (source == null) return;
                GameObject go = AssembleurPersonnage.Poser(source, modeleBoomerang.transform);
                go.name = "Sorts";
                AssembleurPersonnage.MettreCalque(go, modeleBoomerang.layer);
                groupe = go.transform;
            }
            foreach (SortsVisuels s in Tous)
            {
                Transform t = AssembleurPersonnage.Chercher(groupe, s.ToString());
                if (t != null) t.gameObject.SetActive((sorts & s) != 0);
            }
        }

        private static ApparenceBoomerang Obtenir(GameObject cible)
        {
            var app = cible.GetComponent<ApparenceBoomerang>();
            return app != null ? app : cible.AddComponent<ApparenceBoomerang>();
        }

        private void Habiller(int index)
        {
            index = CataloguePersonnages.Borner(index);
            if (index == indexActuel && modele != null) return;

            GameObject source = CataloguePersonnages.ChargerBoomerang(index);
            if (source == null) return;

            // Taille du visuel d'origine, mesurée une seule fois (avant de le masquer)
            if (tailleOrigine < 0f) tailleOrigine = TailleHorizontale(transform, true);

            if (modele != null) Destroy(modele);
            modele = AssembleurPersonnage.Poser(source, transform);
            modele.name = "Modele_" + CataloguePersonnages.Get(index).FichierBoomerang;

            // Mesurée une fois par modèle, puis gardée : le calcul parcourt tous les maillages
            if (!tailles.TryGetValue(index, out float tailleModele)) tailles[index] = tailleModele = TailleHorizontale(modele.transform, false);
            if (tailleOrigine > 0.001f && tailleModele > 0.001f)
                modele.transform.localScale = Vector3.one * (tailleOrigine / tailleModele);

            // Même calque que le boomerang
            AssembleurPersonnage.MettreCalque(modele, gameObject.layer);

            // Masque l'ancien visuel (sans toucher aux colliders ni à la traînée)
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
                if (!r.transform.IsChildOf(modele.transform)) r.enabled = false;

            indexActuel = index;
            MettreSorts(modele, index, sorts);
        }

        /// <summary>
        /// Plus grande largeur (X ou Z) des maillages sous "racine", dans le repère de cet objet.
        /// ignorerModele : ne pas compter le modèle déjà ajouté.
        /// </summary>
        private float TailleHorizontale(Transform racine, bool ignorerModele)
        {
            bool vide = true;
            Bounds b = new Bounds();
            foreach (MeshFilter mf in racine.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                if (ignorerModele && modele != null && mf.transform.IsChildOf(modele.transform)) continue;
                var r = mf.GetComponent<MeshRenderer>();
                if (r != null && !r.enabled) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 coin = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(coin);
                    if (vide) { b = new Bounds(p, Vector3.zero); vide = false; }
                    else b.Encapsulate(p);
                }
            }
            return vide ? 0f : Mathf.Max(b.size.x, b.size.z);
        }
    }
}
