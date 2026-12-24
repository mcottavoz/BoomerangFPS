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

Chacun a **2 variantes de couleur**, et 10 tenues vont à tout le monde. Le boomerang se choisit librement.
Tout cela est purement visuel.

| Personnage | Variante 1 | Variante 2 |
|---|---|---|
| Mochi | Chocolat | Minuit |
| Capitaine Moustache | Corsaire | Caramel |
| Pixel | Arctique | Néon |
| Nougat | Sakura | Fumé |
| Biscotte | Vanille | Cacao |
| Nova | Corail | Abysse |

Tenues : casquette, couronne, haut-de-forme, chapeau de paille, lunettes de soleil, bandeau ninja, casque viking, bonnet, casque audio, cape.

## Où sont les fichiers (`Assets/Resources`)
- `Personnages/*.glb` : 25 os, 7 expressions, 14 animations (Idle, Course, Saut, Chute, Lancer, Rattrape, Melee, Parade, Esquive, Touche, Etourdi, Mort, Victoire, Danse).
- `Boomerangs/*.glb` : centrés, avec un repère `Prise` (la façon de le tenir). `*_Sorts.glb` : accessoires Feu, Glace, Explosif, Multi, Chaos.
- `BrasFPS/*.glb` : le bras vu à la première personne (8 animations).
- `Tenues/*.glb` : à poser sur l'os `Head` (`Chest` pour la cape).
- `Palettes/{Perso}_{1,2}.png` : une variante = une autre texture-palette de 128 × 128 pixels.

## Comment c'est branché
- `CataloguePersonnages` : toutes les listes. Les numéros circulent sur le réseau : ajouter à la fin, ne pas réordonner.
- `Look` : personnage + boomerang + variante + tenue, rangés dans **un seul entier** (SyncVar `codeLook` de `JoueurReseau`). Le serveur corrige les valeurs impossibles.
- `ParametresJeu.Look` : choix sauvegardé. Menu → Jouer → **Ton personnage** : 6 boutons, puis Couleurs / Tenue / Boomerang (un clic = le suivant).
- `AssembleurPersonnage` : fabrique un personnage à partir d'un `Look` (jeu, menu et vue à la première personne).
- `ApparencePersonnage` (ajouté tout seul au Player) : remplace les cubes, choisit l'animation d'après la vitesse, la vie, le gel et le boomerang en vol, et joue les bruits du joueur. Aucun message réseau en plus, sauf « étourdi ».
- `BrasPremierePersonne` (ajouté tout seul à la caméra du joueur local) : le bras. `Charge` suit la jauge de charge.
- `ApparenceBoomerang` + `VisuelsSpells` : modèle du projectile et accessoires des spells, en vol et en main.

Les animations **Parade** et **Esquive** existent mais ne sont pas utilisées : ces mécaniques ne sont pas codées.

## Import dans Unity
Le package **glTFast** (`com.unity.cloud.gltfast`, dans le manifest) importe les .glb. Les `.meta` sont fournis avec
*Animation Method = Legacy* : il n'y a rien à régler. Si un personnage reste figé, vérifier ce réglage dans l'Inspector du .glb.

## Refaire ou ajouter des modèles
Dans `Outils/GenerateurPersonnages` (Python : numpy, scipy, pillow ; ffmpeg pour les sons), lancer les scripts voulus, puis `integrer.py` :

| Script | Produit |
|---|---|
| `persos.py` | personnages et palettes |
| `boomerangs.py` | boomerangs et accessoires de sorts |
| `extras.py` | bras à la première personne et tenues |
| `livres.py` | livres de sorts et emblèmes |
| `kit.py`, puis `arenes.py` | décor, puis plans d'arènes |
| `sons.py` | sons et musiques |

Les icônes de spells (`Assets/Art/IconesSorts`) sont des rendus des emblèmes : elles ne sont pas refaites par ces scripts.
