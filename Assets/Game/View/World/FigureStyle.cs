using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>What a figure fights with, which picks its attack motion and its shot effect.</summary>
    public enum Weapon : byte { None, Rifle, Shotgun, Pistol, TwoPistols, Melee, Thrown, Zap, Bite, Flyer }

    /// <summary>How a figure moves: on two legs, on horseback, on four legs, or on wings.</summary>
    public enum Gait : byte { Biped, Rider, Quadruped, Flyer }

    /// <summary>
    /// The look and motion of each figure type: weapon, gait, and the length of one full stride (world units), so
    /// feet keep pace with the ground. Also the graphics level the figures are drawn at: Low draws every figure as one
    /// mesh with no secondary motion and fewer particles, Medium adds the jointed limbs, High adds breathing, looking
    /// about and leaning into turns.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FigureStyle
    {
        public struct Style
        {
            public Weapon Weapon;
            public Gait Gait;
            public float Stride;
            /// <summary>The weapon arm is drawn raised (a pickaxe over the shoulder, a lariat overhead).</summary>
            public bool ArmUp;
        }

        public static Style Of(string id)
        {
            switch (id)
            {
                case "deputy": return new Style { Weapon = Weapon.Shotgun, Gait = Gait.Biped, Stride = 0.95f };
                case "gunslinger": return new Style { Weapon = Weapon.Pistol, Gait = Gait.Biped, Stride = 1.05f };
                case "rider": return new Style { Weapon = Weapon.Melee, Gait = Gait.Rider, Stride = 1.9f };
                case "sparker": return new Style { Weapon = Weapon.Zap, Gait = Gait.Biped, Stride = 0.95f };
                case "marshal": return new Style { Weapon = Weapon.Rifle, Gait = Gait.Biped, Stride = 1.5f };
                case "preacher": return new Style { Weapon = Weapon.Pistol, Gait = Gait.Biped, Stride = 1.4f };
                case "tinkerer": return new Style { Weapon = Weapon.Zap, Gait = Gait.Biped, Stride = 1.15f };
                case "prospector": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.35f, ArmUp = true };
                case "outlaw": return new Style { Weapon = Weapon.TwoPistols, Gait = Gait.Biped, Stride = 1.55f };
                case "wrangler": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.45f, ArmUp = true };
                case "sapper": return new Style { Weapon = Weapon.Thrown, Gait = Gait.Biped, Stride = 1.25f };
                case "sawbones": return new Style { Weapon = Weapon.Thrown, Gait = Gait.Biped, Stride = 1.45f };
                case "builder": return new Style { Weapon = Weapon.None, Gait = Gait.Biped, Stride = 0.95f };
                case "coyote": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 0.8f };
                case "grizzly": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 1.0f };
                case "thunderbird": return new Style { Weapon = Weapon.Flyer, Gait = Gait.Flyer, Stride = 2f };
                default: return new Style { Weapon = Weapon.Rifle, Gait = Gait.Biped, Stride = 1f };
            }
        }

        public static bool IsRanged(Weapon w) { return w != Weapon.Melee && w != Weapon.Bite && w != Weapon.None; }

        /// <summary>Set by tests to draw at a fixed level; null follows the player's graphics setting.</summary>
        public static GraphicsQuality.Level? LevelOverride;

        static int readFrame = -1000;
        static GraphicsQuality.Level level = GraphicsQuality.Level.High;

        /// <summary>The level figures are drawn at (re-read from the settings about once a second).</summary>
        public static GraphicsQuality.Level Level
        {
            get
            {
                if (LevelOverride.HasValue) return LevelOverride.Value;
                if (Time.frameCount - readFrame > 60 || Time.frameCount < readFrame)
                {
                    readFrame = Time.frameCount;
                    level = GraphicsQuality.Current;
                }
                return level;
            }
        }

        public static bool Low { get { return Level == GraphicsQuality.Level.Low; } }
        public static bool High { get { return Level == GraphicsQuality.Level.High; } }
    }
}
