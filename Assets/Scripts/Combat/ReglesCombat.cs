namespace BoomerangFPS.Combat
{
    /// <summary>
    /// Tous les réglages du combat au même endroit : c'est ici qu'on équilibre le jeu.
    /// Durées en secondes, distances en mètres, vitesses en m/s.
    /// </summary>
    public static class ReglesCombat
    {
        // ─── Parade (clic droit) ───
        public const float DureeParade = 0.35f;            // fenêtre pendant laquelle un coup est renvoyé
        public const float RechargeParade = 1.2f;          // remise à zéro si la parade réussit
        public const float AngleParade = 80f;              // il faut regarder le coup (± cet angle)
        public const float VitesseRenvoi = 1.25f;          // un boomerang renvoyé va plus vite...
        public const float VitesseMax = 45f;               // ...jusqu'à cette limite
        public const float EtourdissementPare = 0.7f;      // un coup au corps à corps paré ralentit l'attaquant

        // ─── Esquive (Maj) ───
        public const float VitesseEsquive = 14f;           // élan : environ 4 m au sol
        public const float DureeInvincible = 0.3f;
        public const float RechargeEsquive = 1.5f;

        // ─── Lancer ───
        public const float DegatsChargeMin = 0.8f;         // multiplicateur sans charge
        public const float DegatsChargeMax = 1.2f;         // multiplicateur à pleine charge
        public const float FenetreParfaite = 0.22f;        // clic juste avant que le boomerang revienne en main
        public const float DureeBonusParfait = 2.5f;       // temps pour profiter du lancer chargé d'office
        public const float MemoireLancer = 0.3f;           // relâché un peu trop tôt : le lancer part dès le retour
        public const float VitesseRappel = 1.7f;           // télékinésie : retour plus rapide

        // ─── Mêlée ───
        public const float RayonMelee = 0.35f;             // épaisseur du coup (un simple rayon ratait trop)
        public const float ToleranceLatence = 0.2f;        // latence maximale compensée

        // ─── Recul (x : vers l'arrière, y : vers le haut) ───
        public const float ReculBoomerang = 6f;
        public const float ReculMelee = 8f;
        public const float ReculExplosion = 8f, HauteurExplosion = 7f;

        // ─── Vie ───
        public const float ProtectionApparition = 1.5f;    // perdue dès qu'on attaque
        public const float SoinParElimination = 25f;
        public const float DegatsMortels = 5000f;          // au-dessus (vide, écraseur) : rien ne protège
        public const float PetitsDegats = 8f;              // en dessous (feu, lave) : pas de parade, n'use pas le bouclier

        // ─── Effets dans la durée ───
        public const float PasEffets = 0.25f;              // brûlure et zones au sol : 4 calculs par seconde, pas un par image
    }
}
