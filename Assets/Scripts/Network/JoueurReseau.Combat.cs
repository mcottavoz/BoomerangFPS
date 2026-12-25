using System;
using System.Collections;
using Mirror;
using UnityEngine;
using BoomerangFPS.Combat;
using BoomerangFPS.Player;

namespace BoomerangFPS.Network
{
    /// <summary>États de combat visibles par tout le monde (cumulables).</summary>
    [Flags]
    public enum EtatCombat : byte { Aucun = 0, Bouclier = 1, Parade = 2, Protege = 4 }

    /// <summary>
    /// Partie « combat » du joueur réseau : parade, esquive, bouclier, recul, protection.
    /// Concept C# : une classe "partial" est écrite dans plusieurs fichiers ; pour Unity c'est un seul composant,
    /// donc rien à ajouter au prefab Player.
    ///
    /// Le serveur décide de tout. Le PC du joueur joue l'animation et le déplacement tout de suite, puis prévient
    /// le serveur. Comme cette demande met un peu de temps à arriver, un coup reçu par un joueur distant attend
    /// ce délai avant d'être appliqué (Encaisser) : une parade faite à temps sur son écran compte vraiment.
    /// </summary>
    public partial class JoueurReseau
    {
        [SyncVar] private byte etatsCombat;
        public EtatCombat Etats => (EtatCombat)etatsCombat;

        // ─── Serveur : dates de fin et de recharge ───
        private float finParade = -1f, finInvincible = -1f, finProtection = -1f;
        private float prochaineParade, prochaineEsquive;
        private bool bouclier;

        public bool EnParade => Time.time < finParade;

        private float DemiLatence =>
            connectionToClient != null && !isLocalPlayer ? Mathf.Min((float)connectionToClient.rtt * 0.5f, ReglesCombat.ToleranceLatence) : 0f;

        /// <summary>Appelé à chaque image sur le serveur : met à jour l'octet synchronisé (envoyé seulement s'il change).</summary>
        private void MajEtatsCombat()
        {
            EtatCombat e = EtatCombat.Aucun;
            if (bouclier) e |= EtatCombat.Bouclier;
            if (EnParade) e |= EtatCombat.Parade;
            if (Time.time < finProtection) e |= EtatCombat.Protege;
            if (etatsCombat != (byte)e) etatsCombat = (byte)e;
        }

        // ─────────────────────────────────────────────────────────
        //  DEMANDES DU JOUEUR
        // ─────────────────────────────────────────────────────────

        public void DemanderParade() { if (Reseau.EnLigne) CmdParade(); else CommencerParade(); }
        public void DemanderEsquive() { if (Reseau.EnLigne) CmdEsquive(); else CommencerEsquive(); }

        [Command] private void CmdParade() { if (CommencerParade()) RpcParade(); }
        [Command] private void CmdEsquive() { if (CommencerEsquive()) RpcEsquive(); }

        private bool CommencerParade()
        {
            // Petite marge : la recharge du client et celle du serveur ne tombent pas pile en même temps
            if (!EstEnVie || Time.time < prochaineParade - 0.1f) return false;
            finParade = Time.time + ReglesCombat.DureeParade;
            prochaineParade = Time.time + ReglesCombat.RechargeParade;
            return true;
        }

        private bool CommencerEsquive()
        {
            if (!EstEnVie || Time.time < prochaineEsquive - 0.1f) return false;
            finInvincible = Time.time + ReglesCombat.DureeInvincible;
            prochaineEsquive = Time.time + ReglesCombat.RechargeEsquive;
            return true;
        }

        // Le propriétaire a déjà joué ses animations : inutile de lui renvoyer
        [ClientRpc(includeOwner = false)] private void RpcParade() => apparence.JouerParade();
        [ClientRpc(includeOwner = false)] private void RpcEsquive() => apparence.JouerEsquive();

