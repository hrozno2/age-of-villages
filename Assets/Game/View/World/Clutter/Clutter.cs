using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The things people left standing about: each is one small model (PlaceholderModels.Clutter).</summary>
    public enum Clutter : byte
    {
        // Goods and tools, one tile or less.
        Barrel, BarrelDown, Barrels, Crate, Crates, Bottles, Sacks, Planks, ChopBlock, Sawhorse, HitchPost, Trough, Barrow,
        Wheel, Hay, Ore, Coal, Anvil, Scrap, Spool, Basket, MilkCans, Bucket, Bench, Coffin, Notice, Target, Stump, Graves,
        // Long things over two tiles.
        Lumber, Logs, Firewood, Cart, Fence, WashLine, TiedHorse,
        // Small growth and stones; they cast no shadow.
        Weeds, Pebbles,
        // Out in the wild.
        BrokenWagon, Skeleton, Signpost, ColdFire, OldFence, Grave, Strewn, TornTent, LostWheel,
    }

    /// <summary>One thing left on the ground.</summary>
    public struct ClutterPiece
    {
        public Clutter Kind;
        /// <summary>Where it stands (map x, z).</summary>
        public Vector2 At;
        public float Yaw, Pitch, Roll, Scale;
        public int Seed;

        public bool Small { get { return Kind == Clutter.Weeds || Kind == Clutter.Pebbles; } }

        /// <summary>How far it reaches from its middle, in tiles; for long things, across.</summary>
        public float Radius { get { return RadiusOf(Kind) * Scale; } }

        public static float RadiusOf(Clutter k)
        {
            switch (k)
            {
                case Clutter.Barrel: case Clutter.Bucket: case Clutter.Stump: return 0.15f;
                case Clutter.Crate: case Clutter.Bottles: case Clutter.Basket: case Clutter.MilkCans: case Clutter.BarrelDown: case Clutter.ChopBlock: return 0.2f;
                case Clutter.Weeds: case Clutter.Pebbles: return 0.1f;
                case Clutter.HitchPost: case Clutter.Trough: case Clutter.Barrow: case Clutter.Coffin: case Clutter.Bench: case Clutter.Planks: return 0.34f;
                default: return 0.28f;
            }
        }
    }
}
