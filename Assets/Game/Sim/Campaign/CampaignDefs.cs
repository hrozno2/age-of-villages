using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// The numbers of "The Long Dry" read from campaign.json: rules, factions, temperaments, terrain kinds, specials,
    /// battle modifiers and the 24 territories with their links. Names and lines live elsewhere (campaign-text.json,
    /// the lore lane's); everything here is ids and integers.
    /// </summary>
    public sealed class CampaignDefs
    {
        public CampaignRules Rules = new CampaignRules();
        public readonly List<FactionDef> Factions = new List<FactionDef>();
        public readonly List<TemperamentDef> Temperaments = new List<TemperamentDef>();
        public readonly List<TerrainDef> Terrains = new List<TerrainDef>();
        public readonly List<SpecialDef> Specials = new List<SpecialDef>();
        public readonly List<ModifierDef> Modifiers = new List<ModifierDef>();
        public readonly List<TerritoryDef> Territories = new List<TerritoryDef>();

        /// <summary>Index of the faction with this id, or -1.</summary>
        public int Faction(string id) { for (int i = 0; i < Factions.Count; i++) if (Factions[i].Id == id) return i; return -1; }
        public int Territory(string id) { for (int i = 0; i < Territories.Count; i++) if (Territories[i].Id == id) return i; return -1; }
        public TemperamentDef Temperament(string id) { foreach (var t in Temperaments) if (t.Id == id) return t; return Temperaments.Count > 0 ? Temperaments[0] : new TemperamentDef(); }
        public TerrainDef Terrain(string id) { foreach (var t in Terrains) if (t.Id == id) return t; return new TerrainDef { Id = id }; }
        public SpecialDef Special(string id) { foreach (var t in Specials) if (t.Id == id) return t; return new SpecialDef { Id = id }; }
        public ModifierDef Modifier(string id) { foreach (var t in Modifiers) if (t.Id == id) return t; return null; }

        /// <summary>Whether territories a and b (indexes) are joined.</summary>
        public bool Adjacent(int a, int b)
        {
            var n = Territories[a].Links;
            for (int i = 0; i < n.Length; i++) if (n[i] == b) return true;
            return false;
        }

        /// <summary>Reads campaign.json's text. Links are made both ways and checked against the territory list.</summary>
        public static CampaignDefs Parse(string json)
        {
            var root = JsonNode.Parse(json);
            var d = new CampaignDefs();
            var r = root["rules"];
            if (r != null) d.Rules = CampaignRules.From(r);
            Each(root, "factions", n => d.Factions.Add(new FactionDef
            {
                Id = n.StringOr("id", ""), Capital = n.StringOr("capital", ""), Temperament = n.StringOr("temperament", ""),
                Start = n.Strings("start"),
            }));
            Each(root, "temperaments", n => d.Temperaments.Add(TemperamentDef.From(n)));
            Each(root, "terrains", n => d.Terrains.Add(new TerrainDef
            {
                Id = n.StringOr("id", ""), Defence = n.IntOr("defence", 0), Layout = n.StringOr("layout", "Badlands"),
                Weather = n.StringOr("weather", null), Modifiers = n.Strings("modifiers"),
            }));
            Each(root, "specials", n => d.Specials.Add(new SpecialDef
            {
                Id = n.StringOr("id", ""), Gold = n.IntOr("gold", 0), Food = n.IntOr("food", 0),
                StartGold = n.IntOr("startGold", 0), WavePercent = n.IntOr("wavePercent", 0),
                FreeBuilding = n.StringOr("freeBuilding", ""), Value = n.IntOr("value", 0),
            }));
            Each(root, "modifiers", n => d.Modifiers.Add(new ModifierDef
            {
                Id = n.StringOr("id", ""), Side = n.StringOr("side", "defender"), StartGold = n.IntOr("startGold", 0),
                WavePercent = n.IntOr("wavePercent", 0), FreeBuilding = n.StringOr("freeBuilding", ""),
            }));
            var links = new List<string[]>();
            Each(root, "territories", n =>
            {
                d.Territories.Add(new TerritoryDef
                {
                    Id = n.StringOr("id", ""), X = n.IntOr("x", 0), Y = n.IntOr("y", 0), Terrain = n.StringOr("terrain", ""),
                    Gold = n.IntOr("gold", 0), Food = n.IntOr("food", 0), Special = n.StringOr("special", ""),
                    Layout = n.StringOr("layout", ""), Modifiers = n.Strings("modifiers"), Capital = n.BoolOr("capital", false),
                    Unknown = n.BoolOr("unknown", false), Spine = n.IntOr("spine", 0),
                    DiscoveryGold = n.IntOr("discoveryGold", 0), DiscoveryFood = n.IntOr("discoveryFood", 0),
                    DiscoveryModifier = n.StringOr("discoveryModifier", ""),
                });
                links.Add(n.Strings("links"));
            });
            var sets = new List<int>[d.Territories.Count];
            for (int i = 0; i < sets.Length; i++) sets[i] = new List<int>();
            for (int i = 0; i < links.Count; i++)
                foreach (var id in links[i])
                {
                    int j = d.Territory(id);
                    if (j < 0 || j == i) throw new FormatException("campaign json: " + d.Territories[i].Id + " links to unknown " + id);
                    if (!sets[i].Contains(j)) sets[i].Add(j);
                    if (!sets[j].Contains(i)) sets[j].Add(i);
                }
            for (int i = 0; i < sets.Length; i++) { sets[i].Sort(); d.Territories[i].Links = sets[i].ToArray(); }
            for (int i = 0; i < d.Territories.Count; i++)
                if (string.IsNullOrEmpty(d.Territories[i].Layout)) d.Territories[i].Layout = d.Terrain(d.Territories[i].Terrain).Layout;
            foreach (var f in d.Factions)
                if (d.Territory(f.Capital) < 0) throw new FormatException("campaign json: faction " + f.Id + " has unknown capital " + f.Capital);
            return d;
        }

        static void Each(JsonNode root, string key, Action<JsonNode> add)
        {
            var a = root[key];
            if (a == null || a.Type != JsonNode.Kind.Array) return;
            foreach (var n in a.Items) add(n);
        }
    }

    /// <summary>Campaign-wide numbers. Gold and food are whole units.</summary>
    public sealed class CampaignRules
    {
        public int StartGold = 200, StartFood = 100, BaseGold = 20, BaseFood = 10;
        /// <summary>Win by holding this many territories (or every rival capital).</summary>
        public int WinTerritories = 18;
        /// <summary>A campaign still running after this many turns ends with the biggest holder as the winner.</summary>
        public int MaxTurns = 150;
        public int AttackFood = 30, AttackGold = 0;
        /// <summary>Extra food an attack costs for each territory the attacker holds (0: the flat AttackFood).</summary>
        public int AttackFoodPerTerritory = 0;
        public int FortifyGold = 120, FortifyMax = 3, FortifyDefence = 12;
        /// <summary>Per fort level, the defender's extra battle bonus in a match there.</summary>
        public int FortifyWavePercent = 10, FortifyStartGold = 50;
        /// <summary>Bonuses bought for the next battle: price per step, what a step gives, steps at most.</summary>
        public int BuyGoldPrice = 100, BuyGoldAmount = 150, BuyWavePrice = 120, BuyWavePercent = 10, BuyBuildingPrice = 150, BuyMaxSteps = 2;
        public string BuyBuilding = "watchtower";
        /// <summary>Caps on what held territories add to one battle.</summary>
        public int MaxStartGold = 600, MaxWavePercent = 40, MaxFreeBuildings = 3;
        /// <summary>Strength in a rule-resolved battle.</summary>
        public int AttackBase = 50, DefendBase = 40, NeutralDefence = 30, CapitalDefence = 20, PerTerritory = 3, PerTerritoryCap = 30;
        public int StrengthPerBonusGold = 1, BonusGoldUnit = 25, StrengthPerWavePercent = 1, StrengthPerBuilding = 4, HumanEdge = 0;
        public int AllyStrength = 15, AllyStartGold = 100, AllyWavePercent = 10, AllyHelpGold = 60;
        /// <summary>Relations: score bounds, the penalties and gains, drift per turn towards 0.</summary>
        public int RelationMin = -100, RelationMax = 100, RelationDrift = 2;
        public int WarPenalty = 40, BetrayPenalty = 70, BetrayWitnessPenalty = 15, BreakPactPenalty = 30, TradeGain = 6, PactGain = 15, HelpGain = 8, TakenPenalty = 15;
        /// <summary>A faction holding at least this many and this percent of the next biggest is "far ahead".</summary>
        public int LeaderMinTerritories = 8, LeaderPercent = 150, GangUpPenalty = 6;
        /// <summary>A faction at or under this many territories counts as weak and seeks pacts.</summary>
        public int WeakTerritories = 3;
        /// <summary>Offers last this many turns; leases this many; a new peace is kept at least PeaceTurns; a war
        /// must run WarMinTurns before peace; peace is taken at this much trust (less when weak).</summary>
        public int OfferTurns = 1, LeaseTurns = 5, PeaceTurns = 3, WarMinTurns = 2, PeaceNeed = -25, PeaceNeedWeak = -60;
        /// <summary>An AI attacks only at this chance to win or better, in tenths of a percent.</summary>
        public int AiMinChance = 300;
        /// <summary>Value of a unit of food in gold, for trades, in percent.</summary>
        public int FoodValuePercent = 100;
        /// <summary>When non-zero, winning by territory count also requires the final spine discovery.</summary>
        public int WinNeedsFinalSpine = 1;
        /// <summary>Extra AI score for attacking an unlocked spine territory.</summary>
        public int SpineTargetBonus = 120;

        public static CampaignRules From(JsonNode n)
        {
            var r = new CampaignRules();
            foreach (var f in typeof(CampaignRules).GetFields())
            {
                string key = char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1);
                var v = n[key];
                if (v == null) continue;
                if (f.FieldType == typeof(int) && v.Type == JsonNode.Kind.Int) f.SetValue(r, v.Int);
                else if (f.FieldType == typeof(string) && v.Type == JsonNode.Kind.String) f.SetValue(r, v.Text);
            }
            return r;
        }
    }

    public sealed class FactionDef
    {
        public string Id, Capital, Temperament;
        /// <summary>Territories held at the start besides the capital.</summary>
        public string[] Start;
    }

    /// <summary>How a leader weighs deals and war; four distinct ones in campaign.json. Percents unless said.</summary>
    public sealed class TemperamentDef
    {
        public string Id = "";
        /// <summary>How much more a deal must give than it asks before this leader takes it.</summary>
        public int Greed = 100;
        /// <summary>Relation needed to accept a pact (lowered when weak, see WeakPactDiscount).</summary>
        public int PactNeed = 20, WeakPactDiscount = 30;
        /// <summary>Chance per turn to attack when it can, and extra chance against a faction it is at peace with.</summary>
        public int Aggression = 50, PeacefulAttack = 5;
        /// <summary>Chance per turn to break a pact with a faction that is far ahead or weak beside it.</summary>
        public int Betray = 5;
        /// <summary>How hard betrayal lands (percent of the penalty) and how much is still held against the doer.</summary>
        public int Grudge = 100, GrudgePerBetrayal = 15;
        /// <summary>Chance to answer a call for help, and the gold kept back before helping.</summary>
        public int Helpful = 50, Reserve = 100;
        /// <summary>Gold kept before spending on forts; chance per turn to fortify a threatened border.</summary>
        public int FortifyChance = 30;

        public static TemperamentDef From(JsonNode n)
        {
            var t = new TemperamentDef();
            foreach (var f in typeof(TemperamentDef).GetFields())
            {
                string key = char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1);
                var v = n[key];
                if (v == null) continue;
                if (f.FieldType == typeof(int) && v.Type == JsonNode.Kind.Int) f.SetValue(t, v.Int);
                else if (f.FieldType == typeof(string) && v.Type == JsonNode.Kind.String) f.SetValue(t, v.Text);
            }
            return t;
        }
    }

    public sealed class TerrainDef
    {
        public string Id = "", Layout = "Badlands";
        /// <summary>Weather id from defs.json that battles on this terrain use, or null for none.</summary>
        public string Weather;
        public int Defence;
        public string[] Modifiers = new string[0];
    }

    /// <summary>A territory's one special: income, and the battle bonus it gives its holder.</summary>
    public sealed class SpecialDef
    {
        public string Id = "", FreeBuilding = "";
        public int Gold, Food, StartGold, WavePercent;
        /// <summary>Worth in gold of a turn's lease, for trades.</summary>
        public int Value;
    }

    /// <summary>A change to a match fought on a territory: side "attacker", "defender" or "both".</summary>
    public sealed class ModifierDef
    {
        public string Id = "", Side = "defender", FreeBuilding = "";
        public int StartGold, WavePercent;
    }

    public sealed class TerritoryDef
    {
        public string Id = "", Terrain = "", Special = "", Layout = "";
        /// <summary>Map position in percentage (0 to 100, origin top left).</summary>
        public int X, Y;
        public int Gold, Food;
        public bool Capital, Unknown;
        /// <summary>1..N for the ordered story spine; 0 if outside the spine.</summary>
        public int Spine;
        public int DiscoveryGold, DiscoveryFood;
        public string DiscoveryModifier = "";
        public string[] Modifiers = new string[0];
        /// <summary>Indexes of joined territories, ascending.</summary>
        public int[] Links = new int[0];
    }
}
