using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Wood-burning generators. Rebuilt from scratch every tick: a complete, staffed generator whose owner has wood
    /// burns it and powers every complete building of that owner within powerRadius tiles of its footprint.
    /// </summary>
    public static class PowerSystem
    {
        const int TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            var running = new List<Building>();
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                b.Powered = false;
                var def = d.buildings[b.Def];
                if (def.powerRadius <= 0 || !b.Complete || b.Workers <= 0) continue;
                if (b.Owner < 0 || b.Owner >= s.Players.Length) continue;

                var owner = s.Players[b.Owner];
                if (owner.Wood <= 0) continue;
                Burn(owner, def, b);
                running.Add(b);
            }
            if (running.Count == 0) return;

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!b.Complete) continue;
                var def = d.buildings[b.Def];
                for (int g = 0; g < running.Count && !b.Powered; g++)
                {
                    var gen = running[g];
                    if (gen.Owner != b.Owner) continue;
                    var genDef = d.buildings[gen.Def];
                    // Tiles between the two footprints along each axis; at most powerRadius on both means in range.
                    int gapX = Modifiers.Gap(b.Origin.X, def.width, gen.Origin.X, genDef.width);
                    int gapY = Modifiers.Gap(b.Origin.Y, def.height, gen.Origin.Y, genDef.height);
                    b.Powered = gapX <= genDef.powerRadius && gapY <= genDef.powerRadius;
                }
            }
        }

        // woodBurnPerMinute * 1000 / 600 milli-wood per tick, carrying the remainder; wood never goes below 0.
        static void Burn(PlayerState owner, BuildingDef def, Building b)
        {
            int numerator = def.woodBurnPerMinute * 1000 + b.BurnRemainder;
            int whole = numerator / TicksPerMinute;
            b.BurnRemainder = numerator % TicksPerMinute;
            owner.Wood = owner.Wood > whole ? owner.Wood - whole : 0;
        }
    }
}
