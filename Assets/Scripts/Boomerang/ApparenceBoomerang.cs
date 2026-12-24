using Mirror;
using UnityEngine;
using BoomerangFPS.Game;
using BoomerangFPS.Network;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Remplace le visuel d'un boomerang (projectile ou boomerang tenu en main) par le modèle
    /// du personnage qui l'a lancé. La physique, les colliders et la traînée ne changent pas :
    /// seuls les MeshRenderer d'origine sont masqués, et le modèle est mis à la même taille.
    /// </summary>
    [DisallowMultipleComponent]
    public class ApparenceBoomerang : MonoBehaviour
    {
        private int indexActuel = -1;
        private GameObject modele;
        private float tailleOrigine = -1f;

        /// <summary>Habille ce boomerang avec celui du personnage n°index.</summary>
        public static void Appliquer(GameObject cible, int indexPersonnage)
        {
            if (cible == null) return;
            var app = cible.GetComponent<ApparenceBoomerang>();
            if (app == null) app = cible.AddComponent<ApparenceBoomerang>();
            app.Habiller(indexPersonnage);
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
            if (joueur != null) Appliquer(cible, joueur.PersonnageIndex);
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
            modele = Instantiate(source, transform);
            modele.name = "Modele_" + CataloguePersonnages.Get(index).FichierBoomerang;
            modele.transform.localPosition = Vector3.zero;
            modele.transform.localRotation = Quaternion.identity;
            modele.transform.localScale = Vector3.one;
            foreach (Collider c in modele.GetComponentsInChildren<Collider>(true)) Destroy(c);

            float tailleModele = TailleHorizontale(modele.transform, false);
            if (tailleOrigine > 0.001f && tailleModele > 0.001f)
                modele.transform.localScale = Vector3.one * (tailleOrigine / tailleModele);

            // Même calque que le boomerang (ex : InvisibleAuJoueur pour le visuel en main)
            foreach (Transform t in modele.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;

            // Masque l'ancien visuel (sans toucher aux colliders ni à la traînée)
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
                if (!r.transform.IsChildOf(modele.transform)) r.enabled = false;

            indexActuel = index;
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
