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
        /// <summary>The relics hidden in the unknown lands, one per region at most.</summary>
        public readonly List<TreasureDef> Treasures = new List<TreasureDef>();
        /// <summary>One battle per territory (goal, twist, tier), in the data's order; and the difficulties to choose from.</summary>
        public readonly List<BattleDef> Battles = new List<BattleDef>();
        public readonly List<DifficultyDef> Difficulties = new List<DifficultyDef>();
        /// <summary>What the people of some unclaimed lands offer the player (CampaignDeals.cs), one per territory at most.</summary>
        public readonly List<DealDef> Deals = new List<DealDef>();
        /// <summary>The heroes who join the player with a land (CampaignHeroes.cs).</summary>
        public readonly List<HeroGift> Heroes = new List<HeroGift>();
        BattleDef[] battleAt = new BattleDef[0];
        /// <summary>Index of the Elder Pact (the faction marked "elder"), or -1: without one the story rules are off.</summary>
        public int Elder = -1;
        /// <summary>Territory indexes of the story's midpoint finds (the ancient elves, the hags' mark, the Glacians), or -1.</summary>
        public int StoryElves = -1, StoryHags = -1, StoryGlacians = -1;

        public TreasureDef TreasureAt(int territory) { foreach (var t in Treasures) if (t.Index == territory) return t; return null; }

        /// <summary>The battle written for this territory (index), or null.</summary>
        public BattleDef Battle(int territory) { return territory >= 0 && territory < battleAt.Length ? battleAt[territory] : null; }
        /// <summary>The deal written for this territory (index), or null.</summary>
        public DealDef Deal(int territory) { foreach (var x in Deals) if (x.Index == territory) return x; return null; }
        public HeroGift HeroAt(int territory) { foreach (var x in Heroes) if (x.Index == territory) return x; return null; }
        /// <summary>Index of the difficulty with this id, or -1.</summary>
        public int DifficultyIndex(string id) { for (int i = 0; i < Difficulties.Count; i++) if (Difficulties[i].Id == id) return i; return -1; }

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
        public static CampaignDefs Parse(string json) { return From(JsonNode.Parse(json)); }

        internal static CampaignDefs From(JsonNode root)
        {
            var d = new CampaignDefs();
            var r = root["rules"];
            if (r != null) d.Rules = CampaignRules.From(r);
            Each(root, "factions", n => d.Factions.Add(new FactionDef
            {
                Id = n.StringOr("id", ""), Capital = n.StringOr("capital", ""), Temperament = n.StringOr("temperament", ""),
                Start = n.Strings("start"), Elder = n.BoolOr("elder", false), Race = n.StringOr("race", ""), LateRace = n.StringOr("lateRace", ""),
                Demand = DemandDef.From(n["demand"]), Sworn = BonusDef.From(Sub(n["banner"], "sworn")), Taken = BonusDef.From(Sub(n["banner"], "taken")),
                Final = BonusDef.From(n["final"]),
            }));
            for (int i = 0; i < d.Factions.Count; i++) if (d.Factions[i].Elder) d.Elder = i;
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
                    Layout = n.StringOr("layout", ""), Weather = n.StringOr("weather", null), Modifiers = n.Strings("modifiers"), Capital = n.BoolOr("capital", false),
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
            foreach (var t in d.Territories) if (t.Weather == null) t.Weather = d.Terrain(t.Terrain).Weather;
            d.battleAt = new BattleDef[d.Territories.Count];
            Each(root, "battles", n =>
            {
                var b = BattleDef.From(n);
                int at = d.Territory(b.Territory);
                if (at < 0 || d.battleAt[at] != null) throw new FormatException("campaign json: battle for an unknown or doubled territory " + b.Territory);
                d.battleAt[at] = b;
                d.Battles.Add(b);
            });
            Each(root, "difficulties", n => d.Difficulties.Add(DifficultyDef.From(n)));
            Each(root, "deals", n =>
            {
                var x = DealDef.From(n);
                x.Index = d.Territory(x.Territory);
                if (x.Index < 0 || d.Deal(x.Index) != null) throw new FormatException("campaign json: deal for an unknown or doubled territory " + x.Territory);
                d.Deals.Add(x);
            });
            Each(root, "heroes", n =>
            {
                var x = new HeroGift { Territory = n.StringOr("territory", ""), Hero = n.StringOr("hero", "") };
                x.Index = d.Territory(x.Territory);
                if (x.Index < 0 || x.Hero.Length == 0) throw new FormatException("campaign json: hero " + x.Hero + " for an unknown territory " + x.Territory);
                d.Heroes.Add(x);
            });
            Each(root, "treasures", n =>
            {
                var tr = new TreasureDef
                {
                    Id = n.StringOr("id", ""), Territory = n.StringOr("territory", ""), StartGold = n.IntOr("startGold", 0),
                    WavePercent = n.IntOr("wavePercent", 0), FreeBuilding = n.StringOr("freeBuilding", ""),
                };
                tr.Index = d.Territory(tr.Territory);
                if (tr.Index < 0 || d.TreasureAt(tr.Index) != null) throw new FormatException("campaign json: treasure " + tr.Id + " has an unknown or doubled territory " + tr.Territory);
                d.Treasures.Add(tr);
            });
            var story = root["story"];
            if (story != null)
            {
                d.StoryElves = d.Territory(story.StringOr("elves", ""));
                d.StoryHags = d.Territory(story.StringOr("hags", ""));
                d.StoryGlacians = d.Territory(story.StringOr("glacians", ""));
            }
            foreach (var f in d.Factions)
                if (d.Territory(f.Capital) < 0) throw new FormatException("campaign json: faction " + f.Id + " has unknown capital " + f.Capital);
            return d;
        }

        static JsonNode Sub(JsonNode n, string key) { return n == null ? null : n[key]; }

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
        public int AttackFood = 30, AttackGold = 0;
        /// <summary>Extra food an attack costs for each territory the attacker holds (0: the flat AttackFood).</summary>
        public int AttackFoodPerTerritory = 0;
        public int FortifyGold = 120, FortifyMax = 3, FortifyDefence = 12;
        /// <summary>Per fort level, the defender's extra battle bonus in a match there.</summary>
        public int FortifyWavePercent = 10, FortifyStartGold = 50;
        /// <summary>Bonuses bought for the next battle: price per step, what a step gives, steps at most.</summary>
        public int BuyGoldPrice = 100, BuyGoldAmount = 150, BuyWoodAmount = 0, BuyStoneAmount = 0, BuyWavePrice = 120, BuyWavePercent = 10, BuyBuildingPrice = 150, BuyMaxSteps = 2;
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
        /// <summary>Extra AI score for attacking an unknown region whose relic is still in the ground.</summary>
        public int TreasureTargetBonus = 40;
        /// <summary>Free buildings relics may add to one battle at most (on top of MaxFreeBuildings).</summary>
        public int MaxTreasureBuildings = 2;
        /// <summary>Act III. Dread rises by DreadPerTurn each round, plus DreadPerTaken for each rival held by force; at
        /// DreadCap with no Banner flying the road to the Spire opens for a last march. The Elder Pact's strength in a rule-resolved battle
        /// grows by DreadStrengthPercent of the Dread.</summary>
        public int DreadPerTurn = 3, DreadPerTaken = 2, DreadCap = 100, DreadStrengthPercent = 30;
        /// <summary>Food each home region of a taken rival costs its holder a round.</summary>
        public int UnrestFood = 15;
        /// <summary>Relation a rival needs with the player before it swears to the Banner.</summary>
        public int SwornRelation = 20;
        /// <summary>The Elder Pact's turn: chance to strike (plus ElderStrikePerDread percent of the Dread), the least
        /// chance to win it strikes at (tenths of a percent), chance to raise a fort, the fort its lands start with.</summary>
        public int ElderStrikeChance = 30, ElderStrikePerDread = 40, ElderMinChance = 300, ElderFortifyChance = 35, ElderStartFort = 1;
        /// <summary>How many of the attackers' lane towers a defender brings down before reaching their town sends them home.</summary>
        public int DefendTowers = 2;
        /// <summary>Settling a battle (CampaignSettle.cs), in percent: with no friend, a friendly nation (at peace, relation
        /// FriendlyRelation or more), a pact, a partner riding along; what each supply bought adds and all of them at most;
        /// what each fort level adds when the player defends.</summary>
        public int SettleAlone = 10, SettleFriendly = 25, SettlePact = 40, SettleRiding = 60, FriendlyRelation = 15;
        public int SettlePerSupply = 2, SettleSupplyMax = 10, SettlePerFort = 5;
        /// <summary>How much better a nation thinks of the player who fought for its land and saved it (CampaignRescue.cs).</summary>
        public int RescueGain = 20;
        /// <summary>A lost battle's price: gold (at most what there is) and, in Act III, Dread; and the percent of the gold the
        /// winner takes when the player's last region would have fallen.</summary>
        public int LossGold = 40, LossDread = 2, LastStandToll = 50;
        /// <summary>The difficulty a save from before they existed plays on.</summary>
        public string SaveDifficulty = "normal";
        /// <summary>A rival's announced march is shown only when it is at least this likely, in percent.</summary>
        public int IntentMinChance = 15;
        /// <summary>A battle plays below its land's own tier until the player holds this many regions for each tier: the campaign starts easy and climbs slowly.</summary>
        public int LandsPerTier = 5;
        /// <summary>The hags' blight (CampaignBlight.cs), in points a round: in the Elder Pact's own land; into a region for
        /// each such neighbour (BlightMaxSources at most), less BlightFortSlow a fort level; healed with none beside it.
        /// The player is warned again at BlightDeepAt; a faction's last BlightSpare regions are never lost.</summary>
        public int BlightHome = 20, BlightSpread = 5, BlightMaxSources = 2, BlightFortSlow = 2, BlightHeal = 10;
        public int BlightDeepAt = 60, BlightSpare = 4, BlightAfterLoss = 50, BlightFreedPercent = 40, BlightStirCap = 50;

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
        /// <summary>The race its towns play in battles against the player (empty: human).</summary>
        public string Race = "";
        /// <summary>The Elder Pact: the race its towns play once the story's truth is out (empty: no change).</summary>
        public string LateRace = "";
        /// <summary>Territories held at the start besides the capital.</summary>
        public string[] Start;
        /// <summary>The Elder Pact: no land at the start, no diplomacy; it enters the map when the story wakes it.</summary>
        public bool Elder;
        /// <summary>What this nation asks before it swears to the player's Banner.</summary>
        public DemandDef Demand = new DemandDef();
        /// <summary>What it brings to the player's battles against the Elder Pact (the final battle among them) once sworn, or once taken.</summary>
        public BonusDef Sworn = new BonusDef(), Taken = new BonusDef();
        /// <summary>The Elder Pact only: what its city has standing in the final battle.</summary>
        public BonusDef Final = new BonusDef();
    }

    /// <summary>
    /// A nation's price for swearing to the Banner. Gold, food, relics and regions are handed over when the oath is
    /// taken; the rest are conditions: no betrayal or broken pact of the player's on its record, no attack on it for
    /// PeaceTurns turns, and no fort on any region of the player's with the Unfortified special.
    /// </summary>
    public sealed class DemandDef
    {
        public int Gold, Food, Treasures, Regions, PeaceTurns;
        public bool NoBrokenFaith;
        public string Unfortified = "";

        public static DemandDef From(JsonNode n)
        {
            var d = new DemandDef();
            if (n == null) return d;
            d.Gold = n.IntOr("gold", 0); d.Food = n.IntOr("food", 0); d.Treasures = n.IntOr("treasures", 0);
            d.Regions = n.IntOr("regions", 0); d.PeaceTurns = n.IntOr("peaceTurns", 0);
            d.NoBrokenFaith = n.BoolOr("noBrokenFaith", false); d.Unfortified = n.StringOr("unfortified", "");
            return d;
        }
    }

    /// <summary>A battle bonus written in the data: gold, a first-wave percent, buildings standing ready.</summary>
    public sealed class BonusDef
    {
        public int StartGold, WavePercent;
        public string[] FreeBuildings = new string[0];
        public bool Empty { get { return StartGold == 0 && WavePercent == 0 && FreeBuildings.Length == 0; } }

        public static BonusDef From(JsonNode n)
        {
            var b = new BonusDef();
            if (n == null) return b;
            b.StartGold = n.IntOr("startGold", 0); b.WavePercent = n.IntOr("wavePercent", 0);
            b.FreeBuildings = n.Strings("freeBuildings");
            return b;
        }
    }

    /// <summary>A relic of the unknown lands: whoever first holds its region carries its small boon into every battle.</summary>
    public sealed class TreasureDef
    {
        public string Id = "", Territory = "", FreeBuilding = "";
        public int Index = -1, StartGold, WavePercent;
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
        /// <summary>The weather of battles here: its own, or its terrain's (null: none).</summary>
        public string Weather;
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
