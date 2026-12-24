using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>A buff the Hero Shop brews for one hero out of what a kind of monster leaves.</summary>
    [Serializable]
    public class StreamBrew
    {
        /// <summary>The ingredient's name, and the camp kinds that leave it.</summary>
        public string name, text, ingredient;
        public List<string> from;
        public int ticks, lastTicks, damagePercent, armorPercent;
    }

    /// <summary>The one legendary item of a match.</summary>
    [Serializable]
    public class StreamLegend
    {
        public string name, text;
        public int ticks, heroLevel, damagePercent, armorPercent;
    }

    /// <summary>Brews the buff for the hero in this team slot.</summary>
    public sealed class BrewBuff : Command
    {
        public int Brew, Hero;
    }

    /// <summary>Forges the match's legendary item for the hero in this team slot.</summary>
    public sealed class ForgeLegend : Command
    {
        public int Hero;
    }

    public enum SpoilResult : byte { Ok, None, Busy, NoShop, NoHero, HasBuff, HeroTooYoung }

    /// <summary>What a town has won from the monsters.</summary>
    public sealed class SpoilSide
    {
        /// <summary>Per brew: ingredients in stock.</summary>
        public List<int> Stock = new List<int>();
        /// <summary>What is brewing (-1 nothing), for which team slot, and the ticks left.</summary>
        public int Brew = -1, BrewFor, BrewTicks;
        /// <summary>The legend: won and not yet forged, the team slot it is forged for (-1 none), the ticks left, and who wears it (-1 nobody).</summary>
        public bool LegendWon;
        public int LegendFor = -1, LegendTicks, LegendHero = -1;
    }

    /// <summary>
    /// The core game's monsters and what they leave: camps leave ingredients for buffs, one a hero at a time and only for
    /// a while; the Tombstone Flyer leaves the rarest; the Red Ghost comes once a match and leaves the one legendary item.
    /// </summary>
    public static class StreamSpoils
    {
        static StreamRules Rules(GameDefs d) { return d.houseRules.stream; }

        static int KindOf(GameDefs d, string id)
        {
            for (int i = 0; i < d.lane.campKinds.Count; i++) if (d.lane.campKinds[i].id == id) return i;
            return -1;
        }

        internal static void Extend(GameDefs d)
        {
            var r = Rules(d);
            foreach (var u in r.monsterUnits) if (!d.lane.campUnits.Exists(x => x.id == u.id)) d.lane.campUnits.Add(u);
            foreach (var k in r.monsters) if (KindOf(d, k.id) < 0) d.lane.campKinds.Add(k);
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            st.Spoils = new SpoilSide[s.Players.Length];
            for (int p = 0; p < st.Spoils.Length; p++) st.Spoils[p] = new SpoilSide { Stock = new List<int>(new int[Rules(d).brews.Count]) };
            st.HeroHelp = new int[s.Heroes.Length]; st.BuffOf = new int[s.Heroes.Length]; st.BuffTicks = new int[s.Heroes.Length];
            for (int i = 0; i < st.BuffOf.Length; i++) st.BuffOf[i] = -1;
            if (s.Lane == null || s.Lane.Camps == null) return;
            int dragon = KindOf(d, Rules(d).dragon);
            foreach (var c in s.Lane.Camps)
            {
                if (!d.lane.campKinds[c.Kind].boss) continue;
                c.Kind = dragon;
                c.RespawnTicks = d.lane.campKinds[dragon].firstSpawnTicks;
            }
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            var st = s.HouseRules;
            for (int i = 0; i < st.BuffTicks.Length; i++) if (st.BuffTicks[i] > 0 && --st.BuffTicks[i] == 0) st.BuffOf[i] = -1;
            // Once a match the great monster takes the dragon's place, as soon as that is free.
            if (!st.GhostCame && s.Tick >= r.ghostTick && s.Lane != null && s.Lane.Camps != null)
                foreach (var c in s.Lane.Camps)
                {
                    if (!d.lane.campKinds[c.Kind].boss || c.Up) continue;
                    c.Kind = KindOf(d, r.ghost);
                    c.RespawnTicks = 1;
                    st.GhostCame = true;
                    break;
                }
            for (int p = 0; p < st.Spoils.Length; p++)
            {
                var side = st.Spoils[p];
                if (side.Brew >= 0 && --side.BrewTicks <= 0)
                {
                    var h = Teams.At(s, p, side.BrewFor);
                    if (h != null) { st.BuffOf[h.Index] = side.Brew; st.BuffTicks[h.Index] = r.brews[side.Brew].lastTicks; }
                    side.Brew = -1;
                }
                if (side.LegendFor >= 0 && --side.LegendTicks <= 0) { side.LegendHero = side.LegendFor; side.LegendFor = -1; }
            }
        }

        /// <summary>The great monster (its camp kind) that stands in this boss camp or rises there next, and in how many ticks:
        /// the Red Ghost takes the empty camp at its own time, however long the Flyer would still be away.</summary>
        public static int NextMonster(MatchState s, GameDefs d, int camp, out int ticks)
        {
            var c = s.Lane.Camps[camp];
            ticks = c.RespawnTicks;
            if (c.Up || !Stream.On(s) || s.HouseRules.GhostCame) return c.Kind;
            int ghost = Math.Max(1, Rules(d).ghostTick - s.Tick);
            if (ghost >= ticks) return c.Kind;
            ticks = ghost;
            return KindOf(d, Rules(d).ghost);
        }

        /// <summary>A camp was cleared by this side.</summary>
        public static void Cleared(MatchState s, GameDefs d, int side, Camp camp)
        {
            var r = Rules(d);
            string id = d.lane.campKinds[camp.Kind].id;
            for (int b = 0; b < r.brews.Count; b++) if (r.brews[b].from.Contains(id)) s.HouseRules.Spoils[side].Stock[b]++;
            if (id != r.ghost) return;
            s.HouseRules.Spoils[side].LegendWon = true;
            camp.Kind = KindOf(d, r.dragon);
            camp.RespawnTicks = d.lane.campKinds[camp.Kind].respawnTicks;
        }

        public static SpoilResult CheckBrew(MatchState s, GameDefs d, int player, int brew, int slot)
        {
            if (!Stream.On(s) || player < 0 || player >= s.HouseRules.Spoils.Length || brew < 0 || brew >= Rules(d).brews.Count) return SpoilResult.None;
            var side = s.HouseRules.Spoils[player];
            if (side.Stock[brew] < 1) return SpoilResult.None;
            if (side.Brew >= 0) return SpoilResult.Busy;
            if (ShopSystem.BuildingOf(s, player) == null) return SpoilResult.NoShop;
            var h = Teams.At(s, player, slot);
            if (h == null) return SpoilResult.NoHero;
            return s.HouseRules.BuffOf[h.Index] >= 0 ? SpoilResult.HasBuff : SpoilResult.Ok;
        }

        public static SpoilResult CheckLegend(MatchState s, GameDefs d, int player, int slot)
        {
            if (!Stream.On(s) || player < 0 || player >= s.HouseRules.Spoils.Length || !s.HouseRules.Spoils[player].LegendWon) return SpoilResult.None;
            if (ShopSystem.BuildingOf(s, player) == null) return SpoilResult.NoShop;
            var h = Teams.At(s, player, slot);
            if (h == null) return SpoilResult.NoHero;
            return h.Level < Rules(d).legend.heroLevel ? SpoilResult.HeroTooYoung : SpoilResult.Ok;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (c is BrewBuff b)
            {
                if (CheckBrew(s, d, b.Player, b.Brew, b.Hero) != SpoilResult.Ok) return true;
                var side = s.HouseRules.Spoils[b.Player];
                side.Stock[b.Brew]--;
                side.Brew = b.Brew; side.BrewFor = b.Hero; side.BrewTicks = Rules(d).brews[b.Brew].ticks;
                return true;
            }
            if (!(c is ForgeLegend f)) return false;
            if (CheckLegend(s, d, f.Player, f.Hero) != SpoilResult.Ok) return true;
            var won = s.HouseRules.Spoils[f.Player];
            won.LegendWon = false; won.LegendFor = f.Hero; won.LegendTicks = Rules(d).legend.ticks;
            return true;
        }

        /// <summary>Whether this hero wears the legendary item.</summary>
        public static bool Wears(MatchState s, HeroState h) { return Stream.On(s) && s.HouseRules.Spoils[h.Owner].LegendHero == h.Slot; }

        /// <summary>A hero's damage with the soldiers beside it, its buff and the legendary item.</summary>
        internal static int Damage(MatchState s, GameDefs d, Unit u, int damage)
        {
            if (!Stream.On(s)) return damage;
            damage = StreamHags.Damage(s, d, u, damage);
            if (!u.IsHero) return Captained(s, d, u) ? (int)((long)damage * (100 + Rules(d).captainPercent) / 100) : damage;
            var h = Teams.Of(s, u);
            int percent = 100 + s.HouseRules.HeroHelp[h.Index];
            int buff = s.HouseRules.BuffOf[h.Index];
            if (buff >= 0) percent += Rules(d).brews[buff].damagePercent;
            if (Wears(s, h)) percent += Rules(d).legend.damagePercent;
            return (int)((long)damage * percent / 100);
        }

        /// <summary>Whether a living hero of the soldier's side leads it: near by, on its trail.</summary>
        public static bool Captained(MatchState s, GameDefs d, Unit u)
        {
            if (u.IsHero || u.Owner < 0 || u.Owner >= s.Players.Length) return false;
            long reach = (long)Rules(d).captainReach * Rules(d).captainReach;
            foreach (var h in s.Heroes)
            {
                if (h.Owner != u.Owner || h.UnitId == 0) continue;
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu != null && hu.Hp > 0 && Geo.DistSq(hu.Pos, u.Pos) <= reach) return true;
            }
            return false;
        }

        /// <summary>What is left of a hit on a hero after its buff and the legendary item.</summary>
        internal static int Taken(MatchState s, GameDefs d, Unit victim, int damage)
        {
            if (!victim.IsHero || !Stream.On(s)) return damage;
            var h = Teams.Of(s, victim);
            int buff = s.HouseRules.BuffOf[h.Index];
            if (buff >= 0) damage = (int)((long)damage * (100 - Rules(d).brews[buff].armorPercent) / 100);
            if (Wears(s, h)) damage = (int)((long)damage * (100 - Rules(d).legend.armorPercent) / 100);
            return Math.Max(1, damage);
        }

        /// <summary>The bot: the best thing it has, for its strongest hero without one.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            int size = Math.Max(1, s.TeamSize), best = -1;
            for (int slot = 0; slot < size; slot++)
                if (CheckLegend(s, d, player, slot) == SpoilResult.Ok && (best < 0 || Teams.At(s, player, slot).Level > Teams.At(s, player, best).Level)) best = slot;
            if (best >= 0) output.Add(new ForgeLegend { Player = player, Hero = best });
            for (int b = Rules(d).brews.Count - 1; b >= 0; b--)
            {
                best = -1;
                for (int slot = 0; slot < size; slot++)
                    if (CheckBrew(s, d, player, b, slot) == SpoilResult.Ok && (best < 0 || Teams.At(s, player, slot).Level > Teams.At(s, player, best).Level)) best = slot;
                if (best < 0) continue;
                output.Add(new BrewBuff { Player = player, Brew = b, Hero = best });
                return;
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            h.Add(st.GhostCame); h.Add(st.Hawks.Count);
            foreach (var k in st.Hawks) { h.Add(k.Owner); h.Add(k.Pos.X); h.Add(k.Pos.Y); }
            for (int i = 0; i < st.BuffOf.Length; i++) { h.Add(st.HeroHelp[i]); h.Add(st.BuffOf[i]); h.Add(st.BuffTicks[i]); }
            foreach (var p in st.Spoils)
            {
                foreach (int n in p.Stock) h.Add(n);
                h.Add(p.Brew); h.Add(p.BrewFor); h.Add(p.BrewTicks); h.Add(p.LegendWon); h.Add(p.LegendFor); h.Add(p.LegendTicks); h.Add(p.LegendHero);
            }
        }
    }
}
