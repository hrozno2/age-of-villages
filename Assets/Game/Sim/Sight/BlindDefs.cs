using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>How well a bot level remembers and guesses (defs.json "blind.levels").</summary>
    [Serializable]
    public class BlindLevel
    {
        public string id;
        /// <summary>Ticks an enemy hero that went out of sight is still believed to stand near where it was last seen.</summary>
        public int heroTicks;
        /// <summary>How far off, in tiles, the place it believes in may be.</summary>
        public int errorTiles;
        /// <summary>Percent of the time the side thinks of the enemy heroes it cannot see (an ambush, a gank) at all.</summary>
        public int guessPercent;
        /// <summary>Percent of the time it reads a badly hurt hero's leaving as going home.</summary>
        public int readsRetreatPercent;
        /// <summary>Ticks a lane may go unseen before a free hero is sent to look at it; 0: never.</summary>
        public int scoutAfterTicks;
    }

    /// <summary>
    /// Blind bots (defs.json "blind"): in a match with fog the bots, and every hero that acts by itself, know only what
    /// their side sees, is told and remembers. A missing block (or no "sight" block) turns it off.
    /// </summary>
    [Serializable]
    public class BlindRules
    {
        /// <summary>Ticks from one look round to the next (the fog's picture looks every 2).</summary>
        public int lookTicks;
        /// <summary>Ticks between two throws of the guessPercent dice.</summary>
        public int guessEveryTicks;
        /// <summary>No fear of ambushes before this tick; fewest enemy heroes missing for one.</summary>
        public int waryFromTicks, waryMissing;
        /// <summary>A hero past its own front holds back when the heroes that may be near weigh this percent of its own side's there.</summary>
        public int waryPercent;
        /// <summary>How far (milli-tiles) past its own front structure a hero goes without a thought.</summary>
        public int waryPastFront;
        /// <summary>The certainty of a guess: a hero that can have walked this far (milli-tiles) since it was seen is half as likely to be here.</summary>
        public int guessSpread;
        /// <summary>A hero last seen below this percent of its health is thought to go home; ticks it is thought to stay there.</summary>
        public int homeHpPercent, homeTicks;
        /// <summary>A bot does not ride to a big fight when the enemy's living heroes, as it guesses them, weigh this percent of its own.</summary>
        public int holdPercent;
        public List<BlindLevel> levels;

        internal static void Validate(GameDefs d, List<string> errors)
        {
            if (d.sight != null) foreach (var e in SightDefs.Validate(d.sight, d)) errors.Add("sight." + e);
            var r = d.blind;
            if (r == null) return;
            if (d.sight == null) errors.Add("blind needs the sight block");
            if (r.lookTicks < 1 || r.guessEveryTicks < 1 || r.guessSpread < 1) errors.Add("blind.lookTicks, guessEveryTicks and guessSpread must be 1 or more");
            if (r.levels == null || r.levels.Count == 0) { errors.Add("blind.levels is empty"); return; }
            bool normal = false;
            foreach (var l in r.levels)
            {
                normal |= l.id == BotLevels.Normal;
                if (l.heroTicks < 0 || l.errorTiles < 0 || l.scoutAfterTicks < 0) errors.Add("blind.levels '" + l.id + "' has a negative number");
                if (l.guessPercent < 0 || l.guessPercent > 100 || l.readsRetreatPercent < 0 || l.readsRetreatPercent > 100) errors.Add("blind.levels '" + l.id + "' has a percent outside 0..100");
            }
            if (!normal) errors.Add("blind.levels has no '" + BotLevels.Normal + "'");
        }

        /// <summary>The level by id; "normal" for null or an id without one.</summary>
        internal static int LevelIndex(GameDefs d, string id)
        {
            int normal = 0;
            for (int i = 0; i < d.blind.levels.Count; i++)
            {
                if (d.blind.levels[i].id == id) return i;
                if (d.blind.levels[i].id == BotLevels.Normal) normal = i;
            }
            return normal;
        }
    }
}
