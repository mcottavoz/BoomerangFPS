using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mirror;
using UnityEditor;
using UnityEngine;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.Player;
using BoomerangFPS.Spells;

namespace BoomerangFPS.EditorTools
{
    /// <summary>
    /// Menu BoomerangFPS → Vérifier le projet : contrôle en quelques secondes que tout est bien importé et branché
    /// (modèles, animations, sons, prefabs, calques, arènes). Ne modifie rien.
    /// Le résultat est dans la Console, et copié dans le presse-papiers pour pouvoir le coller à quelqu'un.
    /// </summary>
    public static class VerifierProjet
    {
        private static readonly string[] ClipsPersonnage = { "Idle", "Course", "Saut", "Chute", "Lancer", "Rattrape", "Melee", "Parade", "Esquive", "Touche", "Etourdi", "Mort", "Victoire", "Danse" };
        private static readonly string[] ClipsBras = { "Idle", "Course", "Charge", "Lancer", "Vide", "Rattrape", "Melee", "Parade" };
        private static readonly string[] Sons = { "Lancer", "Vol", "Rattraper", "Impact", "Explosion", "Parade", "Esquive", "MusiqueMenu", "MusiqueCombat", "MusiqueTension" };

        private static StringBuilder rapport;
        private static int erreurs, controles;

        [MenuItem("BoomerangFPS/Vérifier le projet", priority = 1)]
        public static void Executer()
        {
            rapport = new StringBuilder();
            erreurs = controles = 0;

            Personnages();
            Livres();
            foreach (string s in Sons) Verifier(Resources.Load<AudioClip>("Sons/" + s) != null, $"Son Resources/Sons/{s}");
            Prefabs();
            Projet();
            Arenes();

            string titre = $"Vérification BoomerangFPS (Unity {Application.unityVersion}) : {controles} contrôles, {erreurs} problème(s)\n";
            string texte = titre + (erreurs == 0 ? "Tout est en place." : rapport.ToString());
            EditorGUIUtility.systemCopyBuffer = texte;
            if (erreurs == 0) Debug.Log("✅ " + texte); else Debug.LogError("❌ " + texte);
            EditorUtility.DisplayDialog("Vérifier le projet", erreurs == 0
                ? $"{controles} contrôles : tout est en place."
                : $"{erreurs} problème(s) trouvé(s).\nLe détail est dans la Console et déjà copié : tu peux le coller où tu veux.", "OK");
        }

        private static bool Verifier(bool ok, string quoi, string solution = null)
        {
            controles++;
            if (ok) return true;
            erreurs++;
            rapport.AppendLine($"- {quoi}" + (solution != null ? $"\n    → {solution}" : ""));
            return false;
        }

        // ─── Modèles ───

        private static void Personnages()
        {
            if (!Verifier(CataloguePersonnages.ChargerModele(0) != null, "Aucun modèle .glb n'est importé",
                          "Le package glTFast manque ou a une erreur : Window > Package Manager, puis clic droit sur Assets/Resources > Reimport")) return;

            for (int i = 0; i < CataloguePersonnages.Tous.Length; i++)
            {
                CataloguePersonnages.Fiche f = CataloguePersonnages.Get(i);
                Modele(CataloguePersonnages.ChargerModele(i), "Personnages/" + f.Fichier, ClipsPersonnage, "Head", "Chest", "BoomerangEnMain");
                Modele(CataloguePersonnages.ChargerBras(i), "BrasFPS/" + f.Fichier, ClipsBras, "BoomerangEnMain");
                Modele(CataloguePersonnages.ChargerBoomerang(i), "Boomerangs/" + f.FichierBoomerang, null, "Prise");
                Modele(CataloguePersonnages.ChargerSorts(i), $"Boomerangs/{f.FichierBoomerang}_Sorts", null, "Feu", "Glace", "Explosif", "Multi", "Chaos");
                for (int v = 1; v < CataloguePersonnages.NombreVariantes; v++)
                    Verifier(CataloguePersonnages.ChargerPalette(i, v) != null, $"Palette {f.Fichier}_{v}");
            }
            for (int t = 1; t < CataloguePersonnages.Tenues.Length; t++)
                Modele(CataloguePersonnages.ChargerTenue(t), "Tenues/" + CataloguePersonnages.Tenues[t].Fichier, null);
            Modele(Resources.Load<GameObject>("Effets/Bouclier"), "Effets/Bouclier", null);
        }

        private static void Modele(GameObject go, string nom, string[] clips, params string[] noeuds)
        {
            if (!Verifier(go != null, $"Modèle Resources/{nom}.glb")) return;

            foreach (string n in noeuds)
                Verifier(AssembleurPersonnage.Chercher(go.transform, n) != null, $"{nom} : repère « {n} » absent");

            // Les couleurs passent par ces propriétés : si glTFast change leur nom, variantes et éclairs ne marcheraient plus
            Renderer r = go.GetComponentInChildren<Renderer>(true);
            Material m = r != null ? r.sharedMaterial : null;
            if (Verifier(m != null, $"{nom} : pas de matériau"))
                Verifier(m.HasProperty("baseColorTexture") && m.HasProperty("baseColorFactor"), $"{nom} : shader « {m.shader.name} » sans baseColorTexture / baseColorFactor");

            if (clips == null) return;
            Animation anim = go.GetComponentInChildren<Animation>(true);
            if (!Verifier(anim != null, $"{nom} : pas de composant Animation", "Inspector du .glb : Animation Method = Legacy, puis Apply")) return;
            var presents = new HashSet<string>();
            foreach (AnimationState etat in anim) presents.Add(etat.name);
            string absents = string.Join(", ", clips.Where(c => !presents.Contains(c)));
            Verifier(absents == "", $"{nom} : animations absentes : {absents}");
        }

