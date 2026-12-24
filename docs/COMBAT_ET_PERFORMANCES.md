# Combat et performances

Écrit sans Unity le 2026-12-24 : le code compile contre des API simulées. Les règles de combat ont aussi été essayées dans
la version navigateur, qui est un code séparé. **Rien n'a été mesuré dans le Profiler** : les gains ci-dessous viennent de la lecture du code.

Tous les réglages du combat sont dans `Assets/Scripts/Combat/ReglesCombat.cs`.

## Commandes
| Touche | Action |
|---|---|
| Clic gauche maintenu | charger et lancer |
| Clic gauche court | coup au corps à corps |
| **Clic droit** | parade |
| **Maj gauche** | esquive |
| **E** | rappeler le boomerang (avec la Télékinésie) |

## Ce qui a changé dans les combats
| Nouveauté | Règle |
|---|---|
| Parade | 0,35 s, en regardant le coup. Renvoie le boomerang 25 % plus vite vers son lanceur, qu'il peut blesser. Recharge 1,2 s, nulle si elle réussit. Au corps à corps, l'attaquant est ralenti. |
| Esquive | élan d'environ 4 m, 0,3 s d'invincibilité, recharge 1,5 s |
| Rattrapage parfait | clic moins de 0,22 s avant le retour : le prochain lancer est à pleine charge pendant 2,5 s |
| Dégâts selon la charge | 40 sans charge, 60 à pleine charge (avant : toujours 50) |
| Visée | le boomerang part vers le point visé par le viseur (avant : décalé sur la droite) |
| Lancer mémorisé | relâcher jusqu'à 0,3 s avant le retour lance dès que le boomerang est en main |
| Recul | boomerang, corps à corps et explosions repoussent. L'explosion pousse aussi son auteur : on peut s'en servir pour sauter. |
| Corps à corps | coup plus large, portée qui compense la latence |
| Élimination | rend 25 PV ; annonces Doublé, Triplé |
| Réapparition | 1,5 s de protection, perdue en attaquant |
| Télékinésie | rappel avec E tant qu'on a le sort |

**Réseau :** le serveur décide de tout. Un coup reçu par un joueur distant attend la moitié de son ping (0,2 s maximum) avant de
s'appliquer, pour qu'une parade faite à temps sur son écran compte. Le serveur limite aussi la cadence des coups et des lancers.

**Lancer sans retard :** chez un client, une image du boomerang part tout de suite de la main (`BoomerangPredit`). Quand le vrai arrive
du serveur, il reste caché et l'image le rejoint en douceur. L'image ne fait aucun dégât : seul le vrai compte.

## Bugs corrigés
- Le bouclier rendait les PV après coup : il ne protégeait pas d'un coup mortel, et restait affiché après s'être cassé.
- Les sorts Explosif et Multi restaient actifs pour toujours, même remplacés.
- Avec deux exemplaires d'un sort, perdre le plus ancien coupait aussi l'autre.
- La case du sort Inversion restait occupée après usage.
- Un ennemi gelé pouvait continuer d'attaquer.
- Plusieurs brûlures s'additionnaient sans limite.

**Relecture du 2026-12-24** (bugs trouvés en relisant le code, corrigés, pas encore essayés dans Unity) :
- Un boomerang bloqué derrière un mur au retour restait coincé, et son joueur n'avait plus d'arme : il traverse maintenant le décor après 0,35 s sans se rapprocher.
- Un boomerang rapide pouvait sauter un mur fin, et gardait la vitesse de ses chocs jusqu'à la fin du vol.
- En ligne, une parade faite à temps pouvait être refusée : le côté du coup était mesuré après le rebond.
- Multi se divisait au profit du lanceur même après avoir été paré.
- À la réapparition, on gardait la chute, l'élan et le gel de la vie d'avant.
- Un lancer envoyé juste avant de mourir partait quand même.
- Chez les clients, les livres flottaient trop haut.
- Deux joueurs du même nom étaient confondus (victoire, éliminations) : le second devient « Joueur 2 ».

## Performances
| Avant | Maintenant |
|---|---|
| Feu et glace : un objet réseau créé puis détruit toutes les 0,15 s par boomerang | une liste côté serveur, un petit message, des particules réutilisées (`ZonesAuSol`) |
| Brûlure et feu au sol : dégâts, message réseau et log **à chaque image** | 4 fois par seconde |
| `Debug.Log` dans le jeu final | `Journal.Log`, supprimé à la compilation du jeu final |
| HUD : textes et tris refaits à chaque image | refaits quand la valeur change ; viseur et jauges ont leur propre Canvas |
| Explosions, rebonds : objets créés et détruits | réserve d'effets (`EffetsReseau`) |
| Tous les personnages animés, même hors écran (et mon propre corps) | animés seulement s'ils sont visibles |
| Joueur : deux déplacements de capsule par image | un seul |
| Sons et boomerangs chargés à la première utilisation | chargés à l'avance |
| `r.material` à chaque dégât (copie du matériau) | `MaterialPropertyBlock` |
| Décor toujours en détail complet | 49 pièces ont une version allégée au-delà de 15 m (`lod.py`). Mesuré dans la version navigateur : 36 % de triangles en moins depuis un point d'apparition. |
| Modèle du boomerang créé et détruit à chaque lancer | réserve de modèles (`ApparenceBoomerang`) ; l'objet réseau, léger, reste géré par Mirror |
| Décor en Static Batching | laissé au GPU Resident Drawer (déjà activé) ; petits objets sans ombre |

**Réglages du projet :** `lodBias` à 1 en qualité PC (avant 2), 2 cascades d'ombres au lieu de 4, ombres douces en qualité moyenne, SSAO en demi-résolution, copie de
l'image désactivée (aucun shader du projet ne la lit ; celle de profondeur reste, l'eau de Medieval Cute Series s'en sert), 5 pas de physique au maximum par image.
**Options du joueur :** images par seconde (144 par défaut), secousses de la caméra. Sur un petit PC, choisir la qualité « Mobile ».

## À vérifier dans Unity
1. Parade, esquive, rattrapage parfait en solo, puis à 2 avec du ping (composant Latency Simulation de Mirror).
2. À 2 avec du ping, chez le client : le boomerang part au clic, sans saut ni double image, et revient bien en main.
3. Feu et glace : les flaques s'affichent chez les deux joueurs et blessent bien.
4. Les personnages ne disparaissent pas au bord de l'écran (sinon augmenter la marge `b.Expand` dans `ApparencePersonnage`).
5. Profiler : `Le Jardin`, 6 joueurs, colonne GC Alloc et temps par image, avec un Development Build.
6. Les arènes décorées déjà générées doivent l'être de nouveau pour profiter des réglages du décor.

## Pas encore fait
- Modèles allégés pour les personnages : 6 × 3 300 triangles, le gain serait minuscule.
- Prédiction des boomerangs secondaires (Multi) : ils apparaissent en bout de course, le retard ne se remarque pas.
