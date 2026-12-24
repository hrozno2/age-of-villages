using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // What the Glacians, Ancient Elves and Hag Covens share in the core game: their numbers and words
    // (houseRules.stream.deep), their state (HouseRuleState.Deep) and the cold.

    /// <summary>houseRules.stream.deep.</summary>
    [Serializable]
    public class DeepRules
    {
        public GalleryNumbers gallery;
        public GridNumbers grid;
        public CovenNumbers covens;
        /// <summary>Cold: ticks a hit slows for, and by how many percent.</summary>
        public int chillTicks, chillPercent;
    }

    /// <summary>One town's part of the match state (see StreamGlacians and StreamHags).</summary>
    public sealed class DeepSide
    {
        /// <summary>The gallery: its trail, its mouth's building id (0: none), the ticks it stays open, the wait for the next, the tick those under the ice come up, and they themselves.</summary>
        public int Lane, Mouth, OpenLeft, Wait, UpAt;
        public List<Unit> Under = new List<Unit>();
        /// <summary>The two bargains on offer (-1 none), the one struck and not yet paid off (-1 none) and the tick its time counts from (later than the strike with a Slow Candle).</summary>
        public int OfferA = -1, OfferB = -1, Deal = -1, DealTick;
        /// <summary>Points toward the next enemy soldier that gets up on this side (BoardOption.turnPoints).</summary>
        public int TurnPoints;
        /// <summary>For the reports: mouths opened, sparks jumped or bargains struck; and mouths razed.</summary>
        public int Uses, Razed;
    }

    /// <summary>A spark's jump or a soldier's, for the view only.</summary>
    public struct Zap
    {
        public int Tick;
        public Vec2i From, To;
    }

    public sealed class DeepState
    {
        /// <summary>Per player; empty in a match without any of the three.</summary>
        public DeepSide[] Sides = new DeepSide[0];
        [NotSaved] public List<Zap> Zaps = new List<Zap>();
    }

    public static class StreamDeep
    {
        public static DeepRules Rules(GameDefs d) { return d.houseRules.stream.deep; }

        /// <summary>The player's part if it plays this people, else null.</summary>
        public static DeepSide Side(MatchState s, GameDefs d, int player, string race)
        {
            var sides = s.HouseRules.Deep.Sides;
            return player >= 0 && player < sides.Length && StreamRaces.Is(s, d, player, race) ? sides[player] : null;
        }

        /// <summary>Called at the end of CreateState: the old game's galleries, spires and ledger stay shut in the core game.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            if (!Stream.On(s)) return;
            s.Galleries = new GalleryState();
            s.Lattice = new LatticeState();
            s.Bargains = new BargainState();
            for (int p = 0; p < s.Peoples.Kind.Length; p++) if (s.Peoples.Kind[p] == (int)PeopleKind.Supply) s.Peoples.Kind[p] = (int)PeopleKind.None; // no Freight Depot either
            int n = s.Players.Length;
            bool any = false;
            for (int p = 0; p < n; p++) any |= StreamRaces.Is(s, d, p, StreamRaces.Glacian) || StreamRaces.Is(s, d, p, StreamRaces.AncientElf) || StreamRaces.Is(s, d, p, StreamRaces.Hag);
            if (!any) return;
            s.HouseRules.Deep.Sides = new DeepSide[n];
            for (int p = 0; p < n; p++) s.HouseRules.Deep.Sides[p] = new DeepSide();
        }

        internal static void Step(MatchState s)
        {
            var zaps = s.HouseRules.Deep.Zaps;
            while (zaps.Count > 0 && zaps[0].Tick < s.Tick - 10) zaps.RemoveAt(0); // the oldest is the first
        }

        /// <summary>A soldier's hit landed on this unit: the cold in it, and a spark that jumps on.</summary>
        internal static void Struck(MatchState s, GameDefs d, Unit by, int target, int damage, int[] unitDamage)
        {
            if (by.IsHero || s.HouseRules.Deep.Sides.Length == 0) return;
            if (BuildBoard.Sum(s, d, by.Owner, o => o.chill) > 0) Chill(s, d, s.Units[target]);
            if (by.Sparks > 0 && StreamAncients.Jump(s, d, by, target, damage, unitDamage)) by.Sparks--;
        }

        /// <summary>A tower's shot landed on this unit.</summary>
        internal static void TowerStruck(MatchState s, GameDefs d, Building tower, Unit target)
        {
            if (s.HouseRules.Deep.Sides.Length > 0 && BuildBoard.Sum(s, d, tower.Owner, o => o.towerChill) > 0) Chill(s, d, target);
        }

        static void Chill(MatchState s, GameDefs d, Unit u) { StreamItemEffects.Mark(s, u, ItemMarkKind.Slow, Rules(d).chillPercent, Rules(d).chillTicks); }

        /// <summary>The soldier's def with its town's quicker march in its speed (Lamplit Road).</summary>
        internal static UnitDef March(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            if (u.IsHero || s.HouseRules.Deep.Sides.Length == 0) return def;
            int percent = BuildBoard.Sum(s, d, u.Owner, o => o.marchPercent);
            return percent == 0 ? def : Signatures.AtSpeed(s, def, def.speed * (100 + percent) / 100);
        }

        /// <summary>An enemy soldier fell: with Steal Soldiers some get up in the covens' town.</summary>
        internal static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            var sides = s.HouseRules.Deep.Sides;
            for (int p = 0; p < sides.Length; p++)
            {
                if (p == dead.Owner) s.Players[p].Gold += BuildBoard.Sum(s, d, p, o => o.fallGold) * 1000;
                if (!Sides.Hostile(s, p, dead.Owner)) continue;
                sides[p].TurnPoints += BuildBoard.Sum(s, d, p, o => o.turnPoints);
                if (sides[p].TurnPoints < 100) continue;
                sides[p].TurnPoints -= 100;
                s.HouseRules.BoardRevivals.Add(new Revival { Owner = p, Unit = dead.Def });
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var sides = s.HouseRules.Deep.Sides;
            if (sides.Length == 0) return;
            foreach (var x in sides)
            {
                h.Add(x.Lane); h.Add(x.Mouth); h.Add(x.OpenLeft); h.Add(x.Wait); h.Add(x.UpAt); h.Add(x.Under.Count);
                foreach (var u in x.Under) { h.Add(u.Id); h.Add(u.Hp); }
                h.Add(x.OfferA); h.Add(x.OfferB); h.Add(x.Deal); h.Add(x.DealTick); h.Add(x.TurnPoints); h.Add(x.Uses); h.Add(x.Razed);
            }
            foreach (var u in s.Units) h.Add(u.Sparks);
            foreach (var shield in s.Lattice.Shields) { h.Add(shield.UnitId); h.Add(shield.Hp); }
        }

        public static void Validate(GameDefs d, List<string> errors)
        {
            var r = Rules(d);
            if (r == null || r.gallery == null || string.IsNullOrEmpty(r.gallery.race)) return;
            const string at = "houseRules.stream.deep";
            var g = r.gallery;
            if (g.openTicks < 1 || g.waitTicks < 0 || g.warnTicks < 1 || g.travelTicks < g.warnTicks || g.dazeTicks < 0 || g.stopTiles < 1 || d.galleries == null) errors.Add(at + ".gallery: openTicks, warnTicks and stopTiles at least 1, travelTicks no less than warnTicks, and the galleries block for the mouth");
            if (r.grid == null || r.grid.gapTiles < 0 || r.grid.sparkMost < 1 || r.grid.sparkReach < 1 || r.grid.sparkPercent < 1) errors.Add(at + ".grid: sparkMost, sparkReach and sparkPercent must be at least 1");
            if (r.chillTicks < 1 || r.chillPercent < 1 || r.chillPercent > 100) errors.Add(at + ": chillTicks at least 1, chillPercent 1 to 100");
            var c = r.covens;
            if (c == null || c.bargains == null || c.bargains.Count < 2 || c.firstTick < 0 || c.everyTicks < 1) { errors.Add(at + ".covens: at least 2 bargains and everyTicks of 1"); return; }
            foreach (var b in c.bargains)
                if (string.IsNullOrEmpty(b.name) || string.IsNullOrEmpty(b.now) || string.IsNullOrEmpty(b.later) || b.laterTicks < 1 || (b.soldiers > 0 && DefIndex.Unit(d, b.soldier) < 0))
                    errors.Add(at + ".covens.bargains '" + b.id + "' needs a name, both texts, laterTicks and a soldier the game knows");
        }
    }
}
