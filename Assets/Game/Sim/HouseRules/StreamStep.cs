namespace AgeOfVillages.Sim
{
    public enum StepKind : byte { None, Build, Staff, Level, All, Shop, Hall }

    /// <summary>The most useful next thing a town in the core game can do, in one line with a button.</summary>
    public struct NextStep
    {
        public StepKind Kind;
        public string Text, Button;
        /// <summary>The building def to place, or the building or trail the button is about.</summary>
        public int Subject;
        /// <summary>It cannot be paid yet: the line says what for.</summary>
        public bool Saving;
    }

    /// <summary>Finds a town's <see cref="NextStep"/>; reads the state only. Plain ASCII, one short line.</summary>
    public static partial class StreamStep
    {
        public static NextStep For(MatchState s, GameDefs d, int player)
        {
            if (!Stream.On(s)) return default(NextStep);
            var p = s.Players[player];
            var r = d.houseRules.stream;
            int posts = 0, alive = 0, room = 0;
            Building unstaffed = null, cheapest = null;
            var kinds = new System.Collections.Generic.HashSet<int>();
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)) continue;
                posts++;
                kinds.Add(b.Def);
                if (!b.Complete) continue;
                if (!Stream.Works(d, b)) { if (unstaffed == null) unstaffed = b; continue; }
                room += Stream.Room(d, b);
                if (TownTech.Level(s, b) < d.tech.maxLevel && (cheapest == null || TownTech.Level(s, b) < TownTech.Level(s, cheapest))) cheapest = b;
            }
            foreach (var u in s.Units) if (u.Owner == player && !u.IsHero && u.Hp > 0) alive++;

            if (posts == 0) return Place(s, d, player, "sheriff", (s.HouseRules.FreeBuilding[player] == 0 ? "Your first soldier building is free. " : "") + "A Sheriff's Office sends defenders.");
            foreach (var id in new[] { "homestead", "lumbercamp", "mine" })
                if (!Has(s, d, player, id)) return Place(s, d, player, id, id == "homestead" ? "No food yet: people only come when they can eat." : id == "lumbercamp" ? "No wood yet: everything you build needs it." : "No gold yet: soldiers' buildings and gear need it.");
            if (p.Population >= p.PopulationCap && !Building(s, player, d, "house")) return Place(s, d, player, "house", "No room for more people: " + p.Population + " of " + p.PopulationCap + ".");
            if (unstaffed != null && d.buildings[unstaffed.Def].requiresPower && !unstaffed.Powered) // the electric ones need a Generator
            {
                string name = d.buildings[unstaffed.Def].name;
                bool idle = PowerSystem.Why(s, d, unstaffed) == PowerSystem.Lack.GeneratorIdle;
                var cold = idle ? s.Buildings.Find(g => g.Owner == player && g.Complete && g.Assigned == 0 && d.buildings[g.Def].powerRadius > 0) : null;
                if (cold != null) return new NextStep { Kind = StepKind.Staff, Subject = cold.Id, Text = name + " has no power: nobody works at your Generator.", Button = "Send one" };
                int gen = DefIndex.Building(d, "generator");
                if (!idle) return Place(s, d, player, "generator", name + " has no power, so it sends nothing: a Generator within " + (gen >= 0 ? d.buildings[gen].powerRadius : 0) + " tiles runs it.");
            }
            else if (unstaffed != null) return new NextStep { Kind = StepKind.Staff, Subject = unstaffed.Id, Text = d.buildings[unstaffed.Def].name + ": nobody works there, so it sends no soldiers.", Button = "Send one" };
            var place = PlaceStep(s, d, player);
            if (place.Kind != StepKind.None) return place;
            if (alive >= room)
            {
                string next = Stream.AtCap(s, d, player, DefIndex.Building(d, "sheriff")) ? null : "sheriff";
                foreach (var k in r.kinds)
                {
                    int def = SoldierBuilding(d, k.unit);
                    if (def < 0 || kinds.Contains(def) || BuildBoard.HallTierFor(s, d, player, def) > TownTech.HallTier(s, player) || !Stream.Offered(s, d, def, player)) continue;
                    next = d.buildings[def].id;
                    break;
                }
                if (next != null) return Place(s, d, player, next, "Soldiers " + alive + " of " + room + ": another soldier building sends more.");
            }
            if (cheapest != null && TownTech.CheckLevel(s, d, player, cheapest.Id) == TechResult.Ok)
                return new NextStep { Kind = StepKind.Level, Subject = cheapest.Id, Text = d.buildings[cheapest.Def].name + " can go up to level " + (TownTech.Level(s, cheapest) + 1) + ": its soldiers get " + r.levelPercent + "% stronger.", Button = "Upgrade" };
            if (TownTech.CheckTier(s, d, player) == TechResult.Ok)
                return new NextStep { Kind = StepKind.Hall, Text = "The Town Hall can grow: more ground and new buildings.", Button = "Grow" };
            if (posts >= 3 && s.HouseRules.AllWait[player] == 0)
            {
                int lane = Stream.WeakTrail(s, d, player);
                if (lane >= 0) return new NextStep { Kind = StepKind.All, Subject = lane, Text = PlayHints.LaneNames[lane] + " looks weakest: send everybody there for a while.", Button = "All there" };
            }
            return default(NextStep);
        }

        static int SoldierBuilding(GameDefs d, string unit)
        {
            for (int i = 0; i < d.buildings.Count; i++) if (d.buildings[i].unlocksUnit == unit) return i;
            return -1;
        }

        static bool Has(MatchState s, GameDefs d, int player, string id)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && d.buildings[b.Def].id == id) return true;
            return false;
        }

        // Whether one is going up now.
        static bool Building(MatchState s, int player, GameDefs d, string id)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && !b.Complete && d.buildings[b.Def].id == id) return true;
            return false;
        }

        static NextStep Place(MatchState s, GameDefs d, int player, string id, string text)
        {
            int def = DefIndex.Building(d, id);
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold);
            var p = s.Players[player];
            int needWood = wood - p.Wood / 1000, needGold = gold - p.Gold / 1000;
            string name = d.buildings[def].name;
            if (needWood <= 0 && needGold <= 0) return new NextStep { Kind = StepKind.Build, Subject = def, Text = text, Button = name };
            string need = (needWood > 0 ? needWood + " wood" : "") + (needWood > 0 && needGold > 0 ? " and " : "") + (needGold > 0 ? needGold + " gold" : "");
            return new NextStep { Kind = StepKind.Build, Subject = def, Text = text + " " + name + ": " + need + " to go.", Button = name, Saving = true };
        }
    }
}
