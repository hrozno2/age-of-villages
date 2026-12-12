namespace AgeOfVillages.Sim
{
    /// <summary>The only way to change a match. Player is the issuing player's index.</summary>
    public abstract class Command
    {
        public int Player;
    }

    /// <summary>Queue a building for the player's builder. Def is a building def index.</summary>
    public sealed class PlaceBuilding : Command
    {
        public int Def;
        public TilePos Origin;
    }

    /// <summary>Put a unit def index into a formation board slot; -1 clears it.</summary>
    public sealed class SetBoardSlot : Command
    {
        public int Slot;
        public int UnitDef;
    }

    /// <summary>0..Points.Length-1 targets a capture point; Points.Length the enemy town; Points.Length+1 home (Defend town). See <see cref="Targets"/>.</summary>
    public sealed class SetTarget : Command
    {
        public int TargetId;
    }

    /// <summary>Puts Count of the player's people on a complete building that takes workers (0..its def's workers).</summary>
    public sealed class SetWorkers : Command
    {
        public int BuildingId;
        public int Count;
    }

    /// <summary>
    /// Returns one of the player's complete buildings that take workers to filling itself: clears hand-set, and it
    /// takes the free workers it needs at once, as when it was finished.
    /// </summary>
    public sealed class AutoWorkers : Command
    {
        public int BuildingId;
    }

    /// <summary>
    /// Trades at one of the player's marketplaces: Give is Gold and Get is Wood or Food (buying), or Give is Wood or
    /// Food and Get is Gold (selling). Amounts come from the rules.
    /// </summary>
    public sealed class Trade : Command
    {
        public int MarketId;
        public Resource Give, Get;
    }

    /// <summary>Sets how boldly the player's hero fights: when it retreats, whether it chases and fights under towers.</summary>
    public sealed class SetHeroStance : Command
    {
        public HeroStance Stance;
    }

    /// <summary>Sets what the player's hero goes for: pushing the lane, hunting the enemy hero, taking points or guarding home.</summary>
    public sealed class SetHeroFocus : Command
    {
        public HeroFocus Focus;
    }

    public sealed class Resign : Command
    {
    }
}
