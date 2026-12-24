using UnityEngine;
using BoomerangFPS.Game;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Aperçu 3D du personnage choisi dans le menu principal : il se tient à droite de l'écran,
    /// joue son animation de repos (et sa danse quand on le choisit) avec sa tenue, et son boomerang
    /// tournoie à côté de lui. Créé par MenuManager, rien à placer dans la scène.
    /// </summary>
    public class ApercuPersonnageMenu : MonoBehaviour
    {
        // Place dans le décor du menu (la caméra de DecorMenu3D est en (0, 1.7, -7) et regarde vers +Z)
        private static readonly Vector3 Position = new Vector3(2.4f, 0f, -2.4f);
        private const float Hauteur = 1.75f;

        private GameObject modele, boomerang;
        private Animation anim;
        private int code = -1;
        private float retourRepos;

        public static ApercuPersonnageMenu Creer()
        {
            var go = new GameObject("ApercuPersonnage (auto)");
            go.transform.position = Position;
            var apercu = go.AddComponent<ApercuPersonnageMenu>();

            // Petite lumière dédiée : le décor du menu est sombre
            var lumiere = new GameObject("Lumiere apercu").AddComponent<Light>();
            lumiere.type = LightType.Spot;
            lumiere.spotAngle = 50f;
            lumiere.range = 9f;
            lumiere.intensity = 6f;
            lumiere.color = new Color(1f, 0.93f, 0.85f);
            lumiere.transform.position = Position + new Vector3(-1.2f, 3.6f, -2.2f);
            lumiere.transform.LookAt(Position + Vector3.up * 0.9f);
            lumiere.transform.SetParent(go.transform, true);
            return apercu;
        }

        public void Afficher(Look nouveau)
        {
            if (nouveau.Code == code && modele != null) return;
            bool memePersonnage = code >= 0 && Look.DepuisCode(code).personnage == nouveau.personnage;
            code = nouveau.Code;

            if (modele != null) Destroy(modele);
            if (boomerang != null) Destroy(boomerang);

            modele = AssembleurPersonnage.Creer(nouveau, transform);
            if (modele != null)
            {
                modele.transform.localPosition = Vector3.zero;
                modele.transform.localScale = Vector3.one * (Hauteur / AssembleurPersonnage.HauteurModele);
                anim = modele.GetComponentInChildren<Animation>();
                // Nouveau personnage : il danse un peu. Simple changement de tenue : il reste calme.
                string clip = memePersonnage ? "Idle" : "Danse";
                if (anim != null && anim[clip] != null)
                {
                    anim.Play(clip);
                    retourRepos = memePersonnage ? 0f : Time.unscaledTime + 4f;
                }
            }

            GameObject sourceB = CataloguePersonnages.ChargerBoomerang(nouveau.boomerang);
            if (sourceB != null)
            {
                boomerang = Instantiate(sourceB, transform);
                boomerang.transform.localPosition = new Vector3(-1.05f, 1.2f, 0f);
                boomerang.transform.localScale = Vector3.one * 1.6f;
            }
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            // Face à la caméra (le modèle regarde vers +Z), avec un léger balancement
            transform.rotation = Quaternion.Euler(0f, 180f + 22f * Mathf.Sin(t * 0.5f), 0f);

            if (anim != null && retourRepos > 0f && t >= retourRepos && anim["Idle"] != null)
            {
                anim.CrossFade("Idle", 0.3f);
                retourRepos = 0f;
            }
            if (boomerang != null)
            {
                boomerang.transform.localRotation = Quaternion.Euler(-60f, t * 140f, 0f);
                boomerang.transform.localPosition = new Vector3(-1.05f, 1.2f + 0.08f * Mathf.Sin(t * 1.7f), 0f);
            }
        }
    }
}
