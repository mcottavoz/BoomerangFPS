using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using Mirror;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Menu BoomerangFPS → Remettre le personnage en cubes.
    ///
    /// Reprend le personnage en cubes ("Personnage") de l'ancien Player (copie extraite de git :
    /// Assets/Prefabs/_PersonnageCubes_ancien.prefab) et le remet dans Player.prefab à la place
    /// du modèle Axolotl. Rebranche les références (animateur, boomerang en main...).
    ///
    /// Le boomerang en main était une copie du prefab Boomerang, devenu un objet réseau :
    /// on en fait un simple objet visuel (sans NetworkIdentity, sans physique, sans script de vol).
    /// </summary>
    public static class RestaurerPersonnageCubes
    {
        private const string CheminPlayer = "Assets/Prefabs/Player.prefab";
        private const string CheminAncien = "Assets/Prefabs/_PersonnageCubes_ancien.prefab";
        private const string NomPersonnage = "Personnage";

        [MenuItem("BoomerangFPS/Remettre le personnage en cubes", priority = 20)]
        public static void Executer()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Personnage", "Quitte le mode Play d'abord.", "OK");
                return;
            }

            AssetDatabase.ImportAsset(CheminAncien, ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CheminAncien) == null)
            {
                EditorUtility.DisplayDialog("Personnage", $"Copie de l'ancien Player introuvable :\n{CheminAncien}", "OK");
                return;
            }

            var rapport = new StringBuilder();
            var avertissements = new List<string>();

            GameObject ancien = PrefabUtility.LoadPrefabContents(CheminAncien);
            GameObject racine = PrefabUtility.LoadPrefabContents(CheminPlayer);
            try
            {
                Transform ancienPerso = ancien.transform.Find(NomPersonnage);
                if (ancienPerso == null)
                {
                    EditorUtility.DisplayDialog("Personnage", "Pas d'objet 'Personnage' dans l'ancien Player.", "OK");
                    return;
                }

                // 1. Retire le visuel actuel (Axolotl, ou un ancien Personnage si l'outil est relancé)
                foreach (Transform enfant in new List<Transform>(EnfantsDirects(racine.transform)))
                {
                    if (enfant.GetComponentInChildren<Camera>(true) != null) continue; // garde la caméra
                    rapport.AppendLine($"• Retiré : {enfant.name}");
                    Object.DestroyImmediate(enfant.gameObject);
                }

                // 2. Copie le personnage en cubes (une copie n'est plus liée à aucun prefab)
                GameObject copie = Object.Instantiate(ancienPerso.gameObject, racine.transform);
                copie.name = NomPersonnage;
                copie.transform.localPosition = ancienPerso.localPosition;
                copie.transform.localRotation = ancienPerso.localRotation;
                copie.transform.localScale = ancienPerso.localScale;
                rapport.AppendLine("• Personnage en cubes remis");

                // 3. Le visuel ne doit contenir ni objet réseau, ni physique (règle : pas de colliders sur le visuel)
                int retires = NettoyerVisuel(copie);
                rapport.AppendLine($"• {retires} composant(s) réseau/physique retiré(s) du visuel (boomerang en main inclus)");

                // 4. Rebranche les références
                int liens = RebrancherRacineVersCopie(ancien, ancienPerso, racine, copie.transform, avertissements);
                liens += RebrancherCopieVersRacine(ancien, ancienPerso, racine, copie.transform);
                rapport.AppendLine($"• {liens} référence(s) rebranchée(s)");

                PrefabUtility.SaveAsPrefabAsset(racine, CheminPlayer);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(racine);
                PrefabUtility.UnloadPrefabContents(ancien);
            }

            // La copie temporaire ne sert plus (elle reste dans l'historique git)
            AssetDatabase.DeleteAsset(CheminAncien);
            rapport.AppendLine("• Copie temporaire supprimée");

            string texte = "Personnage en cubes restauré.\n\n" + rapport;
            if (avertissements.Count > 0) texte += "\nÀ vérifier :\n• " + string.Join("\n• ", avertissements);
            Debug.Log(texte);
            EditorUtility.DisplayDialog("Personnage", texte, "OK");
        }

        private static IEnumerable<Transform> EnfantsDirects(Transform t)
        {
            foreach (Transform enfant in t) yield return enfant;
        }

        /// <summary>Retire scripts réseau, NetworkIdentity, Rigidbody et colliders (dans cet ordre, à cause des dépendances).</summary>
        private static int NettoyerVisuel(GameObject visuel)
        {
            int n = 0;
            foreach (NetworkBehaviour nb in visuel.GetComponentsInChildren<NetworkBehaviour>(true)) { Object.DestroyImmediate(nb); n++; }
            foreach (NetworkIdentity ni in visuel.GetComponentsInChildren<NetworkIdentity>(true)) { Object.DestroyImmediate(ni); n++; }
            foreach (Rigidbody rb in visuel.GetComponentsInChildren<Rigidbody>(true)) { Object.DestroyImmediate(rb); n++; }
            foreach (Collider c in visuel.GetComponentsInChildren<Collider>(true)) { Object.DestroyImmediate(c); n++; }
            return n;
        }

        /// <summary>
        /// Les scripts de la racine (BoomerangLauncher...) pointaient vers des objets du Personnage :
        /// on retrouve le même objet (même chemin) dans la copie.
        /// </summary>
        private static int RebrancherRacineVersCopie(GameObject ancien, Transform ancienPerso,
                                                     GameObject racine, Transform copie, List<string> avertissements)
        {
            int n = 0;
            foreach (Component ancienComp in ancien.GetComponents<Component>())
            {
                if (ancienComp == null || ancienComp is Transform) continue;
                Component nouveauComp = racine.GetComponent(ancienComp.GetType());
                if (nouveauComp == null) continue;

                var soAncien = new SerializedObject(ancienComp);
                var soNouveau = new SerializedObject(nouveauComp);
                SerializedProperty prop = soAncien.GetIterator();

                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object cible = prop.objectReferenceValue;
                    Transform t = TransformDe(cible);
                    if (t == null || !t.IsChildOf(ancienPerso)) continue;

                    Object correspondant = Correspondant(cible, CheminRelatif(ancienPerso, t), copie);
                    SerializedProperty propNouveau = soNouveau.FindProperty(prop.propertyPath);
                    if (correspondant == null || propNouveau == null)
                    {
                        avertissements.Add($"{ancienComp.GetType().Name}.{prop.propertyPath} : cible introuvable dans la copie.");
                        continue;
                    }
                    propNouveau.objectReferenceValue = correspondant;
                    n++;
                }
                soNouveau.ApplyModifiedPropertiesWithoutUndo();
            }
            return n;
        }

        /// <summary>
        /// Les scripts du Personnage (ex : PersonnageVisuelAnimator.characterController) pointaient vers
        /// la racine de l'ancien Player : on les fait pointer vers la racine du Player actuel.
        /// </summary>
        private static int RebrancherCopieVersRacine(GameObject ancien, Transform ancienPerso, GameObject racine, Transform copie)
        {
            int n = 0;
            foreach (Component comp in copie.GetComponentsInChildren<Component>(true))
            {
                if (comp == null || comp is Transform) continue;
                var so = new SerializedObject(comp);
                SerializedProperty prop = so.GetIterator();
                bool modifie = false;

                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object cible = prop.objectReferenceValue;
                    Transform t = TransformDe(cible);
                    if (t == null || !t.IsChildOf(ancien.transform) || t.IsChildOf(ancienPerso)) continue;

                    prop.objectReferenceValue = Correspondant(cible, CheminRelatif(ancien.transform, t), racine.transform);
                    modifie = true;
                    n++;
                }
                if (modifie) so.ApplyModifiedPropertiesWithoutUndo();
            }
            return n;
        }

        private static Transform TransformDe(Object o)
        {
            if (o is GameObject go) return go.transform;
            if (o is Component c && c != null) return c.transform;
            return null;
        }

        private static string CheminRelatif(Transform depuis, Transform cible)
        {
            var morceaux = new List<string>();
            for (Transform t = cible; t != null && t != depuis; t = t.parent) morceaux.Insert(0, t.name);
            return string.Join("/", morceaux);
        }

        /// <summary>Objet équivalent (même chemin, même type) sous une autre racine.</summary>
        private static Object Correspondant(Object original, string chemin, Transform nouvelleRacine)
        {
            Transform t = string.IsNullOrEmpty(chemin) ? nouvelleRacine : nouvelleRacine.Find(chemin);
            if (t == null) return null;
            if (original is GameObject) return t.gameObject;
            return t.GetComponent(original.GetType());
        }
    }
}
