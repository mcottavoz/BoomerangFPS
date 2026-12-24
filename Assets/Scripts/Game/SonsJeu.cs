using System.Collections.Generic;
using UnityEngine;
using BoomerangFPS.Network;

namespace BoomerangFPS.Game
{
    /// <summary>
    /// Tous les sons et la musique. Créé tout seul au lancement : rien à placer dans les scènes.
    ///   SonsJeu.Jouer("Lancer", position)  → son 3D (plus on est loin, moins on l'entend)
    ///   SonsJeu.Jouer2D("UIClic")          → son d'interface ou qui ne concerne que moi
    ///   SonsJeu.Attacher(objet, "Vol")     → son en boucle qui suit un objet
    /// Les fichiers sont dans Assets/Resources/Sons (le nom du fichier = le nom du son).
    /// La musique change seule : menu et lobby, combat, puis tension quand quelqu'un est à 1 kill de la victoire.
    /// </summary>
    public class SonsJeu : MonoBehaviour
    {
        private const int NombreVoix = 20;            // sons 3D/2D simultanés
        private const float EcartMinimum = 0.04f;     // un même son demandé 2 fois en même temps n'est joué qu'une fois

        private static SonsJeu instance;
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<(string, int, int), float> derniers = new Dictionary<(string, int, int), float>();

