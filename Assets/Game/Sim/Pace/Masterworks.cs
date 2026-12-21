using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Has one item of the hero remade by name. Work: index into pace.masterworks.list.</summary>
    public sealed class MakeMasterwork : Command
    {
        public int Hero, Work;
    }

    public enum WorkResult : byte { Ok, NotHere, NeedsTier, BuildUnfinished, HasOne, NoItem, CannotAfford }

    /// <summary>
    /// A hero whose build is finished can have one item remade, once, from its own purse. It asks when it can pay and
    /// chooses for itself if nobody answers.
    /// </summary>
    public static class Masterworks
    {
        public static MasterworkDef Of(MatchState s, GameDefs d, HeroState h)
        {
            var e = PaceSystem.Hero(s, h);
            return e == null || e.Work < 0 ? null : d.pace.masterworks.list[e.Work];
        }

        /// <summary>Whether the hero has every item it will ever buy.</summary>
        public static bool Finished(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || d.shop == null) return false;
            if (h.Items.Count >= d.shop.heroSlots) return true;
            var path = BuildPaths.ChosenItems(s, d, h);
            if (path == null || path.Length == 0) return false;
            foreach (int item in path) if (!h.Items.Contains(item)) return false;
            return true;
        }

        /// <summary>The hero's item that this work remakes (its dearest of the families), or -1.</summary>
        public static int ItemFor(GameDefs d, HeroState h, int work)
        {
            var families = d.pace.masterworks.list[work].families;
            int best = -1;
            foreach (int i in h.Items)
                if (families.Contains(d.shop.items[i].family) && (best < 0 || d.shop.items[i].price > d.shop.items[best].price)) best = i;
            return best;
        }

        public static WorkResult Check(MatchState s, GameDefs d, HeroState h, int work)
        {
            var e = PaceSystem.Hero(s, h);
            if (e == null || work < 0 || work >= d.pace.masterworks.list.Count) return WorkResult.NotHere;
            if (e.Work >= 0) return WorkResult.HasOne;
            if (TownTech.HallTier(s, h.Owner) < d.pace.masterworks.tier) return WorkResult.NeedsTier;
            if (!Finished(s, d, h)) return WorkResult.BuildUnfinished;
            if (ItemFor(d, h, work) < 0) return WorkResult.NoItem;
            return h.Purse < d.pace.masterworks.price * 1000L ? WorkResult.CannotAfford : WorkResult.Ok;
        }

        internal static void Make(MatchState s, GameDefs d, int player, int slot, int work)
        {
            var h = Teams.At(s, player, slot);
            if (Check(s, d, h, work) != WorkResult.Ok) return;
            var e = PaceSystem.Hero(s, h);
            h.Purse -= d.pace.masterworks.price * 1000;
            s.Pace.Sides[player].PursePaid += d.pace.masterworks.price * 1000;
            e.Work = work;
            e.MadeAt = s.Tick;
            s.Pace.Add(s.Tick, PaceEventKind.WorkMade, player, work, slot, d.pace.masterworks.price);
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var e = s.Pace.Heroes[i];
                if (e.Work < 0) { Ask(s, d, h, e); continue; }
                if (e.WindWait > 0) e.WindWait--;
                if (e.StormWait > 0) e.StormWait--;
                var w = d.pace.masterworks.list[e.Work];
                if (w.auraRadius <= 0 || s.Tick % 10 != 0) continue;
                var hero = HeroSystem.HeroUnit(s, h);
                if (hero != null) Aura(s, hero, w.auraRadius, w.auraSpeed, w.auraArmor, w.auraHeal);
            }
        }

        /// <summary>Once every ten ticks: own units near the source for a moment faster, tougher, and healed.</summary>
        internal static void Aura(MatchState s, Unit from, int radius, int speed, int armor, int heal)
        {
            long r = (long)radius * radius;
            for (int k = 0; k < s.Units.Count; k++)
            {
                var u = s.Units[k];
                if (u.Owner != from.Owner || u.Hp <= 0 || Geo.DistSq(u.Pos, from.Pos) > r) continue;
                Signatures.AddBuff(s, u.Id, BuffStat.Speed, speed, 12);
                Signatures.AddBuff(s, u.Id, BuffStat.Armor, armor, 12);
                if (heal > 0 && u.Hp < u.MaxHp) u.Hp = Math.Min(u.MaxHp, u.Hp + Math.Max(1, (int)((long)u.MaxHp * heal / 100)));
            }
        }

        static void Ask(MatchState s, GameDefs d, HeroState h, PaceHero e)
        {
            var r = d.pace.masterworks;
            if (h.Purse < r.price * 1000L || TownTech.HallTier(s, h.Owner) < r.tier || !Finished(s, d, h)) return;
            if (e.AskedAt < 0)
            {
                e.AskedAt = s.Tick;
                s.Pace.Add(s.Tick, PaceEventKind.WorkAsked, h.Owner, -1, h.Slot);
                return;
            }
            if (s.Tick - e.AskedAt < r.timeoutTicks) return;
            for (int k = 0; k < r.list.Count; k++)
            {
                int w = (h.Def + k) % r.list.Count;
                if (Check(s, d, h, w) != WorkResult.Ok) continue;
                Make(s, d, h.Owner, h.Slot, w);
                return;
            }
        }

        // ---------------- In a fight ----------------

        /// <summary>The wide blow: enemies close to the one that was hit take a share too.</summary>
        internal static void Cleave(MatchState s, GameDefs d, Unit u, int target, int damage, int[] unitDamage)
        {
            if (!u.IsHero || target < 0 || !PaceSystem.On(s)) return;
            var w = Of(s, d, Teams.Of(s, u));
            if (w == null || w.cleavePercent <= 0) return;
            long r = (long)w.cleaveRadius * w.cleaveRadius;
            int share = (int)((long)damage * w.cleavePercent / 100);
            int owner = s.Units[target].Owner;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (i != target && e.Owner == owner && e.Hp > 0 && Geo.DistSq(e.Pos, s.Units[target].Pos) <= r) unitDamage[i] += share;
            }
        }

        /// <summary>The storm: every few seconds the nearest enemies are struck.</summary>
        internal static void Storms(MatchState s, GameDefs d, int[] unitDamage)
        {
            if (!PaceSystem.On(s)) return;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var e = s.Pace.Heroes[i];
                if (e.Work < 0 || e.StormWait > 0) continue;
                var w = d.pace.masterworks.list[e.Work];
                if (w.stormTicks <= 0) continue;
                var hero = HeroSystem.HeroUnit(s, s.Heroes[i]);
                if (hero == null) continue;
                long r = (long)w.stormRadius * w.stormRadius;
                int hit = (int)((long)hero.Damage * w.stormPercent / 100), struck = 0;
                long past = -1;
                int pastId = -1;
                // Nearest first (ties to the lower id), so the same enemies are struck on every machine.
                while (struck < w.stormTargets)
                {
                    int best = -1;
                    long bestDist = 0;
                    for (int k = 0; k < s.Units.Count; k++)
                    {
                        var u = s.Units[k];
                        if (u.Owner == hero.Owner || u.Owner == Camps.Neutral || u.Hp <= 0) continue;
                        long dist = Geo.DistSq(u.Pos, hero.Pos);
                        if (dist > r || dist < past || (dist == past && u.Id <= pastId)) continue;
                        if (best >= 0 && (dist > bestDist || (dist == bestDist && u.Id > s.Units[best].Id))) continue;
                        best = k; bestDist = dist;
                    }
                    if (best < 0) break;
                    unitDamage[best] += hit;
                    past = bestDist; pastId = s.Units[best].Id;
                    struck++;
                }
                if (struck > 0) e.StormWait = w.stormTicks;
            }
        }

        /// <summary>The second wind: a hero that would fall stands back up, once in a while.</summary>
        internal static void SecondWinds(MatchState s, GameDefs d)
        {
            if (!PaceSystem.On(s)) return;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Hp > 0) continue;
                var h = Teams.Of(s, u);
                var w = Of(s, d, h);
                var e = PaceSystem.Hero(s, h);
                if (w == null || w.windPercent <= 0 || e.WindWait > 0) continue;
                u.Hp = Math.Max(1, (int)((long)u.MaxHp * w.windPercent / 100));
                e.WindWait = w.windTicks;
                e.Winds++;
                s.Pace.Add(s.Tick, PaceEventKind.SecondWind, h.Owner, e.Work, h.Slot);
            }
        }
    }

    /// <summary>What heroes have left over once their build and their masterwork are paid for: it goes to the town's great works.</summary>
    public static class SparePurses
    {
        public static int Of(MatchState s, GameDefs d, HeroState h)
        {
            var e = PaceSystem.Hero(s, h);
            return e == null || e.Work < 0 ? 0 : Math.Max(0, h.Purse);
        }

        /// <summary>The side's spare hero gold, in milli-gold.</summary>
        public static long Total(MatchState s, GameDefs d, int player)
        {
            long sum = 0;
            foreach (var h in s.Heroes) if (h.Owner == player) sum += Of(s, d, h);
            return sum;
        }

        /// <summary>Takes the sum in equal shares; a hero with less gives all it has and the others make up for it.</summary>
        internal static void Take(MatchState s, GameDefs d, int player, long milli)
        {
            s.Pace.Sides[player].PursePaid += (int)milli;
            while (milli > 0)
            {
                int n = 0;
                foreach (var h in s.Heroes) if (h.Owner == player && Of(s, d, h) > 0) n++;
                if (n == 0) return;
                long share = Math.Max(1, milli / n);
                foreach (var h in s.Heroes)
                {
                    if (h.Owner != player || milli <= 0) continue;
                    int give = (int)Math.Min(Math.Min(share, milli), Of(s, d, h));
                    h.Purse -= give;
                    milli -= give;
                }
            }
        }
    }
}
