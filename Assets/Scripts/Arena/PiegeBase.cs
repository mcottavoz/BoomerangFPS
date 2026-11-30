using System.Collections.Generic;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Arena
{
    /// <summary>
    /// Base commune des pièges d'arène.
    ///
    /// Réseau, sans NetworkIdentity :
    ///  - le MOUVEMENT est calculé à partir de l'horloge commune (Reseau.Temps) : chaque PC
    ///    calcule la même position au même moment, rien n'est envoyé ;
    ///  - les DÉGÂTS sont décidés par le serveur seul, qui regarde qui se trouve dans la zone
    ///    dangereuse (Physics.OverlapBox). Plus fiable que OnTriggerEnter pour les joueurs
    ///    distants, dont la position est simplement recopiée par le réseau.
    ///
    /// Exécuté avant les joueurs (DefaultExecutionOrder) : une plateforme a déjà bougé
    /// quand le joueur posé dessus calcule son déplacement.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public abstract class PiegeBase : MonoBehaviour
    {
        [Header("=== Piège ===")]
        [Tooltip("Nom affiché dans le fil des éliminations (« Pics → Joueur »)")]
        [SerializeField] protected string nomAffiche = "Piège";

        [Tooltip("Décalage dans le cycle (secondes) : deux pièges identiques ne bougent pas en même temps")]
        [SerializeField] protected float decalage;

        public string NomAffiche => nomAffiche;

        private static readonly Collider[] tampon = new Collider[64];
        private readonly Dictionary<IDamageable, float> derniersCoups = new Dictionary<IDamageable, float>();
        private readonly HashSet<IDamageable> dejaVus = new HashSet<IDamageable>();
        private MaterialPropertyBlock bloc;

        /// <summary>Temps commun, décalé pour ce piège.</summary>
        protected float TempsPiege => (float)(Reseau.Temps + decalage);

        /// <summary>
        /// SERVEUR : inflige des dégâts à tout ce qui est dans la boîte (coordonnées monde).
        /// Chaque cible ne peut être touchée qu'une fois par "delai" secondes.
        /// </summary>
        protected void InfligerDansBoite(Vector3 centre, Vector3 demiTaille, Quaternion rotation, float degats, float delai)
        {
            if (!Reseau.AAutorite() || degats <= 0f) return;

            int n = Physics.OverlapBoxNonAlloc(centre, demiTaille, tampon, rotation, ~0, QueryTriggerInteraction.Ignore);
            dejaVus.Clear();
            for (int i = 0; i < n; i++)
            {
                // Un joueur a plusieurs colliders (corps, tête...) : on ne le compte qu'une fois
                IDamageable cible = tampon[i].GetComponentInParent<IDamageable>();
                if (cible == null || !cible.EstEnVie || !dejaVus.Add(cible)) continue;

                if (derniersCoups.TryGetValue(cible, out float dernier) && Time.time - dernier < delai) continue;
                derniersCoups[cible] = Time.time;
                cible.RecevoirDegats(degats, gameObject);
            }
        }

        /// <summary>Boîte d'un BoxCollider en coordonnées monde (pour InfligerDansBoite).</summary>
        protected static void BoiteMonde(BoxCollider box, float marge, out Vector3 centre, out Vector3 demiTaille, out Quaternion rotation)
        {
            Transform t = box.transform;
            centre = t.TransformPoint(box.center);
            demiTaille = Vector3.Scale(box.size, t.lossyScale) * 0.5f + Vector3.one * marge;
            demiTaille = new Vector3(Mathf.Abs(demiTaille.x), Mathf.Abs(demiTaille.y), Mathf.Abs(demiTaille.z));
            rotation = t.rotation;
        }

        /// <summary>
        /// Change la couleur d'un objet sans créer de nouveau matériau.
        /// Concept Unity : un MaterialPropertyBlock modifie l'affichage d'UN renderer seulement.
        /// </summary>
        protected void Teinter(Renderer r, Color couleur)
        {
            if (r == null) return;
            bloc ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(bloc);
            bloc.SetColor("_BaseColor", couleur);
            bloc.SetColor("_Color", couleur);
            r.SetPropertyBlock(bloc);
        }

        /// <summary>Courbe douce de 0 à 1 (départ et arrivée en douceur).</summary>
        protected static float Doux(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    }
}
