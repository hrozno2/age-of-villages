namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What finished items do beyond their stats (ShopItemDef.effect). The fight calls these at fixed moments; each does
    /// nothing until an item with that effect is carried.
    /// </summary>
    public static class StreamItemEffects
    {
        /// <summary>An attack lands on a unit, before resists: returns the damage it does (on-hit extras, first strikes).</summary>
        public static int OnAttack(MatchState s, GameDefs d, Unit by, Unit target, int damage) { return damage; }

        /// <summary>An ability is about to hit this unit: true when a spell shield eats it.</summary>
        public static bool Blocks(MatchState s, GameDefs d, Unit by, Unit target) { return false; }

        /// <summary>Damage after resists is about to come off a unit (by may be null: a tower, weather): returns what still lands (reflects, shields when low, untouchable).</summary>
        public static int OnDamaged(MatchState s, GameDefs d, Unit by, Unit target, int damage, DamageKind kind) { return damage; }

        /// <summary>Healing about to reach a unit: returns what is left of it (anti-heal).</summary>
        public static int OnHeal(MatchState s, GameDefs d, Unit target, int heal) { return heal; }

        /// <summary>True while nobody can target or hurt this unit (stasis); it cannot act either.</summary>
        public static bool Untouchable(MatchState s, GameDefs d, Unit u) { return false; }

        /// <summary>Every tick: the effects' own clocks.</summary>
        internal static void Step(MatchState s, GameDefs d) { }
    }
}
