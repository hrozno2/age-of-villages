using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The computer's hands. A level gives so many orders a minute (<see cref="BotLevelDef.orders"/>): whenever its hand is
    /// free it looks at everything it would like to do, gives the most important order and forgets the rest. What a person's
    /// town does by itself or in passing (trades, repairs, feasts, who works where) needs no hand.
    /// </summary>
    public sealed partial class BotController
    {
        /// <summary>A big attack is settled this long before it starts.</summary>
        public const int AttackNoticeTicks = 600;

        // The tick its hand is free again, and what kind of order it gave last.
        int nextOrder, lastRank = -1;
        // The trail of the big attack that comes or runs, and since when the enemy stands at one of its towers; -1 for none.
        int attackLane = -1, pushedSince = -1;
        [NotSaved] bool home, attacking;
        [NotSaved] readonly List<Command> wishes = new List<Command>();
        [NotSaved] Command stepped; // the building its build order has just moved past

        /// <summary>The trail of its next big attack, from a minute before it starts until it is over; -1 in quiet times.</summary>
        public int AttackLane { get { return attackLane; } }

        bool HandFree(MatchState s) { return level.orders == 0 || s.Tick >= nextOrder; }

        // Every think, whether its hand is free or not: the clock of the big attacks.
        void WatchClock(MatchState s, GameDefs d)
        {
            if (!Stream.On(s)) return;
            var r = d.houseRules.stream;
            int from = level.attackFromTick > 0 ? level.attackFromTick : r.botAllFromTick, every = level.attackEveryTicks > 0 ? level.attackEveryTicks : r.botAllEveryTicks;
            int since = s.Tick - from, next = since < 0 ? -since : every - since % every;
            attacking = since >= 0 && since % every < r.botAllTicks;
            if (!attacking && next > AttackNoticeTicks) attackLane = -1;
            else if (attackLane < 0) attackLane = Stream.WeakTrail(s, d, player);
        }

        // The trails of its soldier buildings: at its last tower or its hall everybody comes home; in a big attack its share
        // goes down one trail; where the enemy pushes against a tower every other one does. The rest spread out.
        void Trails(MatchState s, GameDefs d, List<Command> output)
        {
            if (!Stream.On(s)) return;
            int pushed = Stream.Pushed(s, d, player, out home);
            pushedSince = pushed < 0 ? -1 : pushedSince < 0 ? s.Tick : pushedSince;
            if (pushed >= 0 && s.Tick - pushedSince < level.answerTicks) { pushed = -1; home = false; } // it has not seen it yet
            int to = home || !attacking ? pushed : attackLane, share = home ? 1 : attacking ? System.Math.Max(1, level.attackShare) : 2, n = 0;
            foreach (int id in StreamOrders.SoldierBuildings(s, player))
            {
                int want = to >= 0 && n % share == 0 ? to : Stream.TurnLane(s, player, n);
                n++;
                if (Stream.LaneOf(s, id) != want) output.Add(new SetBuildingLane { Player = player, BuildingId = id, Lane = want });
            }
        }

        // How much an order matters: the lower, the sooner.
        int Rank(Command c)
        {
            if (c is SetBuildingLane) return home ? 0 : attacking ? 2 : 6;
            if (c is PickBuild || c is PickBranch || c is PickPerk) return 1;
            if (c is BuyHallTier) return 3;
            if (c is PlaceBuilding) return 4;
            return c is BuyLevel || c is BuyUpgrade || c is UpgradeTower || c is BuyTownWall || c is UpgradeTownWall || c is StartResearch ? 5 : 6;
        }

        // Of everything it would like to do now it orders one thing. Buildings, upgrades and the rest take turns. All its
        // buildings onto a trail are one order, as they are one button for a person.
        void OrderOne(MatchState s, GameDefs d, List<Command> output)
        {
            wishes.RemoveAll(c => c is BuyHallTier ? !BotLevelDef.Buys(level.topHall, TownTech.HallTier(s, player) + 1)
                : c is BuyLevel up && !BotLevelDef.Buys(level.topLevel, TownTech.Level(s, TownTech.Find(s, up.BuildingId)) + 1));
            Command first = null;
            int best = int.MaxValue;
            foreach (var c in wishes)
            {
                int rank = Rank(c);
                if (rank == lastRank && rank > 3) rank += 10;
                if (rank < best) { best = rank; first = c; }
            }
            if (first == null) return;
            foreach (var c in wishes) if (c == first || (c is SetBuildingLane && first is SetBuildingLane)) output.Add(c);
            if (stepped != null && stepped != first) step--; // its turn comes again
            lastRank = Rank(first);
            nextOrder = s.Tick + 600 / level.orders;
        }

        // Whether the level has another soldier building now; anything else it always may.
        bool MayBuild(MatchState s, GameDefs d, int def)
        {
            var from = level.soldierTicks;
            if (from == null || from.Count == 0 || !BotLevels.IsSoldierBuilding(d, def)) return true;
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && BotLevels.IsSoldierBuilding(d, b.Def)) n++;
            return n < from.Count && s.Tick >= from[n];
        }

        // What stays in stock for the next Town Hall level, if the level goes there.
        TechPrice ForHall(MatchState s, GameDefs d)
        {
            return BotLevelDef.Buys(level.topHall, TownTech.HallTier(s, player) + 1) ? BotGathering.Saving(s, d, player) : new TechPrice();
        }
    }
}
