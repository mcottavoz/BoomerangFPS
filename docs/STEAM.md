# Jouer en ligne avec Steam

Écrit sans Unity le 2026-12-24 : le code compile avec les vrais paquets Steamworks.NET et FizzySteamworks, mais **aucune partie Steam n'a encore été lancée**.

## Ce qui est installé
Les deux paquets (licence MIT) sont copiés dans `Packages/`, rien à télécharger :
- `com.rlabrecque.steamworks.net` 2025.165.0 : l'accès à Steam depuis C# ;
- `com.mirror.steamworks.net` (FizzySteamworks 6.0.1) : fait passer Mirror par Steam au lieu d'une adresse IP.

## Comment ça marche
1. **Héberger (Steam)** crée un salon Steam réservé aux amis, puis démarre l'hôte.
2. Dans le lobby, **F** ouvre la fenêtre d'invitation de Steam.
3. L'ami accepte l'invitation, ou choisit la partie dans la liste du panneau Jouer.

Si Steam n'est pas ouvert, le jeu démarre normalement et l'adresse IP marche comme avant. Tout est dans `Network/SteamBoomerang.cs`.

## Tester
Il faut **deux PC et deux comptes Steam amis** : un même compte ne peut pas se rejoindre lui-même.
1. Ouvrir Steam sur les deux PC.
2. Faire un Build et copier `steam_appid.txt` (racine du projet) à côté du `.exe`. Steam affichera « Spacewar », c'est normal.
3. Héberger d'un côté, inviter, accepter de l'autre.

La fenêtre d'invitation ne s'ouvre pas depuis l'éditeur Unity : utiliser un Build, ou la liste d'amis.

## Avant de sortir le jeu
- Créer le jeu sur Steamworks (payant) et mettre son numéro dans `steam_appid.txt`. 480 est l'identifiant d'essai de Valve, partagé par tout le monde.
- Ne pas livrer `steam_appid.txt` avec la version finale : Steam lance le jeu avec le bon numéro.
