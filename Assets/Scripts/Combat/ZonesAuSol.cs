using System.Collections.Generic;
using Mirror;
using UnityEngine;
using BoomerangFPS.Boomerang;
using BoomerangFPS.Network;

namespace BoomerangFPS.Combat
{
    /// <summary>Message réseau « une flaque de feu ou de glace apparaît ici ».</summary>
    public struct MessageZone : NetworkMessage
    {
        public byte type;
        public Vector3 position;
        public float duree;
    }

    /// <summary>
    /// Flaques de feu et de glace laissées par les boomerangs.
    ///
    /// Avant, chaque flaque était un objet réseau avec son collider, créé puis détruit toutes les 0,15 s
    /// par boomerang : avec Multi + Feu + Glace, plus de 40 créations par seconde et par joueur.
    /// Maintenant :
    ///  - serveur : une simple liste de positions, comparée aux personnages 4 fois par seconde ;
    ///  - affichage : un petit message, et des particules réutilisées (elles ne sont jamais détruites).
    /// </summary>
    public class ZonesAuSol : MonoBehaviour
    {
        private const float DemiTaille = 0.75f;     // les flaques font 1,5 m de côté
        private const float RayonPersonnage = 0.35f;
        private const float EcartMinimum = 1f;      // pas deux flaques du même type l'une sur l'autre
        private const int MaximumParType = 80;

        private struct Zone
        {
            public Vector3 position;
            public float fin, force; // force : dégâts par seconde (feu) ou durée du gel (glace)
            public PatchSol.TypePatch type;
            public GameObject proprietaire;
        }

        private class Visuel
        {
            public GameObject racine;
            public ParticleSystem[] particules;
            public float fin;
        }

        private static ZonesAuSol instance;

        private readonly List<Zone> zones = new List<Zone>(128);
        private readonly List<Visuel>[] visuels = { new List<Visuel>(), new List<Visuel>() };
        private readonly GameObject[] prefabs = new GameObject[2];
        private readonly Dictionary<Health, float> finGel = new Dictionary<Health, float>();
        private float prochainPas;

