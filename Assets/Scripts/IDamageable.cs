namespace BoomerangFPS
{
    /// <summary>
    /// Interface implémentée par tout objet pouvant recevoir des dégâts.
    /// Permet au boomerang et à la mêlée de ne pas connaître le type exact de la cible.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>
        /// Inflige des dégâts à cet objet.
        /// </summary>
        /// <param name="degats">Montant de dégâts (positif)</param>
        /// <param name="source">L'objet qui inflige les dégâts (joueur, boomerang...)</param>
        void RecevoirDegats(float degats, UnityEngine.GameObject source);

        /// <summary>
        /// Indique si cet objet est encore en vie.
        /// </summary>
        bool EstEnVie { get; }
    }
}