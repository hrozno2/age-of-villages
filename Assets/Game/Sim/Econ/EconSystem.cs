using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The economy catch-up round's mutable state; every field is in <see cref="EconSystem.Checksum"/>.</summary>
    public sealed class EconState
    {
        public EconSide[] Sides = new EconSide[0];
        /// <summary>Per hero in MatchState.Heroes.</summary>
        public EconHero[] Heroes = new EconHero[0];
        /// <summary>Per resource point: milli-units (before output bonuses) its camps can still draw; refills by the minute.</summary>
        public int[] PointBank = new int[0];
        /// <summary>Lane towers repaired lately (building ids) and the tick each can be repaired again.</summary>
        public List<int> RepairIds = new List<int>(), RepairReady = new List<int>();
    }

    public sealed class EconSide
    {
        /// <summary>The catch-up step the side may use now (0 none, 1..3), and whether the player has it on.</summary>
        public int Step;
        public bool DiscountOn;
        /// <summary>Ticks the side has had the discount on, for the measure.</summary>
        public int DiscountTicks;
        public bool Provisions;
        public int BountyTicks, BountyCooldown, HireTicks, HireCooldown;
        /// <summary>Counts for the log and the measure.</summary>
        public int Provisioned, Repairs, Bounties, Hires;
        /// <summary>Loss-feedback round: ticks left of the feast, ticks until the next may start, feasts held.</summary>
        public int FeastTicks, FeastCooldown, Feasts;
    }

    public sealed class EconHero
    {
        public bool InZone;
        public int ProvisionTicks, ProvisionCooldown;
    }

    public enum EconResult : byte { Ok, Off, CannotAfford, Cooldown, Active, NotATower, Healthy, Unknown }

    /// <summary>
    /// The economy catch-up round, Badlands only (the other maps play as before). Four parts:
    /// the catch-up discount (while a side's heroes are behind the enemy's in average level or in item value, its
    /// player may turn on a small discount on Hero Shop items; the hero simply pays less and the town takes less for the
    /// sale, nothing comes out of the town's stock); storage (each resource is kept up to a limit set by the hall tier
    /// and the Depots; haulers wait while it is full) and point yields (a resource point gives at most so much a minute,
    /// shared by the camps on it); the helps a rich town can buy for its heroes (provisions, lane tower repair, bounty
    /// posters, hired hands; the supply wagon's heal); and what building levels give beyond health (see the queries).
    /// </summary>
    public static class EconSystem
    {
        const int TicksPerMinute = 600;

        public static bool Active(MatchState s, GameDefs d)
        {
            return d.econ != null && s.Map != null && s.Map.Layout == MapLayout.Badlands && s.Econ.Sides.Length == s.Players.Length && s.Players.Length >= 2;
        }

        static bool Configured(GameDefs d) { return d.econ != null; }

        internal static void Init(MatchState s, GameDefs d)
        {
            if (!Configured(d) || s.Map == null || s.Map.Layout != MapLayout.Badlands || s.Players.Length < 2) return;
            var e = s.Econ;
            e.Sides = new EconSide[s.Players.Length];
            for (int i = 0; i < e.Sides.Length; i++) e.Sides[i] = new EconSide();
            e.Heroes = new EconHero[s.Heroes.Length];
            for (int i = 0; i < e.Heroes.Length; i++) e.Heroes[i] = new EconHero();
            int points = s.Map.ResourcePoints != null ? s.Map.ResourcePoints.Length : 0;
            e.PointBank = new int[points];
            for (int i = 0; i < points; i++) e.PointBank[i] = PointBankMax(s, d, i);
        }

        public static EconSide Side(MatchState s, int player)
        {
            var sides = s.Econ.Sides;
            return player >= 0 && player < sides.Length ? sides[player] : null;
        }

        // ---------------- Step ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s, d)) return;
            var e = s.Econ;
            for (int i = 0; i < e.PointBank.Length; i++)
            {
                int max = PointBankMax(s, d, i);
                e.PointBank[i] = Math.Min(max, e.PointBank[i] + PointPerTick(s, d, i));
            }
            var dr = d.econ.discount;
            for (int p = 0; p < e.Sides.Length; p++)
            {
                var side = e.Sides[p];
                if (side.BountyTicks > 0 && --side.BountyTicks == 0) side.BountyCooldown = d.econ.helps.bountyCooldownTicks;
                else if (side.BountyCooldown > 0) side.BountyCooldown--;
                if (side.HireTicks > 0 && --side.HireTicks == 0) side.HireCooldown = d.econ.helps.hireCooldownTicks;
                else if (side.HireCooldown > 0) side.HireCooldown--;
                if (side.FeastTicks > 0) side.FeastTicks--;
                if (side.FeastCooldown > 0) side.FeastCooldown--;
                if (dr != null && dr.checkTicks > 0 && s.Tick % dr.checkTicks == 0) side.Step = s.Tick < dr.startTicks ? 0 : NextStep(s, d, p, side.Step);
                var sp = ShopSystem.Of(s, p);
                int pct = side.DiscountOn ? StepPercent(d, side.Step) : 0;
                if (sp != null) sp.Discount = pct;
                if (pct > 0) side.DiscountTicks++;
            }
            Provisions(s, d);
            for (int i = e.RepairIds.Count - 1; i >= 0; i--)
                if (e.RepairReady[i] <= s.Tick) { e.RepairIds.RemoveAt(i); e.RepairReady.RemoveAt(i); }
        }

        /// <summary>
        /// The step the gap allows: the highest whose opening gap (level or item value) the side is behind by; a step
        /// already open stays open until both gaps are below its opening gap less the hysteresis.
        /// </summary>
        static int NextStep(MatchState s, GameDefs d, int p, int current)
        {
            var r = d.econ.discount;
            Gap(s, d, p, out int level, out int value);
            int open = 0, keep = 0;
            int steps = r.percent != null ? r.percent.Count : 0;
            for (int k = 0; k < steps; k++)
            {
                int lg = At(r.levelGap, k, int.MaxValue), vg = At(r.valueGap, k, int.MaxValue);
                if (level >= lg || value >= vg) open = k + 1;
                if (level >= lg - r.levelBack || value >= vg - r.valueBack) keep = k + 1;
            }
            return Math.Max(open, Math.Min(current, keep));
        }

        /// <summary>
        /// How far the player's heroes are behind the enemy's: average level in hundredths of a level, and total item
        /// value (shop prices, whole gold). Negative when ahead.
        /// </summary>
        public static void Gap(MatchState s, GameDefs d, int p, out int level, out int value)
        {
            level = value = 0;
            if (p < 0 || p >= s.Players.Length || s.TeamSize <= 0) return;
            Sum(s, d, p, out int lv, out int val);
            Sum(s, d, Sides.Rival(s, p), out int theirLv, out int theirVal);
            level = (theirLv - lv) * 100 / s.TeamSize;
            value = theirVal - val;
        }

        // One town's heroes' levels and what their items cost.
        static void Sum(MatchState s, GameDefs d, int side, out int lv, out int val)
        {
            lv = val = 0;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, side, slot);
                if (h == null) continue;
                lv += h.Level;
                if (d.shop != null) foreach (var it in h.Items) if (it >= 0 && it < d.shop.items.Count) val += d.shop.items[it].price;
            }
        }

        public static int StepPercent(GameDefs d, int step)
        {
            var list = d.econ != null && d.econ.discount != null ? d.econ.discount.percent : null;
            return step <= 0 || list == null || list.Count == 0 ? 0 : list[Math.Min(step, list.Count) - 1];
        }

        /// <summary>The discount the side may turn on now, in percent (0: its heroes are not behind enough).</summary>
        public static int AllowedPercent(MatchState s, GameDefs d, int p)
        {
            var side = Active(s, d) ? Side(s, p) : null;
            return side == null ? 0 : StepPercent(d, side.Step);
        }

        /// <summary>The discount on the side's Hero Shop prices now, in percent.</summary>
        public static int DiscountPercent(MatchState s, GameDefs d, int p)
        {
            var side = Active(s, d) ? Side(s, p) : null;
            return side == null || !side.DiscountOn ? 0 : StepPercent(d, side.Step);
        }

        /// <summary>
        /// The Hero Shop's line under the discount toggle: "Your heroes are 3.2 levels behind: up to 15% off", or why
        /// there is none. Empty off Badlands.
        /// </summary>
        public static string DiscountLine(MatchState s, GameDefs d, int p)
        {
            if (!Active(s, d) || d.econ.discount == null) return "";
            var r = d.econ.discount;
            int allowed = AllowedPercent(s, d, p);
            Gap(s, d, p, out int level, out int value);
            if (s.Tick < r.startTicks) return "Catch-up discount opens after minute " + r.startTicks / 600 + " if your heroes fall behind";
            if (allowed <= 0)
            {
                int lv = r.levelGap != null && r.levelGap.Count > 0 ? r.levelGap[0] : 0;
                int val = r.valueGap != null && r.valueGap.Count > 0 ? r.valueGap[0] : 0;
                return "Not behind enough for a discount (needs " + Hundredths(lv) + " levels or " + val + " gold of items behind)";
            }
            string why = level >= 50 ? Hundredths(level) + " levels behind" : value + " gold of items behind";
            if (level >= 50 && value >= 100) why = Hundredths(level) + " levels and " + value + " gold of items behind";
            return "Your heroes are " + why + ": up to " + allowed + "% off. Heroes pay less; the town takes less for the sale";
        }

        static string Hundredths(int v)
        {
            if (v < 0) v = 0;
            int tenths = (v + 5) / 10;
            return tenths % 10 == 0 ? (tenths / 10).ToString() : (tenths / 10) + "." + (tenths % 10);
        }

        // Provisions: a living hero that leaves its build zone while the side has them on takes provisionFood from the
        // town (when it has it) and heals for provisionTicks; at most once per provisionCooldownTicks.
        static void Provisions(MatchState s, GameDefs d)
        {
            var e = s.Econ;
            var r = d.econ.helps;
            for (int i = 0; i < s.Heroes.Length && i < e.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var eh = e.Heroes[i];
                if (eh.ProvisionTicks > 0) eh.ProvisionTicks--;
                if (eh.ProvisionCooldown > 0) eh.ProvisionCooldown--;
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null) { eh.InZone = true; continue; }
                bool inZone = Defence.InZone(s, d, h.Owner, u.Pos);
                if (eh.InZone && !inZone && eh.ProvisionCooldown <= 0)
                {
                    var side = e.Sides[h.Owner];
                    var pl = s.Players[h.Owner];
                    if (side.Provisions && pl.Food >= r.provisionFood * 1000)
                    {
                        pl.Food -= r.provisionFood * 1000;
                        eh.ProvisionTicks = r.provisionTicks;
                        eh.ProvisionCooldown = r.provisionCooldownTicks;
                        side.Provisioned++;
                    }
                }
                eh.InZone = inZone;
            }
        }

        // ---------------- Commands ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case SetDiscount sd:
                    if (Active(s, d)) Side(s, c.Player).DiscountOn = sd.On;
                    return true;
                case SetProvisions sp:
                    if (Active(s, d)) Side(s, c.Player).Provisions = sp.On;
                    return true;
                case RepairLaneTower rt:
                    if (CheckRepair(s, d, c.Player, rt.BuildingId) == EconResult.Ok) Repair(s, d, c.Player, rt.BuildingId);
                    return true;
                case PostBounty _:
                    if (CheckBounty(s, d, c.Player) == EconResult.Ok)
                    {
                        var side = Side(s, c.Player);
                        s.Players[c.Player].Gold -= d.econ.helps.bountyGold * 1000;
                        side.BountyTicks = d.econ.helps.bountyTicks;
                        side.Bounties++;
                    }
                    return true;
                case HireHands _:
                    if (CheckHire(s, d, c.Player) == EconResult.Ok)
                    {
                        var side = Side(s, c.Player);
                        s.Players[c.Player].Food -= d.econ.helps.hireFood * 1000;
                        side.HireTicks = d.econ.helps.hireTicks;
                        side.Hires++;
                    }
                    return true;
                case Feast _:
                    if (CheckFeast(s, d, c.Player) == EconResult.Ok) StartFeast(s, d, c.Player);
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsLaneTower(GameDefs d, Building b)
        {
            int tier = d.buildings[b.Def].laneTier;
            return tier == 1 || tier == 2;
        }

        public static EconResult CheckRepair(MatchState s, GameDefs d, int player, int buildingId)
        {
            if (!Active(s, d)) return EconResult.Off;
            Building b = null;
            foreach (var x in s.Buildings) if (x.Id == buildingId) { b = x; break; }
            if (b == null || b.Owner != player || b.Hp <= 0 || !(IsLaneTower(d, b) || (Stream.On(s) && Mends(s, d, b)))) return EconResult.NotATower;
            if (!b.Complete || b.Hp >= TownTech.MaxHp(s, d, b)) return EconResult.Healthy; // a site gets its health as it goes up
            if (s.Econ.RepairIds.Contains(buildingId)) return EconResult.Cooldown;
            var price = RepairPrice(s, d, player, b);
            var p = s.Players[player];
            return p.Wood < price.Wood * 1000 || p.Stone < price.Stone * 1000 || p.Gold < price.Gold * 1000 ? EconResult.CannotAfford : EconResult.Ok;
        }

        // The core game mends every building but the hall, whose fall ends the match, and the Town Wall, which is mended whole.
        static bool Mends(MatchState s, GameDefs d, Building b)
        {
            return d.buildings[b.Def].id != Placement.TownHallId && !Walls.IsPieceDef(s, b.Def) && !Demolition.TearingDown(s, b.Id);
        }

        static bool IsTower(GameDefs d, Building b) { return IsLaneTower(d, b) || d.buildings[b.Def].towerDamage > 0; }

        /// <summary>
        /// What one repair of this building costs: a tower's fixed wood for part of its health; any other building is made
        /// whole for the wall's share (fort.repairPercent) of its price times what it lacks, less with Repair Crews.
        /// </summary>
        public static TechPrice RepairPrice(MatchState s, GameDefs d, int player, Building b)
        {
            if (IsTower(d, b)) return new TechPrice { Wood = d.econ.helps.repairWood };
            var def = d.buildings[b.Def];
            long max = Math.Max(1, TownTech.MaxHp(s, d, b)), missing = Math.Max(0, max - b.Hp);
            long part = missing * (d.fort != null ? d.fort.repairPercent : 50) * (100 - StreamPlaces.RepairPercent(s, d, player)), all = max * 10000;
            return new TechPrice { Wood = (int)((def.costWood * part + all - 1) / all), Stone = (int)((def.costStone * part + all - 1) / all), Gold = (int)((def.costGold * part + all - 1) / all) };
        }

        /// <summary>Ticks before the tower can be repaired again (0: now).</summary>
        public static int RepairWait(MatchState s, int buildingId)
        {
            int i = s.Econ.RepairIds.IndexOf(buildingId);
            return i < 0 ? 0 : Math.Max(0, s.Econ.RepairReady[i] - s.Tick);
        }

        static void Repair(MatchState s, GameDefs d, int player, int buildingId)
        {
            var r = d.econ.helps;
            foreach (var b in s.Buildings)
            {
                if (b.Id != buildingId) continue;
                int max = TownTech.MaxHp(s, d, b);
                var price = RepairPrice(s, d, player, b);
                b.Hp = !IsTower(d, b) ? max : Math.Min(max, b.Hp + (int)((long)max * r.repairPercent * (100 + StreamPlaces.RepairPercent(s, d, player)) / 10000)); // the core game: Repair Crews mend more
                var p = s.Players[player];
                p.Wood -= price.Wood * 1000; p.Stone -= price.Stone * 1000; p.Gold -= price.Gold * 1000;
                s.Econ.RepairIds.Add(buildingId);
                s.Econ.RepairReady.Add(s.Tick + r.repairCooldownTicks);
                Side(s, player).Repairs++;
                return;
            }
        }

        public static EconResult CheckBounty(MatchState s, GameDefs d, int player)
        {
            if (!Active(s, d)) return EconResult.Off;
            var side = Side(s, player);
            if (side.BountyTicks > 0) return EconResult.Active;
            if (side.BountyCooldown > 0) return EconResult.Cooldown;
            if (s.Players[player].Gold < d.econ.helps.bountyGold * 1000) return EconResult.CannotAfford;
            return EconResult.Ok;
        }

        public static EconResult CheckHire(MatchState s, GameDefs d, int player)
        {
            if (!Active(s, d) || DefIndex.Unit(d, d.econ.helps.hireUnit) < 0) return EconResult.Off;
            var side = Side(s, player);
            if (side.HireTicks > 0) return EconResult.Active;
            if (side.HireCooldown > 0) return EconResult.Cooldown;
            if (s.Players[player].Food < d.econ.helps.hireFood * 1000) return EconResult.CannotAfford;
            return EconResult.Ok;
        }

        /// <summary>Loss-feedback round: whether the side may hold a feast now.</summary>
        public static EconResult CheckFeast(MatchState s, GameDefs d, int player)
        {
            if (!Active(s, d) || d.econ.helps == null || d.econ.helps.feastTicks <= 0) return EconResult.Off;
            var side = Side(s, player);
            if (side == null) return EconResult.Off;
            if (side.FeastTicks > 0) return EconResult.Active;
            if (side.FeastCooldown > 0) return EconResult.Cooldown;
            if (s.Players[player].Food < d.econ.helps.feastFood * 1000L) return EconResult.CannotAfford;
            return EconResult.Ok;
        }

        static void StartFeast(MatchState s, GameDefs d, int player)
        {
            var r = d.econ.helps;
            var side = Side(s, player);
            s.Players[player].Food -= r.feastFood * 1000;
            side.FeastTicks = r.feastTicks;
            side.FeastCooldown = Math.Max(r.feastCooldownTicks, r.feastTicks);
            side.Feasts++;
            int cut = Math.Max(0, Math.Min(100, r.feastRespawnCutPercent));
            if (cut <= 0) return;
            foreach (var h in s.Heroes)
                if (h.Owner == player && h.Mode == HeroMode.Dead && h.RespawnTicks > 1)
                    h.RespawnTicks = Math.Max(1, h.RespawnTicks - (int)((long)h.RespawnTicks * cut / 100));
        }

        /// <summary>Loss-feedback round: whether the side's feast is on now.</summary>
        public static bool Feasting(MatchState s, GameDefs d, int player)
        {
            var side = Active(s, d) ? Side(s, player) : null;
            return side != null && side.FeastTicks > 0;
        }

        /// <summary>Loss-feedback round: extra damage percent for the unit (the side's heroes while it feasts; 0 otherwise).</summary>
        public static int FeastDamagePercent(MatchState s, GameDefs d, Unit u)
        {
            return u != null && u.IsHero && Feasting(s, d, u.Owner) ? d.econ.helps.feastDamagePercent : 0;
        }

        // ---------------- Queries the other systems read ----------------

        /// <summary>Provisions: extra regeneration (percent of max hp a minute) while the hero's provisions last.</summary>
        public static int RegenPercent(MatchState s, GameDefs d, HeroState h)
        {
            if (!Active(s, d) || h.Index >= s.Econ.Heroes.Length) return 0;
            int feast = Feasting(s, d, h.Owner) ? d.econ.helps.feastRegenPercentPerMinute : 0; // loss-feedback round
            return (s.Econ.Heroes[h.Index].ProvisionTicks > 0 ? d.econ.helps.provisionRegenPercent : 0) + feast;
        }

        /// <summary>Bounty posters: extra percent on the purse the side's heroes earn from kills and towers.</summary>
        public static int BountyPercent(MatchState s, GameDefs d, int player)
        {
            var side = Active(s, d) ? Side(s, player) : null;
            return side != null && side.BountyTicks > 0 ? d.econ.helps.bountyPercent : 0;
        }

        /// <summary>Hired hands: the extra tokens of this unit the side owns now.</summary>
        public static int HiredTokens(MatchState s, GameDefs d, int player, int unitDef)
        {
            var side = Active(s, d) ? Side(s, player) : null;
            if (side == null || side.HireTicks <= 0 || unitDef != DefIndex.Unit(d, d.econ.helps.hireUnit)) return 0;
            return d.econ.helps.hireTokens;
        }

        /// <summary>The supply wagon reached the hero: it heals wagonHealPercent of its max hp.</summary>
        internal static void WagonReached(MatchState s, GameDefs d, Unit hero)
        {
            if (!Active(s, d) || hero == null || hero.Hp <= 0) return;
            hero.Hp = Math.Min(hero.MaxHp, hero.Hp + (int)((long)hero.MaxHp * d.econ.helps.wagonHealPercent / 100));
        }

        static int LevelAt(List<int> list, int level, int fallback)
        {
            if (list == null || list.Count == 0) return fallback;
            return list[Math.Max(0, Math.Min(level, list.Count) - 1)];
        }

        /// <summary>Saloon levels: the heal's wait in percent of the rule's (100 off Badlands).</summary>
        public static int SaloonCooldownPercent(MatchState s, GameDefs d, Building saloon)
        {
            return Active(s, d) ? LevelAt(d.econ.levels.saloonCooldownPercent, TownTech.Level(s, saloon), 100) : 100;
        }

        /// <summary>Saloon levels: tiles added to the heal's reach.</summary>
        public static int SaloonRadiusPlus(MatchState s, GameDefs d, Building saloon)
        {
            return Active(s, d) ? LevelAt(d.econ.levels.saloonRadiusPlus, TownTech.Level(s, saloon), 0) : 0;
        }

        /// <summary>Market levels: percent off buying and on top of selling, by the town's best complete market.</summary>
        public static int MarketPercent(MatchState s, GameDefs d, int player)
        {
            if (!Active(s, d)) return 0;
            int market = DefIndex.Building(d, "market"), best = 0;
            foreach (var b in s.Buildings)
                if (b.Owner == player && b.Def == market && b.Complete && b.Hp > 0) best = Math.Max(best, TownTech.Level(s, b));
            return best == 0 ? 0 : LevelAt(d.econ.levels.marketPercent, best, 0);
        }

        /// <summary>Generator levels: tiles added to the power radius.</summary>
        public static int GeneratorRadiusPlus(MatchState s, GameDefs d, Building generator)
        {
            return Active(s, d) ? LevelAt(d.econ.levels.generatorRadiusPlus, TownTech.Level(s, generator), 0) : 0;
        }

        /// <summary>
        /// The plain words for what buying the given level (2 or 3) of the building adds beyond health, on Badlands:
        /// camps' loads, the windmill's boost, the saloon's heal, the market's prices, the generator's reach and the
        /// Depot's storage. Empty for buildings with nothing of the kind (and off Badlands).
        /// </summary>
        public static List<string> LevelLines(MatchState s, GameDefs d, Building b, int level)
        {
            var lines = new List<string>();
            if (!Active(s, d) || b == null) return lines;
            int now = TownTech.Level(s, b);
            var def = d.buildings[b.Def];
            var lv = d.econ.levels;
            if (Gathering.IsGatherBuilding(d, b.Def) && !Gathering.IsDepot(d, b.Def) && d.tech != null && TownTech.PerLevelOutput(s, d, b.Def) > 0)
                lines.Add("+" + TownTech.PerLevelOutput(s, d, b.Def) + "% per hauler load");
            if (Gathering.IsDepot(d, b.Def) && d.econ.storage != null)
            {
                int more = LevelAt(d.econ.storage.depot, level, 0) - LevelAt(d.econ.storage.depot, now, 0);
                if (more > 0) lines.Add("+" + more + " storage of each resource");
            }
            if (Mills.IsMill(d, b.Def) && d.mills.boostPercent != null && d.mills.boostPercent.Count > 0)
            {
                int to = LevelAt(d.mills.boostPercent, level, 0), from = LevelAt(d.mills.boostPercent, now, 0);
                if (to > from) lines.Add("what it adds to its camp: " + from + "% to " + to + "%");
            }
            if (def.id == "saloon")
            {
                int cd = LevelAt(lv.saloonCooldownPercent, level, 100), r = LevelAt(lv.saloonRadiusPlus, level, 0) - LevelAt(lv.saloonRadiusPlus, now, 0);
                if (cd < LevelAt(lv.saloonCooldownPercent, now, 100)) lines.Add("heals heroes every " + cd + "% of the wait");
                if (r > 0) lines.Add("+" + r + " tile heal reach");
            }
            if (def.id == "market")
            {
                int to = LevelAt(lv.marketPercent, level, 0);
                if (to > LevelAt(lv.marketPercent, now, 0)) lines.Add(to + "% better buy and sell prices");
            }
            if (def.powerRadius > 0)
            {
                int r = LevelAt(lv.generatorRadiusPlus, level, 0) - LevelAt(lv.generatorRadiusPlus, now, 0);
                if (r > 0) lines.Add("+" + r + " tiles power reach");
            }
            return lines;
        }

        // ---------------- Storage and point yields ----------------

        /// <summary>Whole units of each resource the player can keep: by hall tier, plus each complete Depot by its level. int.MaxValue off Badlands.</summary>
        public static int StorageCap(MatchState s, GameDefs d, int player)
        {
            if (!Active(s, d) || d.econ.storage == null || d.econ.storage.hall == null || d.econ.storage.hall.Count == 0) return int.MaxValue;
            var st = d.econ.storage;
            int cap = LevelAt(st.hall, TownTech.HallTier(s, player), 0);
            foreach (var b in s.Buildings)
                if (b.Owner == player && b.Complete && b.Hp > 0 && Gathering.IsDepot(d, b.Def)) cap += LevelAt(st.depot, TownTech.Level(s, b), 0);
            return cap;
        }

        /// <summary>The camp card's economy lines: what its point gives a minute and, when the town is full, that its haulers wait.</summary>
        public static string CampLine(MatchState s, GameDefs d, Building camp, Resource kind)
        {
            if (!Active(s, d)) return "";
            int point = Gathering.PointOf(s, d, camp);
            string text = "";
            long ppm = point >= 0 ? PointPerMinute(s, d, point) : long.MaxValue;
            if (ppm != long.MaxValue) text += "\nThe point gives up to " + ppm / 1000 + " " + kind.ToString().ToLowerInvariant() + " a minute, shared by its camps (bonuses on top)";
            if (Full(s, d, camp.Owner, kind)) text += "\nStorage full (" + StorageCap(s, d, camp.Owner) + "): haulers wait. Spend, or build a Depot";
            return text;
        }

        /// <summary>The Depot card's economy line: the storage it adds.</summary>
        public static string DepotLine(MatchState s, GameDefs d, Building depot)
        {
            if (!Active(s, d) || d.econ.storage == null) return "";
            int adds = depot.Complete ? LevelAt(d.econ.storage.depot, TownTech.Level(s, depot), 0) : 0;
            return " Adds " + adds + " storage of each resource; your town keeps up to " + StorageCap(s, d, depot.Owner) + ".";
        }

        /// <summary>
        /// The economy round's hint lines, at most one at a time, most useful first (empty when none applies): the
        /// catch-up discount is open but off; no creeps on the board after minute 3; the town's storage is full.
        /// </summary>
        public static string HintLine(MatchState s, GameDefs d, int player)
        {
            if (!Active(s, d)) return "";
            if (Stream.On(s))
            {
                if (Full(s, d, player, Resource.Food) && CheckFeast(s, d, player) == EconResult.Ok) return FeastHint;
                return AnyFull(s, d, player) ? "Storage full: spend it on buildings, their levels or gear at the Hero Shop" : "";
            }
            var side = Side(s, player);
            int open = AllowedPercent(s, d, player);
            if (open > 0 && !side.DiscountOn) return "Your heroes are behind: turn on the catch-up discount at the Hero Shop (up to " + open + "% off)";
            var p = s.Players[player];
            if (s.Tick >= 1800 && p.BoardSlots != null)
            {
                int placed = 0;
                foreach (var x in p.BoardSlots) if (x >= 0) placed++;
                if (placed == 0) return "No creeps on your lanes: put tokens on the board so your heroes have creeps to farm";
            }
            // Loss-feedback round: a full food store with the feast ready names the feast (the HUD adds its button).
            if (Full(s, d, player, Resource.Food) && CheckFeast(s, d, player) == EconResult.Ok) return FeastHint;
            if (AnyFull(s, d, player)) return "Storage full: spend it on your heroes (Hero Shop, or provisions, bounties and hired hands at the town hall)";
            return "";
        }

        /// <summary>The hint line when the food store is full and a feast is ready.</summary>
        public const string FeastHint = "Food store full: hold a Feast for your heroes, or spend it at the Hero Shop";

        static int Stock(PlayerState p, Resource r)
        {
            return r == Resource.Food ? p.Food : r == Resource.Wood ? p.Wood : r == Resource.Gold ? p.Gold : r == Resource.Stone ? p.Stone : 0;
        }

        /// <summary>Whether the player's stock of the resource is at its storage limit (its haulers wait).</summary>
        public static bool Full(MatchState s, GameDefs d, int player, Resource r)
        {
            int cap = StorageCap(s, d, player);
            return cap != int.MaxValue && Stock(s.Players[player], r) >= cap * 1000L;
        }

        /// <summary>Whether any of the player's food, wood or gold is at its storage limit.</summary>
        public static bool AnyFull(MatchState s, GameDefs d, int player)
        {
            return Full(s, d, player, Resource.Food) || Full(s, d, player, Resource.Wood) || Full(s, d, player, Resource.Gold) || Full(s, d, player, Resource.Stone);
        }

        /// <summary>What a point gives a minute (milli-units, before the camps' output bonuses); long.MaxValue off Badlands.</summary>
        public static long PointPerMinute(MatchState s, GameDefs d, int point)
        {
            if (!Active(s, d) || d.econ.storage == null) return long.MaxValue;
            var rp = s.Map.ResourcePoints[point];
            if (rp.Kind == Resource.Wood && Land.On(s)) return long.MaxValue; // land round: the trees are the limit
            int perMinute = At(d.econ.storage.pointPerMinute, (int)rp.Kind - 1, 0);
            if (perMinute <= 0) return long.MaxValue;
            return (long)perMinute * 1000 * Gathering.Richness(d, rp) / 100;
        }

        static int PointPerTick(MatchState s, GameDefs d, int point)
        {
            long perMinute = PointPerMinute(s, d, point);
            return perMinute == long.MaxValue ? 0 : (int)(perMinute / TicksPerMinute);
        }

        static int PointBankMax(MatchState s, GameDefs d, int point)
        {
            var st = d.econ.storage;
            return st == null ? 0 : PointPerTick(s, d, point) * Math.Max(1, st.pointBankTicks);
        }

        /// <summary>
        /// A hauler is done loading at its camp: whether it may set off now. It waits while its town's stock of the
        /// resource is full, and while the point has not yet given enough for its load (base load, before bonuses);
        /// otherwise the point's bank pays for the load. Always true off Badlands.
        /// </summary>
        internal static bool TakeLoad(MatchState s, GameDefs d, Hauler h, Building camp)
        {
            if (!Active(s, d)) return true;
            if (Full(s, d, h.Owner, h.Kind)) return false;
            int point = Gathering.PointOf(s, d, camp);
            if (point < 0 || PointPerMinute(s, d, point) == long.MaxValue) return true;
            int need = BaseLoad(s, d, camp, point);
            if (need <= 0) return false; // land round: nothing left here
            if (s.Econ.PointBank[point] < need) return false;
            s.Econ.PointBank[point] -= need;
            return true;
        }

        /// <summary>Milli-units of one load before the camp's output bonuses (haulerLoad x richness x share).</summary>
        public static int BaseLoad(MatchState s, GameDefs d, Building camp, int point)
        {
            long load = (long)d.gather.haulerLoad * 1000 * Gathering.RichnessAt(s, d, point) / 100;
            load = load * Gathering.ShareYieldPercent(s, d, camp) / 100;
            return (int)(Land.On(s) ? load * Land.YieldPercent(s, d, camp) / 100 : load);
        }

        // ---------------- Checksum and validation ----------------

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var e = s.Econ;
            h.Add(e.Sides.Length);
            foreach (var x in e.Sides)
            {
                h.Add(x.Step); h.Add(x.DiscountOn); h.Add(x.DiscountTicks); h.Add(x.Provisions);
                h.Add(x.BountyTicks); h.Add(x.BountyCooldown); h.Add(x.HireTicks); h.Add(x.HireCooldown);
                h.Add(x.Provisioned); h.Add(x.Repairs); h.Add(x.Bounties); h.Add(x.Hires);
                h.Add(x.FeastTicks); h.Add(x.FeastCooldown); h.Add(x.Feasts); // loss-feedback round
            }
            h.Add(e.Heroes.Length);
            foreach (var x in e.Heroes) { h.Add(x.InZone); h.Add(x.ProvisionTicks); h.Add(x.ProvisionCooldown); }
            h.Add(e.PointBank.Length);
            foreach (var x in e.PointBank) h.Add(x);
            h.Add(e.RepairIds.Count);
            for (int i = 0; i < e.RepairIds.Count; i++) { h.Add(e.RepairIds[i]); h.Add(e.RepairReady[i]); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.econ;
            if (r == null) return;
            if (r.discount == null || r.storage == null || r.helps == null || r.levels == null || r.bot == null) { errors.Add("econ needs discount, storage, helps, levels and bot"); return; }
            if (r.discount.percent == null || r.discount.percent.Count == 0) errors.Add("econ.discount.percent needs at least one step");
        }

        static int At(List<int> list, int i, int fallback) { return list == null || i < 0 || i >= list.Count ? fallback : list[i]; }
    }
}
