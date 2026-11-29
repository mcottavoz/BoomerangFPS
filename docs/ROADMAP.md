# BoomerangFPS — Audit et roadmap

Document de référence issu de la session du 2026-11-29.
Unity 6000.4.5f1, Mirror 96.0.1. FizzySteamworks n'est pas encore installé.

---

## Avancement

| Phase | État |
|---|---|
| 0. Sécurité | Presque fini (reste le rangement des dossiers, fait au fil de la Phase 1) |
| 1. Base unifiée | En cours : 1.1 codée, à appliquer et tester dans Unity |
| 2 à 7 | À faire |

### Étape 1.1, détail
Code écrit (compile sans erreur) :
- `Network/NetworkManagerBoomerang.cs` : lance un host tout seul au démarrage, sans ouvrir de port en solo (`NetworkServer.listen = false`), et l'arrête quand la scène se décharge.
- `Network/JoueurReseau.cs` : sur le prefab Player, prévient le jeu quand le joueur local apparaît (`JoueurReseau.Local`, `SurJoueurLocalPret`).
- `Network/LiaisonJoueurLocal.cs` : relie le HUD, l'écran de mort et le bouton Recommencer au joueur quand il apparaît.
- `Network/ChargementScene.cs` : arrête le host avant chaque changement de scène (utilisé par `GameManager` et `PlayerDeath`).
- `HUDManager.LierJoueur()`, `PlayerDeath.DefinirCanvasMort()` ; `EnemyAI`, `EnemyController` et `HealthBar` retrouvent le joueur ou la caméra s'ils apparaissent après eux.
- `Editor/Etape11ConfigurerHote.cs` : menu **BoomerangFPS → Étape 1.1** qui modifie `MainScene` et `Player.prefab`.

Reste : lancer le menu dans Unity, puis tester (critère : le solo se joue exactement comme avant).

### Phase 0, détail
- [x] `git init`, `.gitignore` et `.gitattributes` Unity, premier commit `9899749`
- [x] Projet copié de `OneDrive\Bureau\BoomerangFPS` vers `C:\Dev\BoomerangFPS`. L'ancien dossier existe encore : le supprimer après une session de travail sans problème.
- [x] Push sur GitHub : `origin` = https://github.com/mcottavoz/BoomerangFPS.git (privé)
- [ ] Ranger `Assets/Scripts/` en `Core/ Player/ Boomerang/ Spells/ UI/ Arena/ Network/ Game/`. **À faire dans Unity**, pour que les `.meta` suivent et que les prefabs gardent leurs références.

---

## 1. Audit

### Risques pour le projet
- **Pas de git** : corrigé.
- **Projet dans OneDrive** : corrigé. OneDrive synchronisait `Library/` en permanence, ce qui ralentissait l'éditeur et pouvait corrompre des fichiers.

### Dette technique

| Problème | Où | Impact |
|---|---|---|
| Deux versions de tout : mouvement, caméra, boomerang et vie existent en solo et en multi | `PlayerMovement`, `PlayerLook`, `Health`, `BoomerangLauncher` contre `PlayerMultiController`, `BoomerangMultiProjectile` | Le multi n'a ni spells, ni lancer chargé, ni mêlée. Chaque correction est à faire deux fois. |
| `PlayerMultiController` fait 550 lignes et mélange input, logique, vie et HUD | `Multi/PlayerMultiController.cs` | Contraire à la règle de séparation. À démonter en Phase 1. |
| Deux systèmes d'input | Le multi lit `Keyboard.current` avec ZQSD en dur, le solo passe par `InputManager` | Le remapping des touches ne marchera pas en multi. |
| `GameObject.FindWithTag("Player")` | `EnemiAI.cs:72`, `EnemyController.cs:37`, `GameManager.cs:205` | Avec 6 joueurs, renvoie toujours le même joueur : l'IA n'en poursuit qu'un seul. |
| La mort du joueur recharge la scène | `PlayerDeath.Recommencer()` → `SceneManager.LoadScene` | Impossible en réseau : il faut un respawn. |
| `Health` décide de son comportement avec `CompareTag("Player")` | `Health.Mourir()` | Fragile. Il faut plutôt deux composants qui écoutent l'événement `surMort`. |
| Valeurs en dur | 25 de dégâts de mêlée (`BoomerangLauncher`), 50 de dégâts de base, `intervalPatch` 0.15, `intervalChaos` 0.5, portée 0.8 des secondaires (`BoomerangProjectile`) | Impossible d'équilibrer le jeu sans toucher au code. |

### Bugs trouvés en lisant le code (à corriger à l'étape 1.5)
1. **Le spell Multi ignore son angle** : `SpellMultiBoomerang` envoie `angleSeparation`, mais `SeDiviser()` utilise toujours `45f`.
2. **Feu + Glace : seul le feu laisse des zones** : `SpawnerPatch()` utilise un `else if`.
3. **La glace ne gèle que les `NavMeshAgent`** : aucun effet sur un joueur, ce qui posera problème en PvP.
4. **Pas de flammes sur le boomerang Feu** : `prefabFlammes` n'est jamais utilisé et le bloc prévu dans `ActiverModeFeu` est vide.
5. **L'explosion peut toucher plusieurs fois la même cible** : `OverlapSphere` renvoie un collider par partie du corps, et chacun applique les dégâts.

