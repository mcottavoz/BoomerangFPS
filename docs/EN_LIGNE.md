# Essai web en ligne

Version navigateur de BoomerangFPS, jouable à plusieurs (6 au maximum) avec un lien ou un code de 4 lettres.
C'est un code séparé du jeu Unity, qui a son propre multijoueur (Mirror et Steam, voir `STEAM.md`).

## Lancer
```
cd Serveur
npm install
npm start        # http://localhost:8080
npm test         # règles des salons, messages tordus, charge
```
Sur le même Wi-Fi, les autres ouvrent `http://<IP du PC>:8080`.

## Mettre en ligne (Render)
Web Service, runtime Node, dossier racine `Serveur`, build `npm ci`, démarrage `npm start`, contrôle de santé `/sante`, région Francfort.
En gratuit, le serveur s'endort quand personne ne joue : la première ouverture peut prendre une minute. Un redémarrage ferme les salons en cours.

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
