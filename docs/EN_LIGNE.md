# Jouer en ligne

BoomerangFPS existe en programme Windows et Mac (dossier `Jeu`), jouable à 6 au maximum, chacun chez soi, Windows et Mac mélangés.
C'est un code séparé du jeu Unity, qui a son propre multijoueur (Mirror et Steam, voir `STEAM.md`).

## Pour les joueurs
1. Télécharger le jeu : https://github.com/mcottavoz/BoomerangFPS/releases/latest (`.exe` pour Windows, `.dmg` pour Mac).
2. Windows : l'ouvrir. Si « Windows a protégé votre ordinateur » s'affiche : Informations complémentaires, puis Exécuter quand même.
   Mac : l'ouvrir, glisser le jeu dans Applications, le lancer, puis Réglages Système, Confidentialité et sécurité, Ouvrir quand même.
3. En ligne, puis Créer un salon. Les autres entrent le code de 4 lettres et cliquent sur Rejoindre.
F11 passe en fenêtre. Pour désinstaller : Paramètres de Windows, Applications.

## Fabriquer les programmes
GitHub le fait à chaque envoi qui touche `Jeu` ou `Serveur/public` (`.github/workflows/jeu.yml`) :
fabrication, installation, partie à deux sur le vrai serveur, puis mise en téléchargement si tout marche.
Les captures du dernier essai sont dans la version « Contrôle automatique ».
Sur un PC avec Node : `cd Jeu && npm install && npm start`.

## Le serveur
Il ne contient pas le jeu, il transmet les messages entre joueurs d'un même salon (Render, service `boomerangfps`, gratuit, Francfort).
Il s'endort quand personne ne joue ; le jeu le réveille en s'ouvrant, compter une minute au plus. Un redémarrage ferme les salons en cours.
```
cd Serveur
npm install
npm test             # règles des salons, messages tordus, charge
PAGE=1 npm start     # version navigateur sur http://localhost:8080, pour essayer vite
```
Quand les messages changent, augmenter `VERSION` dans `serveur.js` et `jeu.js` : les anciennes versions du jeu demandent alors une mise à jour.

## Qui décide quoi
| Quoi | Qui |
|---|---|
| Déplacement, vie, parade, esquive | chaque joueur, pour son personnage |
| « Mon boomerang te touche » | celui qui lance, d'après ce qu'il voit |
| « J'ai paré / esquivé » | celui qui est visé, quand l'annonce lui arrive |
| Robots | un joueur (le « chef ») ; un autre prend le relais s'il part ou change d'onglet |
| Scores, livres, fin du match | le serveur |

Conséquence : c'est fluide même avec une connexion moyenne, mais un tricheur pourrait mentir sur sa vie. C'est prévu pour jouer entre potes.

## Fichiers
- `Serveur/serveur.js` : salons, scores, livres, reconnexion (20 s pour revenir à sa place).
- `Outils/PagesWeb/demo/jeu.js`, partie « En ligne » : messages et affichage des autres joueurs.
- Après une modification de la page : `npm run copier` dans `Serveur`. Les gros fichiers `public/*.json.gz` sont ceux que produit `prep.py`, compressés.
