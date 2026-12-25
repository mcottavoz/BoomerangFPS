using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mirror;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.UI;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Menu BoomerangFPS → Configurer le projet (Phase 2 : menu, lobby, arènes).
    /// Relançable sans risque : il refait la configuration à l'identique.
    ///
    ///  1. Prefabs réseau (comme en Phase 1) ;
    ///  2. Fiches d'arènes (MapData) dans Assets/Data/Cartes ;
    ///  3. NetworkManager PERSISTANT en prefab : Assets/Resources/NetworkManagerBoomerang.prefab ;
    ///  4. Scène Lobby générée (hub 3D : sol, murs, zones de vote, points d'apparition) ;
    ///  5. MenuPrincipal reçoit le NetworkManager ; les arènes perdent le leur (il vient du menu) ;
    ///     les arènes reçoivent les règles multi (PartieReseau) ; MainScene un spawner d'ennemis (solo) ;
    ///  6. Ordre des scènes du build : Menu, Lobby, arènes.
    /// </summary>
    public static class Phase2ConfigurerFlux
    {
        private const string SceneMenu = "Assets/Scenes/MenuPrincipal.unity";
        private const string SceneLobby = "Assets/Scenes/Lobby.unity";
        private const string SceneArene = "Assets/Scenes/MainScene.unity";
        private const string SceneTest = "Assets/Scenes/MultiScene.unity";

        private const string DossierCartes = "Assets/Data/Cartes";
        private const string DossierMateriaux = "Assets/Data/Materiaux";
        private const string CheminPrefabNM = "Assets/Resources/NetworkManagerBoomerang.prefab";

        private const int LayerSol = 6; // "Ground" : le sol que détecte PlayerMovement

        [MenuItem("BoomerangFPS/Configurer le projet (Phases 2-4 : menu, lobby, arènes, HUD)", priority = 0)]
        public static void Executer()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Phase 2", "Quitte le mode Play d'abord.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var rapport = new StringBuilder();
            var avertissements = new List<string>();

            try
            {
                GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(OutilsReseauEditeur.CheminPlayer);
                if (player == null) { Afficher("Phase 2 : Player.prefab introuvable", rapport, avertissements); return; }

                EditorUtility.DisplayProgressBar("Phase 2", "Prefabs réseau", 0.1f);
                var aSpawner = new List<GameObject>();
                var effets = new List<GameObject>();
                OutilsReseauEditeur.PreparerPrefabs(player, aSpawner, effets, rapport, avertissements);

                // Ouvrir ou créer une scène décharge de la mémoire les assets qu'elle n'utilise pas :
                // les objets ci-dessus deviendraient "détruits". On garde donc leurs CHEMINS,
                // et on les recharge après chaque changement de scène.
                List<string> cheminsSpawn = Chemins(aSpawner);
                List<string> cheminsEffets = Chemins(effets);

                EditorUtility.DisplayProgressBar("Phase 4", "Kit de pièges et arènes", 0.2f);
                Phase4Arenes.Generer(false, rapport, avertissements);

                EditorUtility.DisplayProgressBar("Phase 2", "Fiches d'arènes", 0.3f);
                List<MapData> cartesCreees = CreerCartes(rapport);
                AssetDatabase.SaveAssets();
                List<string> cheminsCartes = Chemins(cartesCreees);
                List<string> scenesArenes = cartesCreees.Where(c => !string.IsNullOrEmpty(c.scene))
                                                        .Select(c => c.scene).Distinct().ToList();

                EditorUtility.DisplayProgressBar("Phase 2", "Scène Lobby", 0.4f);
                CreerSceneLobby(cheminsCartes, rapport);

                EditorUtility.DisplayProgressBar("Phase 2", "NetworkManager persistant", 0.55f);
                CreerPrefabNetworkManager(cheminsSpawn, cheminsEffets, cheminsCartes, rapport);

                EditorUtility.DisplayProgressBar("Phase 2", "Scènes existantes", 0.7f);
                PreparerMenu(rapport);
                foreach (string arene in scenesArenes)
                {
                    // MainScene a son propre menu pause (GameManager) ; le terrain d'essai n'a pas d'ennemis
                    PreparerArene(arene, avecSpawnerEnnemis: arene != SceneTest, avecMenuEchap: arene != SceneArene,
                                  rapport, avertissements);
                }

                EditorUtility.DisplayProgressBar("Phase 2", "Scènes du build", 0.9f);
                ReglerScenesDuBuild(scenesArenes, rapport);

                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(SceneMenu, OpenSceneMode.Single);
            }
            catch (System.Exception e)
            {
                avertissements.Add("Erreur inattendue : " + e.Message);
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Afficher("Phase 2 : configuration terminée", rapport, avertissements);
        }

        // ─────────────────────────────────────────────────────────
        //  CARTES
        // ─────────────────────────────────────────────────────────

        private static List<MapData> CreerCartes(StringBuilder rapport)
        {
            CreerDossier(DossierCartes);
            MapData principale = CarteExistanteOuNouvelle("Carte_ArenePrincipale", "Arène principale", SceneArene, new Color(1f, 0.55f, 0.15f),
                                                          "L'arène d'origine : piliers, caisses et portails.");
            MapData essai = CarteExistanteOuNouvelle("Carte_TerrainEssai", "Terrain d'essai", SceneTest, new Color(0.3f, 0.7f, 1f),
                                                     "Un grand sol plat, idéal pour tester.");
            // Ordre d'affichage : l'arène d'origine en premier, le terrain d'essai en dernier
            // (seulement si personne ne l'a changé : 50 = valeur par défaut)
            if (principale.ordre == 50) { principale.ordre = 0; EditorUtility.SetDirty(principale); }
            if (essai.ordre == 50) { essai.ordre = 90; EditorUtility.SetDirty(essai); }

            // Toutes les fiches du dossier (celles de la Phase 4, et celles que tu crées toi-même)
            var cartes = AssetDatabase.FindAssets("t:MapData", new[] { DossierCartes })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapData>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(c => c != null && AssetDatabase.LoadAssetAtPath<SceneAsset>(c.scene) != null)
                .OrderBy(c => c.ordre).ThenBy(c => c.nomAffiche)
                .ToList();
            rapport.AppendLine($"• Arènes ({cartes.Count}) : {string.Join(", ", cartes.Select(c => c.nomAffiche))}");
            return cartes;
        }

        private static MapData CarteExistanteOuNouvelle(string fichier, string nom, string scene, Color couleur, string description)
        {
            string chemin = $"{DossierCartes}/{fichier}.asset";
            MapData carte = AssetDatabase.LoadAssetAtPath<MapData>(chemin);
            if (carte != null) return carte; // on garde les réglages que l'utilisateur a pu changer

            carte = ScriptableObject.CreateInstance<MapData>();
            carte.nomAffiche = nom;
            carte.scene = scene;
            carte.couleur = couleur;
            carte.description = description;
            AssetDatabase.CreateAsset(carte, chemin);
            return carte;
        }

        // ─────────────────────────────────────────────────────────
        //  LOBBY (hub 3D)
        // ─────────────────────────────────────────────────────────

        private static void CreerSceneLobby(List<string> cheminsCartes, StringBuilder rapport)
        {
            CreerDossier(DossierMateriaux);

            // Une scène neuve à chaque fois : le lobby est entièrement généré par cet outil
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Chargés APRÈS la création de la scène (voir Executer)
            List<MapData> cartes = Charger<MapData>(cheminsCartes);
            Material matSol = Materiau("Lobby_Sol", new Color(0.55f, 0.75f, 0.85f));
            Material matMur = Materiau("Lobby_Mur", new Color(0.35f, 0.38f, 0.45f));
            foreach (Camera cam in OutilsReseauEditeur.TousLesComposants<Camera>(scene))
                Object.DestroyImmediate(cam.gameObject); // la caméra est celle du joueur

            var decor = new GameObject("Decor");
            Cube("Sol", decor.transform, new Vector3(0, -0.5f, 0), new Vector3(30, 1, 30), matSol, LayerSol);
            Cube("MurNord", decor.transform, new Vector3(0, 1.5f, 15), new Vector3(30, 3, 1), matMur, 0);
            Cube("MurSud", decor.transform, new Vector3(0, 1.5f, -15), new Vector3(30, 3, 1), matMur, 0);
            Cube("MurEst", decor.transform, new Vector3(15, 1.5f, 0), new Vector3(1, 3, 30), matMur, 0);
            Cube("MurOuest", decor.transform, new Vector3(-15, 1.5f, 0), new Vector3(1, 3, 30), matMur, 0);
            Cube("Pilier", decor.transform, new Vector3(-7, 1.5f, -6), new Vector3(1.5f, 3, 1.5f), matMur, 0);
            Cube("Pilier", decor.transform, new Vector3(7, 1.5f, -6), new Vector3(1.5f, 3, 1.5f), matMur, 0);

            // Points d'apparition en cercle, côté sud
            var spawns = new GameObject("PointsApparition");
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                var p = new GameObject($"Spawn_{i + 1}");
                p.transform.SetParent(spawns.transform);
                p.transform.position = new Vector3(Mathf.Cos(a) * 4f, 1.1f, -6f + Mathf.Sin(a) * 4f);
                p.transform.rotation = Quaternion.LookRotation(Vector3.forward); // regarde les zones
                p.AddComponent<NetworkStartPosition>();
            }

            // Zones de vote, côté nord : rangées de 3 (la première rangée au fond)
            var zones = new GameObject("ZonesArenes");
            const float ecart = 9f;
            const int parRangee = 3;
            for (int i = 0; i < cartes.Count; i++)
            {
                int rangee = i / parRangee;
                int dansRangee = Mathf.Min(parRangee, cartes.Count - rangee * parRangee);
                float x = -ecart * (dansRangee - 1) / 2f + ecart * (i % parRangee);
                float z = 9.5f - rangee * 6.5f;
                CreerZone(cartes[i], zones.transform, new Vector3(x, 0.02f, z));
            }

            // Logique du lobby (objet réseau de scène) + menu Échap
            var gestion = new GameObject("LobbyManager");
            AttribuerSceneId(gestion.AddComponent<NetworkIdentity>());
            gestion.AddComponent<LobbyManager>();
            gestion.AddComponent<MenuEchapSimple>();

            EditorSceneManager.SaveScene(scene, SceneLobby);
            rapport.AppendLine($"• Scène Lobby générée ({cartes.Count} zones de vote, 6 points d'apparition)");
        }

        private static void CreerZone(MapData carte, Transform parent, Vector3 position)
        {
            const float rayon = 2.5f;
            var zone = new GameObject($"Zone_{carte.nomAffiche}");
            zone.transform.SetParent(parent);
            zone.transform.position = position;
            zone.AddComponent<ZoneCarte>().Configurer(carte, rayon);

            // Disque coloré au sol (sans collider : on marche dessus)
            GameObject disque = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disque.name = "Disque";
            Object.DestroyImmediate(disque.GetComponent<Collider>());
            disque.transform.SetParent(zone.transform, false);
            disque.transform.localScale = new Vector3(rayon * 2f, 0.02f, rayon * 2f);
            disque.GetComponent<Renderer>().sharedMaterial = Materiau($"Zone_{carte.name}", carte.couleur);

            // Nom de l'arène, en 3D au-dessus de la zone
            var texte = new GameObject("Nom");
            texte.transform.SetParent(zone.transform, false);
            texte.transform.localPosition = new Vector3(0, 2.2f, 0);
            texte.transform.rotation = Quaternion.LookRotation(Vector3.forward); // lisible depuis les points d'apparition
            var tm = texte.AddComponent<TextMesh>();
            tm.text = carte.nomAffiche;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = 0.12f;
            tm.fontSize = 64;
            tm.color = carte.couleur;
            Font police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = police;
            texte.GetComponent<MeshRenderer>().sharedMaterial = police.material;
        }

        private static void Cube(string nom, Transform parent, Vector3 position, Vector3 taille, Material mat, int layer)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nom;
            go.layer = layer;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = taille;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
        }

        private static Material Materiau(string nom, Color couleur)
        {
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
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ─────────────────────────────────────────────────────────
        //  NETWORKMANAGER PERSISTANT
        // ─────────────────────────────────────────────────────────

        private static void CreerPrefabNetworkManager(List<string> cheminsSpawn, List<string> cheminsEffets,
                                                      List<string> cheminsCartes, StringBuilder rapport)
        {
            CreerDossier("Assets/Resources");

            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(OutilsReseauEditeur.CheminPlayer);
            List<GameObject> aSpawner = Charger<GameObject>(cheminsSpawn);
            List<GameObject> effets = Charger<GameObject>(cheminsEffets);
            List<MapData> cartes = Charger<MapData>(cheminsCartes);

            var go = new GameObject("NetworkManagerBoomerang");
            try
            {
                var kcp = go.AddComponent<kcp2k.KcpTransport>();
                var nm = go.AddComponent<NetworkManagerBoomerang>();
                nm.transport = kcp;
                nm.dontDestroyOnLoad = true;   // vit du menu à la fin de la partie
                nm.maxConnections = 6;
                nm.autoCreatePlayer = true;
                nm.playerSpawnMethod = PlayerSpawnMethod.RoundRobin;
                nm.playerPrefab = player;
                nm.spawnPrefabs = aSpawner.Where(p => p != null && p != player && p.GetComponent<NetworkIdentity>() != null)
                                          .Distinct().ToList();
                nm.ConfigurerPrefabsEffets(new List<GameObject>(effets));
                nm.offlineScene = SceneMenu;
                nm.onlineScene = "";
                nm.sceneLobby = SceneLobby;
                nm.sceneSolo = SceneArene;
                nm.cartes = new List<MapData>(cartes);

                PrefabUtility.SaveAsPrefabAsset(go, CheminPrefabNM);
                rapport.AppendLine($"• NetworkManager persistant : {CheminPrefabNM} ({nm.spawnPrefabs.Count} prefabs réseau)");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  SCÈNES EXISTANTES
        // ─────────────────────────────────────────────────────────

        private static void PreparerMenu(StringBuilder rapport)
        {
            Scene scene = EditorSceneManager.OpenScene(SceneMenu, OpenSceneMode.Single);
            GameObject prefabNM = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefabNM); // après l'ouverture de la scène
            SupprimerNetworkManagers(scene);
            PrefabUtility.InstantiatePrefab(prefabNM, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            rapport.AppendLine("• MenuPrincipal : NetworkManager ajouté (il suit le joueur dans toutes les scènes)");
        }

        private static void PreparerArene(string chemin, bool avecSpawnerEnnemis, bool avecMenuEchap,
                                          StringBuilder rapport, List<string> avertissements)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(chemin) == null)
            {
                avertissements.Add($"{chemin} introuvable.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(chemin, OpenSceneMode.Single);
            var faits = new List<string>();

            int nm = SupprimerNetworkManagers(scene);
            if (nm > 0) faits.Add("NetworkManager retiré (il vient du menu)");

            // Joueurs posés à la main : c'est le NetworkManager qui crée les joueurs
            GameObject prefabPlayer = AssetDatabase.LoadAssetAtPath<GameObject>(OutilsReseauEditeur.CheminPlayer);
            foreach (Transform t in OutilsReseauEditeur.TousLesComposants<Transform>(scene).ToList())
            {
                if (t == null) continue;
                GameObject g = t.gameObject;
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(g) && PrefabUtility.GetCorrespondingObjectFromSource(g) == prefabPlayer)
                {
                    Object.DestroyImmediate(g);
                    faits.Add("Player posé dans la scène retiré");
                }
            }

            if (OutilsReseauEditeur.TousLesComposants<NetworkStartPosition>(scene).Count == 0)
                avertissements.Add($"{Path.GetFileNameWithoutExtension(chemin)} : aucun point d'apparition (NetworkStartPosition).");

            // Règles multi + affichage de test
            if (OutilsReseauEditeur.TousLesComposants<PartieReseau>(scene).Count == 0)
            {
                var partie = new GameObject("PartieReseau");
                AttribuerSceneId(partie.AddComponent<NetworkIdentity>());
                partie.AddComponent<PartieReseau>();
                if (avecMenuEchap)
                {
                    // Scène de test sans menu pause : menu Échap minimal
                    partie.AddComponent<MenuEchapSimple>();
                }
                faits.Add("règles multi (PartieReseau) ajoutées");
            }

            if (avecSpawnerEnnemis && OutilsReseauEditeur.TousLesComposants<SpawnerEnnemis>(scene).Count == 0)
            {
                GameObject ennemi = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ennemi.prefab");
                if (ennemi != null)
                {
                    var spawner = new GameObject("SpawnerEnnemis");
                    spawner.AddComponent<SpawnerEnnemis>().Configurer(ennemi);
                    faits.Add("apparition d'ennemis en solo ajoutée");
                }
            }

            // Phase 3 : l'ancien HUD de la scène est remplacé par le HUD unique (HUDJeu, créé par code)
            foreach (string ancien in new[] { "CanvasHUD", "CanvasMort", "LiaisonJoueurLocal" })
            {
                foreach (GameObject racine in scene.GetRootGameObjects())
                {
                    if (racine.name != ancien) continue;
                    Object.DestroyImmediate(racine);
                    faits.Add($"ancien {ancien} retiré");
                }
            }
            int manquants = SupprimerScriptsManquants(scene);
            if (manquants > 0) faits.Add($"{manquants} script(s) supprimé(s) retiré(s) des objets");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (faits.Count > 0)
                rapport.AppendLine($"• {Path.GetFileNameWithoutExtension(chemin)} : {string.Join(", ", faits.Distinct())}");
        }

        /// <summary>Retire les composants dont le script a été supprimé ("Missing Script").</summary>
        private static int SupprimerScriptsManquants(Scene scene)
        {
            int n = 0;
            foreach (GameObject racine in scene.GetRootGameObjects())
                foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
                    n += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            return n;
        }

        private static int SupprimerNetworkManagers(Scene scene)
        {
            int n = 0;
            foreach (NetworkManager nm in OutilsReseauEditeur.TousLesComposants<NetworkManager>(scene))
            {
                if (nm == null) continue;
                Object.DestroyImmediate(nm.gameObject);
                n++;
            }
            return n;
        }

        private static void ReglerScenesDuBuild(List<string> arenes, StringBuilder rapport)
        {
            List<string> ordre = new List<string> { SceneMenu, SceneLobby }.Concat(arenes).Distinct()
                .Where(s => AssetDatabase.LoadAssetAtPath<SceneAsset>(s) != null).ToList();
            EditorBuildSettings.scenes = ordre.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();
            rapport.AppendLine($"• Scènes du build : {string.Join(", ", ordre.Select(Path.GetFileNameWithoutExtension))}");
        }

        // ─────────────────────────────────────────────────────────
        //  OUTILS
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Un objet réseau posé dans une scène a besoin d'un sceneId (identifiant commun au serveur et aux clients).
        /// Mirror le calcule dans son OnValidate ; on l'appelle directement pour un objet créé par code.
        /// </summary>
        private static void AttribuerSceneId(NetworkIdentity identite)
        {
            typeof(NetworkIdentity)
                .GetMethod("SetupIDs", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(identite, null);
        }

        private static List<string> Chemins<T>(IEnumerable<T> assets) where T : Object =>
            assets.Where(a => a != null).Select(AssetDatabase.GetAssetPath).Where(p => !string.IsNullOrEmpty(p)).ToList();

        private static List<T> Charger<T>(IEnumerable<string> chemins) where T : Object =>
            chemins.Select(AssetDatabase.LoadAssetAtPath<T>).Where(a => a != null).ToList();

        private static void CreerDossier(string chemin)
        {
            if (AssetDatabase.IsValidFolder(chemin)) return;
            string parent = Path.GetDirectoryName(chemin).Replace('\\', '/');
            CreerDossier(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(chemin));
        }

        private static void Afficher(string titre, StringBuilder rapport, List<string> avertissements)
        {
            string texte = titre + "\n\n" + rapport;
            if (avertissements.Count > 0)
                texte += "\nÀ vérifier :\n• " + string.Join("\n• ", avertissements);

            Journal.Log(texte);
            foreach (string a in avertissements) Debug.LogWarning("[Phase 2] " + a);
            EditorUtility.DisplayDialog("BoomerangFPS", texte, "OK");
        }
    }
}
