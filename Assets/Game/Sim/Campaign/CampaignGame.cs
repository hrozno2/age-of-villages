using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    public enum ActionResult : byte
    {
        Ok, NotYourTurn, Unknown, NotNeighbour, OwnTerritory, NotYours, CannotAfford, AtMax, AlreadyActed, Refused,
        WrongStance, NoPact, Locked, NeedsBanner,
    }

    public enum BuyKind : byte { StartGold, FirstWave, FreeBuilding }

    /// <summary>
    /// "The Long Dry": the conquest campaign as plain deterministic rules. The player acts (attack, fortify, buy
    /// battle bonuses, trade, pacts, peace, ask an ally for help, answer offers), then ends the turn; each AI faction
    /// then moves by rule and the round's income comes in. A battle of the player's (attacking, or defending against an
    /// AI) stops the flow with <see cref="CampaignState.Pending"/> set until <see cref="Resolve"/> gets its result;
    /// AI-against-AI battles resolve by a seeded rule. Same defs, seed and calls give the same campaign.
    /// </summary>
    public sealed partial class CampaignGame
    {
        public readonly CampaignDefs Defs;
        public readonly CampaignState State;

        public CampaignGame(CampaignDefs defs, CampaignState state) { Defs = defs; State = state; }

        /// <summary>What happened since the player last ended the turn (AI moves, income, the player's own actions).</summary>
        public IReadOnlyList<CampaignEvent> Events { get { return State.Events; } }
        public CampaignRules Rules { get { return Defs.Rules; } }
        public int Player { get { return State.Player; } }
        public int FactionCount { get { return Defs.Factions.Count; } }
        public int TerritoryCount { get { return Defs.Territories.Count; } }
        public bool Over { get { return State.Phase == CampaignPhase.Over; } }
        /// <summary>True once the player has won; false while running or after a loss.</summary>
        public bool PlayerWon { get { return Over && State.Winner == State.Player; } }

        /// <summary>A new campaign with the player as this faction id, on this difficulty (null: the rules before there were any).</summary>
        public static CampaignGame New(CampaignDefs d, int seed, string playerFaction, string difficulty = null)
        {
            int n = d.Factions.Count, t = d.Territories.Count;
            var s = new CampaignState
            {
                Player = d.Faction(playerFaction) < 0 ? 0 : d.Faction(playerFaction),
                Rng = Mix((uint)seed),
                Owner = new int[t], Fort = new int[t], DiscoveredBy = new int[t],
                Factions = new FactionState[n],
                Relation = new int[n * n], Stances = new Stance[n * n], StanceTurn = new int[n * n], Memories = new Memory[n * n],
            };
            s.Treasure = new int[t];
            s.Tries = new int[t];
            s.Difficulty = d.DifficultyIndex(difficulty);
            for (int i = 0; i < t; i++) { s.Owner[i] = -1; s.DiscoveredBy[i] = -1; s.Treasure[i] = -1; }
            for (int i = 0; i < n * n; i++) s.Memories[i] = new Memory();
            for (int f = 0; f < n; f++)
            {
                s.Factions[f] = new FactionState { Gold = d.Rules.StartGold, Food = d.Rules.StartFood };
                if (d.Factions[f].Elder) { s.Factions[f].Alive = false; continue; } // the Elder Pact sleeps until the story wakes it
                s.Owner[d.Territory(d.Factions[f].Capital)] = f;
                foreach (var id in d.Factions[f].Start) { int k = d.Territory(id); if (k >= 0) s.Owner[k] = f; }
            }
            if (d.Factions[s.Player].Elder) s.Player = 0;
            var g = new CampaignGame(d, s);
            for (int f = 0; f < n; f++)
                if (f != s.Player && !d.Factions[f].Elder) g.Add(EventKind.Greet, f, s.Player, -1, 0, CampaignEvents.Greet, f);
            if (g.Story) g.Beat(StoryBeat.Race);
            g.Add(EventKind.TurnStart, s.Player, -1, -1, s.Turn, "", -1);
            g.PlanMarches();
            return g;
        }

        /// <summary>The player leads a faction of their own making in the picked nation's place.</summary>
        public void Found(string name, string race, string style) { State.OwnName = name ?? ""; State.OwnRace = race ?? ""; State.OwnStyle = style ?? ""; }

        // ---- queries -------------------------------------------------------------------------------------------

        public int Owner(int territory) { return State.Owner[territory]; }
        public int FortLevel(int territory) { return State.Fort[territory]; }
        public int Gold(int faction) { return State.Factions[faction].Gold; }
        public int Food(int faction) { return State.Factions[faction].Food; }
        public bool Alive(int faction) { return State.Factions[faction].Alive; }
        public int Relation(int a, int b) { return a == b ? 0 : State.Relation[State.Pair(a, b)]; }
        public Stance StanceOf(int a, int b) { return a == b ? Stance.Pact : State.Stances[State.Pair(a, b)]; }
        /// <summary>What b has done to a, as a remembers it.</summary>
        public Memory MemoryOf(int a, int b) { return State.Memories[State.Pair(a, b)]; }
        public IReadOnlyList<Offer> Offers { get { return State.Offers; } }
        public IReadOnlyList<int> Discoveries { get { return State.DiscoveredOrder; } }
        public int DiscoveredCount { get { return State.DiscoveredOrder.Count; } }
        public bool IsDiscovered(int territory) { return State.DiscoveredBy != null && territory >= 0 && territory < State.DiscoveredBy.Length && State.DiscoveredBy[territory] >= 0; }
        public int DiscoveredBy(int territory) { return State.DiscoveredBy != null && territory >= 0 && territory < State.DiscoveredBy.Length ? State.DiscoveredBy[territory] : -1; }

        public int MaxSpine
        {
            get
            {
                int m = 0;
                foreach (var t in Defs.Territories) if (t.Spine > m) m = t.Spine;
                return m;
            }
        }

        public int SpineTerritory(int order)
        {
            for (int i = 0; i < Defs.Territories.Count; i++) if (Defs.Territories[i].Spine == order) return i;
            return -1;
        }

        public bool SpineLocked(int territory, out int requiredTerritory)
        {
            requiredTerritory = -1;
            if (territory < 0 || territory >= TerritoryCount) return false;
            int spine = Defs.Territories[territory].Spine;
            if (spine <= 1) return false;
            int prev = SpineTerritory(spine - 1);
            if (prev < 0 || IsDiscovered(prev)) return false;
            requiredTerritory = prev;
            return true;
        }

        public bool FinalSpineDiscovered()
        {
            int max = MaxSpine;
            if (max <= 0) return true;
            int last = SpineTerritory(max);
            return last < 0 || IsDiscovered(last);
        }

        public int Held(int faction)
        {
            int c = 0;
            for (int i = 0; i < State.Owner.Length; i++) if (State.Owner[i] == faction) c++;
            return c;
        }

        public int Capital(int faction) { return Defs.Territory(Defs.Factions[faction].Capital); }

        /// <summary>Whether the faction holds a territory joined to this one.</summary>
        public bool Borders(int faction, int territory)
        {
            foreach (int k in Defs.Territories[territory].Links) if (State.Owner[k] == faction) return true;
            return false;
        }

        /// <summary>Whether the two factions hold joined territories.</summary>
        public bool Neighbours(int a, int b)
        {
            for (int i = 0; i < State.Owner.Length; i++)
                if (State.Owner[i] == a && Borders(b, i)) return true;
            return false;
        }

        /// <summary>The territories the faction can attack now (joined to one it holds, or the Spire by an open road, not its own, and unlocked).</summary>
        public List<int> Targets(int faction)
        {
            var r = new List<int>();
            for (int i = 0; i < State.Owner.Length; i++)
                if (State.Owner[i] != faction && (faction == State.Player ? Reaches(i) : Borders(faction, i)) && !SpineLocked(i, out _) && !SpireBarred(faction, i)) r.Add(i);
            return r;
        }

        /// <summary>Gold and food the faction takes in at the end of a round.</summary>
        public void Income(int faction, out int gold, out int food)
        {
            gold = Rules.BaseGold; food = Rules.BaseFood;
            for (int i = 0; i < State.Owner.Length; i++)
            {
                if (State.Owner[i] != faction) continue;
                var t = Defs.Territories[i];
                var sp = Defs.Special(t.Special);
                gold += t.Gold + sp.Gold;
                food += t.Food + sp.Food;
            }
            foreach (var l in State.Leases)
                if (l.Faction == faction) { var sp = Defs.Special(Defs.Territories[l.Territory].Special); gold += sp.Gold; food += sp.Food; }
        }

        /// <summary>
        /// Food an attack costs this faction now: AttackFood, plus AttackFoodPerTerritory for each territory it holds
        /// (longer supply lines; 0 in the rules leaves the flat price).
        /// </summary>
        public int AttackFoodCost(int faction)
        {
            return Rules.AttackFood + (Rules.AttackFoodPerTerritory > 0 ? Rules.AttackFoodPerTerritory * Held(faction) : 0);
        }

        /// <summary>
        /// The faction that is far ahead (holds at least LeaderMinTerritories and LeaderPercent of the next biggest), or -1.
        /// </summary>
        public int FarAhead()
        {
            int best = -1, bestN = 0, second = 0;
            for (int f = 0; f < FactionCount; f++)
            {
                if (IsElder(f)) continue;
                int h = Held(f);
                if (h > bestN) { second = bestN; bestN = h; best = f; }
                else if (h > second) second = h;
            }
            if (best < 0 || bestN < Rules.LeaderMinTerritories) return -1;
            return (long)bestN * 100 >= (long)(second < 1 ? 1 : second) * Rules.LeaderPercent ? best : -1;
        }

        public bool Weak(int faction) { return Held(faction) <= Rules.WeakTerritories || State.Factions[faction].LostLately > 0; }

        /// <summary>
        /// How far leader a trusts b: relation, less what betrayals and broken pacts still cost, plus a little for
        /// trades and help.
        /// </summary>
        public int Trust(int a, int b)
        {
            var m = MemoryOf(a, b);
            var t = Temper(a);
            int trades = m.Trades > 5 ? 5 : m.Trades;
            return Relation(a, b) - m.Betrayals * t.GrudgePerBetrayal - m.Broken * t.GrudgePerBetrayal / 2 + trades * 2 + m.Helped * 3 - m.Refused * 2;
        }

        public TemperamentDef Temper(int faction) { return Defs.Temperament(Defs.Factions[faction].Temperament); }

        /// <summary>
        /// The bonus a faction brings to a battle on this territory: its held specials (and leased ones), capped; the
        /// steps it bought; the territory's modifiers for that side; its forts there when defending.
        /// </summary>
        public BattleBonus BonusFor(int faction, int territory, bool attacking, int ally)
        {
            var b = new BattleBonus();
            if (faction >= 0)
            {
                int gold = 0, wave = 0;
                var free = new List<string>();
                for (int i = 0; i < State.Owner.Length; i++)
                    if (State.Owner[i] == faction) AddSpecial(Defs.Special(Defs.Territories[i].Special), ref gold, ref wave, free);
                foreach (var l in State.Leases)
                    if (l.Faction == faction) AddSpecial(Defs.Special(Defs.Territories[l.Territory].Special), ref gold, ref wave, free);
                b.StartGold = gold > Rules.MaxStartGold ? Rules.MaxStartGold : gold;
                b.WavePercent = wave > Rules.MaxWavePercent ? Rules.MaxWavePercent : wave;
                for (int i = 0; i < free.Count && i < Rules.MaxFreeBuildings; i++) b.FreeBuildings.Add(free[i]);
                var fs = State.Factions[faction];
                b.StartGold += fs.BuyGold * Rules.BuyGoldAmount;
                b.WavePercent += fs.BuyWave * Rules.BuyWavePercent;
                for (int i = 0; i < fs.BuyBuilding; i++) b.FreeBuildings.Add(Rules.BuyBuilding);
                AddTreasures(b, faction);
                if (State.DiscoveredBy != null)
                    for (int i = 0; i < State.DiscoveredBy.Length && i < Defs.Territories.Count; i++)
                        if (State.DiscoveredBy[i] == faction && !string.IsNullOrEmpty(Defs.Territories[i].DiscoveryModifier))
                            AddModifier(b, Defs.Territories[i].DiscoveryModifier, attacking);
            }
            if (ally >= 0) { b.StartGold += Rules.AllyStartGold; b.WavePercent += Rules.AllyWavePercent; }
            if (!attacking)
            {
                int fort = State.Fort[territory];
                b.StartGold += fort * Rules.FortifyStartGold;
                b.WavePercent += fort * Rules.FortifyWavePercent;
            }
            var t = Defs.Territories[territory];
            foreach (var id in Defs.Terrain(t.Terrain).Modifiers) AddModifier(b, id, attacking);
            foreach (var id in t.Modifiers) AddModifier(b, id, attacking);
            return b;
        }

        static void AddSpecial(SpecialDef sp, ref int gold, ref int wave, List<string> free)
        {
            gold += sp.StartGold;
            wave += sp.WavePercent;
            if (!string.IsNullOrEmpty(sp.FreeBuilding) && !free.Contains(sp.FreeBuilding)) free.Add(sp.FreeBuilding);
        }

        void AddModifier(BattleBonus b, string id, bool attacking)
        {
            var m = Defs.Modifier(id);
            if (m == null) return;
            bool mine = m.Side == "both" || (m.Side == "attacker") == attacking;
            if (!mine) return;
            b.StartGold += m.StartGold;
            b.WavePercent += m.WavePercent;
            if (!string.IsNullOrEmpty(m.FreeBuilding)) b.FreeBuildings.Add(m.FreeBuilding);
        }

        /// <summary>The battle an attack by attacker on territory would be (no state changes; the seed is the one given).</summary>
        public BattleSetup MakeBattle(int attacker, int territory, int seed, int attackerAlly, int defenderAlly)
        {
            var t = Defs.Territories[territory];
            int defender = State.Owner[territory];
            var b = new BattleSetup
            {
                Territory = territory, TerritoryId = t.Id, Layout = t.Layout, Weather = t.Weather, Seed = seed,
                Attacker = attacker, Defender = defender,
                AttackerId = Defs.Factions[attacker].Id, DefenderId = defender >= 0 ? Defs.Factions[defender].Id : "",
                PlayerAttacks = attacker == State.Player, AttackerAlly = attackerAlly, DefenderAlly = defenderAlly,
            };
            Copy(BonusFor(attacker, territory, true, attackerAlly), b.AttackerBonus);
            Copy(BonusFor(defender, territory, false, defenderAlly), b.DefenderBonus);
            foreach (var id in Defs.Terrain(t.Terrain).Modifiers) b.Modifiers.Add(id);
            foreach (var id in t.Modifiers) b.Modifiers.Add(id);
            AddBanner(b);
            AddMission(b);
            return b;
        }

        static void Copy(BattleBonus from, BattleBonus to)
        {
            to.StartGold = from.StartGold; to.WavePercent = from.WavePercent;
            to.FreeBuildings.Clear(); to.FreeBuildings.AddRange(from.FreeBuildings);
        }

        /// <summary>Strength of each side in a rule-resolved battle.</summary>
        public void Strength(BattleSetup b, out int attack, out int defend)
        {
            var r = Rules;
            var t = Defs.Territories[b.Territory];
            attack = r.AttackBase + Cap(Held(b.Attacker) * r.PerTerritory, r.PerTerritoryCap) + BonusStrength(b.AttackerBonus);
            if (b.AttackerAlly >= 0) attack += r.AllyStrength;
            if (b.Attacker == State.Player) attack += r.HumanEdge;
            defend = b.Defender < 0 ? r.NeutralDefence : r.DefendBase + Cap(Held(b.Defender) * r.PerTerritory, r.PerTerritoryCap);
            defend += Defs.Terrain(t.Terrain).Defence + State.Fort[b.Territory] * r.FortifyDefence + BonusStrength(b.DefenderBonus);
            if (t.Capital && b.Defender >= 0) defend += r.CapitalDefence;
            if (b.DefenderAlly >= 0) defend += r.AllyStrength;
            if (b.Defender >= 0 && b.Defender == State.Player) defend += r.HumanEdge;
            var dif = Difficulty;
            if (dif != null && b.PlayerAttacks) defend += dif.Strength;
            else if (dif != null && b.Defender >= 0 && b.Defender == State.Player) attack += dif.Strength;
            if (IsElder(b.Attacker)) attack += State.Dread * r.DreadStrengthPercent / 100;
            if (IsElder(b.Defender)) defend += State.Dread * r.DreadStrengthPercent / 100;
        }

        static int Cap(int v, int cap) { return v > cap ? cap : v; }

        int BonusStrength(BattleBonus b)
        {
            var r = Rules;
            return (r.BonusGoldUnit > 0 ? b.StartGold / r.BonusGoldUnit * r.StrengthPerBonusGold : 0)
                + b.WavePercent * r.StrengthPerWavePercent + b.FreeBuildings.Count * r.StrengthPerBuilding;
        }

        /// <summary>The attacker's chance to win by rule, in tenths of a percent.</summary>
        public int AttackChance(BattleSetup b)
        {
            Strength(b, out int a, out int d);
            if (a < 1) a = 1;
            if (d < 1) d = 1;
            return (int)((long)a * 1000 / (a + d));
        }

        /// <summary>
        /// The rule's verdict on a battle, from its own seed (it does not touch the campaign): what AI battles use, and
        /// what a screen can offer as "resolve without fighting".
        /// </summary>
        public BattleResult AutoResolve(BattleSetup b)
        {
            uint x = Mix((uint)b.Seed ^ 0x5bd1e995u);
            bool attackerWins = (int)(Next(ref x) % 1000u) < AttackChance(b);
            return new BattleResult { PlayerWon = attackerWins == b.PlayerAttacks };
        }

        // ---- player actions ------------------------------------------------------------------------------------

        bool PlayerTurn { get { return State.Phase == CampaignPhase.PlayerTurn; } }

        /// <summary>Attack a territory joined to one of the player's: starts the battle (see <see cref="State"/>.Pending).</summary>
        public ActionResult Attack(int territory)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            if (territory < 0 || territory >= TerritoryCount) return ActionResult.Unknown;
            int p = State.Player;
            if (State.Owner[territory] == p) return ActionResult.OwnTerritory;
            if (!Reaches(territory)) return ActionResult.NotNeighbour;
            if (SpineLocked(territory, out _)) return ActionResult.Locked;
            if (SpireBarred(p, territory)) return ActionResult.NeedsBanner;
            var fs = State.Factions[p];
            if (fs.Attacks >= 1) return ActionResult.AlreadyActed;
            if (fs.Food < AttackFoodCost(p) || fs.Gold < Rules.AttackGold) return ActionResult.CannotAfford;
            StartAttack(p, territory);
            return ActionResult.Ok;
        }

        /// <summary>Raise a held territory's fort a level, for gold.</summary>
        public ActionResult Fortify(int territory)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            return DoFortify(State.Player, territory);
        }

        ActionResult DoFortify(int f, int territory)
        {
            if (territory < 0 || territory >= TerritoryCount) return ActionResult.Unknown;
            if (State.Owner[territory] != f) return ActionResult.NotYours;
            if (State.Fort[territory] >= Rules.FortifyMax) return ActionResult.AtMax;
            var fs = State.Factions[f];
            if (fs.Gold < Rules.FortifyGold) return ActionResult.CannotAfford;
            fs.Gold -= Rules.FortifyGold;
            State.Fort[territory]++;
            Add(EventKind.Fortified, f, -1, territory, State.Fort[territory], "", -1);
            return ActionResult.Ok;
        }

        /// <summary>Buy a step of a bonus for the player's next battle.</summary>
        public ActionResult Buy(BuyKind kind)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            return DoBuy(State.Player, kind);
        }

        public int Price(BuyKind kind)
        {
            return kind == BuyKind.StartGold ? Rules.BuyGoldPrice : kind == BuyKind.FirstWave ? Rules.BuyWavePrice : Rules.BuyBuildingPrice;
        }

        ActionResult DoBuy(int f, BuyKind kind)
        {
            var fs = State.Factions[f];
            int steps = kind == BuyKind.StartGold ? fs.BuyGold : kind == BuyKind.FirstWave ? fs.BuyWave : fs.BuyBuilding;
            if (steps >= Rules.BuyMaxSteps) return ActionResult.AtMax;
            int price = Price(kind);
            if (fs.Gold < price) return ActionResult.CannotAfford;
            fs.Gold -= price;
            if (kind == BuyKind.StartGold) fs.BuyGold++;
            else if (kind == BuyKind.FirstWave) fs.BuyWave++;
            else fs.BuyBuilding++;
            return ActionResult.Ok;
        }

        ActionResult CanTalk(int f)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            if (f < 0 || f >= FactionCount || f == State.Player || IsElder(f) || !State.Factions[f].Alive) return ActionResult.Unknown;
            if (State.Factions[f].DealtTurn == State.Turn) return ActionResult.AlreadyActed;
            return ActionResult.Ok;
        }

        /// <summary>Put a trade to a leader; it is taken or refused at once (one proposal per leader per turn).</summary>
        public ActionResult OfferTrade(int faction, TradeDeal deal)
        {
            var c = CanTalk(faction);
            if (c != ActionResult.Ok) return c;
            int p = State.Player;
            if (!Valid(p, faction, deal)) return ActionResult.CannotAfford;
            State.Factions[faction].DealtTurn = State.Turn;
            if (!AcceptsTrade(faction, p, deal))
            {
                Add(EventKind.TradeRefused, p, faction, -1, 0, CampaignEvents.Taunt, faction);
                return ActionResult.Refused;
            }
            DoTrade(p, faction, deal);
            return ActionResult.Ok;
        }

        /// <summary>Ask a leader at peace for a pact.</summary>
        public ActionResult ProposePact(int faction)
        {
            var c = CanTalk(faction);
            if (c != ActionResult.Ok) return c;
            if (StanceOf(State.Player, faction) != Stance.Peace) return ActionResult.WrongStance;
            State.Factions[faction].DealtTurn = State.Turn;
            if (!AcceptsPact(faction, State.Player))
            {
                Add(EventKind.PactRefused, State.Player, faction, -1, 0, CampaignEvents.Taunt, faction);
                return ActionResult.Refused;
            }
            MakePact(State.Player, faction, faction);
            return ActionResult.Ok;
        }

        /// <summary>Ask a leader at war for peace.</summary>
        public ActionResult ProposePeace(int faction)
        {
            var c = CanTalk(faction);
            if (c != ActionResult.Ok) return c;
            if (StanceOf(State.Player, faction) != Stance.War) return ActionResult.WrongStance;
            State.Factions[faction].DealtTurn = State.Turn;
            if (!AcceptsPeace(faction, State.Player))
            {
                Add(EventKind.PactRefused, State.Player, faction, -1, 1, CampaignEvents.Taunt, faction);
                return ActionResult.Refused;
            }
            MakePeace(State.Player, faction, faction);
            return ActionResult.Ok;
        }

        /// <summary>End a pact openly (less bad than attacking through it, still remembered).</summary>
        public ActionResult BreakPact(int faction)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            if (faction < 0 || faction >= FactionCount || faction == State.Player || IsElder(faction)) return ActionResult.Unknown;
            if (StanceOf(State.Player, faction) != Stance.Pact) return ActionResult.NoPact;
            DoBreakPact(State.Player, faction);
            return ActionResult.Ok;
        }

        /// <summary>Ask a pact partner to help in the next battle (its help is a bonus for that battle).</summary>
        public ActionResult AskHelp(int faction)
        {
            var c = CanTalk(faction);
            if (c != ActionResult.Ok) return c;
            int p = State.Player;
            if (StanceOf(p, faction) != Stance.Pact) return ActionResult.NoPact;
            if (State.Factions[p].Helper >= 0) return ActionResult.AlreadyActed;
            State.Factions[faction].DealtTurn = State.Turn;
            if (!AcceptsHelp(faction, p))
            {
                MemoryOf(p, faction).Refused++;
                Add(EventKind.HelpRefused, faction, p, -1, 0, CampaignEvents.Taunt, faction);
                return ActionResult.Refused;
            }
            GiveHelp(faction, p);
            return ActionResult.Ok;
        }

        /// <summary>Take an AI leader's offer (index into <see cref="Offers"/>).</summary>
        public ActionResult AcceptOffer(int index)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            if (index < 0 || index >= State.Offers.Count) return ActionResult.Unknown;
            var o = State.Offers[index];
            int p = State.Player;
            if (o.Kind == OfferKind.Pact && StanceOf(p, o.From) != Stance.Peace) { State.Offers.RemoveAt(index); return ActionResult.WrongStance; }
            if (o.Kind == OfferKind.Peace && StanceOf(p, o.From) != Stance.War) { State.Offers.RemoveAt(index); return ActionResult.WrongStance; }
            if (o.Kind == OfferKind.Trade && !Valid(o.From, p, o.Deal)) { State.Offers.RemoveAt(index); return ActionResult.CannotAfford; }
            State.Offers.RemoveAt(index);
            if (o.Kind == OfferKind.Pact) MakePact(o.From, p, o.From);
            else if (o.Kind == OfferKind.Peace) MakePeace(o.From, p, o.From);
            else if (o.Kind == OfferKind.Trade) DoTrade(o.From, p, o.Deal);
            return ActionResult.Ok;
        }

        public ActionResult DeclineOffer(int index)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            if (index < 0 || index >= State.Offers.Count) return ActionResult.Unknown;
            var o = State.Offers[index];
            State.Offers.RemoveAt(index);
            Shift(o.From, State.Player, -3);
            return ActionResult.Ok;
        }

        /// <summary>
        /// End the player's turn: the AI factions move in order, then the round's income comes in and a new turn
        /// starts. Stops early (Phase Battle) when an AI attacks the player; <see cref="Resolve"/> carries on.
        /// </summary>
        public ActionResult EndTurn()
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            State.Events.Clear();
            State.Offers.Clear();
            State.AiCursor = 0;
            RunAi();
            return ActionResult.Ok;
        }

        /// <summary>Report the result of the pending battle; the campaign carries on (or ends).</summary>
        public ActionResult Resolve(BattleResult result)
        {
            if (State.Phase != CampaignPhase.Battle || State.Pending == null) return ActionResult.NotYourTurn;
            var b = State.Pending;
            State.Pending = null;
            State.Phase = CampaignPhase.PlayerTurn;
            bool attackerWon = result.PlayerWon == b.PlayerAttacks;
            Settle(b, attackerWon);
            if (CheckEnd()) return ActionResult.Ok;
            if (StartContest()) return ActionResult.Ok; // the Elder Pact's next claim on the player's land
            if (State.AiCursor >= 0) RunAi();
            return ActionResult.Ok;
        }

        // ---- shared rules --------------------------------------------------------------------------------------

        // An attack by f on territory: stance changes, food, then the battle: pending for the player, by rule otherwise.
        // True when the battle waits for the player.
        bool StartAttack(int f, int territory)
        {
            int d = State.Owner[territory];
            var fs = State.Factions[f];
            fs.Attacks++;
            fs.Food -= AttackFoodCost(f);
            fs.Gold -= Rules.AttackGold;
            if (d >= 0)
            {
                if (f == State.Player) State.Factions[d].AttackedTurn = State.Turn;
                var st = StanceOf(f, d);
                if (st == Stance.Pact) Betray(f, d);
                else if (st == Stance.Peace) DeclareWar(f, d);
            }
            int attackerAlly = fs.Helper;
            int defenderAlly = d >= 0 ? DefenderHelp(d, f) : -1;
            int seed = LessonSeed > 0 ? LessonSeed : (int)(NextRng() & 0x7fffffff);
            var b = MakeBattle(f, territory, seed, attackerAlly, defenderAlly);
            Add(EventKind.Attack, f, d, territory, 0, "", -1);
            bool playerIn = f == State.Player || d == State.Player;
            if (playerIn)
            {
                State.Pending = b;
                State.Phase = CampaignPhase.Battle;
                return true;
            }
            var r = AutoResolve(b);
            Settle(b, r.PlayerWon == b.PlayerAttacks);
            return false;
        }

        // The ally that helps defender d against attacker f: the player's agreed helper, or an AI pact partner who
        // answers (not one that is in a pact with the attacker too).
        int DefenderHelp(int d, int f)
        {
            var ds = State.Factions[d];
            if (ds.Helper >= 0) return ds.Helper;
            if (d == State.Player) return -1;
            for (int a = 0; a < FactionCount; a++)
            {
                if (a == d || a == f || !State.Factions[a].Alive || a == State.Player) continue;
                if (StanceOf(a, d) != Stance.Pact || StanceOf(a, f) == Stance.Pact) continue;
                if (AcceptsHelp(a, d)) { GiveHelp(a, d); return a; }
            }
            return -1;
        }

        void Settle(BattleSetup b, bool attackerWon)
        {
            int f = b.Attacker, d = b.Defender;
            ClearBattleBonus(f);
            if (d >= 0) ClearBattleBonus(d);
            // The first field won from the Elder Pact: its Glacian prisoners learn who lied to them.
            if (Story && (IsElder(f) || IsElder(d)) && (f == State.Player ? attackerWon : d == State.Player && !attackerWon)) Beat(StoryBeat.Truth);
            if (f == State.Player || (d >= 0 && d == State.Player)) AfterPlayerBattle(b, attackerWon == (f == State.Player));
            if (attackerWon && LastStand(b)) return;
            if (attackerWon) Capture(b.Territory, f);
            else if (d < 0) Add(EventKind.Defended, d, f, b.Territory, 0, "", -1);
            else Add(EventKind.Defended, d, f, b.Territory, 0, Voice(d, f, CampaignEvents.Win, CampaignEvents.Lose), Speaker(d, f));
        }

        void ClearBattleBonus(int f)
        {
            var fs = State.Factions[f];
            fs.BuyGold = fs.BuyWave = fs.BuyBuilding = 0;
            fs.Helper = -1;
        }

        // The AI side of a pair speaks when the player is one of them; otherwise the first named.
        int Speaker(int a, int b)
        {
            if (a == State.Player) return b;
            return a;
        }

        // What the speaker says: winKey when the AI side came out on top (a, the doer, is the winner here).
        string Voice(int winner, int loser, string winKey, string loseKey)
        {
            if (winner >= 0 && winner != State.Player) return winKey;
            if (loser >= 0 && loser != State.Player) return loseKey;
            return "";
        }

        void Capture(int territory, int f)
        {
            int o = State.Owner[territory];
            State.Owner[territory] = f;
            State.Fort[territory] = 0;
            for (int i = State.Leases.Count - 1; i >= 0; i--)
                if (State.Leases[i].Territory == territory) State.Leases.RemoveAt(i);
            string quote = Voice(f, o, CampaignEvents.Win, CampaignEvents.Lose);
            int speaker = o >= 0 ? Speaker(f, o) : f;
            if (o < 0 && f == State.Player) { quote = ""; speaker = -1; }
            Add(EventKind.Captured, f, o, territory, 0, quote, speaker);
            BreakBlight(territory, o, f);
            var t = Defs.Territories[territory];
            if (t.Unknown && State.DiscoveredBy != null && State.DiscoveredBy[territory] < 0)
            {
                State.DiscoveredBy[territory] = f;
                State.DiscoveredOrder.Add(territory);
                if (t.DiscoveryGold > 0) State.Factions[f].Gold += t.DiscoveryGold;
                if (t.DiscoveryFood > 0) State.Factions[f].Food += t.DiscoveryFood;
                Add(EventKind.Discovered, f, -1, territory, t.Spine, t.Id, -1);
                Found(territory, f);
            }
            if (o >= 0)
            {
                MemoryOf(o, f).Taken++;
                Shift(o, f, -Rules.TakenPenalty);
                Lost(o, f, territory);
            }
            RefreshUnity();
        }

        // Faction o has lost a territory to f: it knows it is under pressure, and with nothing left it is gone.
        void Lost(int o, int f, int territory)
        {
            State.Factions[o].LostLately++;
            if (Held(o) == 0)
            {
                State.Factions[o].Alive = false;
                State.Factions[o].Sworn = false;
                ClearBattleBonus(o);
                for (int g = 0; g < FactionCount; g++)
                    if (g != o) { SetStance(o, g, Stance.Peace); }
                for (int i = State.Leases.Count - 1; i >= 0; i--)
                    if (State.Leases[i].Faction == o) State.Leases.RemoveAt(i);
                for (int i = State.Offers.Count - 1; i >= 0; i--)
                    if (State.Offers[i].From == o) State.Offers.RemoveAt(i);
                Add(EventKind.Eliminated, o, f, territory, 0, o != State.Player ? CampaignEvents.Lose : "", o != State.Player ? o : -1);
            }
        }

        void Betray(int f, int d)
        {
            SetStance(f, d, Stance.War);
            var m = MemoryOf(d, f);
            m.Betrayals++;
            m.LastBetrayal = State.Turn;
            Shift(d, f, -Rules.BetrayPenalty * Temper(d).Grudge / 100);
            for (int c = 0; c < FactionCount; c++)
                if (c != f && c != d && State.Factions[c].Alive) Shift(c, f, -Rules.BetrayWitnessPenalty * Temper(c).Grudge / 100);
            Add(EventKind.Betrayed, f, d, -1, 0, BetrayQuote(f), Speaker(d, f));
        }

        // "betray" is a leader's line about the player breaking faith with it; a leader who breaks faith taunts.
        string BetrayQuote(int doer) { return doer == State.Player ? CampaignEvents.Betray : CampaignEvents.Taunt; }

        void DeclareWar(int f, int d)
        {
            SetStance(f, d, Stance.War);
            MemoryOf(d, f).WarsDeclared++;
            Shift(d, f, -Rules.WarPenalty);
            Add(EventKind.WarDeclared, f, d, -1, 0, CampaignEvents.War, Speaker(f, d));
        }

        void DoBreakPact(int f, int d)
        {
            SetStance(f, d, Stance.Peace);
            MemoryOf(d, f).Broken++;
            Shift(d, f, -Rules.BreakPactPenalty * Temper(d).Grudge / 100);
            Add(EventKind.PactBroken, f, d, -1, 0, BetrayQuote(f), Speaker(d, f));
        }

        void MakePact(int a, int b, int speaker)
        {
            SetStance(a, b, Stance.Pact);
            Shift(a, b, Rules.PactGain);
            Add(EventKind.PactMade, a, b, -1, 0, CampaignEvents.Pact, speaker == State.Player ? -1 : speaker);
        }

        void MakePeace(int a, int b, int speaker)
        {
            SetStance(a, b, Stance.Peace);
            Shift(a, b, Rules.PactGain / 2);
            Add(EventKind.PeaceMade, a, b, -1, 0, CampaignEvents.Pact, speaker == State.Player ? -1 : speaker);
        }

        void GiveHelp(int helper, int to)
        {
            State.Factions[helper].Gold -= Rules.AllyHelpGold;
            State.Factions[to].Helper = helper;
            MemoryOf(to, helper).Helped++;
            Shift(to, helper, Rules.HelpGain);
            Add(EventKind.HelpGiven, helper, to, -1, Rules.AllyHelpGold, CampaignEvents.Pact, helper == State.Player ? -1 : helper);
        }

        void SetStance(int a, int b, Stance st)
        {
            State.Stances[State.Pair(a, b)] = State.Stances[State.Pair(b, a)] = st;
            State.StanceTurn[State.Pair(a, b)] = State.StanceTurn[State.Pair(b, a)] = State.Turn;
            if (st != Stance.Pact)
            {
                // Help promised under a pact goes with it: nobody marches against its own side.
                if (State.Factions[a].Helper == b) State.Factions[a].Helper = -1;
                if (State.Factions[b].Helper == a) State.Factions[b].Helper = -1;
            }
            if (st != Stance.Pact && (a == State.Player || b == State.Player))
            {
                // An oath to the Banner stands on the pact under it.
                var other = State.Factions[a == State.Player ? b : a];
                if (other.Sworn) { other.Sworn = false; RefreshUnity(); }
            }
        }

        void Shift(int a, int b, int by)
        {
            int v = Relation(a, b) + by;
            if (v < Rules.RelationMin) v = Rules.RelationMin;
            if (v > Rules.RelationMax) v = Rules.RelationMax;
            State.Relation[State.Pair(a, b)] = State.Relation[State.Pair(b, a)] = v;
        }

        // ---- deals ---------------------------------------------------------------------------------------------

        int DealValue(int gold, int food, int special)
        {
            int v = gold + food * Rules.FoodValuePercent / 100;
            if (special >= 0) v += Defs.Special(Defs.Territories[special].Special).Value * Rules.LeaseTurns;
            return v;
        }

        // Whether giver can pay its side of the deal to taker and taker its side.
        bool Valid(int giver, int taker, TradeDeal d)
        {
            if (d == null || d.GiveGold < 0 || d.GiveFood < 0 || d.AskGold < 0 || d.AskFood < 0) return false;
            var g = State.Factions[giver];
            var t = State.Factions[taker];
            if (g.Gold < d.GiveGold || g.Food < d.GiveFood || t.Gold < d.AskGold || t.Food < d.AskFood) return false;
            if (d.GiveSpecial >= 0 && (d.GiveSpecial >= TerritoryCount || State.Owner[d.GiveSpecial] != giver)) return false;
            if (d.AskSpecial >= 0 && (d.AskSpecial >= TerritoryCount || State.Owner[d.AskSpecial] != taker)) return false;
            return true;
        }

        /// <summary>Whether leader a takes this deal from b (b gives the Give side).</summary>
        public bool AcceptsTrade(int a, int b, TradeDeal d)
        {
            if (StanceOf(a, b) == Stance.War) return false;
            int given = DealValue(d.GiveGold, d.GiveFood, d.GiveSpecial);
            int asked = DealValue(d.AskGold, d.AskFood, d.AskSpecial);
            if (asked == 0) return given > 0;
            int need = Temper(a).Greed - Trust(a, b) / 2;
            if (FarAhead() == b) need += 30;
            if (need < 60) need = 60;
            return (long)given * 100 >= (long)asked * need;
        }

        public bool AcceptsPact(int a, int b)
        {
            if (IsElder(a) || IsElder(b)) return false;
            if (StanceOf(a, b) != Stance.Peace || FarAhead() == b) return false;
            var t = Temper(a);
            int need = t.PactNeed - (Weak(a) ? t.WeakPactDiscount : 0);
            return Trust(a, b) >= need;
        }

        public bool AcceptsPeace(int a, int b)
        {
            if (IsElder(a) || IsElder(b)) return false;
            if (StanceOf(a, b) != Stance.War) return false;
            if (State.Turn - State.StanceTurn[State.Pair(a, b)] < Rules.WarMinTurns) return false;
            if (FarAhead() == b && !Weak(a)) return false;
            return Trust(a, b) >= (Weak(a) ? Rules.PeaceNeedWeak : Rules.PeaceNeed);
        }

        bool AcceptsHelp(int a, int b)
        {
            var t = Temper(a);
            if (StanceOf(a, b) != Stance.Pact || State.Factions[a].Gold < t.Reserve + Rules.AllyHelpGold) return false;
            return Roll(100) < t.Helpful + Trust(a, b) / 4;
        }

        void DoTrade(int giver, int taker, TradeDeal d)
        {
            var g = State.Factions[giver];
            var t = State.Factions[taker];
            g.Gold -= d.GiveGold; t.Gold += d.GiveGold;
            g.Food -= d.GiveFood; t.Food += d.GiveFood;
            t.Gold -= d.AskGold; g.Gold += d.AskGold;
            t.Food -= d.AskFood; g.Food += d.AskFood;
            if (d.GiveSpecial >= 0) State.Leases.Add(new Lease { Territory = d.GiveSpecial, Faction = taker, Until = State.Turn + Rules.LeaseTurns });
            if (d.AskSpecial >= 0) State.Leases.Add(new Lease { Territory = d.AskSpecial, Faction = giver, Until = State.Turn + Rules.LeaseTurns });
            MemoryOf(taker, giver).Trades++;
            MemoryOf(giver, taker).Trades++;
            Shift(giver, taker, Rules.TradeGain);
            int ai = giver == State.Player ? taker : giver;
            Add(EventKind.TradeAccepted, giver, taker, -1, d.GiveGold + d.AskGold, CampaignEvents.Trade, ai == State.Player ? -1 : ai);
        }

        // ---- the round -----------------------------------------------------------------------------------------

        // The AI factions move from AiCursor on, in faction order (skipping the player); then the round ends.
        void RunAi()
        {
            while (State.AiCursor >= 0 && State.AiCursor < FactionCount)
            {
                int f = State.AiCursor++;
                if (f == State.Player || !State.Factions[f].Alive || Asleep) continue;
                if (AiTurn(f)) return; // a battle with the player waits
                if (CheckEnd()) return;
            }
            State.AiCursor = -1;
            EndRound();
        }

        void EndRound()
        {
            for (int f = 0; f < FactionCount; f++)
            {
                var fs = State.Factions[f];
                if (!fs.Alive) continue;
                Income(f, out int gold, out int food);
                fs.Gold += gold;
                fs.Food += food;
                if (f == State.Player) Add(EventKind.Income, f, -1, -1, gold, "", -1);
            }
            for (int a = 0; a < FactionCount; a++)
                for (int b = a + 1; b < FactionCount; b++)
                {
                    var st = StanceOf(a, b);
                    int goal = st == Stance.Pact ? 30 : st == Stance.War ? -30 : 0;
                    int v = Relation(a, b);
                    int step = Rules.RelationDrift;
                    if (v < goal) Shift(a, b, goal - v < step ? goal - v : step);
                    else if (v > goal) Shift(a, b, -(v - goal < step ? v - goal : step));
                }
            for (int i = State.Leases.Count - 1; i >= 0; i--)
                if (State.Leases[i].Until <= State.Turn) State.Leases.RemoveAt(i);
            for (int f = 0; f < FactionCount; f++) { State.Factions[f].LostLately = 0; State.Factions[f].Attacks = 0; }
            StoryRound();
            BlightRound();
            State.Turn++;
            if (CheckEnd()) return;
            Add(EventKind.TurnStart, State.Player, -1, -1, State.Turn, "", -1);
            PlanMarches();
            StartContest();
        }

        /// <summary>
        /// Whether this faction has won. With the story on (an Elder Pact in the data): the player wins by taking The
        /// Black Spire under the Banner; a rival nation by holding every other nation's capital; the Elder Pact only by
        /// Dread (see CheckEnd). Without it, the old rule: every rival capital, or WinTerritories held (plus the final
        /// spine when required).
        /// </summary>
        public bool Wins(int f)
        {
            if (!State.Factions[f].Alive) return false;
            if (Story)
            {
                if (IsElder(f)) return false;
                if (f == State.Player) return State.Owner[Spire] == f && (BannerFlying || (!Strict && State.ElderEntered));
                if (!Strict && State.Factions[State.Player].Alive) return false; // a player still on the map is still in it
                for (int g = 0; g < FactionCount; g++)
                    if (g != f && !IsElder(g) && State.Owner[Capital(g)] != f) return false;
                return true;
            }
            if (Held(f) >= Rules.WinTerritories && (Rules.WinNeedsFinalSpine == 0 || FinalSpineDiscovered())) return true;
            for (int g = 0; g < FactionCount; g++)
                if (g != f && State.Owner[Capital(g)] != f) return false;
            return true;
        }

        bool CheckEnd()
        {
            if (Lesson) return false; // a training chapter ends by its own last step
            if (State.Phase == CampaignPhase.Over) return true;
            int p = State.Player;
            int winner = -1;
            for (int f = 0; f < FactionCount && winner < 0; f++) if (Wins(f)) winner = f;
            if (winner < 0 && Story && State.ElderEntered && State.Dread >= Rules.DreadCap && !BannerFlying && Strict)
            {
                // The nations were still apart when the Dread was full: the hags' winter takes the map.
                State.Ending = Ending.Dread;
                Finish(Elder);
                return true;
            }
            if (winner < 0 && State.Turn > Rules.MaxTurns && Strict)
            {
                int best = -1;
                for (int f = 0; f < FactionCount; f++) if (!IsElder(f) && (best < 0 || Held(f) > Held(best))) best = f;
                winner = best;
                if (Story && winner == p) { State.Ending = Ending.Fallen; winner = -1; Finish(-1); return true; } // out of time is not the Banner's win
            }
            if (winner >= 0)
            {
                Finish(winner);
                return true;
            }
            if (!State.Factions[p].Alive)
            {
                Finish(-1);
                return true;
            }
            return false;
        }

        void Finish(int winner)
        {
            State.Phase = CampaignPhase.Over;
            State.Pending = null;
            State.AiCursor = -1;
            State.Winner = winner;
            int p = State.Player;
            if (State.Ending == Ending.None) State.Ending = winner == p ? EndingNow : Ending.Fallen;
            if (winner == p)
            {
                for (int f = 0; f < FactionCount; f++)
                    if (f != p) Add(EventKind.Won, p, f, -1, State.Turn, CampaignEvents.Lose, f);
            }
            else
            {
                int speaker = winner >= 0 ? winner : -1;
                Add(EventKind.Lost, p, winner, -1, State.Turn, speaker >= 0 ? CampaignEvents.Win : "", speaker);
            }
        }

        // ---- plumbing ------------------------------------------------------------------------------------------

        void Add(EventKind kind, int faction, int other, int territory, int amount, string quote, int speaker)
        {
            State.Events.Add(new CampaignEvent
            {
                Turn = State.Turn, Kind = kind, Faction = faction, Other = other, Territory = territory, Amount = amount,
                Quote = quote ?? "", Speaker = speaker,
            });
        }

        internal int Roll(int max)
        {
            uint x = State.Rng;
            uint v = Next(ref x);
            State.Rng = x;
            return max <= 1 ? 0 : (int)(v % (uint)max);
        }

        uint NextRng()
        {
            uint x = State.Rng;
            uint v = Next(ref x);
            State.Rng = x;
            return v;
        }

        static uint Next(ref uint x)
        {
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            return x;
        }

        /// <summary>A seed spread over the bits (so seeds 1, 2, 3 do not start alike); never 0.</summary>
        internal static uint Mix(uint v)
        {
            v ^= v >> 16; v *= 0x7feb352dU; v ^= v >> 15; v *= 0x846ca68bU; v ^= v >> 16;
            return v == 0 ? 1u : v;
        }
    }
}
