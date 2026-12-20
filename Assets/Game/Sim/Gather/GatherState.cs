using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    public enum HaulerState : byte { Loading, ToDrop, ToCamp, Down }

    /// <summary>
    /// One hauler: a camp's worker made visible. It fills a load at its camp, walks it to the nearest drop-off and
    /// walks back. It never fights; an enemy that hits it knocks it down (the load is lost) for gather.downTicks.
    /// </summary>
    public sealed class Hauler
    {
        public int Id, Owner;
        /// <summary>Building id of its camp.</summary>
        public int CampId;
        /// <summary>Building id of the drop-off it walks to while it carries; 0 otherwise.</summary>
        public int DropId;
        /// <summary>Milli-units carried.</summary>
        public int Carry;
        /// <summary>Ticks left loading, or out of work.</summary>
        public int Timer;
        public Resource Kind;
        public Vec2i Pos;
        public HaulerState State;
        /// <summary>Land round: 1 + the map tile of the tree it goes to or cuts at; 0 for none.</summary>
        public int Tree;
    }

    /// <summary>The gathering round's mutable state; every field is in <see cref="GatherSystem.Checksum"/>.</summary>
    public sealed class GatherState
    {
        public List<Hauler> Haulers = new List<Hauler>();
        public int NextHaulerId = 1;
        /// <summary>Milli-units handed in, per player and resource: index player * 3 + (Resource - 1).</summary>
        public int[] Delivered = new int[6];
        /// <summary>Per player: loads handed in, and loads dropped because a hauler was hit.</summary>
        public int[] Loads = new int[2], Drops = new int[2];
    }
}