---

## 2. Roadmap

Durées estimées pour environ 10 h de travail par semaine. Total : environ 6 à 8 mois.

| Phase | Objectif | Livrables | C'est fini quand… | Durée |
|---|---|---|---|---|
| **0. Sécurité** | Git, projet hors OneDrive, dossiers rangés | `.gitignore` Unity, dépôt GitHub, nouvelle arborescence | On peut annuler n'importe quelle modification avec git | 1 soirée |
| **1. Base unifiée** | Solo = host Mirror local, une seule base de code | `NetworkHealth`, `PlayerMovement`/`PlayerLook`/`BoomerangLauncher`/`BoomerangProjectile` en réseau, IA côté serveur, un seul prefab `Player` | Le solo se joue comme aujourd'hui (spells compris), **et** 2 joueurs en LAN ont exactement le même gameplay. Les scripts `Multi/` sont supprimés. | 4–6 sem. |
| **2. Flux de jeu** | Écrans du lancement jusqu'à la partie | Scènes Bootstrap / MainMenu / Lobby / Arène, `NetworkManager` persistant, options sauvegardées | Lancer l'exe → menu → héberger → un 2e joueur rejoint → lobby → Prêt → arène → fin → retour au lobby, sans erreur | 3–4 sem. |
| **3. HUD complet** | HUD découplé par événements C# | Barre de PV, état du boomerang, icônes des spells, kill feed, scoreboard avec ping, écran de fin | Chaque client voit son propre HUD, et aucun script de gameplay ne référence l'UI | 2–3 sem. |
| **4. Arènes** | Kit modulaire et pièges en réseau | `MapData` (ScriptableObject), spawn points, 3 arènes | 3 arènes jouables à 6, pièges synchronisés | 4–6 sem. |
| **5. Multi complet** | Game manager réseau, cas limites | Manches et victoire côté serveur, déconnexions, joueurs qui rejoignent en cours de partie | Partie à 6 (ParrelSync ou plusieurs builds) sans désynchronisation, et le départ d'un client ne casse rien | 3–4 sem. |
| **6. Steam et polish** | FizzySteamworks, sons, game feel, modes | Lobby Steam, invitations, pseudos ; screen shake, knockback, sons, musique | Partie en ligne entre deux PC via une invitation Steam | 4–6 sem. |
| **7. Release** | Optimisation et page Steam | Pooling, profiler, build propre, page Steam, trailer | Le build tient 60 FPS à 6 joueurs, la page Steam est soumise | 3–4 sem. |

**Lobby** : le hub 3D est recommandé. Il réutilise le perso, la physique et les portails (`Portail.cs` existe déjà), et il colle à l'esprit du jeu. Décision à prendre en Phase 2.

**Décision d'architecture réseau** : le **mouvement reste en autorité client** (NetworkTransform ClientToServer, comme aujourd'hui), alors que **le boomerang, les dégâts et les spells sont en autorité serveur**. C'est le bon compromis pour un jeu entre amis : le déplacement reste fluide même avec du ping, et la triche sur les dégâts est impossible. La limite : un client modifié peut tricher sur sa position. Pour l'empêcher, il faudrait de la prédiction côté client, beaucoup plus complexe, à ne pas faire avant la sortie.

---

## 3. Phase 1, étape par étape

Chaque étape se teste avant de passer à la suivante, et le solo marche toujours à la fin de chacune. Commiter avant chaque étape.

1. **1.1 : le solo devient un host.** Ajouter un `NetworkManager` dans `MainScene` qui lance `StartHost()` tout seul ; le Player devient le prefab joueur réseau. Aucun script de gameplay modifié. *Test : le solo se joue comme avant.*
2. **1.2 : `NetworkHealth`.** La vie passe en `[SyncVar]`, les dégâts ne s'appliquent que sur le serveur, `IDamageable` est conservé, pour les joueurs comme pour les ennemis. `PlayerDeath` fait un respawn au lieu de recharger la scène.
3. **1.3 : mouvement et caméra.** `PlayerMovement` et `PlayerLook` deviennent des `NetworkBehaviour` qui ne lisent l'input que si `isLocalPlayer`. Ce morceau de `PlayerMultiController` est supprimé.
4. **1.4 : le boomerang.** L'input reste chez le client, qui envoie une `[Command]` au serveur. Les flags des spells sont stockés sur le serveur, `BoomerangProjectile` devient un `NetworkBehaviour` exécuté côté serveur. `BoomerangMulti` est supprimé.
5. **1.5 : spells, livres et PatchSol côté serveur**, avec la correction des bugs 1 à 5.
6. **1.6 : l'IA côté serveur** cible le joueur vivant le plus proche, via un registre de joueurs au lieu de `FindWithTag`.

---

## Questions encore ouvertes
- Le solo marche-t-il entièrement en ce moment ? Il sert de référence pour vérifier que la migration ne casse rien.
- Temps disponible par semaine, pour ajuster les estimations (10 h supposées).
- Les ajouts multi (PV, dégâts, respawn, HUD) compilent. Reste à vérifier qu'ils marchent à deux : `MultiScene`, Host dans l'éditeur + Client dans un build, 3 touches de boomerang tuent.