        private static ZonesAuSol Instance
        {
            get
            {
                // Créé à la demande, détruit avec la scène : aucune flaque ne survit à un changement d'arène
                if (instance == null) instance = new GameObject("ZonesAuSol (auto)").AddComponent<ZonesAuSol>();
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques() => instance = null;

        // ─────────────────────────────────────────────────────────
        //  SERVEUR
        // ─────────────────────────────────────────────────────────

        /// <summary>Serveur : pose une flaque. Les réglages (durée, dégâts, gel) sont lus sur le prefab.</summary>
        public static void Poser(PatchSol modele, Vector3 position, GameObject proprietaire)
        {
            if (modele == null || !Reseau.AAutorite()) return;
            ZonesAuSol z = Instance;

            for (int i = z.zones.Count - 1; i >= 0; i--)
                if (z.zones[i].type == modele.Type && (z.zones[i].position - position).sqrMagnitude < EcartMinimum * EcartMinimum)
                    return;

            z.zones.Add(new Zone
            {
                position = position,
                fin = Time.time + modele.DureeVie,
                type = modele.Type,
                force = modele.Type == PatchSol.TypePatch.Feu ? modele.DegatsParSeconde : modele.DureeGel,
                proprietaire = proprietaire,
            });

            var message = new MessageZone { type = (byte)modele.Type, position = position, duree = modele.DureeVie };
            if (NetworkServer.active) NetworkServer.SendToAll(message); // le client du host le reçoit aussi
            else SurMessage(message);
        }

        private void Update()
        {
            float t = Time.time;
            MajVisuels(t);
            if (t < prochainPas || zones.Count == 0) return;
            prochainPas = t + ReglesCombat.PasEffets;

            for (int i = zones.Count - 1; i >= 0; i--)
                if (t >= zones[i].fin)
                {
                    zones[i] = zones[zones.Count - 1]; // l'ordre n'a pas d'importance : on bouche le trou avec la dernière
                    zones.RemoveAt(zones.Count - 1);
                }

            // De la fin vers le début : une cible éliminée quitte la liste pendant la boucle
            for (int c = Health.Actifs.Count - 1; c >= 0; c--)
            {
                if (c >= Health.Actifs.Count) continue;
                Health cible = Health.Actifs[c];
                if (!cible.EstEnVie) continue;
                Vector3 p = cible.transform.position;
                bool brule = false;

                for (int i = 0; i < zones.Count; i++)
                {
                    Zone z = zones[i];
                    if (z.proprietaire == cible.gameObject) continue;
                    if (Mathf.Abs(p.x - z.position.x) > DemiTaille + RayonPersonnage) continue;
                    if (Mathf.Abs(p.z - z.position.z) > DemiTaille + RayonPersonnage) continue;
                    float dy = p.y - z.position.y;
                    if (dy < -0.4f || dy > (cible.EstJoueur ? 0.6f : 1.4f)) continue; // origine aux pieds pour un joueur, au centre pour un ennemi

                    if (z.type == PatchSol.TypePatch.Feu)
                    {
                        if (brule) continue; // deux flaques sous les pieds ne brûlent pas deux fois plus
                        brule = true;
                        cible.RecevoirDegats(z.force * ReglesCombat.PasEffets, z.proprietaire);
                        if (!cible.EstEnVie) break;
                    }
                    else if (!finGel.TryGetValue(cible, out float fin) || t >= fin)
                    {
                        finGel[cible] = t + z.force * 2f; // gelé, puis un temps de répit pour pouvoir s'échapper
                        BoomerangProjectile.GelerCible(cible.gameObject, z.force);
                    }
                }
            }
        }

        // ─────────────────────────────────────────────────────────
        //  AFFICHAGE (tous les PC)
        // ─────────────────────────────────────────────────────────

        public static void SurMessage(MessageZone m)
        {
            if (m.type < 2) Instance.Montrer(m);
        }

        private void Montrer(MessageZone m)
        {
            List<Visuel> liste = visuels[m.type];
            Visuel v = null;
            foreach (Visuel libre in liste)
                if (!libre.racine.activeSelf) { v = libre; break; }

            if (v == null)
            {
                if (liste.Count >= MaximumParType) return;
                v = Creer((PatchSol.TypePatch)m.type);
                if (v == null) return;
                liste.Add(v);
            }

            v.racine.transform.position = m.position;
            v.racine.SetActive(true);
            foreach (ParticleSystem p in v.particules) p.Play(true);
            v.fin = Time.time + m.duree;
        }

        private void MajVisuels(float t)
        {
            foreach (List<Visuel> liste in visuels)
                for (int i = 0; i < liste.Count; i++)
                    if (liste[i].racine.activeSelf && t >= liste[i].fin) liste[i].racine.SetActive(false);
        }

        /// <summary>Copie seulement la partie visible du prefab (ses enfants), sans collider ni identité réseau.</summary>
        private Visuel Creer(PatchSol.TypePatch type)
        {
            GameObject prefab = prefabs[(int)type] != null ? prefabs[(int)type] : prefabs[(int)type] = TrouverPrefab(type);
            if (prefab == null) return null;

            var racine = new GameObject("Flaque " + type);
            racine.transform.SetParent(transform, false);
            foreach (Transform enfant in prefab.transform)
                Instantiate(enfant.gameObject, racine.transform, false);
            return new Visuel { racine = racine, particules = racine.GetComponentsInChildren<ParticleSystem>(true) };
        }

        private static GameObject TrouverPrefab(PatchSol.TypePatch type)
        {
            if (NetworkManager.singleton == null) return null;
            foreach (GameObject p in NetworkManager.singleton.spawnPrefabs)
                if (p != null && p.TryGetComponent(out PatchSol patch) && patch.Type == type) return p;
            return null;
        }
    }
}