        // ─────────────────────────────────────────────────────────
        //  DÉFENSE (serveur)
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// Exécute "coup" maintenant, ou un peu plus tard si ce joueur est distant : on laisse à sa
        /// parade ou à son esquive le temps d'arriver.
        /// </summary>
        public void Encaisser(Action coup)
        {
            float attente = DemiLatence;
            if (attente < 0.01f) coup();
            else StartCoroutine(EncaisserApres(coup, attente));
        }

        private static IEnumerator EncaisserApres(Action coup, float attente)
        {
            yield return new WaitForSeconds(attente);
            coup();
        }

        /// <summary>Une parade est-elle active, et tournée vers ce point ? Si oui, elle est réussie.</summary>
        public bool TenterParade(Vector3 origineDuCoup)
        {
            if (!EnParade || !EstEnVie) return false;
            Vector3 vers = origineDuCoup - transform.position;
            vers.y = 0f;
            if (vers.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, vers) > ReglesCombat.AngleParade) return false;

            prochaineParade = 0f; // récompense : on peut parer de nouveau tout de suite (échanges de renvois)
            if (Reseau.EnLigne) RpcParadeReussie(); else apparence.SurParadeReussie();
            return true;
        }

        [ClientRpc] private void RpcParadeReussie() => apparence.SurParadeReussie();

        /// <summary>
        /// Serveur : ce coup est-il annulé (protection, esquive, parade, bouclier) ? Appelé par Health avant de retirer des PV.
        /// </summary>
        public bool BloqueDegats(float degats, GameObject source)
        {
            if (degats >= ReglesCombat.DegatsMortels) return false; // vide, écraseur : rien ne protège
            if (Time.time < finProtection || Time.time < finInvincible) return true;
            if (degats < ReglesCombat.PetitsDegats) return false;

            // Coup au corps à corps d'un joueur ou d'un ennemi (les boomerangs sont gérés avant, par le projectile)
            if (source != null && source != gameObject && source.TryGetComponent(out Health attaquant)
                && (source.transform.position - transform.position).sqrMagnitude < 12f && TenterParade(source.transform.position))
            {
                attaquant.Ralentir(0.3f, ReglesCombat.EtourdissementPare);
                return true;
            }

            if (!bouclier) return false;
            bouclier = false;
            GetComponent<Spells.SpellManager>()?.Consommer<Spells.SpellBouclier>();
            if (Reseau.EnLigne) RpcBouclierCasse(); else apparence.SurBouclierCasse();
            return true;
        }

        [ClientRpc] private void RpcBouclierCasse() => apparence.SurBouclierCasse();

        public void DonnerBouclier() { if (Reseau.AAutorite(this)) bouclier = true; }
        public void RetirerBouclier() => bouclier = false;

        /// <summary>Serveur, à la réapparition : intouchable un court instant.</summary>
        public void Proteger(float duree) => finProtection = Time.time + duree;

        /// <summary>Serveur : attaquer fait perdre la protection.</summary>
        public void SurAttaque() => finProtection = -1f;

        // ─────────────────────────────────────────────────────────
        //  RECUL
        // ─────────────────────────────────────────────────────────

        /// <summary>Serveur : pousse ce joueur. C'est son PC qui applique le mouvement.</summary>
        public void Pousser(Vector3 vitesse)
        {
            if (Time.time < finInvincible) return;
            if (Reseau.EnLigne && netIdentity != null && connectionToClient != null) TargetPousser(vitesse);
            else AppliquerPoussee(vitesse);
        }

        [TargetRpc] private void TargetPousser(Vector3 vitesse) => AppliquerPoussee(vitesse);

        private void AppliquerPoussee(Vector3 vitesse)
        {
            var mouvement = GetComponent<PlayerMovement>();
            if (mouvement != null && mouvement.enabled) mouvement.Pousser(vitesse);
            SecousseCamera.Ajouter(0.5f);
        }
    }
}
