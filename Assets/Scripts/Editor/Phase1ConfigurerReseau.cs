using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mirror;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Network;
using BoomerangFPS.Player;
using BoomerangFPS.Spells;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Outil "tout-en-un" de la Phase 1 : menu BoomerangFPS → Phase 1.
    /// On peut le relancer sans risque : il ne refait que ce qui manque.
    ///
    ///  1.1  MainScene en host local (voir Etape11ConfigurerHote) ;
    ///  1.2+ NetworkIdentity sur chaque prefab qui a un script réseau (joueur, boomerang,
    ///       livres, patches au sol, ennemis) ;
    ///  1.3  NetworkTransform sur le joueur (son PC envoie sa position) ; InputManager retiré du joueur ;
    ///  1.4  NetworkTransform sur le boomerang et les ennemis (le serveur envoie leur position) ;
    ///  1.5  liste "Spawn Prefabs" et catalogue d'effets visuels du NetworkManager ; base de spells du joueur ;
    ///  1.6  MultiScene utilise le nouveau Player (test à 2 joueurs, Host/Client).
    /// </summary>
    public static class Phase1ConfigurerReseau
    {
        private const string CheminMainScene = "Assets/Scenes/MainScene.unity";
        private const string CheminMultiScene = "Assets/Scenes/MultiScene.unity";
        private const string CheminPlayer = "Assets/Prefabs/Player.prefab";

        // Prefabs de l'ancien prototype multi : on n'y touche pas (ils seront supprimés en fin de Phase 1)
        private static readonly string[] PrefabsIgnores =
        {
            "Assets/Prefabs/PlayerMulti.prefab",
            "Assets/Prefabs/BoomerangMulti.prefab",
        };

        [MenuItem("BoomerangFPS/Phase 1 : tout configurer (étapes 1.1 à 1.6)", priority = 0)]
        public static void Executer()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Phase 1", "Quitte le mode Play d'abord.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var rapport = new StringBuilder();
            var avertissements = new List<string>();

            try
            {
                // ── 1.1 ──
                EditorUtility.DisplayProgressBar("Phase 1", "Étape 1.1 : MainScene en host local", 0.1f);
                Scene main = EditorSceneManager.OpenScene(CheminMainScene, OpenSceneMode.Single);
                if (Etape11ConfigurerHote.EstDejaFaite(main))
                {
                    rapport.AppendLine("1.1 : déjà faite");
                }
                else
                {
                    var r11 = new StringBuilder();
                    if (!Etape11ConfigurerHote.Appliquer(main, r11, avertissements))
                    {
                        Afficher("Phase 1 : arrêt à l'étape 1.1", rapport, avertissements);
                        return;
                    }
                    rapport.AppendLine("1.1 : MainScene passée en host local");
                }

                GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPlayer);
                if (player == null)
                {
                    avertissements.Add($"Prefab introuvable : {CheminPlayer}");
                    Afficher("Phase 1 : arrêt", rapport, avertissements);
                    return;
                }

                // ── Prefabs réseau ──
                EditorUtility.DisplayProgressBar("Phase 1", "Prefabs réseau", 0.3f);
                GameObject boomerang = LireReference<BoomerangLauncher>(player, "prefabBoomerang");
                var aSpawner = new List<GameObject>();
                ConfigurerPrefabsReseau(boomerang, aSpawner, rapport, avertissements);

                // La base de spells du joueur doit être celle des livres (sinon les numéros ne correspondent pas)
                SpellDatabase database = aSpawner
                    .Select(p => p.GetComponentInChildren<BookPickup>(true))
                    .Where(b => b != null && b.Database != null)
                    .Select(b => b.Database)
                    .FirstOrDefault() ?? TrouverSpellDatabase();
                if (database == null) avertissements.Add("Aucune SpellDatabase trouvée : les spells ne s'afficheront pas chez les clients.");

                ConfigurerJoueur(database, rapport, avertissements);

                // ── Catalogue d'effets ──
                EditorUtility.DisplayProgressBar("Phase 1", "Catalogue d'effets visuels", 0.6f);
                List<GameObject> effets = CollecterEffets(boomerang, aSpawner);
                rapport.AppendLine($"1.5 : {aSpawner.Count} prefab(s) réseau, {effets.Count} effet(s) visuel(s) partagé(s)");

                // ── NetworkManager de MainScene ──
                main = EditorSceneManager.OpenScene(CheminMainScene, OpenSceneMode.Single);
                var nmMain = Etape11ConfigurerHote.TousLesComposants<NetworkManagerBoomerang>(main).FirstOrDefault();
                if (nmMain != null)
                {
                    RemplirNetworkManager(nmMain, player, aSpawner, effets);
                    EditorSceneManager.MarkSceneDirty(main);
                    EditorSceneManager.SaveScene(main);
                    rapport.AppendLine("      NetworkManager de MainScene mis à jour");
                }
                else avertissements.Add("NetworkManagerBoomerang introuvable dans MainScene.");

                // ── MultiScene ──
                EditorUtility.DisplayProgressBar("Phase 1", "MultiScene", 0.8f);
                ConvertirMultiScene(player, aSpawner, effets, rapport, avertissements);

                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(CheminMainScene, OpenSceneMode.Single);
            }
            catch (Exception e)
            {
                avertissements.Add("Erreur inattendue : " + e.Message);
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Afficher("Phase 1 : configuration terminée", rapport, avertissements);
        }

        // ─────────────────────────────────────────────────────────
        //  JOUEUR
        // ─────────────────────────────────────────────────────────

        private static void ConfigurerJoueur(SpellDatabase database, StringBuilder rapport, List<string> avertissements)
        {
            ModifierPrefab(CheminPlayer, racine =>
            {
                bool modifie = AssurerIdentite(racine);

                if (!racine.TryGetComponent(out JoueurReseau _)) { racine.AddComponent<JoueurReseau>(); modifie = true; }

                // 1.3 : le PC du joueur envoie sa position (autorité client sur le mouvement)
                modifie |= AssurerNetworkTransform(racine, SyncDirection.ClientToServer);

                // 1.3 : l'InputManager se crée maintenant tout seul ; sur le joueur, il détruisait le 2e joueur
                foreach (InputManager im in racine.GetComponentsInChildren<InputManager>(true))
                {
                    UnityEngine.Object.DestroyImmediate(im);
                    modifie = true;
                }

                // 1.5 : pour traduire les numéros de spells reçus du réseau
                SpellManager sm = racine.GetComponent<SpellManager>();
                if (sm != null && database != null && sm.Database != database)
                {
                    sm.ConfigurerDatabase(database);
                    modifie = true;
                }

                foreach (NetworkIdentity enfant in racine.GetComponentsInChildren<NetworkIdentity>(true))
                    if (enfant.gameObject != racine)
                        avertissements.Add($"Player : NetworkIdentity sur l'enfant '{enfant.name}' (Mirror n'en veut qu'une, sur la racine).");

                return modifie;
            });

            rapport.AppendLine("1.3 : Player.prefab : NetworkTransform (client → serveur), InputManager retiré, base de spells");
        }

        // ─────────────────────────────────────────────────────────
        //  AUTRES PREFABS RÉSEAU
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Donne un NetworkIdentity à chaque prefab du projet qui utilise un script réseau du jeu,
        /// et un NetworkTransform (serveur → clients) à ceux qui bougent : boomerang, ennemis.
        /// </summary>
        private static void ConfigurerPrefabsReseau(GameObject boomerang, List<GameObject> aSpawner,
                                                   StringBuilder rapport, List<string> avertissements)
        {
            HashSet<string> scriptsReseau = ScriptsQuiDemandentUnObjetReseau();
            string cheminBoomerang = boomerang != null ? AssetDatabase.GetAssetPath(boomerang) : null;
            if (cheminBoomerang == null) avertissements.Add("Prefab du boomerang introuvable (BoomerangLauncher.prefabBoomerang).");

            var traites = new List<string>();

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                if (chemin == CheminPlayer || chemin.StartsWith("Assets/Mirror/") || PrefabsIgnores.Contains(chemin)) continue;

                // Dépendances directes = scripts utilisés par CE prefab (pas ceux de ses prefabs imbriqués)
                bool concerne = chemin == cheminBoomerang
                    || AssetDatabase.GetDependencies(chemin, false).Any(scriptsReseau.Contains);
                if (!concerne) continue;

                ModifierPrefab(chemin, racine =>
                {
                    bool modifie = AssurerIdentite(racine);
                    bool bouge = chemin == cheminBoomerang
                              || racine.GetComponentInChildren<EnemyAI>(true) != null
                              || racine.GetComponentInChildren<EnemyController>(true) != null;
                    if (bouge) modifie |= AssurerNetworkTransform(racine, SyncDirection.ServerToClient);
                    return modifie;
                });

                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                if (asset != null && !aSpawner.Contains(asset)) aSpawner.Add(asset);
                traites.Add(System.IO.Path.GetFileNameWithoutExtension(chemin));
            }

            rapport.AppendLine($"1.2–1.6 : objets réseau : {string.Join(", ", traites)}");
        }

        /// <summary>Chemins des scripts du jeu qui obligent leur objet à être un objet réseau.</summary>
        private static HashSet<string> ScriptsQuiDemandentUnObjetReseau()
        {
            var chemins = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Scripts" }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                if (chemin.Contains("/Multi/") || chemin.Contains("/Editor/")) continue;

                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(chemin);
                Type type = script != null ? script.GetClass() : null;
                if (type == null) continue;

                bool reseau = typeof(NetworkBehaviour).IsAssignableFrom(type)
                           || type == typeof(PatchSol)          // apparaît en cours de partie
                           || type == typeof(EnemyAI)
                           || type == typeof(EnemyController);
                if (reseau) chemins.Add(chemin);
            }
            return chemins;
        }

        // ─────────────────────────────────────────────────────────
        //  EFFETS VISUELS
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Rassemble les prefabs d'effets (particules) que le serveur fait jouer :
        /// ceux référencés par les spells, le boomerang, les livres, et Assets/Prefabs/Effet*.
        /// </summary>
        private static List<GameObject> CollecterEffets(GameObject boomerang, List<GameObject> objetsReseau)
        {
            var effets = new List<GameObject>();
            void Ajouter(GameObject go)
            {
                if (go == null || go == boomerang || objetsReseau.Contains(go) || effets.Contains(go)) return;
                if (go.GetComponent<NetworkIdentity>() != null) return; // c'est un objet réseau, pas un effet
                effets.Add(go);
            }

            // Prefabs référencés par les spells (explosion, flammes...)
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" }))
            {
                var spell = AssetDatabase.LoadAssetAtPath<SpellBase>(AssetDatabase.GUIDToAssetPath(guid));
                if (spell == null) continue;
                foreach (GameObject go in ReferencesGameObject(spell)) Ajouter(go);
            }

            if (boomerang != null)
                Ajouter(LireReference<BoomerangProjectile>(boomerang, "prefabEffetRebond"));

            foreach (GameObject livre in objetsReseau)
                if (livre.GetComponentInChildren<BookPickup>(true) != null)
                    Ajouter(LireReference<BookPickup>(livre, "prefabEffetRamassage"));

            foreach (string guid in AssetDatabase.FindAssets("Effet t:Prefab", new[] { "Assets/Prefabs" }))
                Ajouter(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)));

            return effets;
        }

        private static IEnumerable<GameObject> ReferencesGameObject(UnityEngine.Object obj)
        {
            var so = new SerializedObject(obj);
            SerializedProperty prop = so.GetIterator();
            while (prop.NextVisible(true))
                if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue is GameObject go)
                    yield return go;
        }

        // ─────────────────────────────────────────────────────────
        //  NETWORK MANAGERS
        // ─────────────────────────────────────────────────────────

        private static void RemplirNetworkManager(NetworkManagerBoomerang nm, GameObject player,
                                                  List<GameObject> aSpawner, List<GameObject> effets)
        {
            nm.playerPrefab = player;
            nm.spawnPrefabs = aSpawner.Where(p => p != null && p != player && p.GetComponent<NetworkIdentity>() != null)
                                      .Distinct().ToList();
            nm.ConfigurerPrefabsEffets(new List<GameObject>(effets));
            EditorUtility.SetDirty(nm);
        }

        /// <summary>
        /// MultiScene : remplace l'ancien NetworkManager (prototype PlayerMulti) par NetworkManagerBoomerang
        /// avec le nouveau Player, les boutons Host/Client de Mirror, des points d'apparition et un mini-HUD.
        /// </summary>
        private static void ConvertirMultiScene(GameObject player, List<GameObject> aSpawner, List<GameObject> effets,
                                                StringBuilder rapport, List<string> avertissements)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CheminMultiScene) == null)
            {
                avertissements.Add("MultiScene introuvable : conversion ignorée.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(CheminMultiScene, OpenSceneMode.Single);
            List<NetworkManager> managers = Etape11ConfigurerHote.TousLesComposants<NetworkManager>(scene);
            NetworkManagerBoomerang nm = managers.OfType<NetworkManagerBoomerang>().FirstOrDefault();

            if (nm == null)
            {
                ushort port = 7777;
                foreach (NetworkManager ancien in managers)
                {
                    if (ancien.GetComponent<kcp2k.KcpTransport>() is kcp2k.KcpTransport kcpAncien) port = kcpAncien.Port;
                    UnityEngine.Object.DestroyImmediate(ancien.gameObject);
                }

                var go = new GameObject("NetworkManager");
                var kcp = go.AddComponent<kcp2k.KcpTransport>();
                kcp.Port = port;
                nm = go.AddComponent<NetworkManagerBoomerang>();
                nm.transport = kcp;
                nm.dontDestroyOnLoad = false;
                nm.maxConnections = 6;
                nm.autoCreatePlayer = true;
                nm.playerSpawnMethod = PlayerSpawnMethod.RoundRobin;
                nm.ConfigurerModeSolo(demarrerAuto: false, sansReseau: false); // on choisit Host ou Client à la main
                go.AddComponent<NetworkManagerHUD>();
                go.AddComponent<HUDDebugReseau>();
                rapport.AppendLine("1.6 : MultiScene : nouveau NetworkManager (boutons Host/Client + mini-HUD)");
            }
            else rapport.AppendLine("1.6 : MultiScene : NetworkManager déjà converti, listes mises à jour");

            RemplirNetworkManager(nm, player, aSpawner, effets);

            if (Etape11ConfigurerHote.TousLesComposants<NetworkStartPosition>(scene).Count == 0)
            {
                CreerPointsApparition(6, 5f);
                rapport.AppendLine("      6 points d'apparition créés en cercle");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void CreerPointsApparition(int nombre, float rayon)
        {
            Physics.SyncTransforms();
            var parent = new GameObject("PointsApparition");

            for (int i = 0; i < nombre; i++)
            {
                float angle = i * Mathf.PI * 2f / nombre;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * rayon, 50f, Mathf.Sin(angle) * rayon);

                // Pose le point juste au-dessus du sol
                pos.y = Physics.Raycast(pos, Vector3.down, out RaycastHit hit, 100f) ? hit.point.y + 1.1f : 1.1f;

                var point = new GameObject($"Spawn_{i + 1}");
                point.transform.SetParent(parent.transform);
                point.transform.position = pos;
                point.transform.rotation = Quaternion.LookRotation(new Vector3(-pos.x, 0f, -pos.z)); // regarde le centre
                point.AddComponent<NetworkStartPosition>();
            }
        }

        // ─────────────────────────────────────────────────────────
        //  OUTILS
        // ─────────────────────────────────────────────────────────

        /// <summary>Ouvre un prefab, applique une modification, et ne sauvegarde que s'il a changé.</summary>
        private static void ModifierPrefab(string chemin, Func<GameObject, bool> modification)
        {
            GameObject racine = PrefabUtility.LoadPrefabContents(chemin);
            try
            {
                if (modification(racine))
                    PrefabUtility.SaveAsPrefabAsset(racine, chemin);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(racine);
            }
        }

        private static bool AssurerIdentite(GameObject racine)
        {
            if (racine.TryGetComponent(out NetworkIdentity _)) return false;
            racine.AddComponent<NetworkIdentity>();
            return true;
        }

        private static bool AssurerNetworkTransform(GameObject racine, SyncDirection direction)
        {
            NetworkTransformBase nt = racine.GetComponent<NetworkTransformBase>();
            bool modifie = false;

            if (nt == null)
            {
                nt = racine.AddComponent<NetworkTransformReliable>();
                nt.target = racine.transform;
                nt.syncPosition = true;
                nt.syncRotation = true;
                nt.syncScale = false;
                modifie = true;
            }

            if (nt.syncDirection != direction)
            {
                nt.syncDirection = direction;
                modifie = true;
            }
            return modifie;
        }

        /// <summary>Lit un champ GameObject (même privé) d'un composant d'un prefab.</summary>
        private static GameObject LireReference<T>(GameObject prefab, string champ) where T : Component
        {
            if (prefab == null) return null;
            T comp = prefab.GetComponentInChildren<T>(true);
            if (comp == null) return null;
            SerializedProperty prop = new SerializedObject(comp).FindProperty(champ);
            return prop != null ? prop.objectReferenceValue as GameObject : null;
        }

        private static SpellDatabase TrouverSpellDatabase()
        {
            string guid = AssetDatabase.FindAssets("t:SpellDatabase", new[] { "Assets" }).FirstOrDefault();
            return guid != null ? AssetDatabase.LoadAssetAtPath<SpellDatabase>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        }

        private static void Afficher(string titre, StringBuilder rapport, List<string> avertissements)
        {
            string texte = titre + "\n\n" + rapport;
            if (avertissements.Count > 0)
                texte += "\nÀ vérifier :\n• " + string.Join("\n• ", avertissements);

            Debug.Log(texte);
            foreach (string a in avertissements) Debug.LogWarning("[Phase 1] " + a);
            EditorUtility.DisplayDialog("BoomerangFPS", texte, "OK");
        }
    }
}
