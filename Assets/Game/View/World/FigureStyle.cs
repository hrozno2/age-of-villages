using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>What a figure fights with, which picks its attack motion and its shot effect.</summary>
    public enum Weapon : byte { None, Rifle, Shotgun, Pistol, TwoPistols, Melee, Thrown, Zap, Bite, Flyer, Cannon, Gatling }

    /// <summary>How a figure moves: on two legs, on horseback, on four legs, on wings, or on wheels.</summary>
    public enum Gait : byte { Biped, Rider, Quadruped, Flyer, Wheels }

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
            /// <summary>
            /// Heroes round: degrees the gun arm (both, with two pistols) lifts further when it takes aim, for a gun drawn
            /// hanging at the hip or held low, so it comes up level to fire.
            /// </summary>
            public float Raise;
            /// <summary>Extra degrees the body turns side-on while aiming (a rifle held across the body comes onto the target).</summary>
            public float AimTurn;
            /// <summary>The left hand carries something (a staff, a shield, a keg, a bag): it swings little at a walk.</summary>
            public bool SteadyL;
            /// <summary>The left arm keeps its place in a fight too (it holds a keg on the shoulder, a heavy bag).</summary>
            public bool StillL;
            /// <summary>
            /// The stance while standing idle, in degrees: the body leaning forward (a hunch) or back (a slouch), turned
            /// side-on, and the head bowed. Fades out as the figure walks or takes aim.
            /// </summary>
            public float IdleLean, IdleTurn, IdleNod;
            /// <summary>On wheels: how high and how far ahead the gun's mouth is, against the figure's height, and how far a
            /// shot throws it back (tiles).</summary>
            public float MouthUp, MouthAhead, Recoil;
        }

        public static Style Of(string id)
        {
            id = PlaceholderModels.Figure(id);
            switch (id)
            {
                case "deputy": return new Style { Weapon = Weapon.Shotgun, Gait = Gait.Biped, Stride = 0.95f, AimTurn = 22f };
                case "gunslinger": return new Style { Weapon = Weapon.Pistol, Gait = Gait.Biped, Stride = 1.05f };
                case "rider": return new Style { Weapon = Weapon.Melee, Gait = Gait.Rider, Stride = 1.9f };
                case "sparker": return new Style { Weapon = Weapon.Zap, Gait = Gait.Biped, Stride = 0.95f, AimTurn = 34f };
                // The core game's helpers; anything unknown takes the last line.
                case "medic": case "hawker": case "tonicseller": case PlaceholderModels.ParsonId:
                    return new Style { Weapon = Weapon.Pistol, Gait = Gait.Biped, Stride = 0.95f, SteadyL = true, StillL = true };
                case "brawler": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1f };
                case "longrifle": return new Style { Weapon = Weapon.Rifle, Gait = Gait.Biped, Stride = 1.05f, AimTurn = 8f };
                case "airship": return new Style { Weapon = Weapon.Zap, Gait = Gait.Biped, Stride = 1f }; // lightning from above
                case "ironwagon": return new Style { Weapon = Weapon.Rifle, Gait = Gait.Wheels, Stride = 1f, MouthUp = 0.5f, MouthAhead = 0.53f, Recoil = 0.08f };
                case "gatlingwagon": return new Style { Weapon = Weapon.Gatling, Gait = Gait.Wheels, Stride = 1f, MouthUp = 0.67f, MouthAhead = 0.82f, Recoil = 0.02f };
                case "fieldcannon": return new Style { Weapon = Weapon.Cannon, Gait = Gait.Wheels, Stride = 1f, MouthUp = 0.65f, MouthAhead = 1.07f, Recoil = 0.22f };
                case "ammomule": return new Style { Weapon = Weapon.None, Gait = Gait.Quadruped, Stride = 1f };
                // Heroes round: each hero's stance and how its weapon comes up, matched to how its figure is drawn.
                // The Marshal's rifle is held low across the body and shouldered level to fire.
                case "marshal": return new Style { Weapon = Weapon.Rifle, Gait = Gait.Biped, Stride = 1.5f, AimTurn = 14f, IdleTurn = 10f };
                // The Preacher leans on his staff, head bowed under the hat; the pistol hangs until it is needed.
                case "preacher": return new Style { Weapon = Weapon.Pistol, Gait = Gait.Biped, Stride = 1.4f, Raise = 58f, SteadyL = true, StillL = true, IdleLean = 3f, IdleNod = 9f };
                case "tinkerer": return new Style { Weapon = Weapon.Zap, Gait = Gait.Biped, Stride = 1.15f, IdleLean = 4f, IdleNod = -5f };
                // The Prospector hunches behind his pan, which comes up as a shield in a fight.
                case "prospector": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.35f, ArmUp = true, SteadyL = true, IdleLean = 7f };
                // The Outlaw slouches, hat low, a hand by each holster; the pistols come up and fire in turn.
                case "outlaw": return new Style { Weapon = Weapon.TwoPistols, Gait = Gait.Biped, Stride = 1.55f, Raise = 61f, IdleLean = -5f, IdleTurn = -8f, IdleNod = 11f };
                case "wrangler": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.45f, ArmUp = true, IdleTurn = 8f };
                // The Sapper keeps the keg on his shoulder and throws with the other arm.
                case "sapper": return new Style { Weapon = Weapon.Thrown, Gait = Gait.Biped, Stride = 1.25f, SteadyL = true, StillL = true, IdleLean = 5f };
                case "sawbones": return new Style { Weapon = Weapon.Thrown, Gait = Gait.Biped, Stride = 1.45f, SteadyL = true, StillL = true, IdleLean = -3f, IdleNod = 4f };
                case "drifter": return new Style { Weapon = Weapon.Zap, Gait = Gait.Biped, Stride = 1.45f, IdleLean = 2f, IdleTurn = -6f, IdleNod = 6f };
                case "singer": return new Style { Weapon = Weapon.Pistol, Gait = Gait.Biped, Stride = 1.2f, SteadyL = true, IdleTurn = 12f, IdleNod = -4f };
                case "riverpirate": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.55f, ArmUp = true, IdleLean = -4f, IdleTurn = 8f };
                // The Peacekeeper stands behind the shield and swings the hammer.
                case "peacekeeper": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.35f, ArmUp = true, SteadyL = true, StillL = true };
                case "oathkeeper": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.2f, ArmUp = true, SteadyL = true, StillL = true, IdleLean = -3f, IdleTurn = 8f };
                case "smith": return new Style { Weapon = Weapon.Melee, Gait = Gait.Biped, Stride = 1.15f, ArmUp = true, SteadyL = true, IdleLean = 3f, IdleNod = -4f };
                case "wantedman": return new Style { Weapon = Weapon.Rifle, Gait = Gait.Biped, Stride = 1.5f, AimTurn = 14f, IdleLean = -3f, IdleTurn = 8f };
                case "builder": return new Style { Weapon = Weapon.None, Gait = Gait.Biped, Stride = 0.95f };
                case "coyote": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 0.8f };
                case "grizzly": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 1.0f };
                case "thunderbird": return new Style { Weapon = Weapon.Flyer, Gait = Gait.Flyer, Stride = 2f };
                // Hazards round: the bayou's creatures.
                case "lanterneye": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 0.75f };
                case "mudjaw": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 1.1f };
                case "hollowback": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 1.3f };
                case "redghost": return new Style { Weapon = Weapon.Bite, Gait = Gait.Quadruped, Stride = 2.6f }; // the core game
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
