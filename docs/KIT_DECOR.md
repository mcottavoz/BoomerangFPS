# Kit de décor modulaire

41 pièces low-poly (même style que les personnages) pour construire des arènes.
Fichiers : `Assets/Art/KitDecor/<Catégorie>/*.glb` (importés par glTFast). Générateur : `Outils/GenerateurPersonnages/kit.py`.

## Conventions
- 1 unité = 1 m, grille de **2 m** (régler le snapping de l'éditeur sur 2, ou 1 pour les accessoires).
- **Sols** : 2 × 2 m, dessus en y = 0 (épaisseur vers le bas). On les pose bord à bord.
- **Murs** : 2 m de large, 3 m de haut, 0,4 m d'épaisseur, origine au pied et au centre. Les poser à ±(bord + 0,2) pour qu'ils longent le sol.
- **Escalier / Rampe / Plateforme** : montent de 1 m sur une case ; on empile les plateformes.
- **Accessoires** : origine au sol, au centre.

## Dans Unity
1. Glisser une pièce dans la scène (ou en faire un prefab).
2. Ajouter un collider : `Mesh Collider` pour les sols et murs (ou un Box Collider ajusté), rien pour les petits décors traversables.
3. Pour les pièges : poser `Sol_Lave` sur une `ZoneMortelle`, `Tremplin` sur le `Kit_Tremplin` existant.
4. Le NavMesh des ennemis se recuit après avoir changé une arène.

Une scène de démo assemblée (14 × 14 m) est visible dans la visionneuse « Kit de décor BoomerangFPS ».

## Liste
| Catégorie | Pièce | Description | Taille (m) |
|---|---|---|---|
| Sols | `Sol_Herbe` | Dalle d'herbe sur terre, quelques touffes | 2.0 × 0.38 × 2.0 |
| Sols | `Sol_Sable` | Dalle de sable avec petits cailloux | 2.0 × 0.32 × 2.0 |
| Sols | `Sol_Pierre` | Dallage de 4 pierres taillées | 2.0 × 0.25 × 2.0 |
| Sols | `Sol_Damier` | Dallage d'arène en damier clair et sombre | 2.0 × 0.25 × 2.0 |
| Sols | `Sol_Bois` | Plancher de 5 lattes | 1.98 × 0.24 × 2.0 |
| Sols | `Sol_Lave` | Lave avec îlots de basalte (zone dangereuse) | 2.0 × 0.34 × 2.0 |
| Sols | `Sol_Basalte` | Roche volcanique sombre, craquelée | 2.0 × 0.26 × 2.0 |
| Sols | `Sol_Glace` | Glace glissante avec reflets | 2.0 × 0.26 × 2.0 |
| Sols | `Sol_Eau` | Bassin d'eau peu profonde avec rebord | 2.0 × 0.25 × 2.0 |
| Structures | `Escalier` | Escalier 2 m de large, monte de 1 m sur 2 m | 2.0 × 1.0 × 2.0 |
| Structures | `Rampe` | Plan incliné, monte de 1 m sur 2 m | 2.0 × 1.0 × 2.0 |
| Structures | `Plateforme` | Bloc 2 x 1 x 2 m à poser ou empiler | 2.04 × 1.0 × 2.04 |
| Structures | `Plateforme_Bois` | Estrade en bois sur pieds, 1 m de haut | 1.98 × 1.0 × 2.0 |
| Structures | `Pilier` | Colonne de pierre 3 m avec base et chapiteau | 0.8 × 3.0 × 0.8 |
| Structures | `Pont` | Pont de bois 2 x 4 m avec garde-corps | 2.02 × 1.18 × 4.0 |
| Structures | `Tremplin` | Pad de saut jaune à ressort (va avec Kit_Tremplin) | 1.29 × 0.47 × 1.29 |
| Murs | `Mur_Pierre` | Mur de pierres appareillées 2 x 3 m | 1.98 × 2.99 × 0.4 |
| Murs | `Mur_Brique` | Mur de briques 2 x 3 m | 2.0 × 3.06 × 0.44 |
| Murs | `Mur_Palissade` | Palissade de rondins pointus 2 x 3 m | 2.0 × 3.0 × 0.32 |
| Murs | `Mur_Porte` | Mur de pierre avec passage de 1,2 x 2,2 m | 1.98 × 2.99 × 0.44 |
| Murs | `Mur_Fenetre` | Mur de pierre avec ouverture de tir | 1.98 × 2.99 × 0.48 |
| Murs | `Muret` | Muret de couverture 2 x 1 m (cache à hauteur de hanche) | 2.04 × 1.0 × 0.48 |
| Murs | `Barriere` | Barrière en bois 2 m, 1 m de haut | 2.02 × 1.1 × 0.16 |
| Murs | `Coin_Mur` | Poteau d'angle 0,4 x 3,2 m pour joindre deux murs | 0.56 × 3.13 × 0.56 |
| Accessoires | `Caisse` | Caisse en bois 1 m (couverture, empilable) | 1.02 × 1.0 × 1.02 |
| Accessoires | `Caisse_Petite` | Petite caisse 0,6 m | 0.62 × 0.6 × 0.62 |
| Accessoires | `Tonneau` | Tonneau cerclé | 0.74 × 0.9 × 0.7 |
| Accessoires | `Rocher_Grand` | Gros rocher moussu ~2 m | 1.33 × 0.91 × 1.84 |
| Accessoires | `Rocher_Moyen` | Rocher ~1 m | 0.94 × 0.28 × 0.91 |
| Accessoires | `Rochers_Petits` | Groupe de 3 petits cailloux | 0.88 × 0.17 × 0.72 |
| Accessoires | `Rocher_Volcan` | Rocher de basalte veiné de lave | 1.1 × 0.63 × 1.2 |
| Accessoires | `Arbre_Rond` | Arbre feuillu en blocs, ~4 m | 2.15 × 4.15 × 1.88 |
| Accessoires | `Arbre_Sapin` | Sapin en étages, ~4,5 m | 2.2 × 4.55 × 1.91 |
| Accessoires | `Buisson` | Buisson en blocs avec fleurs | 1.4 × 0.73 × 1.03 |
| Accessoires | `Champignon` | Gros champignon décoratif ~1,2 m | 1.1 × 1.25 × 1.1 |
| Accessoires | `Lanterne` | Lampadaire en bois avec lanterne | 0.82 × 2.3 × 0.5 |
| Accessoires | `Panneau` | Panneau indicateur en bois | 1.07 × 1.4 × 0.16 |
| Accessoires | `Pot_Fleurs` | Jardinière carrée fleurie | 0.81 × 0.75 × 0.81 |
| Accessoires | `Cristal` | Amas de cristaux lumineux | 1.28 × 1.23 × 0.84 |
| Accessoires | `Tas_Foin` | Botte de foin (couverture molle) | 1.2 × 0.72 × 0.82 |
| Accessoires | `Drapeau` | Mât avec fanion d'équipe | 1.04 × 3.1 × 0.4 |
