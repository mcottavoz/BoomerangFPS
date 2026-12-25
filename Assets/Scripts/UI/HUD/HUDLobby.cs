using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;
using UnityEngine.UI;
using BoomerangFPS.Game;
using BoomerangFPS.Network;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Partie du HUD affichée seulement dans le lobby (quand LobbyManager existe) :
    ///  - haut gauche : liste des joueurs, prêt ou non, et l'arène pour laquelle chacun vote ;
    ///  - adresse IP à donner aux amis (hôte) ;
    ///  - bas centre : consigne, ou compte à rebours avant le départ.
    /// Créé par HUDJeu, dans le même Canvas.
    /// </summary>
    public class HUDLobby : MonoBehaviour
    {
        private const int MaxLignes = 6;

        private RectTransform racine;
        private RectTransform cadre;
        private Text titre, adresse, consigne, sousConsigne, compte;
        private readonly List<(GameObject ligne, Image pastille, Text nom, Text etat)> lignes = new List<(GameObject, Image, Text, Text)>();
        private int dernieresSecondes = -1;
        private float debutPulsation;

        public void Construire(Transform parent)
        {
            racine = HUDOutils.Rect("Lobby", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            cadre = HUDOutils.Rect("Joueurs", racine, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -40), new Vector2(520, 100));
            HUDOutils.Panneau(cadre, new Color(0.05f, 0.06f, 0.09f, 0.78f));
            HUDOutils.Lisere(cadre);
            titre = HUDOutils.Txt(HUDOutils.Rect("Titre", cadre, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -16), new Vector2(-48, 40)),
                                  "", 26, TextAnchor.MiddleLeft, FontStyle.Bold);

            for (int i = 0; i < MaxLignes; i++)
            {
                RectTransform l = HUDOutils.Rect("Ligne", cadre, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -66 - i * 40), new Vector2(-48, 36));
                Image p = HUDOutils.Img(HUDOutils.Rect("Pastille", l, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(18, 18)), Color.white);
                p.sprite = ThemeUI.Cercle;
                Text nom = HUDOutils.Txt(HUDOutils.Rect("Nom", l, new Vector2(0, 0), new Vector2(0.55f, 1), new Vector2(30, 0), new Vector2(-30, 0)),
                                         "", 22, TextAnchor.MiddleLeft, FontStyle.Bold);
                nom.rectTransform.pivot = new Vector2(0, 0.5f);
                Text etat = HUDOutils.Txt(HUDOutils.Rect("Etat", l, new Vector2(0.55f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero),
                                          "", 19, TextAnchor.MiddleRight);
                lignes.Add((l.gameObject, p, nom, etat));
            }

            adresse = HUDOutils.Txt(HUDOutils.Rect("Adresse", cadre, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 14), new Vector2(-48, 30)),
                                    "", 19, TextAnchor.MiddleLeft);
            adresse.rectTransform.pivot = new Vector2(0, 0);

            consigne = HUDOutils.Txt(HUDOutils.Rect("Consigne", racine, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(1400, 44)),
                                     "Place-toi dans la zone d'une arène pour voter et être prêt", 30, TextAnchor.MiddleCenter, FontStyle.Bold);
            sousConsigne = HUDOutils.Txt(HUDOutils.Rect("SousConsigne", racine, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 212), new Vector2(1400, 32)),
                                         "La partie démarre quand tout le monde est dans une zone   •   Échap : menu", 21, TextAnchor.MiddleCenter);
            sousConsigne.color = ThemeUI.TexteDoux;

            compte = HUDOutils.Txt(HUDOutils.Rect("Compte", racine, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 160), new Vector2(1400, 140)),
                                   "", 56, TextAnchor.MiddleCenter, FontStyle.Bold);
            compte.color = ThemeUI.Accent;
        }

        private void Update()
        {
            LobbyManager lobby = LobbyManager.Instance;
            bool visible = lobby != null && JoueurReseau.Local != null;
            if (racine.gameObject.activeSelf != visible) racine.gameObject.SetActive(visible);
            if (!visible) return;

            var clavier = UnityEngine.InputSystem.Keyboard.current;
            if (SteamBoomerang.DansUnLobby && clavier != null && clavier.fKey.wasPressedThisFrame) SteamBoomerang.Inviter();

            // La liste des joueurs change rarement : 5 fois par seconde suffisent (le compte à rebours reste animé à chaque image)
            if (Time.unscaledTime >= prochaineListe)
            {
                prochaineListe = Time.unscaledTime + 0.2f;
                MajListe(lobby);
            }
            MajDecompte(lobby);
        }

        private float prochaineListe;

        private void MajListe(LobbyManager lobby)
        {
            List<JoueurReseau> joueurs = JoueurReseau.Tous.Where(j => j != null).Take(MaxLignes).ToList();
            int max = NetworkManager.singleton != null ? NetworkManager.singleton.maxConnections : MaxLignes;
            int prets = joueurs.Count(j => lobby.VoteDe(j) != null);
            titre.text = $"LOBBY   <size=20><color=#{ThemeUI.Hex(ThemeUI.TexteDoux)}>{joueurs.Count}/{max} joueurs  •  {prets} prêt(s)</color></size>";

            for (int i = 0; i < lignes.Count; i++)
            {
                var (ligne, pastille, nom, etat) = lignes[i];
                bool occupee = i < joueurs.Count;
                ligne.SetActive(occupee);
                if (!occupee) continue;

                JoueurReseau j = joueurs[i];
                MapData vote = lobby.VoteDe(j);
                pastille.color = j.Couleur;
                nom.text = j == JoueurReseau.Local ? $"{j.Pseudo} <color=#{ThemeUI.Hex(ThemeUI.TexteDoux)}>(toi)</color>" : j.Pseudo;
                etat.text = vote != null
                    ? $"<color=#{ThemeUI.Hex(vote.couleur)}>●</color> <color=#{ThemeUI.Hex(ThemeUI.Succes)}>{vote.nomAffiche}</color>"
                    : $"<color=#{ThemeUI.Hex(ThemeUI.TexteDoux)}>en attente</color>";
            }

            bool steam = SteamBoomerang.DansUnLobby;
            bool hote = steam || (NetworkServer.active && NetworkServer.listen);
            adresse.text = steam ? $"<color=#{ThemeUI.Hex(ThemeUI.AccentClair)}><b>F</b></color> : inviter des amis Steam" : hote ? $"Ton adresse pour tes amis : <color=#{ThemeUI.Hex(ThemeUI.AccentClair)}><b>{lobby.AdresseLocale}</b></color>" : "";
            float hauteur = 66 + joueurs.Count * 40 + (hote ? 44 : 12);
            cadre.sizeDelta = new Vector2(cadre.sizeDelta.x, hauteur);
        }

        private void MajDecompte(LobbyManager lobby)
        {
            // Consigne, ou compte à rebours qui "pulse" à chaque seconde
            bool decompte = lobby.EnCompteRebours;
            consigne.gameObject.SetActive(!decompte);
            sousConsigne.gameObject.SetActive(!decompte);
            compte.gameObject.SetActive(decompte);
            if (decompte)
            {
                int s = lobby.SecondesRestantes;
                if (s != dernieresSecondes) { dernieresSecondes = s; debutPulsation = Time.unscaledTime; }
                compte.text = $"<size=30><color=#FFFFFF>Départ pour {lobby.CarteChoisie}</color></size>\n{s}";
                float p = Mathf.Clamp01((Time.unscaledTime - debutPulsation) / 0.35f);
                compte.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, 1f - (1f - p) * (1f - p));
            }
            else dernieresSecondes = -1;
        }
    }
}
