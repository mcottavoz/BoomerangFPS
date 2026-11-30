using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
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
    /// Outils d'éditeur partagés pour la configuration réseau des prefabs (issus de la Phase 1).
    /// Tout est relançable : seul ce qui manque est ajouté.
    /// </summary>
    public static class OutilsReseauEditeur
    {
        public const string CheminPlayer = "Assets/Prefabs/Player.prefab";

        /// <summary>
        /// Prépare tous les prefabs réseau et renvoie ce qu'il faut mettre dans le NetworkManager :
        /// prefabs à faire apparaître (Spawn Prefabs) et effets visuels partagés.
        /// </summary>
        public static void PreparerPrefabs(GameObject player, List<GameObject> aSpawner, List<GameObject> effets,
                                           StringBuilder rapport, List<string> avertissements)
        {
            GameObject boomerang = LireReference<BoomerangLauncher>(player, "prefabBoomerang");
            ConfigurerPrefabsReseau(boomerang, aSpawner, rapport, avertissements);

            // La base de spells du joueur doit être celle des livres (sinon les numéros ne correspondent pas)
            SpellDatabase database = aSpawner
                .Select(p => p.GetComponentInChildren<BookPickup>(true))
                .Where(b => b != null && b.Database != null)
                .Select(b => b.Database)
                .FirstOrDefault() ?? TrouverSpellDatabase();
            if (database == null) avertissements.Add("Aucune SpellDatabase trouvée : les spells ne s'afficheront pas chez les clients.");

            ConfigurerJoueur(database, avertissements);
            effets.AddRange(CollecterEffets(boomerang, aSpawner));
            rapport.AppendLine($"• Prefabs réseau : {aSpawner.Count}, effets visuels partagés : {effets.Count}");
        }

        // ─────────────────────────────────────────────────────────
        //  JOUEUR
        // ─────────────────────────────────────────────────────────

        private static void ConfigurerJoueur(SpellDatabase database, List<string> avertissements)
        {
            ModifierPrefab(CheminPlayer, racine =>
            {
                bool modifie = AssurerIdentite(racine);
                if (!racine.TryGetComponent(out JoueurReseau _)) { racine.AddComponent<JoueurReseau>(); modifie = true; }

                // Le PC du joueur envoie sa position (autorité client sur le mouvement)
                modifie |= AssurerNetworkTransform(racine, SyncDirection.ClientToServer);

                foreach (InputManager im in racine.GetComponentsInChildren<InputManager>(true))
                {
                    UnityEngine.Object.DestroyImmediate(im);
                    modifie = true;
                }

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
        }

        // ─────────────────────────────────────────────────────────
        //  AUTRES PREFABS
        // ─────────────────────────────────────────────────────────

        private static void ConfigurerPrefabsReseau(GameObject boomerang, List<GameObject> aSpawner,
                                                   StringBuilder rapport, List<string> avertissements)
        {
            HashSet<string> scriptsReseau = ScriptsQuiDemandentUnObjetReseau();
            string cheminBoomerang = boomerang != null ? AssetDatabase.GetAssetPath(boomerang) : null;
            if (cheminBoomerang == null) avertissements.Add("Prefab du boomerang introuvable (BoomerangLauncher.prefabBoomerang).");

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                if (chemin == CheminPlayer || chemin.StartsWith("Assets/Mirror/") || chemin.StartsWith("Assets/Resources/")) continue;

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
            }
        }

        private static HashSet<string> ScriptsQuiDemandentUnObjetReseau()
        {
            var chemins = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Scripts" }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                if (chemin.Contains("/Editor/")) continue;

                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(chemin);
                Type type = script != null ? script.GetClass() : null;
                if (type == null) continue;

                bool reseau = typeof(NetworkBehaviour).IsAssignableFrom(type)
                           || type == typeof(PatchSol)
                           || type == typeof(EnemyAI)
                           || type == typeof(EnemyController);
                if (reseau) chemins.Add(chemin);
            }
            return chemins;
        }

        // ─────────────────────────────────────────────────────────
        //  EFFETS VISUELS
        // ─────────────────────────────────────────────────────────

        private static List<GameObject> CollecterEffets(GameObject boomerang, List<GameObject> objetsReseau)
        {
            var effets = new List<GameObject>();
            void Ajouter(GameObject go)
            {
                if (go == null || go == boomerang || objetsReseau.Contains(go) || effets.Contains(go)) return;
                if (go.GetComponent<NetworkIdentity>() != null) return;
                effets.Add(go);
            }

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
        //  OUTILS GÉNÉRAUX
        // ─────────────────────────────────────────────────────────

        public static List<T> TousLesComposants<T>(Scene scene) where T : Component
        {
            var liste = new List<T>();
            foreach (GameObject racine in scene.GetRootGameObjects())
                liste.AddRange(racine.GetComponentsInChildren<T>(true));
            return liste;
        }

        /// <summary>Ouvre un prefab, applique une modification, et ne sauvegarde que s'il a changé.</summary>
        public static void ModifierPrefab(string chemin, Func<GameObject, bool> modification)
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

        public static bool AssurerIdentite(GameObject racine)
        {
            if (racine.TryGetComponent(out NetworkIdentity _)) return false;
            racine.AddComponent<NetworkIdentity>();
            return true;
        }

        public static bool AssurerNetworkTransform(GameObject racine, SyncDirection direction)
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

        public static GameObject LireReference<T>(GameObject prefab, string champ) where T : Component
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
    }
}
