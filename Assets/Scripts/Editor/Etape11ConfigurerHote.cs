using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Mirror;
using BoomerangFPS.Network;
using BoomerangFPS.Player;
using BoomerangFPS.UI;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Outil à lancer UNE fois : menu BoomerangFPS → Étape 1.1.
    ///
    /// Transforme MainScene pour que le solo tourne en host Mirror :
    ///  1. reporte dans Player.prefab les modifications faites sur le Player de la scène ;
    ///  2. ajoute NetworkIdentity + JoueurReseau au prefab ;
    ///  3. crée le NetworkManager (+ transport KCP), le point d'apparition et la liaison UI ;
    ///  4. retire le Player de la scène (c'est désormais le NetworkManager qui le crée).
    ///
    /// Faire un commit git avant : en cas de souci, "git restore ." annule tout (Unity fermé).
    /// </summary>
    public static class Etape11ConfigurerHote
    {
        private const string CheminScene = "Assets/Scenes/MainScene.unity";
        private const string CheminPrefab = "Assets/Prefabs/Player.prefab";

        [MenuItem("BoomerangFPS/Étape 1.1 : passer MainScene en host local")]
        public static void Executer()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Étape 1.1", "Quitte le mode Play d'abord.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
            if (EstDejaFaite(scene))
            {
                EditorUtility.DisplayDialog("Étape 1.1",
                    "MainScene contient déjà un NetworkManager : l'étape a déjà été faite.", "OK");
                return;
            }

            var rapport = new StringBuilder();
            var avertissements = new List<string>();
            if (!Appliquer(scene, rapport, avertissements))
            {
                Erreur(string.Join("\n", avertissements));
                return;
            }

            string texte = "Étape 1.1 terminée.\n\n" + rapport;
            if (avertissements.Count > 0)
                texte += "\nÀ vérifier :\n• " + string.Join("\n• ", avertissements);

            Debug.Log(texte);
            foreach (string a in avertissements) Debug.LogWarning("[Étape 1.1] " + a);
            EditorUtility.DisplayDialog("Étape 1.1", texte + "\n\nLance Play pour tester.", "OK");
        }

        /// <summary>L'étape a-t-elle déjà été appliquée à cette scène ?</summary>
        public static bool EstDejaFaite(Scene scene) => TousLesComposants<NetworkManager>(scene).Count > 0;

        /// <summary>
        /// Applique l'étape 1.1 à MainScene (déjà ouverte). Utilisé aussi par l'outil "Phase 1".
        /// </summary>
        /// <returns>Faux en cas d'erreur bloquante (expliquée dans avertissements).</returns>
        public static bool Appliquer(Scene scene, StringBuilder rapport, List<string> avertissements)
        {
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
            if (prefabAsset == null)
            {
                avertissements.Add($"Prefab introuvable : {CheminPrefab}");
                return false;
            }

            GameObject joueur = TrouverInstanceJoueur(scene, prefabAsset);
            if (joueur == null)
            {
                avertissements.Add("Aucune instance de Player.prefab trouvée dans MainScene.");
                return false;
            }

            // ── 1. Ce dont on a besoin avant de supprimer le joueur de la scène ──
            Vector3 positionDepart = joueur.transform.position;
            Quaternion rotationDepart = joueur.transform.rotation;

            PlayerDeath mort = joueur.GetComponent<PlayerDeath>();
            GameObject canvasMort = null;
            if (mort != null)
            {
                var so = new SerializedObject(mort);
                canvasMort = so.FindProperty("canvasMort").objectReferenceValue as GameObject;
            }

            // Boutons de la scène qui appellent une méthode du joueur (ex : Recommencer)
            List<Button> boutonsRecommencer = DetacherBoutonsDuJoueur(scene, joueur, avertissements);

            // Le prefab ne peut pas garder des références vers des objets de la scène :
            // on les retire de l'instance avant de reporter les modifications dans le prefab.
            RetirerReferencesVersLaScene(joueur, avertissements);

            // ── 2. Reporte les modifications de la scène dans Player.prefab ──
            PrefabUtility.ApplyPrefabInstance(joueur, InteractionMode.AutomatedAction);
            rapport.AppendLine("• Modifications du Player de la scène reportées dans Player.prefab");

            // ── 3. Composants réseau sur le prefab ──
            GameObject contenu = PrefabUtility.LoadPrefabContents(CheminPrefab);
            try
            {
                foreach (NetworkIdentity enfant in contenu.GetComponentsInChildren<NetworkIdentity>(true))
                    if (enfant.gameObject != contenu)
                        avertissements.Add($"NetworkIdentity sur un enfant du joueur ({enfant.name}) : Mirror n'en veut qu'une, sur la racine.");

                if (!contenu.TryGetComponent(out NetworkIdentity _)) contenu.AddComponent<NetworkIdentity>();
                if (!contenu.TryGetComponent(out JoueurReseau _)) contenu.AddComponent<JoueurReseau>();
                PrefabUtility.SaveAsPrefabAsset(contenu, CheminPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contenu);
            }
            rapport.AppendLine("• NetworkIdentity + JoueurReseau ajoutés à Player.prefab");

            // ── 4. Objets réseau de la scène ──
            var goManager = new GameObject("NetworkManager");
            var transport = goManager.AddComponent<kcp2k.KcpTransport>();
            var manager = goManager.AddComponent<NetworkManagerBoomerang>();
            manager.transport = transport;
            manager.playerPrefab = prefabAsset;       // possible car il a maintenant un NetworkIdentity
            manager.autoCreatePlayer = true;
            manager.dontDestroyOnLoad = false;        // vit et meurt avec la scène (voir NetworkManagerBoomerang)
            manager.maxConnections = 6;
            manager.playerSpawnMethod = PlayerSpawnMethod.RoundRobin;
            EditorUtility.SetDirty(manager);
            rapport.AppendLine("• NetworkManager (NetworkManagerBoomerang + KcpTransport) créé");

            var goSpawn = new GameObject("SpawnJoueur");
            goSpawn.transform.SetPositionAndRotation(positionDepart, rotationDepart);
            goSpawn.AddComponent<NetworkStartPosition>();
            rapport.AppendLine($"• SpawnJoueur créé à l'ancienne position du joueur {positionDepart}");

            List<HUDManager> huds = TousLesComposants<HUDManager>(scene);
            if (huds.Count == 0) avertissements.Add("Aucun HUDManager trouvé dans la scène.");
            if (huds.Count > 1) avertissements.Add($"{huds.Count} HUDManager trouvés : seul le premier est relié.");

            var goLiaison = new GameObject("LiaisonJoueurLocal");
            var liaison = goLiaison.AddComponent<LiaisonJoueurLocal>();
            liaison.Configurer(huds.Count > 0 ? huds[0] : null, canvasMort, boutonsRecommencer);
            EditorUtility.SetDirty(liaison);
            rapport.AppendLine($"• LiaisonJoueurLocal créé (HUD, CanvasMort, {boutonsRecommencer.Count} bouton(s) Recommencer)");

            // ── 5. Le joueur n'est plus dans la scène : le NetworkManager le créera ──
            // Vide d'abord les champs de la scène qui pointaient vers lui (sinon "Missing" dans l'Inspector)
            NettoyerReferencesVersJoueur(scene, joueur, avertissements);
            Object.DestroyImmediate(joueur);
            rapport.AppendLine("• Player retiré de la scène");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return true;
        }

        // ─────────────────────────────────────────────────────────
        //  OUTILS
        // ─────────────────────────────────────────────────────────

        internal static GameObject TrouverInstanceJoueur(Scene scene, GameObject prefabAsset)
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
            foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(go)
                    && PrefabUtility.GetCorrespondingObjectFromSource(go) == prefabAsset)
                    return go;
            }
            return null;
        }

        internal static List<T> TousLesComposants<T>(Scene scene) where T : Component
        {
            var liste = new List<T>();
            foreach (GameObject racine in scene.GetRootGameObjects())
                liste.AddRange(racine.GetComponentsInChildren<T>(true));
            return liste;
        }

        private static bool FaitPartieDuJoueur(Object obj, GameObject joueur)
        {
            if (obj is GameObject go) return go.transform.IsChildOf(joueur.transform);
            if (obj is Component c) return c != null && c.transform.IsChildOf(joueur.transform);
            return false;
        }

        /// <summary>
        /// Retire des boutons de la scène les appels "OnClick" qui visent le joueur.
        /// Ceux qui appelaient PlayerDeath.Recommencer seront rebranchés au lancement par LiaisonJoueurLocal.
        /// </summary>
        private static List<Button> DetacherBoutonsDuJoueur(Scene scene, GameObject joueur, List<string> avertissements)
        {
            var boutons = new List<Button>();

            foreach (Button bouton in TousLesComposants<Button>(scene))
            {
                if (bouton.transform.IsChildOf(joueur.transform)) continue;

                for (int i = bouton.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                {
                    Object cible = bouton.onClick.GetPersistentTarget(i);
                    if (!FaitPartieDuJoueur(cible, joueur)) continue;

                    string methode = bouton.onClick.GetPersistentMethodName(i);
                    if (cible is PlayerDeath && methode == nameof(PlayerDeath.Recommencer))
                    {
                        if (!boutons.Contains(bouton)) boutons.Add(bouton);
                    }
                    else
                    {
                        avertissements.Add($"Bouton '{bouton.name}' appelait {cible.GetType().Name}.{methode} sur le joueur : à rebrancher à la main.");
                    }

                    UnityEventTools.RemovePersistentListener(bouton.onClick, i);
                    EditorUtility.SetDirty(bouton);
                }
            }

            return boutons;
        }

        /// <summary>Remet à vide, sur le joueur de la scène, les champs qui pointent vers d'autres objets de la scène.</summary>
        private static void RetirerReferencesVersLaScene(GameObject joueur, List<string> avertissements)
        {
            foreach (Component comp in joueur.GetComponentsInChildren<Component>(true))
            {
                if (comp == null || comp is Transform) continue; // script manquant / liens de hiérarchie
                var so = new SerializedObject(comp);
                SerializedProperty prop = so.GetIterator();
                bool modifie = false;

                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object valeur = prop.objectReferenceValue;
                    if (!(valeur is GameObject || valeur is Component)) continue; // null ou asset non-objet
                    if (EditorUtility.IsPersistent(valeur) || FaitPartieDuJoueur(valeur, joueur)) continue;

                    // canvasMort est repassé au joueur par LiaisonJoueurLocal : pas besoin de le signaler
                    if (!(comp is PlayerDeath && prop.name == "canvasMort"))
                        avertissements.Add($"{comp.GetType().Name}.{prop.propertyPath} (sur {comp.name}) pointait vers '{valeur.name}' de la scène : référence retirée du joueur.");

                    prop.objectReferenceValue = null;
                    modifie = true;
                }

                if (modifie) so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// Vide les champs des objets de la scène qui pointent vers le joueur, et les signale.
        /// Le HUD est relié au lancement par LiaisonJoueurLocal, et les ennemis retrouvent
        /// le joueur tout seuls : ceux-là ne sont pas signalés.
        /// </summary>
        private static void NettoyerReferencesVersJoueur(Scene scene, GameObject joueur, List<string> avertissements)
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
            foreach (Component comp in racine.GetComponentsInChildren<Component>(true))
            {
                if (comp == null || comp is Transform || comp.transform.IsChildOf(joueur.transform)) continue;

                var so = new SerializedObject(comp);
                SerializedProperty prop = so.GetIterator();
                bool modifie = false;

                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (!FaitPartieDuJoueur(prop.objectReferenceValue, joueur)) continue;

                    bool gereAutomatiquement = comp is HUDManager || comp is EnemyAI || comp is EnemyController;
                    if (!gereAutomatiquement)
                        avertissements.Add($"{comp.GetType().Name}.{prop.propertyPath} sur '{comp.name}' pointait vers le joueur : champ vidé, à rebrancher si besoin.");

                    prop.objectReferenceValue = null;
                    modifie = true;
                }

                if (modifie) so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void Erreur(string message)
        {
            Debug.LogError("[Étape 1.1] " + message);
            EditorUtility.DisplayDialog("Étape 1.1", message, "OK");
        }
    }
}
