# BoomerangFPS — Audit et roadmap

Document de référence issu de la session du 2026-11-29.
Unity 6000.4.5f1, Mirror 96.0.1. FizzySteamworks installé (voir `STEAM.md`).

---

## Avancement

| Phase | État |
|---|---|
| 0. Sécurité | Presque fini (reste le rangement des dossiers, fait au fil de la Phase 1) |
| 1. Base unifiée | **Terminée** : solo testé, test à 2 réussi le 2026-11-30 |
| 2. Flux de jeu | Configurée dans Unity (outil passé le 2026-11-30), **parcours complet à tester** |
| 3. HUD complet | Outil passé le 2026-11-30, **à tester en jeu** |
| 4. Arènes | Codée (compile sans erreur), **à générer et tester dans Unity** |
| Steam | Codé (compile hors Unity), **à tester à 2 PC** : `STEAM.md` |
| Programme Windows et Mac en ligne | **En téléchargement**, essayé à deux sous Windows et sous macOS : `EN_LIGNE.md` |
| Combat et performances | Codé (compile hors Unity), **à tester et mesurer dans Unity** |
| Contenu visuel et sonore | Codé (compile hors Unity), **à tester dans Unity** |
| 5 à 7 | À faire |

### Combat et performances (2026-12-24)
Parade, esquive, rattrapage parfait, recul, renvoi de boomerang, bugs de sorts corrigés, et nettoyage des calculs faits à chaque image.
Règles, gains et points à vérifier dans Unity : `COMBAT_ET_PERFORMANCES.md`.

### Contenu visuel et sonore (2026-12-24)
**Écrit sans Unity : le C# compile contre des API simulées, rien n'a encore été lancé dans l'éditeur.**

**À faire dans Unity :**
1. Ouvrir le projet, laisser glTFast s'installer et les .glb s'importer. La Console ne doit pas avoir d'erreur rouge.
2. **BoomerangFPS → Configurer le projet** : crée les scènes Le Jardin, Le Temple gelé et Le Marché (les anciennes sont gardées).
   Puis **BoomerangFPS → Vérifier le projet** : contrôle les modèles, animations, sons, prefabs, calques et scènes sans rien modifier.
   S'il manque quelque chose, la liste est dans la Console et déjà copiée dans le presse-papiers.
3. Menu → Jouer : changer de personnage, couleurs, tenue, boomerang, puis Solo dans Le Jardin.
4. Vérifier : bras à la première personne, livres, icônes du HUD, sons, sens des arènes (décor et murs invisibles alignés).
5. Test à 2 : l'autre joueur voit le bon look, les accessoires des sorts et l'animation étourdi.

**Ce qui a été fait :** 6 personnages (14 animations, 7 expressions, 2 variantes de couleur), 10 tenues, bras FPS, boomerang au choix
et transformé par les sorts, 8 livres et 8 icônes, 43 sons et musiques, 28 nouvelles pièces de décor, 3 arènes décorées.
Détails : `PERSONNAGES.md`, `LIVRES_ET_SONS.md`, `KIT_DECOR.md`.

### Phase 4 : arènes (2026-11-30)
**À faire dans Unity :** Ctrl+R, puis **BoomerangFPS → Configurer le projet (Phases 2-4 : menu, lobby, arènes, HUD)**. Les 3 arènes sont générées si elles n'existent pas encore. **BoomerangFPS → Régénérer toutes les arènes** les refait de zéro, et efface les retouches faites à la main.

**Ce qui a été fait**
- **Pièges synchronisés sans réseau :**
  - Chaque piège calcule sa position à partir de l'horloge commune (`Reseau.Temps` = `NetworkTime.time`, ou le temps du jeu en solo, qui s'arrête à la pause). Aucun NetworkIdentity n'est nécessaire.
  - Les dégâts sont décidés par le serveur : il regarde qui est dans la zone dangereuse (`Physics.OverlapBox`). C'est plus fiable que `OnTriggerEnter` pour les joueurs distants.
