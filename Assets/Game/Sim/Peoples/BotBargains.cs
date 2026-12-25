using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Hag Covens: how the bot plays the Bargain. It ranks what its ledger offers (bargains.list botRank, more when its
    /// hero team's focus is one the Bargain suits) and signs the best it may take. It never takes a price its carry would
    /// pay: a price on the whole team's heroes is refused, and a hero's own Bargain goes to another hero, by
    /// bargains.botSigners. It turns water black under its fighters by an enemy tower, or under a crowd of enemies at
    /// its house, and calls in whoever it can. It keeps no memory.
    /// </summary>
    public static class BotBargains
    {
        const int SlowEvery = 50;

        public static void Think(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (d.bargains == null || !Bargains.Plays(s, player)) return;
            if (Bargains.CheckCall(s, d, player) == BargainResult.Ok) output.Add(new CallIn { Player = player });
            if (s.Tick % SlowEvery != 0) return;
            Sign(s, d, player, output);
            Water(s, d, player, output);
        }

        static void Sign(MatchState s, GameDefs d, int player, List<Command> output)
        {
            int best = -1, bestRank = 0, hero = -1;
            for (int k = 0; k < d.bargains.offers; k++)
            {
                int i = Bargains.Offered(s, d, player, k);
                if (i < 0) continue;
                int rank = Rank(s, d, player, i);
                if (rank <= bestRank) continue;
                int signer = -1;
                if (d.bargains.list[i].needsHero && (signer = Signer(s, d, player)) < 0) continue;
                if (Bargains.CheckSign(s, d, player, i, signer) != BargainResult.Ok) continue;
                best = i; bestRank = rank; hero = signer;
            }
            if (best >= 0) output.Add(new SignBargain { Player = player, Bargain = best, Hero = hero });
        }

        /// <summary>How much the bot wants the Bargain for its hero team; 0 for never.</summary>
        public static int Rank(MatchState s, GameDefs d, int player, int bargain)
        {
            var b = d.bargains.list[bargain];
            if (b.botRank <= 0 || PricesTheTeam(b)) return 0;
            var focus = TeamComps.FocusOf(s, d, player);
            return b.botRank + (focus != null && b.botFocuses != null && b.botFocuses.Contains(focus.id) ? d.bargains.botFocusBonus : 0);
        }

        /// <summary>Whether every hero of the team, its carry too, would pay for it.</summary>
        public static bool PricesTheTeam(BargainDef b)
        {
            return !b.needsHero && (b.heroDamagePercent < 0 || b.heroBleedPercent > 0 || b.heroXpPercent < 0 || b.heroRespawnPercent > 0);
        }

        /// <summary>The team slot of the hero the bot's carry is: the one whose role is "carry", else the one whose own blow is hardest.</summary>
        public static int Carry(MatchState s, GameDefs d, int player)
        {
            int best = -1, most = -1;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                if (h == null || d.heroes == null || h.Def >= d.heroes.Count) continue;
                var def = d.heroes[h.Def];
                if (def.role == "carry") return slot;
                if (def.unit.damage > most) { most = def.unit.damage; best = slot; }
            }
            return best;
        }

        /// <summary>The team slot of the hero the bot lets sign a hero's Bargain, or -1: never the carry, nor one already bound.</summary>
        public static int Signer(MatchState s, GameDefs d, int player)
        {
            int carry = Carry(s, d, player);
            var roles = d.bargains.botSigners;
            for (int r = 0; roles != null && r < roles.Count; r++)
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var h = Teams.At(s, player, slot);
                    if (slot != carry && h != null && h.Def < d.heroes.Count && d.heroes[h.Def].role == roles[r] && !Bound(s, player, slot)) return slot;
                }
            return -1;
        }

        static bool Bound(MatchState s, int player, int slot)
        {
            var list = s.Bargains.Signed;
            for (int i = 0; i < list.Count; i++) if (list[i].Owner == player && list[i].Hero == slot) return true;
            return false;
        }

        static void Water(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var r = d.bargains;
            if (Bargains.WaterTicksLeft(s, player) > 0 || s.Players[player].Gold < (r.blackWaterCostGold + r.botReserveGold) * 1000) return;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.Owner == Camps.Neutral) continue;
                bool mine = u.Owner == player;
                if (!mine && !Sides.Hostile(s, u.Owner, player)) continue; // an ally's people are neither
                // Own fighters under an enemy tower's eye: hide them. Enemies: bog them down, by its own house.
                if (mine ? !UnderTower(s, d, player, u.Pos) : !Placement.InZone(s, d, player, new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile))) continue;
                var at = new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile);
                if (Around(s, u) < r.botPoolUnits || Bargains.CheckWater(s, d, player, at) != BargainResult.Ok) continue;
                output.Add(new BlackWater { Player = player, At = at });
                return;
            }
        }

        static bool UnderTower(MatchState s, GameDefs d, int player, Vec2i at)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || !b.Complete || !Sides.Hostile(s, b.Owner, player)) continue;
                var def = d.buildings[b.Def];
                if (def.towerDamage > 0 && Geo.DistSq(MovementSystem.NearestPoint(d, b, at), at) <= (long)def.towerRange * def.towerRange) return true;
            }
            return false;
        }

        // Units of the same side within three tiles of it, itself counted.
        static int Around(MatchState s, Unit u)
        {
            int n = 0;
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].Owner == u.Owner && s.Units[i].Hp > 0 && Geo.DistSq(s.Units[i].Pos, u.Pos) <= 9L * Geo.Tile * Geo.Tile) n++;
            return n;
        }
    }

    public sealed partial class BotController
    {
        // Hag Covens: one Ledger House, once the town trains fighters. True when it placed it.
        bool LedgerBuild(MatchState s, GameDefs d, List<Command> output)
        {
            if (!UsesPeoples || !Bargains.Plays(s, player)) return false;
            int def = Bargains.LedgerDef(s, d);
            if (def < 0 || s.Tick < d.bargains.botLedgerFromTicks || s.Builders[player].Queue.Count > 0 || !MaySite(s, def) || Bargains.HasLedger(s, d, player)) return false;
            bool trains = false;
            for (int i = 0; i < s.Buildings.Count && !trains; i++)
                trains = s.Buildings[i].Owner == player && s.Buildings[i].Complete && SupplyLine.IsTraining(d, s.Buildings[i].Def);
            if (!trains) return false;
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold, out int stone);
            var p = s.Players[player];
            if (p.Wood < wood * 1000L || p.Gold < gold * 1000L || p.Stone < stone * 1000L) return false;
            if (!FindSite(s, d, def, out TilePos at)) { noSiteVersion[def] = s.Occupancy.Version; return false; }
            output.Add(new PlaceBuilding { Player = player, Def = def, Origin = at });
            return true;
        }
    }
}
