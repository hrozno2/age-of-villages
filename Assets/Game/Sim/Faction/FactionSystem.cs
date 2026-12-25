using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The factions in a match: who plays which, and the little each faction keeps track of. Empty (no
    /// players) in a match where nobody has a faction; every field but the caches is in the checksum.</summary>
    public sealed class FactionState
    {
        /// <summary>Per player, the index of its faction in the faction rules, or -1 for none. Empty without factions.</summary>
        public int[] Of = new int[0];
        /// <summary>Per hero (parallel to MatchState.Heroes): Waystation haste ticks left; Reliquary charge carried.</summary>
        public int[] Haste = new int[0], Charge = new int[0];
        /// <summary>Per player: the Town Wall levels already paid back; gold earned from scrap, bounties and scrip.</summary>
        public int[] WallPaid = new int[0], Scrap = new int[0], Bounty = new int[0], Scrip = new int[0];
        /// <summary>Per player: ticks to the next Company Scrip pay day.</summary>
        public int[] ScripTimer = new int[0];

        // Copies of unit defs with a faction's speed in them, rebuilt when their source def or the speed changes.
        [NotSaved] internal UnitDef[] SpeedFrom, SpeedCopy;
        [NotSaved] internal int[] SpeedPercent;
    }

    /// <summary>
    /// Factions round. Each player may play a faction (MatchSetup.Factions); one with none plays exactly as before,
    /// and so does a match where nobody has one (no hook below changes a number then, and nothing enters the checksum).
    /// A faction changes, through hooks in the systems that compute each number:
    /// building cost (Placement, Match.Place), build time (a head start on the site), max health (TownTech.MaxHp),
    /// tower damage (TownTech.TowerDamage); wave unit cost, health and damage (WaveSystem) and speed (UnitStats);
    /// growth (PopulationSystem); hauler reach and load (GatherSystem, Gathering); the supply wagon's health; scrap
    /// and bounties on deaths (HeroRewards); favoured heroes' xp (HeroRewards.AddXp). Its unique building and its
    /// passive act in <see cref="Step"/> and in those hooks:
    /// <list type="bullet">
    /// <item>Courthouse (Compact): an enemy hero killed anywhere pays the town uniqueGold and every living hero of the
    /// town uniquePurse.</item>
    /// <item>Reliquary (Saints): heroes' ability cooldowns run uniquePercent faster; twice that within uniqueRadius tiles.</item>
    /// <item>Waystation (Kin): a hero that passes within uniqueRadius tiles of it rides uniquePercent faster for uniqueTicks.</item>
    /// <item>Boiler House (Dominion): the town's towers within uniqueRadius tiles of it hit uniquePercent harder.</item>
    /// <item>Posse Law (Compact): heroes respawn passivePercent sooner.</item>
    /// <item>Salvage Blessing (Saints): an enemy dying within passiveRadius tiles of a hero heals it passivePercent of its max hp.</item>
    /// <item>Hit and Run (Kin): a hero under half health moves passivePercent faster.</item>
    /// <item>Company Scrip (Dominion): every passiveTicks each hero is paid passivePurse gold.</item>
    /// </list>
    /// </summary>
    public static class FactionSystem
    {
        // ---------------- Setup ----------------

        /// <summary>Whether any player in the match has a faction.</summary>
        public static bool Active(MatchState s) { return s.Faction != null && s.Faction.Of.Length > 0; }

        /// <summary>Called at the end of CreateState: records each player's faction and, when any is set, adds the
        /// unique buildings to the end of the defs' buildings (once; the list and every index into it stay as they were).</summary>
        public static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            if (s.Faction == null) s.Faction = new FactionState();
            var r = d.factions;
            if (setup == null || setup.Factions == null || r == null || r.factions == null) return;
            if ((HouseRules.Read(d, setup.HouseRules) & HouseRule.Stream) != 0) return; // the core game: a faction is a name and a logo, nothing more
            var of = new int[s.Players.Length];
            bool any = false;
            for (int p = 0; p < of.Length; p++)
            {
                of[p] = p < setup.Factions.Length ? FactionDefs.Index(r, setup.Factions[p]) : -1;
                any |= of[p] >= 0;
            }
            if (!any) return;
            foreach (var f in r.factions)
                if (f != null && f.unique != null && DefIndex.Building(d, f.unique.id) < 0) d.buildings.Add(f.unique);
            var st = s.Faction;
            st.Of = of;
            int n = s.Heroes.Length;
            st.Haste = new int[n];
            st.Charge = new int[n];
            st.WallPaid = new int[of.Length];
            st.Scrap = new int[of.Length];
            st.Bounty = new int[of.Length];
            st.Scrip = new int[of.Length];
            st.ScripTimer = new int[of.Length];
            for (int p = 0; p < of.Length; p++)
            {
                var f = Def(s, d, p);
                if (f != null) st.ScripTimer[p] = f.passiveTicks;
            }
            // Favoured heroes start with a little gold in the purse.
            foreach (var h in s.Heroes)
                if (Favoured(s, d, h)) h.Purse += Def(s, d, h.Owner).favouredPurse * 1000;
        }

        /// <summary>The player's faction, or null.</summary>
        public static FactionDef Def(MatchState s, GameDefs d, int player)
        {
            if (s.Faction == null || player < 0 || player >= s.Faction.Of.Length || d.factions == null) return null;
            int i = s.Faction.Of[player];
            return i < 0 ? null : d.factions.factions[i];
        }

        /// <summary>The player's faction id, or null.</summary>
        public static string Id(MatchState s, GameDefs d, int player) { var f = Def(s, d, player); return f == null ? null : f.id; }

        /// <summary>Whether the hero is one its faction favours.</summary>
        public static bool Favoured(MatchState s, GameDefs d, HeroState h)
        {
            var f = h == null ? null : Def(s, d, h.Owner);
            if (f == null || f.favoured == null || d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count) return false;
            return f.favoured.Contains(d.heroes[h.Def].id);
        }

        /// <summary>The faction whose unique building this def is, or null for any other building.</summary>
        public static FactionDef UniqueOwner(GameDefs d, int def)
        {
            if (d.factions == null || d.factions.factions == null || def < 0 || def >= d.buildings.Count) return null;
            var id = d.buildings[def].id;
            foreach (var f in d.factions.factions)
                if (f != null && f.unique != null && f.unique.id == id) return f;
            return null;
        }

        /// <summary>Whether this player may place this def as far as factions go: any def but another faction's unique
        /// building (the view's build bar can use this to leave those out).</summary>
        public static bool Offered(MatchState s, GameDefs d, int player, int def)
        {
            var owner = UniqueOwner(d, def);
            return owner == null || owner == Def(s, d, player);
        }

        // ---------------- Buildings ----------------

        // allBuildings covers what a town places (not its hall, nor the lane towers); an entry by id covers anything.
        static int ModOf(FactionDef f, BuildingDef def, int field)
        {
            int total = 0;
            string id = def.id;
            if (f.allBuildings != null && def.laneTier == 0 && id != Placement.TownHallId) total += Field(f.allBuildings, field);
            if (f.buildings != null)
                for (int i = 0; i < f.buildings.Count; i++)
                    if (f.buildings[i] != null && f.buildings[i].id == id) total += Field(f.buildings[i], field);
            return total;
        }

        const int Cost = 0, BuildTime = 1, Hp = 2, Strength = 3;

        static int Field(BuildingMod m, int field)
        {
            switch (field)
            {
                case Cost: return m.cost;
                case BuildTime: return m.buildTime;
                case Hp: return m.hp;
                default: return m.strength;
            }
        }

        static int Percent(MatchState s, GameDefs d, int player, int def, int field)
        {
            var f = Def(s, d, player);
            if (f == null || def < 0 || def >= d.buildings.Count) return 0;
            return ModOf(f, d.buildings[def], field);
        }

        static int Scale(int value, int percent)
        {
            if (percent == 0) return value;
            long v = (long)value * (100 + percent) / 100;
            return v < 0 ? 0 : (int)v;
        }

        /// <summary>What this player pays for the def, in whole wood and gold (the def's own cost without a faction).</summary>
        public static void BuildingCost(MatchState s, GameDefs d, int player, int def, out int wood, out int gold) { BuildingCost(s, d, player, def, out wood, out gold, out _); }

        /// <summary>The same with its stone, which only the core game asks for.</summary>
        public static void BuildingCost(MatchState s, GameDefs d, int player, int def, out int wood, out int gold, out int stone)
        {
            if (Stream.NextIsFree(s, d, player, def) || BuildBoard.Free(s, d, player, def)) { wood = gold = stone = 0; return; } // the core game: the first camp and the first soldier building; the board's free station
            var b = d.buildings[def];
            int percent = Percent(s, d, player, def, Cost) + Stream.CopyPercent(s, d, player, def);
            wood = WheelSystem.Cost(s, d, Scale(b.costWood, percent)); // content wave: Gold Rain
            gold = WheelSystem.Cost(s, d, Scale(b.costGold, percent));
            stone = WheelSystem.Cost(s, d, Scale(b.costStone, percent));
        }

        /// <summary>A placed site's head start: a faction that builds faster starts it part done (with that part's health).</summary>
        public static void Placed(MatchState s, GameDefs d, Building b)
        {
            int head = HeadStart(s, d, b.Owner, b.Def);
            if (head <= 0) return;
            var def = d.buildings[b.Def];
            b.BuildProgress = head;
            long hp = (long)def.hp * head / def.buildTicks;
            b.Hp = hp < 1 ? 1 : (int)hp;
        }

        /// <summary>The build ticks a placed site of the def starts with for the player (0 without a faster builder).</summary>
        public static int HeadStart(MatchState s, GameDefs d, int player, int defIndex)
        {
            int percent = Percent(s, d, player, defIndex, BuildTime);
            if (percent >= 0) return 0;
            var def = d.buildings[defIndex];
            if (percent < -90) percent = -90;
            int head = (int)((long)def.buildTicks * -percent / 100);
            return head <= 0 || head >= def.buildTicks ? 0 : head;
        }

        /// <summary>The percent the faction adds to the building's max health (0 without one).</summary>
        public static int HpPercent(MatchState s, GameDefs d, Building b)
        {
            return Active(s) ? Percent(s, d, b.Owner, b.Def, Hp) : 0;
        }

        /// <summary>The percent the faction (and a Boiler House) adds to the tower's damage (0 without one).</summary>
        public static int TowerPercent(MatchState s, GameDefs d, Building b)
        {
            if (!Active(s)) return 0;
            int percent = Percent(s, d, b.Owner, b.Def, Strength);
            var f = Def(s, d, b.Owner);
            if (f != null && FactionDefs.Effect(f) == FactionEffect.BoilerHouse && UniqueNear(s, d, b.Owner, f, Centre(d, b), f.uniqueRadius))
                percent += f.uniquePercent;
            return percent;
        }

        /// <summary>The percent the faction adds to the town's growth.</summary>
        public static int GrowthPercent(MatchState s, GameDefs d, int player)
        {
            var f = Active(s) ? Def(s, d, player) : null;
            return f == null ? 0 : f.growthPercent;
        }

        /// <summary>Milli-tiles a hauler of this player hands over beyond gather.deliverReach.</summary>
        public static int GatherReach(MatchState s, GameDefs d, int player)
        {
            var f = Active(s) ? Def(s, d, player) : null;
            return f == null ? 0 : f.gatherReach;
        }

        /// <summary>The hauler load with the faction's carry in it.</summary>
        public static int Load(MatchState s, GameDefs d, int player, int load)
        {
            var f = Active(s) ? Def(s, d, player) : null;
            return f == null ? load : Scale(load, f.carryPercent);
        }

        /// <summary>The supply wagon's health with the faction's change in it.</summary>
        public static int WagonHp(MatchState s, GameDefs d, int player, int hp)
        {
            var f = Active(s) ? Def(s, d, player) : null;
            return f == null ? hp : System.Math.Max(1, Scale(hp, f.wagonHpPercent));
        }

        // ---------------- Units ----------------

        static int UnitPercent(FactionDef f, string id, int field)
        {
            int total = 0;
            if (f.allUnits != null) total += UnitField(f.allUnits, field);
            if (f.units != null)
                for (int i = 0; i < f.units.Count; i++)
                    if (f.units[i] != null && f.units[i].id == id) total += UnitField(f.units[i], field);
            return total;
        }

        const int UCost = 0, USpeed = 1, UHp = 2, UDamage = 3;

        static int UnitField(UnitMod m, int field)
        {
            switch (field)
            {
                case UCost: return m.cost;
                case USpeed: return m.speed;
                case UHp: return m.hp;
                default: return m.damage;
            }
        }

        /// <summary>A wave unit's food or gold cost (milli-units) for this player.</summary>
        public static int UnitCost(MatchState s, GameDefs d, int player, int unitDef, int cost)
        {
            var f = Active(s) ? Def(s, d, player) : null;
            if (f == null || unitDef < 0 || unitDef >= d.units.Count) return cost;
            return Scale(cost, UnitPercent(f, d.units[unitDef].id, UCost));
        }

        /// <summary>A wave unit just fielded: its health and damage with the faction's change in them.</summary>
        public static void Spawned(MatchState s, GameDefs d, Unit u)
        {
            var f = Active(s) ? Def(s, d, u.Owner) : null;
            if (f == null || u.Def < 0 || u.Def >= d.units.Count) return;
            var id = d.units[u.Def].id;
            int hp = UnitPercent(f, id, UHp), damage = UnitPercent(f, id, UDamage);
            if (hp != 0)
            {
                u.PlainMaxHp = System.Math.Max(1, Scale(u.PlainMaxHp, hp));
                u.MaxHp = System.Math.Max(1, Scale(u.MaxHp, hp));
                u.Hp = u.MaxHp;
            }
            if (damage != 0)
            {
                u.PlainDamage = System.Math.Max(1, Scale(u.PlainDamage, damage));
                u.Damage = System.Math.Max(1, Scale(u.Damage, damage));
            }
        }

        /// <summary>The unit's stats with its faction's speed in them: wave units by the faction's unit changes; heroes by
        /// the Waystation's haste and Hit and Run. The def itself when nothing changes (and in every match without factions).</summary>
        public static UnitDef Speed(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            if (!Active(s) || def == null || u.Owner < 0 || u.Owner >= s.Faction.Of.Length) return def;
            var f = Def(s, d, u.Owner);
            if (f == null) return def;
            int percent = 0, slot;
            if (u.IsHero)
            {
                if (u.HeroIndex < 0 || u.HeroIndex >= s.Faction.Haste.Length) return def;
                if (s.Faction.Haste[u.HeroIndex] > 0) percent += f.uniquePercent;
                if (FactionDefs.Passive(f) == FactionPassive.HitAndRun && (long)u.Hp * 2 < u.MaxHp) percent += f.passivePercent;
                slot = (d.units == null ? 0 : d.units.Count) * s.Players.Length + u.HeroIndex;
            }
            else
            {
                if (u.Def < 0 || u.Def >= d.units.Count) return def;
                percent = UnitPercent(f, d.units[u.Def].id, USpeed);
                slot = u.Owner * d.units.Count + u.Def;
            }
            if (percent == 0) return def;
            return Copy(s, slot, def, percent);
        }

        static UnitDef Copy(MatchState s, int slot, UnitDef def, int percent)
        {
            var st = s.Faction;
            int need = slot + 1;
            if (st.SpeedCopy == null || st.SpeedCopy.Length < need)
            {
                int size = System.Math.Max(need, 64);
                System.Array.Resize(ref st.SpeedCopy, size);
                System.Array.Resize(ref st.SpeedFrom, size);
                System.Array.Resize(ref st.SpeedPercent, size);
            }
            var copy = st.SpeedCopy[slot];
            if (copy != null && ReferenceEquals(st.SpeedFrom[slot], def) && st.SpeedPercent[slot] == percent) return copy;
            copy = new UnitDef
            {
                id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = def.range, cooldownTicks = def.cooldownTicks,
                speed = System.Math.Max(1, Scale(def.speed, percent)), splashRadius = def.splashRadius, costFood = def.costFood,
                costGold = def.costGold, targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
            };
            st.SpeedCopy[slot] = copy;
            st.SpeedFrom[slot] = def;
            st.SpeedPercent[slot] = percent;
            return copy;
        }

        // ---------------- Heroes ----------------

        /// <summary>The xp a hero gains, with its faction's favoured-hero bonus in it.</summary>
        public static int Xp(MatchState s, GameDefs d, HeroState h, int xp)
        {
            if (!Active(s) || !Favoured(s, d, h)) return xp;
            return Scale(xp, Def(s, d, h.Owner).favouredXpPercent);
        }

        /// <summary>A hero just died and started its respawn wait: Posse Law shortens it.</summary>
        public static void HeroDown(MatchState s, GameDefs d, HeroState h)
        {
            var f = Active(s) && h != null ? Def(s, d, h.Owner) : null;
            if (f == null || FactionDefs.Passive(f) != FactionPassive.PosseLaw) return;
            h.RespawnTicks = System.Math.Max(1, Scale(h.RespawnTicks, -f.passivePercent));
        }

        /// <summary>A unit died (before it leaves the field): Saints scrap, the Courthouse's bounty, Salvage Blessing.</summary>
        public static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            if (!Active(s)) return;
            var st = s.Faction;
            for (int p = 0; p < st.Of.Length; p++)
            {
                var f = Def(s, d, p);
                if (f == null) continue;
                if (f.scrapUnitGold > 0 && NearHall(s, d, p, dead.Pos, f.scrapRadius))
                {
                    s.Players[p].Gold += f.scrapUnitGold * 1000;
                    st.Scrap[p] += f.scrapUnitGold;
                }
                if (!Sides.Hostile(s, dead.Owner, p) || dead.Owner == Camps.Neutral) continue;
                var effect = FactionDefs.Effect(f);
                if (effect == FactionEffect.Courthouse && dead.IsHero && HasUnique(s, d, p, f))
                {
                    s.Players[p].Gold += f.uniqueGold * 1000;
                    st.Bounty[p] += f.uniqueGold;
                    for (int slot = 0; slot < s.TeamSize; slot++)
                    {
                        var h = Teams.At(s, p, slot);
                        if (h != null && h.UnitId != 0) h.Purse += f.uniquePurse * 1000;
                    }
                }
                if (FactionDefs.Passive(f) == FactionPassive.SalvageBlessing)
                {
                    long r = (long)f.passiveRadius * Geo.Tile;
                    for (int slot = 0; slot < s.TeamSize; slot++)
                    {
                        var hu = HeroSystem.HeroUnit(s, Teams.At(s, p, slot));
                        if (hu == null || hu.Hp <= 0 || Geo.DistSq(hu.Pos, dead.Pos) > r * r) continue;
                        hu.Hp = System.Math.Min(hu.MaxHp, hu.Hp + (int)((long)hu.MaxHp * f.passivePercent / 100));
                    }
                }
            }
        }

        /// <summary>A building was destroyed (before it is removed): Saints scrap.</summary>
        public static void BuildingDestroyed(MatchState s, GameDefs d, Building b)
        {
            if (!Active(s)) return;
            var st = s.Faction;
            var def = d.buildings[b.Def];
            for (int p = 0; p < st.Of.Length; p++)
            {
                var f = Def(s, d, p);
                if (f == null || f.scrapBuildingPercent <= 0 || !NearHall(s, d, p, Centre(d, b), f.scrapRadius)) continue;
                int gold = (int)((long)(def.costWood + def.costGold + def.costStone) * f.scrapBuildingPercent / 100);
                if (gold <= 0) continue;
                s.Players[p].Gold += gold * 1000;
                st.Scrap[p] += gold;
            }
        }

        // ---------------- The tick ----------------

        /// <summary>Unique buildings and passives that act over time: Reliquary charge, Waystation haste, Company Scrip,
        /// and the Town Wall paid back. Nothing without factions.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s)) return;
            var st = s.Faction;
            for (int i = 0; i < st.Haste.Length && i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (st.Haste[i] > 0) st.Haste[i]--;
                var f = Def(s, d, h.Owner);
                if (f == null) continue;
                var u = HeroSystem.HeroUnit(s, h);
                var effect = FactionDefs.Effect(f);
                if (effect == FactionEffect.Waystation && u != null && UniqueNear(s, d, h.Owner, f, u.Pos, f.uniqueRadius))
                    st.Haste[i] = f.uniqueTicks;
                if (effect == FactionEffect.Reliquary) Charge(s, d, f, h, u, i);
            }
            for (int p = 0; p < st.Of.Length; p++)
            {
                var f = Def(s, d, p);
                if (f == null) continue;
                if (FactionDefs.Passive(f) == FactionPassive.CompanyScrip && f.passiveTicks > 0 && --st.ScripTimer[p] <= 0)
                {
                    st.ScripTimer[p] = f.passiveTicks;
                    for (int slot = 0; slot < s.TeamSize; slot++)
                    {
                        var h = Teams.At(s, p, slot);
                        if (h == null) continue;
                        h.Purse += f.passivePurse * 1000;
                        st.Scrip[p] += f.passivePurse;
                    }
                }
                if (f.wallRefundPercent > 0) WallRefund(s, d, f, p);
            }
        }

        // Reliquary: while one stands, a hero's ability cooldown runs uniquePercent faster (twice that within its radius).
        static void Charge(MatchState s, GameDefs d, FactionDef f, HeroState h, Unit u, int i)
        {
            if (s.Team == null || s.Team.Heroes == null || i >= s.Team.Heroes.Length) return;
            var t = s.Team.Heroes[i];
            if (t == null || t.AbilityCooldown <= 0 || !HasUnique(s, d, h.Owner, f)) return;
            int percent = f.uniquePercent;
            if (u != null && UniqueNear(s, d, h.Owner, f, u.Pos, f.uniqueRadius)) percent *= 2;
            var st = s.Faction;
            st.Charge[i] += percent;
            int extra = st.Charge[i] / 100;
            st.Charge[i] %= 100;
            if (extra > 0) t.AbilityCooldown = System.Math.Max(0, t.AbilityCooldown - extra);
        }

        // Compact: a part of each Town Wall level's price comes back once it is paid for.
        static void WallRefund(MatchState s, GameDefs d, FactionDef f, int p)
        {
            var side = FortSystem.Side(s, p);
            if (side == null) return;
            int paid = System.Math.Max(side.Level, side.Pending);
            var st = s.Faction;
            while (st.WallPaid[p] < paid)
            {
                st.WallPaid[p]++;
                var price = FortSystem.LevelPrice(d, st.WallPaid[p]);
                s.Players[p].Wood += (int)((long)price.Wood * f.wallRefundPercent * 10);
                s.Players[p].Gold += (int)((long)price.Gold * f.wallRefundPercent * 10);
                s.Players[p].Stone += (int)((long)price.Stone * f.wallRefundPercent * 10);
            }
        }

        // ---------------- Helpers ----------------

        static Vec2i Centre(GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            return new Vec2i(b.Origin.X * Geo.Tile + def.width * Geo.Tile / 2, b.Origin.Y * Geo.Tile + def.height * Geo.Tile / 2);
        }

        static bool NearHall(MatchState s, GameDefs d, int player, Vec2i at, int tiles)
        {
            if (tiles <= 0 || player >= s.Map.TownHalls.Length) return false;
            long r = (long)tiles * Geo.Tile;
            return Geo.DistSq(at, Defence.HallCentre(s, d, player)) <= r * r;
        }

        /// <summary>Whether the player has a complete, standing unique building of its faction.</summary>
        public static bool HasUnique(MatchState s, GameDefs d, int player, FactionDef f)
        {
            return CountUnique(s, d, player, f, true) > 0;
        }

        /// <summary>The player's standing unique buildings of its faction (complete only, or sites too).</summary>
        public static int CountUnique(MatchState s, GameDefs d, int player, FactionDef f, bool completeOnly)
        {
            if (f == null || f.unique == null) return 0;
            int def = DefIndex.Building(d, f.unique.id);
            int n = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Def == def && b.Hp > 0 && (b.Complete || !completeOnly)) n++;
            }
            return n;
        }

        // A complete, standing unique building of the player's within this many tiles of the point (from its footprint).
        static bool UniqueNear(MatchState s, GameDefs d, int player, FactionDef f, Vec2i at, int tiles)
        {
            if (f.unique == null) return false;
            int def = DefIndex.Building(d, f.unique.id);
            long r = (long)tiles * Geo.Tile;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Def != def || b.Hp <= 0 || !b.Complete) continue;
                if (Geo.DistSq(MovementSystem.NearestPoint(d, b, at), at) <= r * r) return true;
            }
            return false;
        }

        /// <summary>Every faction value that changes, in order; nothing when no player has a faction.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!Active(s)) return;
            var st = s.Faction;
            Add(ref h, st.Of); Add(ref h, st.Haste); Add(ref h, st.Charge); Add(ref h, st.WallPaid);
            Add(ref h, st.Scrap); Add(ref h, st.Bounty); Add(ref h, st.Scrip); Add(ref h, st.ScripTimer);
        }

        static void Add(ref Match.Fnv h, int[] a)
        {
            h.Add(a.Length);
            for (int i = 0; i < a.Length; i++) h.Add(a[i]);
        }
    }
}
