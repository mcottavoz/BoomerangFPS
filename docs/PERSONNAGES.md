# Personnages et boomerangs

Six duos jouables, tous sur le **même gabarit cubique** : même tronc, même tête, mêmes bras et jambes,
même squelette, mêmes animations. La hitbox est donc identique pour tous (le CharacterController du
prefab Player ne change pas). Seuls les oreilles, queues, museaux, accessoires et couleurs varient.

| # | Personnage | Boomerang |
|---|---|---|
| 0 | Mochi (lapin) | Classico |
| 1 | Capitaine Moustache (chat) | Croissant Lunaire |
| 2 | Pixel (renard) | Éclair |
| 3 | Nougat (panda roux) | Nuage |
| 4 | Biscotte (hamster) | Spirale |
| 5 | **Nova (axolotl), par défaut** | Étoile |

## Où sont les fichiers
- `Assets/Resources/Personnages/*.glb` : modèles rigués (25 os, noms Humanoid + queue, oreilles, `BoomerangSocket`).
- `Assets/Resources/Boomerangs/*.glb` : boomerangs seuls, centrés, à plat dans le plan XZ.
- `Outils/GenerateurPersonnages/` : scripts Python qui régénèrent tous les .glb (`python3 build2.py`, numpy + scipy).

## Comment c'est branché
- `CataloguePersonnages` : la liste ci-dessus. L'index circule sur le réseau.
- `ParametresJeu.Personnage` : choix sauvegardé (PlayerPrefs), Nova par défaut.
- Menu → Jouer → **Ton personnage** : 6 boutons + aperçu 3D animé à droite de l'écran (`ApercuPersonnageMenu`).
- `JoueurReseau` : SyncVar `personnageIndex`, envoyée avec le pseudo et la couleur (`CmdDefinirProfil`).
- `ApparencePersonnage` (ajouté automatiquement au Player) : instancie le modèle à la taille de la capsule,
  masque les cubes, joue les animations Idle / Course / Saut / Lancer / Touche / Mort / Victoire.
  - Joueur local : modèle sur le calque `InvisibleAuJoueur`, on garde le bras droit en cubes (teinté) et le boomerang en main.
  - Joueurs distants : on voit le modèle animé, avec son boomerang en main qui disparaît quand il est lancé.
- `ApparenceBoomerang` : remplace le visuel du projectile (et du boomerang en main) par celui du lanceur,
  à la même taille. Physique, colliders et traînée inchangés.

## Prérequis Unity
1. Le package **glTFast** (`com.unity.cloud.gltfast`, ajouté au manifest) importe les .glb.
2. Sur chaque .glb de `Resources/Personnages` : Inspector → **Animation Method = Legacy** → Apply
   (si ce n'est pas déjà le réglage par défaut). Sans ça, un avertissement s'affiche et le perso reste figé.

## Ajouter un personnage
1. Ajouter une fonction dans `build2.py` (copier une existante), l'ajouter à `DUOS`, relancer le script.
2. Copier les deux .glb dans `Resources/Personnages` et `Resources/Boomerangs`.
3. Ajouter une ligne dans `CataloguePersonnages.Tous`.