        private static void Livres()
        {
            string[] spells = AssetDatabase.FindAssets("t:SpellBase", new[] { "Assets/Scripts/Spells" });
            Verifier(spells.Length > 0, "Aucun spell trouvé dans Assets/Scripts/Spells");
            foreach (string guid in spells)
            {
                var spell = AssetDatabase.LoadAssetAtPath<SpellBase>(AssetDatabase.GUIDToAssetPath(guid));
                if (spell == null) continue;
                GameObject livre = VisuelsSpells.ChargerLivre(spell);
                Verifier(spell.icone != null, $"{spell.name} : pas d'icône");
                if (Verifier(livre != null, $"{spell.name} : pas de livre 3D (voir VisuelsSpells)"))
                    Modele(livre, "Livre de " + spell.name, new[] { "Flotte", "Ouvre" });
            }
        }

        // ─── Prefabs et projet ───

        private static void Prefabs()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(OutilsReseauEditeur.CheminPlayer);
            if (Verifier(player != null, "Player.prefab introuvable"))
            {
                Verifier(player.GetComponent<JoueurReseau>() != null, "Player.prefab : JoueurReseau absent", "BoomerangFPS > Configurer le projet");
                Verifier(player.GetComponent<BoomerangLauncher>() != null, "Player.prefab : BoomerangLauncher absent");
                Verifier(player.GetComponent<PlayerMovement>() != null, "Player.prefab : PlayerMovement absent");
                Verifier(player.GetComponent<SpellManager>() != null, "Player.prefab : SpellManager absent");
                Verifier(player.GetComponentInChildren<Camera>(true) != null, "Player.prefab : pas de caméra");
                int manquants = player.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
                Verifier(manquants == 0, $"Player.prefab : {manquants} script(s) manquant(s)");
            }

            var nm = Resources.Load<GameObject>("NetworkManagerBoomerang");
            if (!Verifier(nm != null, "Resources/NetworkManagerBoomerang introuvable", "BoomerangFPS > Configurer le projet")) return;
            var manager = nm.GetComponent<NetworkManager>();
            if (!Verifier(manager != null, "NetworkManagerBoomerang : NetworkManager absent")) return;
            Verifier(manager.transport != null, "NetworkManagerBoomerang : aucun transport");
            Verifier(manager.spawnPrefabs.All(p => p != null), "NetworkManagerBoomerang : une case vide dans Spawn Prefabs", "BoomerangFPS > Configurer le projet");
            Verifier(manager.spawnPrefabs.Any(p => p != null && p.GetComponent<BoomerangProjectile>() != null), "Spawn Prefabs : le boomerang n'y est pas", "BoomerangFPS > Configurer le projet");
            foreach (PatchSol.TypePatch type in new[] { PatchSol.TypePatch.Feu, PatchSol.TypePatch.Glace })
                Verifier(manager.spawnPrefabs.Any(p => p != null && p.TryGetComponent(out PatchSol s) && s.Type == type),
                         $"Spawn Prefabs : flaque de {type} absente, elle serait invisible", "BoomerangFPS > Configurer le projet");
        }

        private static void Projet()
        {
            Verifier(LayerMask.NameToLayer("Ground") == 6, "Le calque 6 doit s'appeler Ground (sauts et flaques en dépendent)");
            Verifier(LayerMask.NameToLayer("InvisibleAuJoueur") >= 0, "Calque InvisibleAuJoueur absent (tu verrais l'intérieur de ta tête)");
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                Verifier(AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) != null, $"Scène du build introuvable : {s.path}");
        }

        private static void Arenes()
        {
            List<PlansDecor.Plan> plans = PlansDecor.Charger();
            Verifier(plans.Count == 3, $"{plans.Count} plan(s) d'arène lu(s) dans Assets/Data/Plans, 3 attendus");
            foreach (PlansDecor.Plan p in plans)
            {
                string absentes = string.Join(", ", p.pieces.Select(x => x.n).Distinct().Where(n => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/KitDecor/{n}.glb") == null));
                Verifier(absentes == "", $"{p.nom} : pièces de décor absentes : {absentes}");
                Verifier(p.apparitions.Length >= 6 && p.livres.Length > 0 && p.collisions.Length > 0, $"{p.nom} : plan incomplet");
                string scene = $"Assets/Scenes/Arene_{p.cle}.unity";
                if (Verifier(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) != null, $"{p.nom} : scène pas encore créée", "BoomerangFPS > Configurer le projet"))
                    Verifier(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == scene), $"{p.nom} : scène absente du build", "BoomerangFPS > Configurer le projet");
            }
        }
    }
}
