# Livres de sorts, icônes et sons

## Livres
Un livre par spell dans `Assets/Resources/Livres` (même volume que l'ancien : environ 0,6 × 0,8 × 0,2 m).

| Livre | Ce qui le distingue |
|---|---|
| Feu | cuir rouge, flammes sur la tranche, allumette en marque-page |
| Explosif | couverture noire, mèche allumée |
| Glace | cristaux aux coins, stalactites |
| Multi | turquoise et or, petits boomerangs en orbite |
| Telekinesie | violet, œil central, anneau en orbite |
| Bouclier | bleu, coins d'acier, créneaux |
| Inversion (malus) | magenta à cornes, chaînes et cadenas |
| Lenteur (malus) | vieux cuir vert, escargot et champignons, chaînes et cadenas |

Les bonus ont une sangle de cuir, les malus des chaînes : on les reconnaît de loin.
`BookPickup` affiche le livre du spell tiré, debout, avec l'animation `Flotte`. Au ramassage, une copie joue `Ouvre`.
Si le modèle manque, l'ancien livre coloré reste affiché. L'icône de chaque spell est dans son asset (champ `icone`) et s'affiche dans le HUD.

**Nouveau spell :** ajouter une ligne dans `VisuelsSpells` (nom de l'asset → livre, son, accessoire).

## Sons
`SonsJeu` se crée tout seul au lancement. Fichiers dans `Assets/Resources/Sons`, générés par `sons.py` (aucun droit d'auteur tiers).
- `SonsJeu.Jouer("Nom", position)` : son 3D. `SonsJeu.Jouer2D("Nom")` : interface. `SonsJeu.Attacher(objet, "Nom")` : boucle qui suit un objet.
- Musique automatique : menu et lobby, combat, puis tension quand un joueur est à 1 élimination de la victoire. Volume séparé dans les options.
- Certains sons ne s'entendent que sur le PC concerné ou sur l'hôte : tremplin et portail (joueur local), bouclier cassé (hôte).

| Son | Description | Durée |
|---|---|---|
| `Lancer` | Fouet du bras et départ | 0.3 s |
| `Vol` | Sifflement en vol, boucle calée sur 2 tours (boucle) | 1.0 s |
| `Rattraper` | Claquement dans la paume, note claire | 0.4 s |
| `RattraperParfait` | Rattrapage parfait : arpège brillant | 0.9 s |
| `Charge` | Tension qui monte pendant la charge (1 s) | 1.0 s |
| `Rebond` | Bois contre pierre | 0.1 s |
| `Impact` | Un joueur est touché | 0.2 s |
| `Elimination` | Coup décisif | 1.3 s |
| `Melee` | Coup dans le vide | 0.2 s |
| `Parade` | Le boomerang est renvoyé | 0.9 s |
| `Feu` | Crépitement, boucle (boucle) | 2.0 s |
| `Explosion` | Explosion cartoon | 1.5 s |
| `Gel` | La glace saisit la cible | 1.1 s |
| `BrisGlace` | La glace éclate | 0.7 s |
| `Division` | Le boomerang se divise en trois | 0.3 s |
| `Telekinesie` | Rappel du boomerang | 0.9 s |
| `BouclierOn` | Le bouclier apparaît | 1.2 s |
| `BouclierCasse` | Le bouclier absorbe un coup | 0.7 s |
| `Malus` | Livre maudit : descente grinçante | 0.9 s |
| `LivreApparait` | Un livre se matérialise | 0.9 s |
| `LivreRamasse` | Pages qui claquent, puis magie | 1.1 s |
| `Tremplin` | Ressort | 0.4 s |
| `Portail` | Téléportation | 1.0 s |
| `Pics` | Les pics sortent | 0.2 s |
| `Ecraseur` | Le mur frappe | 0.8 s |
| `Saut` | Saut | 0.2 s |
| `Atterrissage` | Atterrissage | 0.1 s |
| `Pas1` | Bruit de pas | 0.1 s |
| `Pas2` | Bruit de pas | 0.1 s |
| `Pas3` | Bruit de pas | 0.1 s |
| `Esquive` | Dash | 0.3 s |
| `Degats` | Tu es touché | 0.2 s |
| `Mort` | Élimination du joueur local | 1.1 s |
| `Reapparition` | Retour en jeu | 0.9 s |
| `UISurvol` | Survol d'un bouton | 0.1 s |
| `UIClic` | Clic | 0.1 s |
| `Decompte` | 3… 2… 1… | 0.2 s |
| `DebutManche` | C'est parti ! | 0.9 s |
| `Victoire` | Fanfare de victoire | 2.7 s |
| `Defaite` | Fin de partie perdue | 1.8 s |
| `MusiqueMenu` | Menu et lobby : légère et malicieuse (boucle) | 18.5 s |
| `MusiqueCombat` | En partie : nerveuse (boucle) | 13.9 s |
| `MusiqueTension` | Dernière élimination : même thème, plus vite et plus haut (boucle) | 12.2 s |

Pas encore utilisés, en attente de la mécanique ou du branchement : `RattraperParfait`, `Parade`, `Esquive`.
