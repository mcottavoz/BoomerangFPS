using System.Diagnostics;

namespace BoomerangFPS
{
    /// <summary>
    /// Messages de suivi (« 🪃 Lancer », « 📖 Livre généré »...).
    /// Concept C# : [Conditional] fait disparaître l'appel ET la construction du texte quand le symbole n'existe pas.
    /// Dans le jeu final, ces messages ne coûtent donc rien. (Debug.Log, lui, y resterait : il écrit dans un
    /// fichier et relève toute la pile d'appels à chaque message.)
    /// Pour un vrai problème, garder Debug.LogWarning / Debug.LogError : eux restent dans le jeu final.
    /// </summary>
    public static class Journal
    {
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void Log(object message, UnityEngine.Object contexte = null) => UnityEngine.Debug.Log(message, contexte);
    }
}
