using UnityEngine;
using BoomerangFPS.Game;
using BoomerangFPS.Network;
using BoomerangFPS.Spells;

namespace BoomerangFPS.Boomerang
{
    /// <summary>
    /// Fait partir MON boomerang tout de suite, sans attendre le serveur (utile seulement chez un client qui a du ping).
    ///
    /// Concept réseau, la « prédiction » : le vrai boomerang est créé par le serveur, et n'apparaît chez moi qu'après
    /// un aller-retour. En attendant, une image part de ma main avec la même vitesse. Quand le vrai arrive, il reste
    /// invisible et l'image se rapproche de lui en douceur, puis le suit jusqu'au bout.
    /// L'image ne décide de rien : ni dégâts, ni collisions. Seul le vrai compte.
    /// </summary>
    public class BoomerangPredit : MonoBehaviour
    {
        private const float AttenteMax = 1.2f;       // au-delà, le serveur a refusé le lancer (mort, cadence...)
        private const float Rapprochement = 7f;      // plus c'est grand, plus l'image rejoint vite le vrai
        private const float VitesseRotation = 720f;

        private GameObject image, modele;
        private TrailRenderer trainee;
        private BoomerangProjectile vrai;
        private bool raccorde;
        private int index;
        private SortsVisuels sorts;
        private Vector3 direction, decalage;
        private float vitesse, reste, debut;

        /// <summary>L'image est-elle en l'air ? Le boomerang n'est alors plus dans la main.</summary>
        public bool Actif => image != null;

        public void Lancer(GameObject prefab, int indexBoomerang, SortsVisuels sortsActifs, Vector3 position, Vector3 dir, float force)
        {
            Arreter();
            if (!prefab.TryGetComponent(out BoomerangProjectile reglages)) return;

            index = indexBoomerang;
            sorts = sortsActifs;
            modele = ApparenceBoomerang.PrendreModele(index, null);
            if (modele == null) return;

            image = new GameObject("BoomerangPredit");
            image.transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir));
            modele.transform.SetParent(image.transform, false);
            modele.transform.localScale = Vector3.one * ApparenceBoomerang.EchellePour(prefab, index, modele);
            ApparenceBoomerang.MettreSorts(modele, index, sorts);
            CopierTrainee(prefab);

            direction = dir;
            vitesse = reglages.Vitesse * force;
            reste = reglages.DistanceMax * force;
            debut = Time.time;
            raccorde = false;
            vrai = null;
        }

        /// <summary>Le vrai boomerang vient d'arriver du serveur. Renvoie vrai si l'image le représente (il doit alors se cacher).</summary>
        public bool Raccorder(BoomerangProjectile boomerang)
        {
            if (image == null || raccorde) return false;
            vrai = boomerang;
            raccorde = true;
            decalage = image.transform.position - boomerang.transform.position;
            return true;
        }

        private void Update()
        {
            if (image == null) return;
            float dt = Time.deltaTime;

            if (raccorde)
            {
                if (vrai == null) { Arreter(); return; } // ramassé, détruit ou divisé
                decalage *= Mathf.Exp(-Rapprochement * dt);
                image.transform.position = vrai.transform.position + decalage;
                if (vrai.Sorts != sorts)
                {
                    sorts = vrai.Sorts;
                    ApparenceBoomerang.MettreSorts(modele, index, sorts);
                }
            }
            else
            {
                if (Time.time - debut > AttenteMax) { Arreter(); return; }
                float pas = Mathf.Min(vitesse * dt, reste);
                // Un obstacle ou le bout de la course : l'image attend là que le vrai la rejoigne
                if (pas > 0f && Obstacle(pas)) reste = pas = 0f;
                reste -= pas;
                image.transform.position += direction * pas;
            }
            image.transform.Rotate(Vector3.up, VitesseRotation * dt, Space.World);
        }

        private static readonly RaycastHit[] tampon = new RaycastHit[8];

        private bool Obstacle(float pas)
        {
            int n = Physics.RaycastNonAlloc(image.transform.position, direction, tampon, pas + 0.3f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!tampon[i].transform.IsChildOf(transform)) return true;
            return false;
        }

        /// <summary>Même traînée que le vrai boomerang : l'image doit être indiscernable.</summary>
        private void CopierTrainee(GameObject prefab)
        {
            var source = prefab.GetComponentInChildren<TrailRenderer>(true);
            if (source == null) return;
            trainee = image.AddComponent<TrailRenderer>();
            trainee.sharedMaterial = source.sharedMaterial;
            trainee.time = source.time;
            trainee.widthCurve = source.widthCurve;
            trainee.widthMultiplier = source.widthMultiplier;
            trainee.minVertexDistance = source.minVertexDistance;
            trainee.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color c = BoomerangProjectile.CouleurTrainee(sorts);
            trainee.startColor = c;
            c.a = 0f;
            trainee.endColor = c;
        }

        private void Arreter()
        {
            if (image == null) return;
            ApparenceBoomerang.RendreModele(modele, index);
            Destroy(image);
            image = modele = null;
            vrai = null;
            raccorde = false;
        }

        private void OnDisable() => Arreter();
    }
}
