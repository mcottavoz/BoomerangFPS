# Kit de décor modulaire

81 pièces low-poly (même style que les personnages) pour construire des arènes.
Fichiers : `Assets/Art/KitDecor/<Catégorie>/*.glb` (importés par glTFast). Générateur : `Outils/GenerateurPersonnages/kit.py`.

## Conventions
- 1 unité = 1 m, grille de **2 m** (régler le snapping de l'éditeur sur 2, ou 1 pour les accessoires).
- **Sols** : 2 × 2 m, dessus en y = 0 (épaisseur vers le bas). On les pose bord à bord.
- **Murs** : 2 m de large, 3 m de haut, 0,4 m d'épaisseur, origine au pied et au centre. Les poser à ±(bord + 0,2) pour qu'ils longent le sol.
- **Escalier / Rampe / Plateforme** : montent de 1 m sur une case ; on empile les plateformes.
- **Accessoires et fleurs** : origine au sol, au centre. Les fleurs et touffes sont décoratives : pas de collider.
- Les détails des sols (touffes, cailloux, coquillages…) dépassent de quelques centimètres : un Box Collider plat au niveau y = 0 suffit.

## Dans Unity
1. Glisser une pièce dans la scène (ou en faire un prefab).
2. Ajouter un collider : `Mesh Collider` pour les sols et murs (ou un Box Collider ajusté), rien pour les petits décors traversables.
3. Pour les pièges : poser `Sol_Lave` sur une `ZoneMortelle`, `Tremplin` sur le `Kit_Tremplin` existant.
4. Le NavMesh des ennemis se recuit après avoir changé une arène.

## Une seule matière
Toutes les pièces partagent la même palette. Les arènes générées leur donnent le même matériau
(`Assets/Data/Materiaux/Kit_Decor.mat`) : Unity peut les regrouper (static batching).

## Les 3 arènes décorées
`Assets/Data/Plans/{Jardin,Temple,Marche}.json` décrit chaque arène : pièces, boîtes de collision, apparitions, livres, pièges.
`PlansDecor` les lit et `Phase4Arenes` en fait des scènes, comme La Fosse, Le Volcan et Le Moulin.
- Les plans sont dans le repère glTF. glTFast inverse l'axe X à l'import, `PlansDecor` fait donc pareil en les lisant.
- Le décor n'a pas de collider : ce sont les boîtes du plan qui bloquent (calque sol pour ce sur quoi on marche).
- `arenes.py` vérifie que chaque apparition, livre et tremplin est libre et que toute l'arène est accessible.

## Liste
| Dossier | Pièce | Description | Taille (m) |
|---|---|---|---|
| Sols | `Sol_Herbe` | Herbe sur terre : touffes, trèfles, petites fleurs et cailloux | 2.0 × 0.39 × 2.01 |
| Sols | `Sol_Herbe_Fleurie` | Prairie fleurie : herbe dense, marguerites, coquelicots, tulipes | 2.0 × 0.62 × 2.0 |
| Sols | `Sol_Chemin` | Chemin de terre battue bordé d'herbe, avec pas japonais | 2.0 × 0.39 × 2.0 |
| Sols | `Sol_Paves` | Pavés irréguliers avec mousse dans les joints | 2.0 × 0.31 × 2.0 |
| Sols | `Sol_Sable` | Sable ridé par le vent, coquillages et herbe sèche | 2.0 × 0.44 × 2.0 |
| Sols | `Sol_Pierre` | Dallage de 4 pierres taillées, mousse et éclats | 2.0 × 0.29 × 2.0 |
| Sols | `Sol_Damier` | Damier d'arène avec bordure et dalles usées | 2.0 × 0.26 × 2.0 |
| Sols | `Sol_Bois` | Plancher de 5 lattes, nœuds du bois et clous | 1.98 × 0.24 × 1.99 |
| Sols | `Sol_Lave` | Lave bouillonnante avec îlots de basalte (zone dangereuse) | 2.0 × 0.34 × 2.0 |
| Sols | `Sol_Basalte` | Orgues de basalte : colonnes hexagonales, veines de lave | 2.0 × 0.25 × 2.0 |
| Sols | `Sol_Glace` | Glace glissante : reflets, fissures, plaques de neige | 2.01 × 0.27 × 2.0 |
| Sols | `Sol_Eau` | Bassin d'eau avec nénuphars, galets au fond et rebord | 2.0 × 0.42 × 2.0 |
| Structures | `Escalier` | Escalier 2 m de large, monte de 1 m sur 2 m | 2.0 × 1.0 × 2.0 |
| Structures | `Rampe` | Plan incliné, monte de 1 m sur 2 m | 2.0 × 1.0 × 2.0 |
| Structures | `Plateforme` | Bloc 2 x 1 x 2 m à poser ou empiler | 2.04 × 1.0 × 2.04 |
| Structures | `Plateforme_Bois` | Estrade en bois sur pieds, 1 m de haut | 1.98 × 1.0 × 2.0 |
| Structures | `Pilier` | Colonne de pierre 3 m avec base et chapiteau | 0.8 × 3.0 × 0.8 |
| Structures | `Pont` | Pont de bois 2 x 4 m avec garde-corps | 2.02 × 1.18 × 4.0 |
| Structures | `Tremplin` | Pad de saut jaune à ressort (va avec Kit_Tremplin) | 1.29 × 0.47 × 1.29 |
| Murs | `Mur_Pierre` | Mur de pierres appareillées 2 x 3 m | 1.98 × 2.99 × 0.4 |
| Murs | `Mur_Brique` | Mur de briques 2 x 3 m | 2.0 × 3.06 × 0.44 |
| Murs | `Mur_Palissade` | Palissade de rondins pointus 2 x 3 m | 2.0 × 2.97 × 0.32 |
| Murs | `Mur_Porte` | Mur de pierre avec passage de 1,2 x 2,2 m | 1.98 × 2.99 × 0.44 |
| Murs | `Mur_Fenetre` | Mur de pierre avec ouverture de tir | 1.98 × 2.99 × 0.48 |
| Murs | `Muret` | Muret de couverture 2 x 1 m (cache à hauteur de hanche) | 2.04 × 1.0 × 0.48 |
| Murs | `Barriere` | Barrière en bois 2 m, 1 m de haut | 2.02 × 1.1 × 0.16 |
| Murs | `Coin_Mur` | Poteau d'angle 0,4 x 3,2 m pour joindre deux murs | 0.56 × 3.13 × 0.56 |
| Accessoires | `Caisse` | Caisse en bois 1 m (couverture, empilable) | 1.02 × 1.0 × 1.02 |
| Accessoires | `Caisse_Petite` | Petite caisse 0,6 m | 0.62 × 0.6 × 0.62 |
| Accessoires | `Tonneau` | Tonneau cerclé | 0.74 × 0.9 × 0.7 |
| Accessoires | `Rocher_Grand` | Gros rocher moussu ~2 m | 2.12 × 0.87 × 1.72 |
| Accessoires | `Rocher_Moyen` | Rocher ~1 m | 1.01 × 0.48 × 0.91 |
| Accessoires | `Rochers_Petits` | Groupe de 3 petits cailloux | 0.89 × 0.21 × 0.62 |
| Accessoires | `Rocher_Volcan` | Rocher de basalte veiné de lave | 1.31 × 0.7 × 1.18 |
| Accessoires | `Arbre_Rond` | Arbre feuillu en blocs, ~4 m | 2.29 × 4.15 × 1.99 |
| Accessoires | `Arbre_Sapin` | Sapin en étages, ~4,5 m | 2.2 × 4.55 × 1.91 |
| Accessoires | `Buisson` | Buisson en blocs avec fleurs | 1.34 × 0.74 × 1.19 |
| Accessoires | `Champignon` | Gros champignon décoratif ~1,2 m | 1.1 × 1.25 × 1.1 |
| Accessoires | `Lanterne` | Lampadaire en bois avec lanterne | 0.82 × 2.3 × 0.5 |
| Accessoires | `Panneau` | Panneau indicateur en bois | 1.07 × 1.4 × 0.16 |
| Accessoires | `Pot_Fleurs` | Jardinière carrée fleurie | 0.81 × 0.75 × 0.81 |
| Accessoires | `Cristal` | Amas de cristaux lumineux | 1.28 × 1.23 × 0.91 |
| Accessoires | `Tas_Foin` | Botte de foin (couverture molle) | 1.2 × 0.72 × 0.82 |
| Accessoires | `Drapeau` | Mât avec fanion d'équipe | 1.04 × 3.1 × 0.4 |
| Fleurs | `Fleurs_Marguerites` | Touffe de marguerites (~0,3 m) | 0.52 × 0.3 × 0.45 |
| Fleurs | `Fleurs_Tulipes` | Bouquet de tulipes multicolores (~0,35 m) | 0.36 × 0.42 × 0.46 |
| Fleurs | `Fleurs_Coquelicots` | Coquelicots rouges dans les herbes hautes | 0.61 × 0.43 × 0.5 |
| Fleurs | `Fleurs_Bleuets` | Petites fleurs bleues et violettes en coussin | 0.56 × 0.16 × 0.53 |
| Fleurs | `Tournesol` | Grand tournesol (~1,4 m) | 0.4 × 1.5 × 0.18 |
| Fleurs | `Herbes_Hautes` | Herbes hautes et roseaux (~0,7 m) | 0.52 × 0.92 × 0.44 |
| Fleurs | `Parterre_Fleurs` | Parterre 2 x 1 m bordé de pierres, plein de fleurs | 2.04 × 0.43 × 1.04 |
| Fleurs | `Nenuphars` | Trois nénuphars dont deux fleuris (à poser sur Sol_Eau) | 0.68 × 0.05 × 0.56 |
| Fleurs | `Bordure_Fleurie` | Bande de fleurs 2 m pour longer un mur ou un chemin | 2.0 × 0.3 × 0.3 |
| Sols | `Grand_Sol_Herbe` | Grande dalle d'herbe 4 x 4 m, légère | 4.0 × 0.39 × 4.0 |
| Sols | `Grand_Sol_Neige` | Grande dalle de neige 4 x 4 m, légère | 4.0 × 0.28 × 4.0 |
| Sols | `Grand_Sol_Paves` | Grande dalle de pavés 4 x 4 m, légère | 4.0 × 0.29 × 4.0 |
| Sols | `Grand_Sol_Glace` | Lac gelé 4 x 4 m | 4.0 × 0.25 × 4.0 |
| Jardin | `Haie` | Haie taillée 2 m, 1,2 m de haut, avec fleurs | 2.0 × 1.2 × 0.66 |
| Jardin | `Arche_Fleurie` | Arche de bois couverte de roses, passage de 2 m | 2.58 × 3.24 × 0.73 |
| Jardin | `Fontaine` | Fontaine ronde à deux vasques, 3 m de large | 2.98 × 2.16 × 3.0 |
| Jardin | `Cerisier` | Cerisier en fleurs, ~4,5 m, pétales au sol | 3.25 × 4.16 × 2.85 |
| Jardin | `Banc` | Banc de jardin, 1,8 m | 1.8 × 0.94 × 0.51 |
| Temple | `Sol_Neige` | Neige avec congères et traces | 2.0 × 0.28 × 2.0 |
| Temple | `Sol_Temple` | Dalle du temple gravée d'un boomerang, givrée | 2.0 × 0.27 × 2.0 |
| Temple | `Mur_Temple` | Mur du temple 2 x 3 m, corniche et stalactites | 2.0 × 3.25 × 0.56 |
| Temple | `Mur_Glace` | Blocs de glace translucides 2 x 2 m | 1.98 × 2.07 × 0.53 |
| Temple | `Pilier_Temple` | Colonne du temple 4 m prise dans la glace | 1.22 × 4.0 × 1.22 |
| Temple | `Statue_Boomerang` | Statue : grand boomerang d'or sur un socle givré, 3,2 m | 2.2 × 2.85 × 2.0 |
| Temple | `Sapin_Neige` | Sapin enneigé, ~4,5 m | 2.2 × 4.62 × 1.91 |
| Temple | `Cristaux_Glace` | Grand amas de cristaux de glace, 2,2 m (couverture) | 2.23 × 2.17 × 1.82 |
| Temple | `Brasero` | Brasero à flamme bleue, 1,4 m | 0.8 × 1.52 × 0.8 |
| Marche | `Etal_Fruits` | Étal de fruits avec auvent rayé, 2,5 m | 2.5 × 2.48 × 1.7 |
| Marche | `Etal_Legumes` | Étal de légumes avec auvent rayé, 2,5 m | 2.5 × 2.48 × 1.7 |
| Marche | `Etal_Potions` | Étal de potions avec auvent rayé, 2,5 m | 2.5 × 2.48 × 1.7 |
| Marche | `Maison_Facade` | Façade à colombages 4 x 3,2 m, porte et fenêtre | 4.0 × 3.2 × 0.8 |
| Marche | `Toit_Tuiles` | Toit de tuiles 4 m, on peut marcher dessus (à poser à 3,2 m) | 4.28 × 1.08 × 2.28 |
| Marche | `Charrette` | Charrette de foin à deux roues | 1.68 × 1.44 × 3.17 |
| Marche | `Sacs` | Pile de trois sacs de grain | 1.22 × 0.92 × 0.62 |
| Marche | `Fanions` | Guirlande de fanions, 6 m (à tendre entre deux murs) | 6.01 × 0.72 × 0.03 |
| Marche | `Puits` | Puits couvert, 2,6 m de haut | 2.1 × 2.55 × 1.74 |
| Marche | `Enseigne` | Enseigne suspendue en forme de boomerang | 0.1 × 0.72 × 0.88 |
