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

        // ─────────────────────────────────────────────────────────
        //  RÉSERVE DE MODÈLES
        // ─────────────────────────────────────────────────────────

        // Un modèle et ses accessoires font une quinzaine d'objets : on les garde pour le prochain lancer
        // au lieu de les détruire. L'objet réseau, lui, reste créé et détruit par Mirror (il est léger).
        private static readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.Stack<GameObject>> reserve =
            new System.Collections.Generic.Dictionary<int, System.Collections.Generic.Stack<GameObject>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques() { reserve.Clear(); tailles.Clear(); }

        /// <summary>Un modèle prêt à servir, pris dans la réserve ou créé. Null si le fichier manque.</summary>
        public static GameObject PrendreModele(int index, Transform parent)
        {
            index = CataloguePersonnages.Borner(index);
            if (reserve.TryGetValue(index, out var pile))
                while (pile.Count > 0)
                {
                    GameObject libre = pile.Pop();
                    if (libre == null) continue; // détruit avec l'ancienne scène
                    libre.transform.SetParent(parent, false);
                    libre.transform.localPosition = Vector3.zero;
                    libre.transform.localRotation = Quaternion.identity;
                    libre.transform.localScale = Vector3.one;
                    libre.SetActive(true);
                    return libre;
                }

            GameObject source = CataloguePersonnages.ChargerBoomerang(index);
            if (source == null) return null;
            GameObject neuf = AssembleurPersonnage.Poser(source, parent);
            neuf.name = "Modele_" + CataloguePersonnages.Get(index).FichierBoomerang;
            return neuf;
        }

        public static void RendreModele(GameObject modele, int index)
        {
            if (modele == null) return;
            MettreSorts(modele, index, SortsVisuels.Aucun);
            modele.transform.SetParent(null, false);
            modele.SetActive(false);
            index = CataloguePersonnages.Borner(index);
            if (!reserve.TryGetValue(index, out var pile)) reserve[index] = pile = new System.Collections.Generic.Stack<GameObject>();
            pile.Push(modele);
        }

        /// <summary>Le boomerang va être détruit : son modèle retourne en réserve.</summary>
        public static void Liberer(GameObject boomerang)
        {
            // Pendant un changement de scène, tout est déjà en train d'être détruit
            if (!boomerang.scene.isLoaded || !boomerang.TryGetComponent(out ApparenceBoomerang app) || app.modele == null) return;
            RendreModele(app.modele, app.indexActuel);
            app.modele = null;
            app.indexActuel = -1;
        }

        /// <summary>Échelle à donner au modèle n°index pour qu'il ait la taille du boomerang d'origine du prefab.</summary>
        public static float EchellePour(GameObject prefab, int index, GameObject modele)
        {
            if (taillePrefab < 0f) taillePrefab = TailleHorizontale(prefab.transform, prefab.transform, null);
            float t = TailleModele(index, modele);
            return taillePrefab > 0.001f && t > 0.001f ? taillePrefab / t * prefab.transform.localScale.x : 1f;
        }

        private static float taillePrefab = -1f;

        /// <summary>Largeur d'un modèle, mesurée une fois puis gardée : le calcul parcourt tous les maillages.</summary>
        private static float TailleModele(int index, GameObject modele)
        {
            if (!tailles.TryGetValue(index, out float t)) tailles[index] = t = TailleHorizontale(modele.transform, modele.transform, modele.transform.Find("Sorts"));
            return t;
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

            // Taille du visuel d'origine, mesurée une seule fois (avant de le masquer)
            if (tailleOrigine < 0f) tailleOrigine = TailleHorizontale(transform, transform, modele != null ? modele.transform : null);

            GameObject nouveau = PrendreModele(index, transform);
            if (nouveau == null) return;
            RendreModele(modele, indexActuel);
            modele = nouveau;

            float tailleModele = TailleModele(index, modele);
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
        /// Plus grande largeur (X ou Z) des maillages sous "racine", dans le repère de "repere".
        /// ignorer : partie à ne pas compter (peut être null).
        /// </summary>
        private static float TailleHorizontale(Transform repere, Transform racine, Transform ignorer)
        {
            bool vide = true;
            Bounds b = new Bounds();
            foreach (MeshFilter mf in racine.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                if (ignorer != null && mf.transform.IsChildOf(ignorer)) continue;
                var r = mf.GetComponent<MeshRenderer>();
                if (r != null && !r.enabled) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = repere.worldToLocalMatrix * mf.transform.localToWorldMatrix;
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
