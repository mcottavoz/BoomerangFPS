using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Mirror;
using BoomerangFPS.Game;
using BoomerangFPS.Spells;
using BoomerangFPS.UI;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Phase 4 : génère les arènes multijoueur à partir du kit (KitArene).
    ///
    ///  • La Fosse   : arène carrée, tour centrale entourée de pics, coins surélevés, murs écraseurs.
    ///  • Le Volcan  : îles au-dessus de la lave, plateformes mobiles, ponts balayés, portails.
    ///  • Le Moulin  : octogone, grand balayeur central, estrades atteintes par tremplins.
    ///  • Le Jardin, Le Temple gelé, Le Marché : arènes décorées, décrites dans Assets/Data/Plans (PlansDecor).
    ///
    /// Chaque arène reçoit : points d'apparition (6), livres de sorts, règles multi (PartieReseau),
    /// menu Échap, ennemis en solo (+ NavMesh cuit), zone mortelle sous la carte, lumière et ambiance.
    ///
    /// Les scènes ne sont générées QUE si elles n'existent pas (pour ne pas écraser tes retouches).
    /// Menu "Régénérer les arènes" pour les refaire de zéro.
    /// </summary>
    public static class Phase4Arenes
    {
        private const string DossierCartes = "Assets/Data/Cartes";
        private const string DossierNavMesh = "Assets/Data/NavMesh";
        private const string GuidLivre = "0cb64da8b68eb7c4aa49f4cc02ca6db7"; // le livre utilisé dans MainScene
        private const string CheminEnnemi = "Assets/Prefabs/Ennemi.prefab";

        private class DefArene
        {
            public string fichier, scene, nom, description;
            public Color couleur;
            public int ordre;
            public KitArene.Theme theme;
            public System.Action<KitArene.Constructeur> construire;
            public float rayonEnnemis;
        }

        /// <summary>Arènes en blocs (ci-dessous) puis arènes décorées (plans JSON, voir PlansDecor).</summary>
        private static List<DefArene> Arenes
        {
            get
            {
                List<DefArene> toutes = ArenesEnBlocs;
                int ordre = 40;
                foreach (PlansDecor.Plan plan in PlansDecor.Charger())
                {
                    PlansDecor.Plan p = plan;
                    toutes.Add(new DefArene
                    {
                        fichier = "Carte_" + p.cle, scene = $"Assets/Scenes/Arene_{p.cle}.unity", nom = p.nom, ordre = ordre,
                        couleur = PlansDecor.Couleur(p.couleur), rayonEnnemis = p.taille * 0.4f, description = p.description,
                        theme = PlansDecor.Theme(p), construire = c => PlansDecor.Construire(p, c),
                    });
                    ordre += 10;
                }
                return toutes;
            }
        }

        private static List<DefArene> ArenesEnBlocs => new List<DefArene>
        {
            new DefArene
            {
                fichier = "Carte_Fosse", scene = "Assets/Scenes/Arene_Fosse.unity", nom = "La Fosse", ordre = 10,
                couleur = new Color(0.95f, 0.7f, 0.35f), rayonEnnemis = 15f,
                description = "Arène de sable : tour centrale cernée de pics, coins en hauteur, murs écraseurs sur les flancs.",
                theme = new KitArene.Theme
                {
                    nom = "Fosse",
                    sol = new Color(0.82f, 0.68f, 0.5f), mur = new Color(0.62f, 0.36f, 0.25f),
                    deco = new Color(0.5f, 0.33f, 0.24f), accent = new Color(0.98f, 0.72f, 0.3f),
                    lumiere = new Color(1f, 0.93f, 0.8f), intensite = 1.25f, directionSoleil = new Vector3(55, -35, 0),
                    ciel = new Color(0.7f, 0.75f, 0.85f), horizon = new Color(0.75f, 0.65f, 0.55f), terre = new Color(0.4f, 0.3f, 0.22f),
                    brouillard = new Color(0.85f, 0.75f, 0.62f),
                },
                construire = ConstruireFosse,
            },
            new DefArene
            {
                fichier = "Carte_Volcan", scene = "Assets/Scenes/Arene_Volcan.unity", nom = "Le Volcan", ordre = 20,
                couleur = new Color(1f, 0.35f, 0.15f), rayonEnnemis = 22f,
                description = "Trois îles au-dessus de la lave, reliées par des plateformes mobiles et des ponts balayés.",
                theme = new KitArene.Theme
                {
                    nom = "Volcan",
                    sol = new Color(0.25f, 0.23f, 0.25f), mur = new Color(0.16f, 0.14f, 0.16f),
                    deco = new Color(0.34f, 0.28f, 0.27f), accent = new Color(1f, 0.45f, 0.15f),
                    lumiere = new Color(1f, 0.7f, 0.5f), intensite = 1.05f, directionSoleil = new Vector3(40, 30, 0),
                    ciel = new Color(0.35f, 0.18f, 0.15f), horizon = new Color(0.45f, 0.2f, 0.12f), terre = new Color(0.6f, 0.2f, 0.05f),
                    brouillard = new Color(0.25f, 0.12f, 0.1f),
                },
                construire = ConstruireVolcan,
            },
            new DefArene
            {
                fichier = "Carte_Moulin", scene = "Assets/Scenes/Arene_Moulin.unity", nom = "Le Moulin", ordre = 30,
                couleur = new Color(0.45f, 0.85f, 0.45f), rayonEnnemis = 18f,
                description = "Octogone de pierre : un grand balayeur tourne au centre, des tremplins mènent aux estrades.",
                theme = new KitArene.Theme
                {
                    nom = "Moulin",
                    sol = new Color(0.45f, 0.63f, 0.38f), mur = new Color(0.62f, 0.62f, 0.64f),
                    deco = new Color(0.52f, 0.4f, 0.28f), accent = new Color(0.98f, 0.86f, 0.4f),
                    lumiere = new Color(1f, 0.97f, 0.9f), intensite = 1.3f, directionSoleil = new Vector3(60, -120, 0),
                    ciel = new Color(0.6f, 0.78f, 0.95f), horizon = new Color(0.7f, 0.8f, 0.75f), terre = new Color(0.3f, 0.35f, 0.25f),
                    brouillard = new Color(0.75f, 0.85f, 0.9f),
                },
                construire = ConstruireMoulin,
            },
        };

        // ─────────────────────────────────────────────────────────
        //  MENUS
        // ─────────────────────────────────────────────────────────

        [MenuItem("BoomerangFPS/Régénérer toutes les arènes (efface leurs retouches)", priority = 20)]
        public static void Regenerer()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorUtility.DisplayDialog("Régénérer les arènes",
                    "Les scènes Arene_Fosse, Arene_Volcan et Arene_Moulin vont être refaites de zéro.\n" +
                    "Les modifications faites à la main dedans seront perdues.", "Régénérer", "Annuler")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var rapport = new StringBuilder();
            var avertissements = new List<string>();
            Generer(true, rapport, avertissements);
            Journal.Log("Arènes régénérées :\n" + rapport);

            // Puis la configuration complète (lobby, NetworkManager, scènes du build)
            Phase2ConfigurerFlux.Executer();
        }

        // ─────────────────────────────────────────────────────────
        //  GÉNÉRATION
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Crée le kit, les scènes d'arènes manquantes (toutes si "forcer") et leurs fiches MapData.
        /// Appelé par l'outil principal (Configurer le projet).
        /// </summary>
        public static void Generer(bool forcer, StringBuilder rapport, List<string> avertissements)
        {
            KitArene.CreerPrefabs(rapport);
            AssetDatabase.SaveAssets();

            var faites = new List<string>();
            foreach (DefArene def in Arenes)
            {
                bool existe = AssetDatabase.LoadAssetAtPath<SceneAsset>(def.scene) != null;
                if (!existe || forcer)
                {
                    try
                    {
                        ConstruireScene(def, avertissements);
                        faites.Add(def.nom);
                    }
                    catch (System.Exception e)
                    {
                        avertissements.Add($"{def.nom} : erreur pendant la génération ({e.Message})");
                        Debug.LogException(e);
                    }
                }
                CreerCarte(def);
            }
            AssetDatabase.SaveAssets();

            rapport.AppendLine(faites.Count > 0
                ? $"• Arènes générées : {string.Join(", ", faites)}"
                : "• Arènes de la Phase 4 déjà présentes (conservées telles quelles)");
        }

        private static void CreerCarte(DefArene def)
        {
            Outils.CreerDossier(DossierCartes);
            string chemin = $"{DossierCartes}/{def.fichier}.asset";
            MapData carte = AssetDatabase.LoadAssetAtPath<MapData>(chemin);
            if (carte != null) return; // on garde les réglages que l'utilisateur a pu changer

            carte = ScriptableObject.CreateInstance<MapData>();
            carte.nomAffiche = def.nom;
            carte.scene = def.scene;
            carte.couleur = def.couleur;
            carte.description = def.description;
            carte.joueursMin = 2;
            carte.joueursMax = 6;
            carte.ordre = def.ordre;
            AssetDatabase.CreateAsset(carte, chemin);
        }

        private static void ConstruireScene(DefArene def, List<string> avertissements)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // La caméra est celle du joueur ; on règle la lumière du soleil
            Light soleil = null;
            foreach (GameObject racine in scene.GetRootGameObjects())
            {
                if (racine.TryGetComponent(out Camera _)) Object.DestroyImmediate(racine);
                else if (racine.TryGetComponent(out Light l)) soleil = l;
            }
            Ambiance(def.theme, soleil);

            var c = new KitArene.Constructeur(scene, def.theme);
            def.construire(c);
            c.Vide(-12f, 300f);

            // Livres de sorts (le serveur les fait apparaître sur ces emplacements)
            GameObject livre = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(GuidLivre));
            if (livre == null) avertissements.Add($"{def.nom} : prefab du livre introuvable (GUID {GuidLivre}).");
            var points = new List<Transform>();
            foreach (Transform t in c.livres) points.Add(t);
            var spawnerLivres = new GameObject("BookSpawner");
            spawnerLivres.transform.SetParent(c.racine, false);
            spawnerLivres.AddComponent<BookSpawner>().Configurer(livre, points.ToArray(), Mathf.Min(4, points.Count));

            // Ennemis (solo uniquement)
            GameObject ennemi = AssetDatabase.LoadAssetAtPath<GameObject>(CheminEnnemi);
            if (ennemi != null)
            {
                var spawner = new GameObject("SpawnerEnnemis");
                spawner.transform.SetParent(c.racine, false);
                spawner.AddComponent<SpawnerEnnemis>().Configurer(ennemi, def.rayonEnnemis, 4);
            }

            // Règles multi + menu Échap (objet réseau de scène)
            var partie = new GameObject("PartieReseau");
            Outils.AttribuerSceneId(partie.AddComponent<NetworkIdentity>());
            partie.AddComponent<PartieReseau>();
            partie.AddComponent<MenuEchapSimple>();

            CuireNavMesh(def, c);

            EditorSceneManager.SaveScene(scene, def.scene);
        }

        /// <summary>Lumière, ciel et brouillard propres à l'arène (enregistrés dans la scène).</summary>
        private static void Ambiance(KitArene.Theme t, Light soleil)
        {
            if (soleil != null)
            {
                soleil.color = t.lumiere;
                soleil.intensity = t.intensite;
                soleil.shadows = LightShadows.Soft;
                soleil.transform.rotation = Quaternion.Euler(t.directionSoleil);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = t.ciel;
            RenderSettings.ambientEquatorColor = t.horizon;
            RenderSettings.ambientGroundColor = t.terre;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.brouillard;
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 140f;
        }

        /// <summary>
        /// NavMesh (zones où les ennemis peuvent marcher) : calculé sur la géométrie fixe.
        /// Les pièges (qui bougent) et la lave en sont exclus grâce à un NavMeshModifier.
        /// Le résultat est sauvegardé dans Assets/Data/NavMesh.
        /// </summary>
        private static void CuireNavMesh(DefArene def, KitArene.Constructeur c)
        {
            var modif = c.pieges.gameObject.AddComponent<NavMeshModifier>();
            modif.ignoreFromBuild = true;
            modif.applyToChildren = true;

            var surface = c.racine.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = (1 << KitArene.LayerSol) | 1; // sol + murs (Default)
            surface.BuildNavMesh();

            Outils.CreerDossier(DossierNavMesh);
            string chemin = $"{DossierNavMesh}/NavMesh_{def.theme.nom}.asset";
            AssetDatabase.DeleteAsset(chemin);
            if (surface.navMeshData != null)
            {
                AssetDatabase.CreateAsset(surface.navMeshData, chemin);
                EditorUtility.SetDirty(surface);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  PLANS DES ARÈNES  (sol à y = 0, unités en mètres)
        // ─────────────────────────────────────────────────────────

        /// <summary>La Fosse : 40 × 40.</summary>
        private static void ConstruireFosse(KitArene.Constructeur c)
        {
            c.Sol("Sol", Vector3.zero, 0f, new Vector3(40, 1, 40));
            c.Enceinte(40, 40, 4f);

            // Tour centrale (dessus à 2,5 m) et ses deux rampes
            c.Estrade("Tour", Vector3.zero, 2.5f, new Vector2(6, 6));
            c.Rampe("RampeSud", new Vector3(0, 0, -9), new Vector3(0, 2.5f, -3), 3f);
            c.Rampe("RampeNord", new Vector3(0, 0, 9), new Vector3(0, 2.5f, 3), 3f);

            // Pics de chaque côté de la tour, en décalé
            c.PiegePics(new Vector3(4.6f, 0, -1.2f), 0f);
            c.PiegePics(new Vector3(4.6f, 0, 1.2f), 2.1f);
            c.PiegePics(new Vector3(-4.6f, 0, -1.2f), 1.05f);
            c.PiegePics(new Vector3(-4.6f, 0, 1.2f), 3.15f);

            // Coins surélevés : deux par rampe, deux par tremplin
            foreach (Vector3 coin in new[] { new Vector3(14, 0, 14), new Vector3(-14, 0, -14), new Vector3(-14, 0, 14), new Vector3(14, 0, -14) })
                c.Estrade("Coin", coin, 1.8f, new Vector2(7, 7));
            c.Rampe("RampeCoinNE", new Vector3(4.5f, 0, 14), new Vector3(10.5f, 1.8f, 14), 3f);
            c.Rampe("RampeCoinSO", new Vector3(-4.5f, 0, -14), new Vector3(-10.5f, 1.8f, -14), 3f);
            c.Tremplin(new Vector3(-7.5f, 0, 7.5f), new Vector3(-14, 0, 14), 11f, 7f);
            c.Tremplin(new Vector3(7.5f, 0, -7.5f), new Vector3(14, 0, -14), 11f, 7f);

            // Murs écraseurs dans les couloirs est et ouest
            c.MurEcraseur(new Vector3(11, 1.5f, 0), new Vector3(0.8f, 3f, 6f), new Vector3(7.9f, 0, 0), 0f);
            c.MurEcraseur(new Vector3(-11, 1.5f, 0), new Vector3(0.8f, 3f, 6f), new Vector3(-7.9f, 0, 0), 3.2f);

            // Couverts
            foreach (Vector3 p in new[] { new Vector3(8, 0, 5), new Vector3(-8, 0, -5), new Vector3(8, 0, -4), new Vector3(-8, 0, 4) })
                c.Pilier(p, 3.2f, 1.2f);
            c.Pilier(new Vector3(-6, 0, 15.5f), 3.5f);
            c.Pilier(new Vector3(6, 0, -15.5f), 3.5f);
            c.Caisse(new Vector3(-3, 0, -11), 1.3f, 15);
            c.Caisse(new Vector3(3, 0, 11), 1.3f, -20);
            c.Caisse(new Vector3(12, 0, -5.5f), 1.2f, 30);
            c.Caisse(new Vector3(-12, 0, 5.5f), 1.2f, 10);
            c.Caisse(new Vector3(-5, 0, 12.5f), 1f, 40);
            c.Caisse(new Vector3(5, 0, -12.5f), 1f, -35);

            // 6 apparitions en cercle (hors des couloirs des écraseurs)
            for (int i = 0; i < 6; i++)
            {
                float a = (30f + i * 60f) * Mathf.Deg2Rad;
                c.Apparition(new Vector3(Mathf.Cos(a) * 16f, 0, Mathf.Sin(a) * 16f), Vector3.zero);
            }

            c.PointLivre(new Vector3(0, 2.5f, 0));
            foreach (Vector3 coin in new[] { new Vector3(14, 1.8f, 14), new Vector3(-14, 1.8f, -14), new Vector3(-14, 1.8f, 14), new Vector3(14, 1.8f, -14) })
                c.PointLivre(coin);
            c.PointLivre(new Vector3(0, 0, -14));
        }

        /// <summary>Le Volcan : trois îles au-dessus de la lave.</summary>
        private static void ConstruireVolcan(KitArene.Constructeur c)
        {
            // Lave sur toute la zone (dessus à -1,2 m), îles au-dessus
            c.Lave(Vector3.zero, -1.2f, new Vector2(80, 60), 150f);
            c.Sol("IleOuest", new Vector3(-19.5f, 0, 0), 0f, new Vector3(15, 3, 20));
            c.Sol("IleEst", new Vector3(19.5f, 0, 0), 0f, new Vector3(15, 3, 20));
            c.Sol("IleCentre", Vector3.zero, 0f, new Vector3(10, 3, 10));

            // Falaises au fond (bloquent la vue et les boomerangs perdus)
            c.Bloc("FalaiseOuest", new Vector3(-28, 3, 0), new Vector3(2, 9, 24));
            c.Bloc("FalaiseEst", new Vector3(28, 3, 0), new Vector3(2, 9, 24));

            // Voie nord : plateformes mobiles île ↔ centre
            c.PlateformeMobile(new Vector3(-10.25f, 0, 6), 0f, new Vector3(3.5f, 0, 0), 2.2f, 0f);
            c.PlateformeMobile(new Vector3(6.75f, 0, 6), 0f, new Vector3(3.5f, 0, 0), 2.2f, 1.6f);

            // Voie sud : ponts fixes, balayés par une barre qui tourne au-dessus de la lave
            c.Sol("PontOuest", new Vector3(-8.5f, 0, -6), 0f, new Vector3(7.2f, 0.5f, 2.6f), c.deco);
            c.Sol("PontEst", new Vector3(8.5f, 0, -6), 0f, new Vector3(7.2f, 0.5f, 2.6f), c.deco);
            c.Bloc("SocleBalayeurO", new Vector3(-8.5f, -1.5f, -9.5f), new Vector3(1.6f, 3f, 1.6f));
            c.Bloc("SocleBalayeurE", new Vector3(8.5f, -1.5f, -9.5f), new Vector3(1.6f, 3f, 1.6f));
            c.Balayeur(new Vector3(-8.5f, 0, -9.5f), 5f, 70f, true, 0f);
            c.Balayeur(new Vector3(8.5f, 0, -9.5f), 5f, -70f, true, 0.7f);

            // Perchoir au-dessus du centre, atteint par deux tremplins
            c.Estrade("Perchoir", Vector3.zero, 4.5f, new Vector2(5, 5));
            foreach (Vector3 p in new[] { new Vector3(2.2f, 0, 2.2f), new Vector3(-2.2f, 0, 2.2f), new Vector3(2.2f, 0, -2.2f), new Vector3(-2.2f, 0, -2.2f) })
                c.Bloc("Poteau", p + Vector3.up * 2f, new Vector3(0.4f, 4f, 0.4f));
            c.Tremplin(new Vector3(0, 0, -3.8f), new Vector3(0, 0, 0), 17f, 3.5f);
            c.Tremplin(new Vector3(0, 0, 3.8f), new Vector3(0, 0, 0), 17f, 3.5f);

            // Portails au fond des îles (raccourci d'un bout à l'autre)
            c.Portails(new Vector3(-24.5f, 0, 0), 90f, new Vector3(24.5f, 0, 0), -90f);

            // Rochers (couverts)
            foreach (float s in new[] { -1f, 1f })
            {
                c.Bloc("Rocher", new Vector3(16 * s, 0.9f, 4), new Vector3(1.8f, 1.8f, 2.2f), 20 * s, c.deco, sol: true);
                c.Bloc("Rocher", new Vector3(20 * s, 0.7f, -5), new Vector3(2.4f, 1.4f, 1.6f), -35 * s, c.deco, sol: true);
                c.Bloc("Rocher", new Vector3(14 * s, 0.6f, -2), new Vector3(1.2f, 1.2f, 1.2f), 45, c.deco, sol: true);
                c.Bloc("Rocher", new Vector3(25 * s, 1.1f, 8.5f), new Vector3(2f, 2.2f, 2f), 10, c.deco, sol: true);
            }

            // Apparitions : 3 par île extérieure
            foreach (float s in new[] { -1f, 1f })
            {
                c.Apparition(new Vector3(22 * s, 0, 6), new Vector3(0, 0, 6));
                c.Apparition(new Vector3(22 * s, 0, -6), new Vector3(0, 0, -6));
                c.Apparition(new Vector3(15 * s, 0, 0), Vector3.zero);
            }

            c.PointLivre(new Vector3(0, 4.5f, 0));
            c.PointLivre(new Vector3(-3.5f, 0, 3.5f));
            c.PointLivre(new Vector3(-18, 0, 8));
            c.PointLivre(new Vector3(18, 0, -8));
            c.PointLivre(new Vector3(-25, 0, -7));
            c.PointLivre(new Vector3(25, 0, -7));
        }

        /// <summary>Le Moulin : octogone de 42 m de large.</summary>
        private static void ConstruireMoulin(KitArene.Constructeur c)
        {
            c.Sol("Sol", Vector3.zero, 0f, new Vector3(46, 1, 46));
            c.EnceintePolygone(8, 21f, 4.5f);

            // Grand balayeur central
            c.Balayeur(Vector3.zero, 9f, 45f, true, 0f);

            // Anneau de pics
            float[] decalages = { 0f, 1.05f, 2.1f, 3.15f };
            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 90f, 0) * Vector3.forward;
                c.PiegePics(dir * 12.5f, decalages[i]);
            }

            // Estrades en diagonale, atteintes par tremplins depuis l'intérieur
            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = Quaternion.Euler(0, 45f + i * 90f, 0) * Vector3.forward;
                c.Estrade("Estrade", dir * 15f, 2f, new Vector2(6, 6));
                c.Tremplin(dir * 9.6f, dir * 15f, 11f, 5f);
                c.PointLivre(dir * 15f + Vector3.up * 2f);
            }

            // Plateformes mobiles en hauteur entre les estrades (est et ouest)
            float x = 15f * Mathf.Sin(45f * Mathf.Deg2Rad);
            c.PlateformeMobile(new Vector3(x, 0, 6.1f), 2f, new Vector3(0, 0, -12.2f), 4f, 0f);
            c.PlateformeMobile(new Vector3(-x, 0, -6.1f), 2f, new Vector3(0, 0, 12.2f), 4f, 2.5f);

            // Couverts
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0, 22.5f + i * 45f, 0) * Vector3.forward;
                if (i % 2 == 0) c.Caisse(dir * 17f, 1.3f, i * 17f);
                else c.Pilier(dir * 17.5f, 3f, 1.2f);
            }

            // Apparitions : 6 autour, face au centre
            for (int i = 0; i < 6; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 60f, 0) * Vector3.forward;
                c.Apparition(dir * 18f, Vector3.zero);
            }

            c.PointLivre(new Vector3(0, 0, 5.5f));
            c.PointLivre(new Vector3(0, 0, -5.5f));
        }
    }
}
