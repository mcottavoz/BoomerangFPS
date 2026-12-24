using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mirror;
using BoomerangFPS.Arena;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Kit modulaire des arènes (Phase 4).
    ///  - Prefabs de pièges dans Assets/Prefabs/Kit (à glisser dans n'importe quelle scène) :
    ///    Kit_Pics, Kit_Ecraseur, Kit_Plateforme, Kit_Balayeur, Kit_Tremplin, Kit_Portail ;
    ///  - "Constructeur" : petites fonctions pour assembler une arène par code
    ///    (sol, murs, rampes, piliers, caisses, points d'apparition, emplacements de livres...).
    /// Les pièges n'ont pas de NetworkIdentity : ils se synchronisent par l'horloge commune.
    /// </summary>
    public static class KitArene
    {
        public const string DossierKit = "Assets/Prefabs/Kit";
        public const string DossierMateriaux = "Assets/Data/Materiaux";
        public const int LayerSol = 6; // "Ground" : le sol que détecte PlayerMovement

        public const string Pics = DossierKit + "/Kit_Pics.prefab";
        public const string Ecraseur = DossierKit + "/Kit_Ecraseur.prefab";
        public const string Plateforme = DossierKit + "/Kit_Plateforme.prefab";
        public const string BalayeurPrefab = DossierKit + "/Kit_Balayeur.prefab";
        public const string TremplinPrefab = DossierKit + "/Kit_Tremplin.prefab";
        public const string PortailPrefab = DossierKit + "/Kit_Portail.prefab";

        // ─────────────────────────────────────────────────────────
        //  MATÉRIAUX
        // ─────────────────────────────────────────────────────────

        public static Material Materiau(string nom, Color couleur, float lissage = 0.15f, float emission = 0f)
        {
            Outils.CreerDossier(DossierMateriaux);
            string chemin = $"{DossierMateriaux}/{nom}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, chemin);
            }
            mat.color = couleur;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", lissage);
            if (emission > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", couleur * emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material Danger => Materiau("Kit_Danger", new Color(0.85f, 0.22f, 0.12f), 0.3f, 0.2f);
        public static Material Metal => Materiau("Kit_Metal", new Color(0.62f, 0.64f, 0.68f), 0.75f);
        public static Material MetalSombre => Materiau("Kit_MetalSombre", new Color(0.25f, 0.25f, 0.28f), 0.5f);
        public static Material MatTremplin => Materiau("Kit_Tremplin", new Color(0.2f, 0.9f, 1f), 0.6f, 1.2f);
        public static Material MatPortail => Materiau("Kit_Portail", new Color(0.65f, 0.3f, 1f), 0.6f, 1.5f);
        public static Material MatLave => Materiau("Kit_Lave", new Color(1f, 0.38f, 0.08f), 0.2f, 2.2f);

        // ─────────────────────────────────────────────────────────
        //  PREFABS DU KIT (recréés à chaque passage : les arènes suivent les changements)
        // ─────────────────────────────────────────────────────────

        public static void CreerPrefabs(System.Text.StringBuilder rapport)
        {
            Outils.CreerDossier(DossierKit);
            Material danger = Danger, metal = Metal, sombre = MetalSombre;

            // ─── Pics ───
            Sauver(Pics, racine =>
            {
                var piege = racine.AddComponent<PiegeAPics>();
                GameObject socle = Cube("Socle", racine.transform, new Vector3(0, 0.05f, 0), new Vector3(2.2f, 0.1f, 2.2f), sombre, LayerSol);
                var pointes = new GameObject("Pointes").transform;
                pointes.SetParent(racine.transform, false);
                pointes.localPosition = new Vector3(0, -0.95f, 0); // cachées dans le sol
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        GameObject p = Cube("Pointe", pointes, new Vector3(x * 0.62f, 0.45f, z * 0.62f), new Vector3(0.17f, 0.9f, 0.17f), metal, 0, collider: false);
                        p.transform.localRotation = Quaternion.Euler(0, 45, 0);
                        GameObject bout = Cube("Bout", p.transform, new Vector3(0, 0.55f, 0), new Vector3(0.6f, 0.12f, 0.6f), metal, 0, collider: false);
                        bout.transform.localRotation = Quaternion.identity;
                    }
                Regler(piege, ("pointes", pointes), ("socle", socle.GetComponent<Renderer>()));
            });

            // ─── Mur écraseur : la racine EST le mur (on règle sa taille avec l'échelle) ───
            Sauver(Ecraseur, racine =>
            {
                var filtre = racine.AddComponent<MeshFilter>();
                filtre.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                racine.AddComponent<MeshRenderer>().sharedMaterial = metal;
                racine.AddComponent<BoxCollider>();
                var rb = racine.AddComponent<Rigidbody>();
                rb.isKinematic = true; // déplacé par le script, pas par la physique
                racine.AddComponent<MurEcraseur>();
            });

            // ─── Plateforme mobile ───
            Sauver(Plateforme, racine =>
            {
                racine.layer = LayerSol;
                racine.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                racine.AddComponent<MeshRenderer>().sharedMaterial = Materiau("Kit_Plateforme", new Color(0.95f, 0.75f, 0.3f), 0.3f, 0.05f);
                racine.AddComponent<BoxCollider>();
                racine.AddComponent<Rigidbody>().isKinematic = true;
                racine.AddComponent<PlateformeMovante>();
                racine.transform.localScale = new Vector3(3.5f, 0.4f, 3.5f);
            });

            // ─── Balayeur ───
            Sauver(BalayeurPrefab, racine =>
            {
                var b = racine.AddComponent<Balayeur>();
                GameObject pilier = Primitive(PrimitiveType.Cylinder, "Pilier", racine.transform, new Vector3(0, 0.75f, 0), new Vector3(1.1f, 0.75f, 1.1f), sombre, 0);
                Primitive(PrimitiveType.Cylinder, "Chapeau", pilier.transform, new Vector3(0, 1.05f, 0), new Vector3(1.2f, 0.1f, 1.2f), danger, 0, collider: false);
                var rotor = new GameObject("Rotor").transform;
                rotor.SetParent(racine.transform, false);
                GameObject bras = Cube("Bras", rotor, new Vector3(0, 0.55f, 0), new Vector3(12f, 0.35f, 0.35f), danger, 0, collider: false);
                Regler(b, ("rotor", rotor), ("bras", bras.transform));
            });

            // ─── Tremplin ───
            Sauver(TremplinPrefab, racine =>
            {
                var t = racine.AddComponent<Tremplin>();
                Primitive(PrimitiveType.Cylinder, "Base", racine.transform, new Vector3(0, 0.06f, 0), new Vector3(2.6f, 0.06f, 2.6f), sombre, LayerSol);
                GameObject plateau = Primitive(PrimitiveType.Cylinder, "Plateau", racine.transform, new Vector3(0, 0.14f, 0), new Vector3(2.1f, 0.04f, 2.1f), MatTremplin, LayerSol);
                // Flèche au sol : indique la direction de la propulsion
                GameObject fleche = Cube("Fleche", racine.transform, new Vector3(0, 0.19f, 0.55f), new Vector3(0.35f, 0.02f, 0.7f), sombre, 0, collider: false);
                fleche.transform.localRotation = Quaternion.identity;
                Regler(t, ("rendu", plateau.GetComponent<Renderer>()));
            });

            // ─── Portail : la racine est au centre de l'ouverture (hauteur 1,2 m) ───
            Sauver(PortailPrefab, racine =>
            {
                var zone = racine.AddComponent<SphereCollider>();
                zone.isTrigger = true;
                zone.radius = 1f;
                racine.AddComponent<Arena.Portail>();
                Material cadre = sombre;
                Cube("CadreG", racine.transform, new Vector3(-1.2f, 0.1f, 0), new Vector3(0.3f, 2.6f, 0.3f), cadre, 0);
                Cube("CadreD", racine.transform, new Vector3(1.2f, 0.1f, 0), new Vector3(0.3f, 2.6f, 0.3f), cadre, 0);
                Cube("CadreH", racine.transform, new Vector3(0, 1.5f, 0), new Vector3(2.7f, 0.3f, 0.3f), cadre, 0);
                GameObject voile = Primitive(PrimitiveType.Cylinder, "Voile", racine.transform, new Vector3(0, 0.1f, 0), new Vector3(2.1f, 0.02f, 2.5f), MatPortail, 0, collider: false);
                voile.transform.localRotation = Quaternion.Euler(90, 0, 0);
            });

            rapport.AppendLine($"• Kit de pièges : {DossierKit} (Pics, Écraseur, Plateforme, Balayeur, Tremplin, Portail)");
        }

        private static void Sauver(string chemin, System.Action<GameObject> construire)
        {
            var racine = new GameObject(Path.GetFileNameWithoutExtension(chemin));
            try
            {
                construire(racine);
                PrefabUtility.SaveAsPrefabAsset(racine, chemin);
            }
            finally
            {
                Object.DestroyImmediate(racine);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  BRIQUES DE BASE
        // ─────────────────────────────────────────────────────────

        public static GameObject Cube(string nom, Transform parent, Vector3 positionLocale, Vector3 taille, Material mat, int layer, bool collider = true) =>
            Primitive(PrimitiveType.Cube, nom, parent, positionLocale, taille, mat, layer, collider);

        public static GameObject Primitive(PrimitiveType type, string nom, Transform parent, Vector3 positionLocale, Vector3 taille,
                                           Material mat, int layer, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = nom;
            go.layer = layer;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = positionLocale;
            go.transform.localScale = taille;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>
        /// Règle des champs (même privés, [SerializeField]) par leur nom.
        /// Concept Unity : SerializedObject/SerializedProperty modifient les données comme l'Inspector,
        /// y compris sur une instance de prefab (la modification est enregistrée comme "override").
        /// </summary>
        public static void Regler(Object cible, params (string nom, object valeur)[] valeurs)
        {
            var so = new SerializedObject(cible);
            foreach (var (nom, valeur) in valeurs)
            {
                SerializedProperty p = so.FindProperty(nom);
                if (p == null) { Debug.LogWarning($"[Kit] Champ '{nom}' introuvable sur {cible.GetType().Name}"); continue; }
                switch (valeur)
                {
                    case float f: p.floatValue = f; break;
                    case int i: p.intValue = i; break;
                    case bool b: p.boolValue = b; break;
                    case string s: p.stringValue = s; break;
                    case Vector2 v2: p.vector2Value = v2; break;
                    case Vector3 v3: p.vector3Value = v3; break;
                    case Color c: p.colorValue = c; break;
                    case Object o: p.objectReferenceValue = o; break;
                    case null: p.objectReferenceValue = null; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─────────────────────────────────────────────────────────
        //  CONSTRUCTEUR D'ARÈNE
        // ─────────────────────────────────────────────────────────

        /// <summary>Thème de couleurs d'une arène.</summary>
        public struct Theme
        {
            public string nom;
            public Color sol, mur, deco, accent;
            public Color lumiere, ciel, horizon, terre, brouillard;
            public float intensite;
            public Vector3 directionSoleil;
        }

        /// <summary>
        /// Assemble une arène dans la scène ouverte. Tout est rangé sous une racine "Arene" :
        /// Geometrie, Pieges, PointsApparition, Livres.
        /// </summary>
        public class Constructeur
        {
            public readonly Transform racine, geometrie, pieges, apparitions, livres;
            public readonly Material sol, mur, deco, accent;
            private readonly Scene scene;
            private Transform decor;

            public Constructeur(Scene scene, Theme theme)
            {
                this.scene = scene;
                racine = new GameObject("Arene").transform;
                geometrie = Enfant("Geometrie");
                pieges = Enfant("Pieges");
                apparitions = Enfant("PointsApparition");
                livres = Enfant("Livres");

                sol = Materiau($"{theme.nom}_Sol", theme.sol, 0.1f);
                mur = Materiau($"{theme.nom}_Mur", theme.mur, 0.1f);
                deco = Materiau($"{theme.nom}_Deco", theme.deco, 0.2f);
                accent = Materiau($"{theme.nom}_Accent", theme.accent, 0.4f, 0.15f);
            }

            private Transform Enfant(string nom)
            {
                var t = new GameObject(nom).transform;
                t.SetParent(racine, false);
                return t;
            }

            private static void Statique(GameObject go) =>
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI
                                                           | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

            /// <summary>Bloc de sol dont le DESSUS est à la hauteur "dessus".</summary>
            public GameObject Sol(string nom, Vector3 centre, float dessus, Vector3 taille, Material mat = null)
            {
                GameObject go = Cube(nom, geometrie, new Vector3(centre.x, dessus - taille.y / 2f, centre.z), taille, mat ?? sol, LayerSol);
                Statique(go);
                return go;
            }

            /// <summary>Mur ou bloc (pas un sol : on ne le détecte pas comme sol, on ne peut pas sauter depuis le dessus).</summary>
            public GameObject Bloc(string nom, Vector3 centre, Vector3 taille, float rotationY = 0f, Material mat = null, bool sol = false)
            {
                GameObject go = Cube(nom, geometrie, centre, taille, mat ?? mur, sol ? LayerSol : 0);
                go.transform.localRotation = Quaternion.Euler(0, rotationY, 0);
                Statique(go);
                return go;
            }

            /// <summary>Plateforme surélevée (on peut marcher dessus) : dessus à "hauteur".</summary>
            public GameObject Estrade(string nom, Vector3 centre, float hauteur, Vector2 taille, Material mat = null)
            {
                GameObject go = Sol(nom, centre, hauteur, new Vector3(taille.x, hauteur, taille.y), mat ?? deco);
                // Bordure d'accent sur le dessus
                GameObject bord = Cube("Bord", geometrie, new Vector3(centre.x, hauteur + 0.03f, centre.z),
                                       new Vector3(taille.x + 0.1f, 0.06f, taille.y + 0.1f), accent, LayerSol);
                Statique(bord);
                return go;
            }

            /// <summary>Rampe du point "bas" au point "haut" (sur leurs dessus).</summary>
            public GameObject Rampe(string nom, Vector3 bas, Vector3 haut, float largeur, Material mat = null)
            {
                const float epaisseur = 0.4f;
                Vector3 dir = haut - bas;
                Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                Vector3 centre = (bas + haut) / 2f - rot * Vector3.up * (epaisseur / 2f);
                GameObject go = Cube(nom, geometrie, centre, new Vector3(largeur, epaisseur, dir.magnitude + 0.4f), mat ?? deco, LayerSol);
                go.transform.localRotation = rot;
                Statique(go);
                return go;
            }

            public GameObject Pilier(Vector3 piedSol, float hauteur, float diametre = 1.4f)
            {
                GameObject go = Bloc("Pilier", piedSol + Vector3.up * (hauteur / 2f), new Vector3(diametre, hauteur, diametre), 0f, mur);
                GameObject chapeau = Cube("Chapeau", geometrie, piedSol + Vector3.up * (hauteur + 0.1f),
                                          new Vector3(diametre + 0.3f, 0.2f, diametre + 0.3f), accent, 0);
                Statique(chapeau);
                return go;
            }

            public GameObject Caisse(Vector3 piedSol, float taille = 1.3f, float rotationY = 0f) =>
                Bloc("Caisse", piedSol + Vector3.up * (taille / 2f), Vector3.one * taille, rotationY, deco, sol: true);

            /// <summary>Murs extérieurs d'une arène rectangulaire, avec un liseré d'accent en haut.</summary>
            public void Enceinte(float largeurX, float largeurZ, float hauteur)
            {
                float x = largeurX / 2f + 0.5f, z = largeurZ / 2f + 0.5f;
                Bloc("MurNord", new Vector3(0, hauteur / 2f, z), new Vector3(largeurX + 2f, hauteur, 1f));
                Bloc("MurSud", new Vector3(0, hauteur / 2f, -z), new Vector3(largeurX + 2f, hauteur, 1f));
                Bloc("MurEst", new Vector3(x, hauteur / 2f, 0), new Vector3(1f, hauteur, largeurZ));
                Bloc("MurOuest", new Vector3(-x, hauteur / 2f, 0), new Vector3(1f, hauteur, largeurZ));
                Bloc("Lisere", new Vector3(0, hauteur + 0.1f, z), new Vector3(largeurX + 2.2f, 0.2f, 1.2f), 0f, accent);
                Bloc("Lisere", new Vector3(0, hauteur + 0.1f, -z), new Vector3(largeurX + 2.2f, 0.2f, 1.2f), 0f, accent);
                Bloc("Lisere", new Vector3(x, hauteur + 0.1f, 0), new Vector3(1.2f, 0.2f, largeurZ), 0f, accent);
                Bloc("Lisere", new Vector3(-x, hauteur + 0.1f, 0), new Vector3(1.2f, 0.2f, largeurZ), 0f, accent);
            }

            /// <summary>Enceinte à N côtés (octogone...), "rayon" = distance du centre au milieu d'un mur.</summary>
            public void EnceintePolygone(int cotes, float rayon, float hauteur)
            {
                float longueur = 2f * rayon * Mathf.Tan(Mathf.PI / cotes) + 0.6f;
                for (int i = 0; i < cotes; i++)
                {
                    float a = (i + 0.5f) * 360f / cotes;
                    Vector3 dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                    Bloc("Mur", dir * (rayon + 0.5f) + Vector3.up * (hauteur / 2f), new Vector3(longueur, hauteur, 1f), a);
                    Bloc("Lisere", dir * (rayon + 0.5f) + Vector3.up * (hauteur + 0.1f), new Vector3(longueur, 0.2f, 1.2f), a, accent);
                }
            }

            /// <summary>Point d'apparition (NetworkStartPosition) qui regarde vers "regard".</summary>
            public void Apparition(Vector3 position, Vector3 regard)
            {
                var p = new GameObject($"Apparition_{apparitions.childCount + 1}");
                p.transform.SetParent(apparitions, false);
                p.transform.position = position + Vector3.up * 0.1f;
                Vector3 d = regard - position;
                d.y = 0f;
                p.transform.rotation = Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d : Vector3.forward);
                p.AddComponent<NetworkStartPosition>();
            }

            /// <summary>Emplacement possible pour un livre de sort.</summary>
            public void PointLivre(Vector3 piedSol)
            {
                var p = new GameObject($"PointLivre_{livres.childCount + 1}");
                p.transform.SetParent(livres, false);
                p.transform.position = piedSol + Vector3.up * 1f;
            }

            /// <summary>Boîte de collision invisible (le décor visible est posé séparément).</summary>
            public void Collision(Vector3 centre, Vector3 taille, Quaternion rotation, bool sol)
            {
                var go = new GameObject(sol ? "ColSol" : "Col") { layer = sol ? LayerSol : 0 };
                go.transform.SetParent(geometrie, false);
                go.transform.SetPositionAndRotation(centre, rotation);
                go.AddComponent<BoxCollider>().size = taille;
                Statique(go);
            }

            /// <summary>
            /// Pièce de décor (.glb) : visuel seulement, sans collision.
            /// modeleLoin : version allégée affichée au-delà d'une quinzaine de mètres (peut être null).
            /// </summary>
            public void Decor(GameObject modele, GameObject modeleLoin, Vector3 position, float rotationY, Vector3 echelle, Material matiere)
            {
                if (decor == null) decor = Enfant("Decor");
                if (modeleLoin == null) { Poser(modele, decor, position, rotationY, echelle, matiere); return; }

                // Concept Unity : un LODGroup choisit la version à dessiner selon la place que l'objet prend à l'écran
                var groupe = new GameObject(modele.name);
                groupe.transform.SetParent(decor, false);
                groupe.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotationY, 0));
                Renderer[] pres = Poser(modele, groupe.transform, position, rotationY, echelle, matiere);
                Renderer[] loin = Poser(modeleLoin, groupe.transform, position, rotationY, echelle, matiere);
                var lod = groupe.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.5f, pres), new LOD(0.01f, loin) });
                lod.RecalculateBounds();

                // Part de l'écran qu'occupe l'objet à DistanceLoin, avec le champ de vision par défaut (75°)
                const float distanceLoin = 15f;
                float seuil = Mathf.Clamp(lod.size / (2f * distanceLoin * Mathf.Tan(37.5f * Mathf.Deg2Rad)), 0.012f, 0.9f);
                lod.SetLODs(new[] { new LOD(seuil, pres), new LOD(Mathf.Min(0.006f, seuil * 0.4f), loin) });
            }

            private Renderer[] Poser(GameObject modele, Transform parent, Vector3 position, float rotationY, Vector3 echelle, Material matiere)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(modele, scene);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotationY, 0));
                go.transform.localScale = echelle;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = matiere;
                    // Une fleur ou un caillou n'a pas besoin d'ombre portée : des centaines d'objets en moins à dessiner deux fois
                    if (r.bounds.size.magnitude < 1.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                // Pas de BatchingStatic : le « GPU Resident Drawer » activé dans PC_RPAsset regroupe tout seul les pièces
                // identiques, mais il ignore les objets déjà fusionnés (et la fusion copierait 400 000 triangles en mémoire)
                foreach (Transform t in go.GetComponentsInChildren<Transform>())
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                return go.GetComponentsInChildren<Renderer>();
            }

            // ─── Pièges (instances des prefabs du kit) ───

            private GameObject Instance(string prefab, Vector3 position, float rotationY = 0f)
            {
                GameObject modele = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(modele, scene);
                go.transform.SetParent(pieges, false);
                go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotationY, 0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                return go;
            }

            public void PiegePics(Vector3 position, float decalage)
            {
                GameObject go = Instance(Pics, position);
                Regler(go.GetComponent<PiegeAPics>(), ("decalage", decalage));
            }

            public void MurEcraseur(Vector3 centre, Vector3 taille, Vector3 course, float decalage)
            {
                GameObject go = Instance(Ecraseur, centre);
                go.transform.localScale = taille;
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                Regler(go.GetComponent<Arena.MurEcraseur>(), ("course", course), ("decalage", decalage));
            }

            /// <summary>Plateforme mobile ; "dessus" = hauteur de sa surface.</summary>
            public void PlateformeMobile(Vector3 depart, float dessus, Vector3 trajet, float dureeTrajet, float decalage)
            {
                GameObject go = Instance(Plateforme, new Vector3(depart.x, dessus - 0.2f, depart.z));
                Regler(go.GetComponent<PlateformeMovante>(), ("trajet", trajet), ("dureeTrajet", dureeTrajet), ("decalage", decalage));
            }

            public void Balayeur(Vector3 pied, float rayon, float vitesse, bool deuxCotes, float decalage)
            {
                GameObject go = Instance(BalayeurPrefab, pied);
                var b = go.GetComponent<Arena.Balayeur>();
                Regler(b, ("rayon", rayon), ("vitesse", vitesse), ("deuxCotes", deuxCotes), ("decalage", decalage));
                // Ajuste tout de suite la longueur de la barre dans la scène
                Transform bras = go.transform.Find("Rotor/Bras");
                if (bras != null)
                {
                    bras.localScale = new Vector3(deuxCotes ? rayon * 2f : rayon, 0.35f, 0.35f);
                    bras.localPosition = new Vector3(deuxCotes ? 0f : rayon * 0.5f, 0.55f, 0f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(bras);
                }
            }

            /// <summary>Tremplin orienté vers "cible" (Y de propulsion = "hauteur" en m/s, "elan" vers la cible).</summary>
            public void Tremplin(Vector3 position, Vector3 cible, float vitesseHaut, float elan)
            {
                Vector3 d = cible - position;
                float rotY = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                GameObject go = Instance(TremplinPrefab, position, rotY);
                Regler(go.GetComponent<Arena.Tremplin>(), ("propulsion", new Vector3(0f, vitesseHaut, elan)));
            }

            /// <summary>Paire de portails reliés (position = pied du portail).</summary>
            public void Portails(Vector3 piedA, float rotA, Vector3 piedB, float rotB)
            {
                GameObject a = Instance(PortailPrefab, piedA + Vector3.up * 1.2f, rotA);
                GameObject b = Instance(PortailPrefab, piedB + Vector3.up * 1.2f, rotB);
                Regler(a.GetComponent<Arena.Portail>(), ("portailSortie", b.GetComponent<Arena.Portail>()));
                Regler(b.GetComponent<Arena.Portail>(), ("portailSortie", a.GetComponent<Arena.Portail>()));
            }

            /// <summary>Bassin de lave : surface solide (on s'y enfonce en brûlant) + zone de dégâts continus.</summary>
            public void Lave(Vector3 centre, float dessus, Vector2 taille, float degatsParSeconde)
            {
                GameObject surface = Cube("Lave", pieges, new Vector3(centre.x, dessus - 0.5f, centre.z), new Vector3(taille.x, 1f, taille.y), MatLave, LayerSol);
                surface.isStatic = false;
                var zone = new GameObject("ZoneLave");
                zone.transform.SetParent(pieges, false);
                zone.transform.position = new Vector3(centre.x, dessus + 0.4f, centre.z);
                var box = zone.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(taille.x, 1.2f, taille.y);
                var z = zone.AddComponent<ZoneMortelle>();
                Regler(z, ("degatsContinuels", true), ("degatsParSeconde", degatsParSeconde), ("nomAffiche", "Lave"));
            }

            /// <summary>Grande zone mortelle sous l'arène : tomber = être éliminé.</summary>
            public void Vide(float hauteur, float taille)
            {
                var zone = new GameObject("LeVide");
                zone.transform.SetParent(pieges, false);
                zone.transform.position = new Vector3(0, hauteur, 0);
                var box = zone.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(taille, 4f, taille);
                var z = zone.AddComponent<ZoneMortelle>();
                Regler(z, ("degats", 9999f), ("nomAffiche", "Le vide"));
            }
        }
    }

    /// <summary>Petits outils éditeur partagés.</summary>
    public static class Outils
    {
        public static void CreerDossier(string chemin)
        {
            if (AssetDatabase.IsValidFolder(chemin)) return;
            string parent = Path.GetDirectoryName(chemin).Replace('\\', '/');
            CreerDossier(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(chemin));
        }

        /// <summary>
        /// Un objet réseau posé dans une scène a besoin d'un sceneId (identifiant commun au serveur et aux clients).
        /// Mirror le calcule dans son OnValidate ; on l'appelle directement pour un objet créé par code.
        /// </summary>
        public static void AttribuerSceneId(NetworkIdentity identite)
        {
            typeof(NetworkIdentity)
                .GetMethod("SetupIDs", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(identite, null);
        }

        public static List<T> Charger<T>(IEnumerable<string> chemins) where T : Object
        {
            var liste = new List<T>();
            foreach (string c in chemins)
            {
                T a = AssetDatabase.LoadAssetAtPath<T>(c);
                if (a != null) liste.Add(a);
            }
            return liste;
        }
    }
}
