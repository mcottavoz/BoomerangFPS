using System.Collections.Generic;
using UnityEngine;
using BoomerangFPS.Game;

namespace BoomerangFPS.UI
{
    /// <summary>
    /// Fond animé du menu principal, généré par code : un grand boomerang qui tournoie,
    /// d'autres qui décrivent des allers-retours autour, un sol sombre, du brouillard
    /// et une caméra qui flotte doucement. Rien à placer dans la scène.
    /// </summary>
    public class DecorMenu3D : MonoBehaviour
    {
        private class Volant
        {
            public Transform t;
            public float rayon, vitesse, phase, hauteur, rotation;
        }

        private readonly List<Volant> volants = new List<Volant>();
        private Transform heros;
        private Camera cam;
        private Vector3 camDepart;
        private Light lumiereChaude;

        public static DecorMenu3D Creer()
        {
            var go = new GameObject("DecorMenu3D (auto)");
            return go.AddComponent<DecorMenu3D>();
        }

        private void Start()
        {
            cam = Camera.main;
            Color nuit = new Color(0.05f, 0.065f, 0.11f);
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = nuit;
                cam.transform.position = new Vector3(0f, 1.7f, -7f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.3f, 0f) - cam.transform.position);
                cam.fieldOfView = 55f;
                camDepart = cam.transform.position;
            }

            // Brouillard : les objets lointains se fondent dans le fond (réglage propre à cette scène)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = nuit;
            RenderSettings.fogStartDistance = 8f;
            RenderSettings.fogEndDistance = 30f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.25f, 0.28f, 0.38f);

            // Sol et quelques piliers en silhouette
            Material matSol = Materiau(new Color(0.09f, 0.1f, 0.15f), 0.2f);
            Material matPilier = Materiau(new Color(0.16f, 0.18f, 0.25f), 0.1f);
            Primitive(PrimitiveType.Cylinder, new Vector3(0, -0.05f, 6), new Vector3(60, 0.05f, 60), Quaternion.identity, matSol);
            float[] xs = { -9f, -5.5f, 6.5f, 10f, -2f, 3f };
            float[] zs = { 8f, 14f, 9f, 16f, 20f, 24f };
            for (int i = 0; i < xs.Length; i++)
            {
                float h = 2.5f + (i % 3) * 1.6f;
                Primitive(PrimitiveType.Cube, new Vector3(xs[i], h / 2f, zs[i]), new Vector3(1.4f, h, 1.4f),
                          Quaternion.Euler(0, i * 23f, 0), matPilier);
            }

            // Le boomerang principal, à droite de l'écran (le menu est à gauche)
            heros = Boomerang(ThemeUI.Accent, 1.6f, emission: 0.25f).transform;
            heros.position = new Vector3(2.6f, 1.5f, 0.5f);

            lumiereChaude = new GameObject("LumiereChaude").AddComponent<Light>();
            lumiereChaude.transform.SetParent(transform);
            lumiereChaude.type = LightType.Point;
            lumiereChaude.color = new Color(1f, 0.6f, 0.25f);
            lumiereChaude.range = 9f;
            lumiereChaude.intensity = 4f;
            lumiereChaude.transform.position = heros.position + new Vector3(-1f, 1f, -1.5f);

            // Petits boomerangs aux couleurs des joueurs, en allers-retours elliptiques
            for (int i = 0; i < ParametresJeu.Palette.Length; i++)
            {
                Transform b = Boomerang(ParametresJeu.Palette[i], 0.55f, emission: 0.1f).transform;
                volants.Add(new Volant
                {
                    t = b,
                    rayon = 4f + i * 1.3f,
                    vitesse = 0.35f + (i % 3) * 0.12f,
                    phase = i * 1.7f,
                    hauteur = 0.8f + (i % 4) * 0.7f,
                    rotation = 540f + i * 90f,
                });
            }
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            if (heros != null)
            {
                // Tourne sur lui-même, penché, et flotte
                heros.rotation = Quaternion.Euler(18f + Mathf.Sin(t * 0.6f) * 6f, 0f, -14f) * Quaternion.Euler(0f, t * 220f, 0f);
                heros.position = new Vector3(2.6f + Mathf.Sin(t * 0.4f) * 0.25f, 1.5f + Mathf.Sin(t * 1.1f) * 0.15f, 0.5f);
            }

            foreach (Volant v in volants)
            {
                // Ellipse décentrée vers le fond : comme un boomerang qui part loin puis revient
                float a = t * v.vitesse + v.phase;
                v.t.position = new Vector3(Mathf.Cos(a) * v.rayon * 0.9f, v.hauteur + Mathf.Sin(a * 2f) * 0.3f,
                                           8f + Mathf.Sin(a) * v.rayon * 0.6f);
                v.t.rotation = Quaternion.Euler(10f, 0f, 20f) * Quaternion.Euler(0f, t * v.rotation, 0f);
            }

            if (cam != null)
            {
                cam.transform.position = camDepart + new Vector3(Mathf.Sin(t * 0.15f) * 0.5f, Mathf.Sin(t * 0.23f) * 0.15f, 0f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(0.3f, 1.3f, 0f) - cam.transform.position);
            }

            if (lumiereChaude != null) lumiereChaude.intensity = 3.5f + Mathf.Sin(t * 2f) * 0.6f;
        }

        // ─────────────────────────────────────────────────────────
        //  CONSTRUCTION
        // ─────────────────────────────────────────────────────────

        /// <summary>Boomerang en "V" fait de deux pavés (même style "cubes" que le personnage).</summary>
        private GameObject Boomerang(Color couleur, float taille, float emission)
        {
            var racine = new GameObject("Boomerang");
            racine.transform.SetParent(transform);
            racine.transform.localScale = Vector3.one * taille;
            Material mat = Materiau(couleur, 0.55f, emission);

            for (int i = 0; i < 2; i++)
            {
                float angle = i == 0 ? 50f : -50f;
                Quaternion r = Quaternion.Euler(0f, angle, 0f);
                Vector3 position = r * new Vector3(0f, 0f, 0.55f) + new Vector3(0f, 0f, -0.3f);
                GameObject bras = Primitive(PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.07f, 1.1f), Quaternion.identity, mat);
                bras.transform.SetParent(racine.transform, false);
                bras.transform.localPosition = position;
                bras.transform.localRotation = r;
            }
            return racine;
        }

        private GameObject Primitive(PrimitiveType type, Vector3 position, Vector3 echelle, Quaternion rotation, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = echelle;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material Materiau(Color couleur, float lissage, float emission = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = couleur };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", lissage);
            if (emission > 0f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", couleur * emission);
            }
            return mat;
        }
    }
}