        private readonly AudioSource[] voix = new AudioSource[NombreVoix];
        private int suivante;
        private AudioSource charge, musiqueA, musiqueB; // deux sources de musique pour les fondus
        private string musique = "";
        private int decompte;
        private bool finAnnoncee;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReinitialiserStatiques() { instance = null; clips.Clear(); derniers.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Creer()
        {
            if (instance != null) return;
            var go = new GameObject("SonsJeu (auto)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SonsJeu>();
        }

        // ─────────────────────────────────────────────────────────
        //  API
        // ─────────────────────────────────────────────────────────

        public static void Jouer(string nom, Vector3 position, float volume = 1f)
        {
            // Même son au même moment à deux endroits différents : on garde les deux
            if (instance != null && Autorise((nom, Mathf.RoundToInt(position.x / 2f), Mathf.RoundToInt(position.z / 2f)))) instance.Lire(nom, position, volume, true);
        }

        public static void Jouer2D(string nom, float volume = 1f)
        {
            if (instance != null && Autorise((nom, int.MinValue, 0))) instance.Lire(nom, Vector3.zero, volume, false);
        }

        /// <summary>Son en boucle qui suit un objet et s'arrête quand il est détruit.</summary>
        public static AudioSource Attacher(GameObject objet, string nom, float volume = 0.6f)
        {
            AudioClip clip = Clip(nom);
            if (clip == null || objet == null) return null;
            AudioSource s = Nouvelle(objet, true);
            s.clip = clip;
            s.loop = true;
            s.volume = volume;
            s.Play();
            return s;
        }

        public static void DemarrerCharge()
        {
            if (instance == null) return;
            instance.charge.clip = Clip("Charge");
            instance.charge.volume = 0.5f;
            if (instance.charge.clip != null) instance.charge.Play();
        }

        public static void ArreterCharge()
        {
            if (instance != null && instance.charge != null) instance.charge.Stop();
        }

        // ─────────────────────────────────────────────────────────

        private static bool Autorise((string, int, int) cle)
        {
            float t = Time.unscaledTime;
            if (derniers.TryGetValue(cle, out float avant) && t - avant < EcartMinimum && t >= avant) return false;
            if (derniers.Count > 400) derniers.Clear();
            derniers[cle] = t;
            return true;
        }

        private static AudioClip Clip(string nom)
        {
            if (clips.TryGetValue(nom, out AudioClip c)) return c;
            c = Resources.Load<AudioClip>("Sons/" + nom);
            if (c == null) Debug.LogWarning($"🔇 Son introuvable : Resources/Sons/{nom}");
            clips[nom] = c; // même absent : on n'avertit qu'une fois
            return c;
        }

        private static AudioSource Nouvelle(GameObject go, bool en3D)
        {
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = en3D ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 3f;
            s.maxDistance = 38f;
            s.dopplerLevel = 0f; // la caméra bouge vite : l'effet Doppler ferait miauler les sons
            return s;
        }

        private void Awake()
        {
            for (int i = 0; i < NombreVoix; i++)
            {
                var go = new GameObject("Voix" + i);
                go.transform.SetParent(transform);
                voix[i] = Nouvelle(go, true);
            }
            charge = Nouvelle(gameObject, false);
            musiqueA = Nouvelle(gameObject, false);
            musiqueB = Nouvelle(gameObject, false);
            musiqueA.loop = musiqueB.loop = true;
            musiqueA.volume = musiqueB.volume = 0f;
            charge.ignoreListenerPause = musiqueA.ignoreListenerPause = musiqueB.ignoreListenerPause = true;
        }

        /// <summary>
        /// Charge tous les sons au lancement, un par un. Sinon, chacun était lu sur le disque la première fois
        /// qu'il servait : un à-coup au premier lancer, à la première explosion...
        /// </summary>
        private System.Collections.IEnumerator Start()
        {
            foreach (string nom in ACharger)
            {
                ResourceRequest r = Resources.LoadAsync<AudioClip>("Sons/" + nom);
                yield return r;
                if (r.asset is AudioClip c) clips[nom] = c;
            }
        }

        private static readonly string[] ACharger =
        {
            "Lancer", "Vol", "Rattraper", "RattraperParfait", "Charge", "Rebond", "Impact", "Elimination", "Melee", "Parade", "Esquive",
            "Feu", "Explosion", "Gel", "BrisGlace", "Division", "Telekinesie", "BouclierOn", "BouclierCasse", "Malus",
            "LivreApparait", "LivreRamasse", "Tremplin", "Portail", "Pics", "Ecraseur", "Saut", "Atterrissage", "Pas1", "Pas2", "Pas3",
            "Degats", "Mort", "Reapparition", "MusiqueCombat", "MusiqueTension",
        };

        private void OnEnable() => EvenementsJeu.ToucheLocal += SurTouche;
        private void OnDisable() => EvenementsJeu.ToucheLocal -= SurTouche;

        private void SurTouche(bool elimine) => Jouer2D(elimine ? "Elimination" : "Impact", elimine ? 0.8f : 0.6f);

        private void Lire(string nom, Vector3 position, float volume, bool en3D)
        {
            AudioClip clip = Clip(nom);
            if (clip == null) return;

            // Première voix libre, sinon la plus ancienne
            AudioSource s = null;
            for (int i = 0; i < NombreVoix && s == null; i++)
            {
                AudioSource v = voix[(suivante + i) % NombreVoix];
                if (!v.isPlaying) s = v;
            }
            if (s == null) s = voix[suivante];
            suivante = (suivante + 1) % NombreVoix;

            s.Stop();
            s.transform.position = position;
            s.spatialBlend = en3D ? 1f : 0f;
            s.clip = clip;
            s.volume = volume;
            s.pitch = en3D ? Random.Range(0.95f, 1.05f) : 1f; // légère variation : moins répétitif
            s.Play();
        }

        // ─────────────────────────────────────────────────────────
        //  MUSIQUE ET MOMENTS CLÉS
        // ─────────────────────────────────────────────────────────

        private void Update()
        {
            string voulue = ChoisirMusique();
            if (voulue != musique)
            {
                musique = voulue;
                (musiqueA, musiqueB) = (musiqueB, musiqueA);
                musiqueA.clip = Clip(voulue);
                if (musiqueA.clip != null) musiqueA.Play();
            }
            float pas = Time.unscaledDeltaTime * 0.8f;
            musiqueA.volume = Mathf.MoveTowards(musiqueA.volume, ParametresJeu.VolumeMusique * 0.5f, pas);
            musiqueB.volume = Mathf.MoveTowards(musiqueB.volume, 0f, pas);
            if (musiqueB.volume <= 0f && musiqueB.isPlaying) musiqueB.Stop();

            SuivreLobby();
            SuivreFinDePartie();
        }

        private static string ChoisirMusique()
        {
            if (JoueurReseau.Tous.Count == 0 || LobbyManager.Instance != null) return "MusiqueMenu";
            PartieReseau partie = PartieReseau.Instance;
            if (partie != null && partie.EstActive && !partie.Terminee)
                foreach (JoueurReseau j in JoueurReseau.Tous)
                    if (j != null && j.Kills >= partie.KillsPourGagner - 1) return "MusiqueTension";
            return "MusiqueCombat";
        }

        private void SuivreLobby()
        {
            LobbyManager lobby = LobbyManager.Instance;
            int s = lobby != null && lobby.EnCompteRebours ? lobby.SecondesRestantes : 0;
            if (s != decompte && s > 0 && s <= 5) Jouer2D("Decompte");
            if (s == 0 && decompte == 1 && (lobby == null || lobby.EnCompteRebours)) Jouer2D("DebutManche");
            decompte = s;
        }

        private void SuivreFinDePartie()
        {
            PartieReseau partie = PartieReseau.Instance;
            bool terminee = partie != null && partie.Terminee;
            if (terminee && !finAnnoncee)
                Jouer2D(JoueurReseau.Local != null && JoueurReseau.Local.Pseudo == partie.Gagnant ? "Victoire" : "Defaite");
            finAnnoncee = terminee;
        }
    }
}
