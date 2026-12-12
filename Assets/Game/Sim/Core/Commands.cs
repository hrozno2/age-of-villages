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

    /// <summary>0..Points.Length-1 targets a capture point; Points.Length targets the enemy town.</summary>
    public sealed class SetTarget : Command
    {
        public int TargetId;
    }

    public sealed class Resign : Command
    {
    }
}
