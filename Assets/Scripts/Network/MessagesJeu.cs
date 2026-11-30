using Mirror;
using BoomerangFPS.Game;

namespace BoomerangFPS.Network
{
    /// <summary>
    /// Message réseau "X a éliminé Y", envoyé par le serveur à tous les clients (fil des éliminations).
    /// </summary>
    public struct MessageElimination : NetworkMessage
    {
        public string tueur;
        public int couleurTueur;
        public string victime;
        public int couleurVictime;
    }

    public static class MessagesJeu
    {
        /// <summary>Serveur (ou hors réseau) : annonce une élimination à tout le monde.</summary>
        public static void DiffuserElimination(InfosElimination infos)
        {
            if (NetworkServer.active)
            {
                // Le client du host le reçoit aussi, comme les autres
                NetworkServer.SendToAll(new MessageElimination
                {
                    tueur = infos.tueur ?? "",
                    couleurTueur = infos.couleurTueur,
                    victime = infos.victime ?? "",
                    couleurVictime = infos.couleurVictime,
                });
                return;
            }
            if (!Reseau.EnLigne) EvenementsJeu.SignalerElimination(infos);
        }

        /// <summary>Réception côté client.</summary>
        public static void SurElimination(MessageElimination m)
        {
            EvenementsJeu.SignalerElimination(new InfosElimination
            {
                tueur = m.tueur,
                couleurTueur = m.couleurTueur,
                victime = m.victime,
                couleurVictime = m.couleurVictime,
            });
        }
    }
}