- `PiegeBase` est la base commune : nom affiché dans le fil des éliminations (« Pics → Joueur »), décalage dans le cycle et teinte par `MaterialPropertyBlock`.
- Pièges et éléments :
  - **Pics** : le socle clignote en rouge avant la sortie.
  - **Mur écraseur** : il clignote avant de foncer.
  - **Plateforme mobile** : elle transporte le joueur sans `SetParent`. `PlayerMovement` suit le mouvement de ce qu'il a sous les pieds.
  - **Balayeur** : une barre tourne à hauteur des jambes, il faut sauter par-dessus.
  - **Tremplin** : propulsion appliquée par le PC du joueur, avec `PlayerMovement.Propulser`.
  - **Zone mortelle / lave** : réécrite, compatible avec MainScene.
- **Kit** `Assets/Prefabs/Kit` : Kit_Pics, Kit_Ecraseur, Kit_Plateforme, Kit_Balayeur, Kit_Tremplin, Kit_Portail. On peut les glisser dans n'importe quelle scène.
- **3 arènes générées** par `Phase4Arenes` :
  - **La Fosse** (sable) : tour centrale cernée de pics, coins en hauteur, écraseurs sur les flancs.
  - **Le Volcan** : îles au-dessus de la lave, plateformes mobiles, ponts balayés, portails, perchoir atteint par tremplins.
  - **Le Moulin** : octogone, grand balayeur central, estrades atteintes par tremplins, plateformes en hauteur.
  - Chacune a 6 apparitions, des livres, PartieReseau, le menu Échap, des ennemis en solo, un NavMesh cuit (`Assets/Data/NavMesh`), une zone de vide sous la carte, et sa lumière et son ambiance.
- **Fiches d'arènes (MapData) utilisées partout :**
  - toutes les fiches de `Assets/Data/Cartes`, triées par `ordre`, sont prises en compte ;
  - elles servent pour les zones de vote du lobby (rangées de 3), le choix de l'arène en solo (menu) et les scènes du build ;
  - pour ajouter une arène : créer une scène et une fiche, puis relancer l'outil.
- **Mode survie** : en solo dans une arène sans GameManager, les ennemis réapparaissent et les éliminations sont comptées.

### Interface (2026-11-30)
- `ThemeUI` : couleurs et sprites générés par code (coins arrondis, cercle, dégradés, vignette).
- `ConstructeurUI` restylé : survol animé (`EffetBouton`) et apparition en fondu (`ApparitionPanneau`).
- **Menu principal** reconstruit :
  - fond 3D animé (`DecorMenu3D`) ;
  - titre et gros boutons à gauche ;
  - panneau Jouer : profil, solo avec choix de l'arène, multijoueur ;
  - astuces qui défilent.
- `PanneauOptions` partagé : disponible aussi en jeu dans le **menu Échap** (vraie UI). Le FOV s'applique en direct.
- **Lobby** : `HUDLobby` remplace l'OnGUI (liste des joueurs et de leurs votes, IP de l'hôte, compte à rebours).
- HUD aux blocs arrondis avec liseré orange.

### Phase 3 : HUD
**À faire dans Unity :** relancer **BoomerangFPS → Configurer le projet (Phases 2-3 : menu, lobby, arènes, HUD)**. L'outil retire l'ancien HUD des scènes.

**Ce qui a été fait**
- `HUDJeu` : HUD unique construit par code, créé une fois pour tout le jeu, visible dès qu'un joueur local existe. Il contient :
  - pseudo et barre de vie (avec une « barre retard » qui montre les PV qu'on vient de perdre) ;
  - viseur qui s'écarte pendant la charge, jauge de charge, hit-marker (rouge sur une élimination) ;
  - état du boomerang, et un repère autour du viseur qui pointe vers TON boomerang en vol ;
  - 3 cases de spells (couleur du spell, malus assombris) ;
  - indicateurs rouges de la direction des dégâts reçus ;
  - annonces au centre (« Premier à 5 éliminations ! », « Manche 2 », victoire) et infos de partie en haut ;
  - fil des éliminations (haut droite) ;
  - écran de mort (« par X », compte à rebours de réapparition) ;
  - tableau des scores (Tab : élim., morts, ping) et écran de fin avec le MVP.
- `EtiquettesJoueurs` : pseudo et barre de vie au-dessus des autres joueurs.
- `EvenementsJeu` : le gameplay annonce les événements, le HUD écoute. **Aucun script de gameplay ne référence l'UI.**
  - Exception : le `GameManager` solo garde ses écrans de pause et de victoire existants.
- Réseau :
  - `TargetRpc` vers la victime (direction des dégâts) et vers l'attaquant (hit-marker), regroupés pour ne pas envoyer de message à chaque frame de brûlure ;
  - `MessageElimination` diffusé à tous ;
  - ping de chaque joueur envoyé par le serveur ;
  - chaque boomerang sait qui l'a lancé (`netIdLanceur`).
- Supprimés : `HUDManager`, `LiaisonJoueurLocal`, `HUDDebugReseau`, l'OnGUI de `PartieReseau`. `PlayerDeath` n'affiche plus rien lui-même.
- (Remplacés depuis par une vraie UI : la liste du lobby et le menu Échap simple.)

### Phase 2 : flux de jeu
**À faire dans Unity**
1. Menu **BoomerangFPS → Configurer le projet (Phase 2 : menu, lobby, arènes)**. On peut le relancer sans risque.
2. Tester le parcours : MenuPrincipal → Jouer → Solo, puis Héberger, puis un 2e joueur qui rejoint par son adresse IP → lobby → zone d'une arène → arène → 5 éliminations → retour au lobby.

**Ce qui a été fait**
- `NetworkManagerBoomerang` est **persistant** (prefab `Resources/NetworkManagerBoomerang`, posé dans MenuPrincipal). Il propose `LancerSolo` / `Heberger` / `Rejoindre(ip)` / `QuitterPartie` / `RetourLobby`. La scène hors ligne est le menu : en quittant, ou si l'hôte part, on y revient tout seul.
- Filet de sécurité : Play directement dans une arène lance un solo ; Play dans le Lobby lance un host.
- `ChargementScene` : un changement de scène côté serveur emmène tout le monde (`ServerChangeScene`). Le retour au menu se fait en quittant la partie.
- Menu : panneau **Jouer** (pseudo, couleur, Solo / Héberger / Rejoindre) et panneau **Options** (volume, sensibilité, champ de vision, qualité, plein écran). Les deux sont construits par code (`ConstructeurUI`), et les réglages sont sauvegardés dans `ParametresJeu`.
- **Lobby en hub 3D** (scène générée) : on se balade avec son personnage. Se tenir dans la zone d'une arène = prêt + vote. Quand tout le monde est dans une zone, il y a un compte à rebours, puis l'arène la plus votée est chargée.
- `MapData` : fiche d'arène, avec 2 fiches pour l'instant (Arène principale, Terrain d'essai).
- `JoueurReseau` : pseudo et couleur (le corps est teint), éliminations et morts. Le profil est renvoyé à chaque apparition.
- `PartieReseau` (multi uniquement) : le premier à 5 éliminations gagne, puis retour au lobby. Le crédit du kill passe par `Health.DernierAttaquant`.
- `GameManager` : les manches contre l'IA ne s'appliquent qu'en solo, et la pause ne fige plus le temps en multi.
- `SpawnerEnnemis` : des ennemis apparaissent en solo dans MainScene (il n'y en avait aucun).
- `MenuEchapSimple` : menu Échap du lobby et des arènes sans menu pause.
- Affichages provisoires en OnGUI (liste du lobby, scores, victoire) : ils seront remplacés par le vrai HUD en Phase 3.
- Les outils d'éditeur de la Phase 1 sont fusionnés dans `OutilsReseauEditeur`. Les anciens menus sont retirés.

### Phase 1 (terminée)
- Supprimer l'ancien prototype (`Scripts/Multi/`, `PlayerMulti`, `BoomerangMulti`) : fait (commit 7d41861).
- Personnage en cubes restauré (commit 6eb7b06).

### Phase 1, détail
**1.1 Solo = host local**
- `NetworkManagerBoomerang` démarre un host tout seul, sans ouvrir de port en solo (`NetworkServer.listen = false`). Il démarre avant les autres scripts (`DefaultExecutionOrder(-1000)`) et s'arrête quand la scène se décharge.
- Le Player n'est plus dans la scène : le NetworkManager le crée sur `SpawnJoueur`.
- `JoueurReseau` (sur le Player) : `JoueurReseau.Local`, la liste `Tous`, l'événement `SurJoueurLocalPret`, et `PlusProche()`.
- `LiaisonJoueurLocal` relie le HUD, l'écran de mort et le bouton Recommencer au joueur dès qu'il apparaît.
- `ChargementScene` arrête le host avant chaque changement de scène.

**1.2 Vie en réseau**
- `Health` est un `NetworkBehaviour` : les PV sont une `[SyncVar]`, et seul le serveur les modifie. Les événements (`surDegats`, `surMort`, et le nouveau `surPvModifie`) se déclenchent sur tous les PC.
- `PlayerDeath` : s'il y a un `GameManager` (solo), la manche est perdue comme avant. Sinon (multi), le joueur réapparaît après 3 s sur un point d'apparition.
- Le `GameManager` ne décide des manches que sur le serveur.

**1.3 Mouvement et caméra**
- Le Player reçoit un `NetworkTransform` réglé **client → serveur** : le PC du joueur envoie sa position.
- Sur les joueurs distants, `JoueurReseau` coupe le mouvement, la visée, la caméra et l'AudioListener.
- `InputManager` se crée tout seul et ne vit plus sur le Player : sur le Player, son doublon détruisait le 2e joueur.
- `PlayerMovement.Ralentir()` gère la lenteur et le gel. Le serveur décide, puis le propriétaire l'applique (`TargetRpc`).
- L'animation de course calcule la vitesse à partir du déplacement réel, pour qu'elle marche aussi sur les joueurs distants.
- Les portails ne téléportent un joueur que sur le PC qui le contrôle.

**1.4 Boomerang**
- `BoomerangLauncher` fonctionne en trois couches : l'input chez le joueur, une `[Command]` vers le serveur, puis la logique sur le serveur. Le serveur vérifie le point de lancer.
- `BoomerangProjectile` ne tourne que sur le serveur. Chez les clients, c'est une simple image : pas de physique, pas de collider. Une SyncVar donne la couleur de la traînée.
- Le boomerang en main est synchronisé (SyncVar `boomerangsEnVol`), et les animations des autres joueurs passent par des `ClientRpc`.
- `EffetsReseau` : le serveur envoie « joue l'effet n°X », et chaque PC le crée (explosion, rebond, ramassage, flammes).
- Bug corrigé : après une pause, le clic ne lançait plus le boomerang (l'input n'était jamais réabonné).

**1.5 Spells, livres, patches au sol**
- `BookSpawner` ne tourne que sur le serveur. Les livres sont des objets réseau, cachés par SyncVar au lieu d'être désactivés.
- `SpellManager` : la liste des spells est recopiée chez les clients sous forme de numéros (`SyncList`, avec `SpellDatabase.IndexDe` et `ParIndex`).
- Les patches au sol sont des objets réseau, et leurs effets ne sont calculés que par le serveur.
- Les 5 bugs sont corrigés :
  1. Multi utilise l'angle du spell au lieu de 45° en dur.
  2. Feu + Glace laisse maintenant les deux patches.
  3. La glace gèle aussi les joueurs.
  4. Les flammes s'affichent sur le boomerang Feu.
  5. L'explosion ne touche qu'une fois chaque cible.
- Le gel d'un ennemi ne reste plus bloqué si le boomerang disparaît avant la fin.

**1.6 IA**
- `EnemyAI` et `EnemyController` ne tournent que sur le serveur. Ils visent le joueur vivant le plus proche, réévalué toutes les 0,5 s. Chez les clients, l'ennemi est déplacé par son `NetworkTransform`.
- `MultiScene` est convertie : nouveau Player, boutons Host/Client, 6 points d'apparition, et un mini-HUD de test (`HUDDebugReseau`).

**Points à surveiller pendant les tests**
- `MainScene` ne contient actuellement **aucun ennemi** : `Ennemi.prefab` n'y est pas posé. Pour tester l'IA, glisser des `Ennemi` dans la scène.
- **En multi** : vérifier que le serveur détecte bien un joueur distant qui entre dans un trigger (livre, zone mortelle, patch). Sinon, ajouter un Rigidbody kinématique au Player.
- **Le bouclier** (`BouclierActif`) n'a de visuel que sur le serveur.
- **La pause** met `Time.timeScale` à 0, ce qui n'est pas adapté au multi (Phase 2).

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
